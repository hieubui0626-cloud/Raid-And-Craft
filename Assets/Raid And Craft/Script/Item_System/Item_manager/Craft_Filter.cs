using System;
using System.Collections.Generic;

/// <summary>Trạng thái nút bấm Craft/Forge.</summary>
public enum Craft_Status
{
    /// <summary>Không còn kết quả nào khớp.</summary>
    NoResult,
    /// <summary>Còn nhiều kết quả và chưa chọn dòng nào: nút chưa sáng.</summary>
    Multiple,
    /// <summary>Chốt được một kết quả nhưng chưa đủ nguyên liệu/Blueprint.</summary>
    NeedMaterials,
    /// <summary>Đủ nguyên liệu nhưng thiếu Coin.</summary>
    NeedCoin,
    /// <summary>Sáng nút: bấm được.</summary>
    Ready,
    /// <summary>Influ của Material không hợp ô của món: chặn.</summary>
    InfluNotAllowed,
}

/// <summary>
/// Bộ lọc kết quả cho bàn Craft/Forge (không dùng MonoBehaviour, kiểm tra được không cần chạy game).
/// Lọc dần: bỏ thêm gì vào bàn thì danh sách kết quả hẹp lại. Nút chỉ sáng khi còn đúng 1 kết quả (hoặc người chơi chọn một dòng
/// khi còn nhiều), đủ nguyên liệu và đủ Coin. Nguyên liệu bỏ dư được: chỉ trừ phần cần, từ Tier thấp lên cao.
/// </summary>
public static class Craft_Filter
{
    // ------------------------------------------------------------------
    // CRAFT
    // ------------------------------------------------------------------

    /// <summary>
    /// Các công thức còn khớp với những gì trong bàn: bàn Craft không có món trang bị; Blueprint (nếu có) phải đúng của công thức;
    /// mọi nguyên liệu đã bỏ phải phù hợp công thức (vai trò Base, thuộc một họ trong Requirements). Bàn trống = mọi công thức.
    /// </summary>
    public static void FilterCraft(Craft_Inputs inputs, IReadOnlyList<Craft_Recipe> recipes, List<Craft_Recipe> result)
    {
        result.Clear();
        if (inputs == null || inputs.Conflict || inputs.Equipment != null) return;

        foreach (Craft_Recipe recipe in recipes)
        {
            if (recipe == null) continue;
            if (inputs.Blueprint != null && recipe.Blueprint != inputs.Blueprint) continue;

            bool compatible = true;
            foreach (Material_Stack m in inputs.Materials)
            {
                if (!recipe.AcceptsMaterial(m.material)) { compatible = false; break; }
            }

            if (compatible) result.Add(recipe);
        }
    }

    /// <summary>
    /// Dựng kế hoạch Craft nếu bàn có đủ Blueprint và nguyên liệu (chưa tính Coin). Trừ từ Tier thấp lên cao cho từng dòng Requirements;
    /// Tier món = Tier_Rules.CraftTier của phần tiêu thụ, kẹp bởi maxTier. False nếu thiếu.
    /// </summary>
    public static bool TryBuildCraftPlan(Craft_Recipe recipe, Craft_Inputs inputs, out Craft_Plan plan)
    {
        plan = null;
        if (recipe == null || inputs == null || inputs.Conflict || inputs.Equipment != null) return false;
        if (recipe.Blueprint == null || inputs.Blueprint != recipe.Blueprint) return false;

        var remaining = new Dictionary<Material_Item_Data, int>();
        foreach (Material_Stack m in inputs.Materials) remaining[m.material] = m.count;

        var consumed = new List<Material_Stack>();

        foreach (Craft_Recipe.Material_Requirement req in recipe.Requirements)
        {
            if (req.family == null) return false;

            var pool = new List<Material_Item_Data>();
            foreach (KeyValuePair<Material_Item_Data, int> kv in remaining)
            {
                if (kv.Value > 0 && req.family.Contains(kv.Key) && kv.Key.HasRole(Material_Item_Data.Craft_Role.Base)) pool.Add(kv.Key);
            }

            SortLowTierFirst(pool);

            int need = Math.Max(1, req.count);
            foreach (Material_Item_Data material in pool)
            {
                if (need <= 0) break;

                int take = Math.Min(remaining[material], need);
                remaining[material] -= take;
                need -= take;
                AddConsumed(consumed, material, take);
            }

            if (need > 0) return false;
        }

        plan = new Craft_Plan
        {
            Recipe = recipe,
            Blueprint = recipe.Blueprint,
            CoinCost = recipe.CoinCost,
            Tier = Tier_Rules.CraftTier(ToAmounts(consumed), recipe.MaxTier),
        };
        plan.ConsumedMaterials.AddRange(consumed);
        return true;
    }

    /// <summary>
    /// Trạng thái nút Craft. chosen: dòng người chơi click chọn khi còn nhiều kết quả (null = chưa chọn).
    /// selected/plan: kết quả đang chốt và kế hoạch của nó (plan chỉ có khi đủ nguyên liệu).
    /// </summary>
    public static Craft_Status EvaluateCraft(IReadOnlyList<Craft_Recipe> matches, Craft_Inputs inputs, int coins, Craft_Recipe chosen,
        out Craft_Recipe selected, out Craft_Plan plan)
    {
        selected = null;
        plan = null;

        if (matches == null || matches.Count == 0) return Craft_Status.NoResult;

        if (matches.Count == 1) selected = matches[0];
        else if (chosen != null && Contains(matches, chosen)) selected = chosen;
        else return Craft_Status.Multiple;

        if (!TryBuildCraftPlan(selected, inputs, out plan)) return Craft_Status.NeedMaterials;
        if (coins < plan.CoinCost) return Craft_Status.NeedCoin;
        return Craft_Status.Ready;
    }

    // ------------------------------------------------------------------
    // FORGE
    // ------------------------------------------------------------------

    /// <summary>
    /// Các thao tác Forge còn khớp: bàn Forge có đúng một món trang bị và không có Blueprint; mọi nguyên liệu đã bỏ phải có vai trò
    /// thao tác cần; thao tác không áp dụng được cho món thì ẩn (Gỡ Influ khi món không có Influ, Nâng Tier khi Tier mới không lớn hơn,
    /// Roll Base khi base không có Base Rolls, Roll Affix khi pool của Material rỗng, Đổi Influ khi Material không có Influ nào).
    /// affixDatabase dùng áp nhóm loại trừ khi tính pool Affix (null = bỏ qua loại trừ).
    /// </summary>
    public static void FilterForge(Craft_Inputs inputs, IReadOnlyList<Forge_Operation> operations, Affix_Database affixDatabase,
        IReadOnlyList<Craft_Recipe> recipes, List<Forge_Operation> result)
    {
        result.Clear();
        if (inputs == null || inputs.Conflict || inputs.Equipment == null || inputs.Blueprint != null) return;

        foreach (Forge_Operation op in operations)
        {
            if (op == null) continue;
            if (IsForgeVisible(op, inputs, affixDatabase, recipes)) result.Add(op);
        }
    }

    /// <summary>Dựng kế hoạch Forge nếu thao tác hiện được và đủ nguyên liệu (chưa tính Coin). False nếu thiếu.</summary>
    public static bool TryBuildForgePlan(Forge_Operation op, Craft_Inputs inputs, Affix_Database affixDatabase, IReadOnlyList<Craft_Recipe> recipes,
        out Craft_Plan plan)
    {
        plan = null;
        if (op == null || inputs == null) return false;
        if (!IsForgeVisible(op, inputs, affixDatabase, recipes)) return false;

        BuildForgePreview(op, inputs, recipes, out Craft_Plan preview, out bool enough);
        if (!enough) return false;

        plan = preview;
        return true;
    }

    /// <summary>Trạng thái nút Forge (cùng quy tắc với EvaluateCraft).</summary>
    public static Craft_Status EvaluateForge(IReadOnlyList<Forge_Operation> matches, Craft_Inputs inputs, Affix_Database affixDatabase,
        IReadOnlyList<Craft_Recipe> recipes, int coins, Forge_Operation chosen, out Forge_Operation selected, out Craft_Plan plan)
    {
        selected = null;
        plan = null;

        if (matches == null || matches.Count == 0) return Craft_Status.NoResult;

        if (matches.Count == 1) selected = matches[0];
        else if (chosen != null && Contains(matches, chosen)) selected = chosen;
        else return Craft_Status.Multiple;

        if (!TryBuildForgePlan(selected, inputs, affixDatabase, recipes, out plan)) return Craft_Status.NeedMaterials;
        if (selected.Type == Forge_Operation_Type.ChangeInflu &&
            !Roll_Rules.HasApplicableInflu(plan.EffectMaterial, inputs.Equipment.Base.EquipSlot))
            return Craft_Status.InfluNotAllowed;
        if (coins < plan.CoinCost) return Craft_Status.NeedCoin;

        return Craft_Status.Ready;

        
    }

    private static bool IsForgeVisible(Forge_Operation op, Craft_Inputs inputs, Affix_Database affixDatabase, IReadOnlyList<Craft_Recipe> recipes)
    {
        Item_Instance item = inputs.Equipment;
        if (item == null || inputs.Conflict || inputs.Blueprint != null) return false;

        var required = op.RequiredRole;

        // Mọi nguyên liệu đã bỏ phải có vai trò cần; thao tác không cần Material thì bàn không được có Material.
        if (!op.NeedsMaterial)
        {
            if (inputs.Materials.Count > 0) return false;
        }
        else
        {
            foreach (Material_Stack m in inputs.Materials)
            {
                if (!m.material.HasRole(required)) return false;

                // Material không dùng được với món có Tier cao hơn Tier của Material.
                if (m.material.RarityTier < item.Tier) return false;
            }
        }

        switch (op.Type)
        {
            case Forge_Operation_Type.RollBase:
                if (!(item.Base is Equippable_Item_Data asset) || asset.BaseRolls.Count == 0) return false;
                break;

            case Forge_Operation_Type.RemoveInflu:
                if (item.Influ == null) return false;
                break;

            case Forge_Operation_Type.RaiseTier:
            {
                // Nâng Tier theo công thức của chính món: nguyên liệu thuộc họ trong Requirements và có Tier CAO HƠN Tier món.
                Craft_Recipe recipe = FindRecipeFor(item.Base, recipes);
                if (recipe == null || item.Tier >= recipe.MaxTier) return false;

                foreach (Material_Stack m in inputs.Materials)
                {
                    if (!recipe.AcceptsMaterial(m.material) || m.material.RarityTier <= item.Tier) return false;
                }
                break;
            }
        }

        // Kiểm tra theo Material đã bỏ (chưa bỏ gì thì giữ nguyên hiện).
        if (op.NeedsMaterial && inputs.Materials.Count > 0)
        {
            BuildForgePreview(op, inputs, recipes, out Craft_Plan preview, out _);
            Material_Item_Data effect = preview.EffectMaterial;
            if (effect == null) return false;

            switch (op.Type)
            {
                case Forge_Operation_Type.RollAffix:
                {
                    var pool = new List<Affix_Data>();
                    effect.GetAffixPool(item.Base.EquipSlot, item.AffixLines, affixDatabase, pool);
                    if (pool.Count == 0) return false;
                    break;
                }

                case Forge_Operation_Type.ChangeInflu:
                {
                    var options = new List<Material_Item_Data.Influ_Option>();
                    effect.GetInfluOptions(options);
                    if (options.Count == 0) return false;
                    break;
                }

                case Forge_Operation_Type.RaiseTier:
                    if (preview.Tier <= item.Tier) return false;
                    break;
            }
        }

        return true;
    }

    // Kế hoạch từ những nguyên liệu đang có (có thể chưa đủ): enough = đã đủ MaterialCount.
    private static void BuildForgePreview(Forge_Operation op, Craft_Inputs inputs, IReadOnlyList<Craft_Recipe> recipes, out Craft_Plan plan, out bool enough)
    {
        plan = new Craft_Plan { Operation = op, CoinCost = op.CoinCost, Tier = inputs.Equipment != null ? inputs.Equipment.Tier : 1 };
        enough = true;

        if (!op.NeedsMaterial) return;

        if (op.Type == Forge_Operation_Type.RaiseTier)
        {
            BuildRaiseTierPreview(inputs, recipes, plan, out enough);
            return;
        }

        var pool = new List<Material_Item_Data>();
        var remaining = new Dictionary<Material_Item_Data, int>();
        foreach (Material_Stack m in inputs.Materials)
        {
            if (!m.material.HasRole(op.RequiredRole)) continue;
            pool.Add(m.material);
            remaining[m.material] = m.count;
        }

        SortLowTierFirst(pool);

        var consumed = new List<Material_Stack>();
        int need = op.MaterialCount;
        Material_Item_Data last = null;

        foreach (Material_Item_Data material in pool)
        {
            if (need <= 0) break;

            int take = Math.Min(remaining[material], need);
            need -= take;
            AddConsumed(consumed, material, take);
            last = material;
        }

        plan.ConsumedMaterials.AddRange(consumed);
        plan.EffectMaterial = last;
        enough = need <= 0;
    }

    // Nâng Tier: số lượng và họ nguyên liệu lấy từ công thức của món (Requirements), chỉ nhận Material có Tier cao hơn Tier món,
    // trừ từ Tier thấp lên cao. Tier mới = trung bình theo trọng số phần tiêu thụ, kẹp bởi maxTier của công thức.
    private static void BuildRaiseTierPreview(Craft_Inputs inputs, IReadOnlyList<Craft_Recipe> recipes, Craft_Plan plan, out bool enough)
    {
        enough = false;
        Item_Instance item = inputs.Equipment;
        Craft_Recipe recipe = item != null ? FindRecipeFor(item.Base, recipes) : null;
        if (recipe == null) return;

        var remaining = new Dictionary<Material_Item_Data, int>();
        foreach (Material_Stack m in inputs.Materials)
        {
            if (m.material.RarityTier > item.Tier) remaining[m.material] = m.count;
        }

        var consumed = new List<Material_Stack>();
        enough = true;

        foreach (Craft_Recipe.Material_Requirement req in recipe.Requirements)
        {
            if (req.family == null) { enough = false; continue; }

            var pool = new List<Material_Item_Data>();
            foreach (KeyValuePair<Material_Item_Data, int> kv in remaining)
            {
                if (kv.Value > 0 && req.family.Contains(kv.Key) && kv.Key.HasRole(Material_Item_Data.Craft_Role.Base)) pool.Add(kv.Key);
            }

            SortLowTierFirst(pool);

            int need = Math.Max(1, req.count);
            foreach (Material_Item_Data material in pool)
            {
                if (need <= 0) break;

                int take = Math.Min(remaining[material], need);
                remaining[material] -= take;
                need -= take;
                AddConsumed(consumed, material, take);
                plan.EffectMaterial = material;
            }

            if (need > 0) enough = false;
        }

        plan.ConsumedMaterials.AddRange(consumed);
        if (consumed.Count > 0) plan.Tier = Math.Max(item.Tier, Tier_Rules.CraftTier(ToAmounts(consumed), recipe.MaxTier));
    }

    /// <summary>Công thức làm ra loại món này (dùng cho Nâng Tier). Null nếu không có.</summary>
    public static Craft_Recipe FindRecipeFor(Item_Data item, IReadOnlyList<Craft_Recipe> recipes)
    {
        if (item == null || recipes == null) return null;

        foreach (Craft_Recipe recipe in recipes)
        {
            if (recipe != null && recipe.Result == item) return recipe;
        }

        return null;
    }

    /// <summary>Trên bàn có Material Tier thấp hơn Tier món không (UI dùng để báo lý do không có thao tác).</summary>
    public static bool HasLowerTierMaterial(Craft_Inputs inputs)
    {
        if (inputs == null || inputs.Equipment == null) return false;

        foreach (Material_Stack m in inputs.Materials)
        {
            if (m.material.RarityTier < inputs.Equipment.Tier) return true;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // TIỆN ÍCH
    // ------------------------------------------------------------------

    private static void SortLowTierFirst(List<Material_Item_Data> list)
    {
        list.Sort((a, b) =>
        {
            int c = a.RarityTier.CompareTo(b.RarityTier);
            return c != 0 ? c : string.CompareOrdinal(a.ItemId, b.ItemId);
        });
    }

    private static void AddConsumed(List<Material_Stack> consumed, Material_Item_Data material, int count)
    {
        if (count <= 0) return;

        for (int i = 0; i < consumed.Count; i++)
        {
            if (consumed[i].material == material)
            {
                consumed[i] = new Material_Stack(material, consumed[i].count + count);
                return;
            }
        }

        consumed.Add(new Material_Stack(material, count));
    }

    private static List<Tier_Amount> ToAmounts(IReadOnlyList<Material_Stack> consumed)
    {
        var list = new List<Tier_Amount>(consumed.Count);
        foreach (Material_Stack m in consumed) list.Add(new Tier_Amount(m.material.RarityTier, m.count));
        return list;
    }

    private static bool Contains<T>(IReadOnlyList<T> list, T item) where T : class
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == item) return true;
        }

        return false;
    }
}
