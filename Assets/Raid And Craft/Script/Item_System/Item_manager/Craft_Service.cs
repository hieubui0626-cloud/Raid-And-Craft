using System.Collections.Generic;

/// <summary>Lý do một lần Craft/Forge thất bại (khi thất bại, không có gì thay đổi: kho, Coin và món đều giữ nguyên).</summary>
public enum Craft_Error
{
    None = 0,
    /// <summary>Kế hoạch sai/thiếu dữ liệu (không có công thức, thiếu Material hiệu lực, thao tác không áp dụng được...).</summary>
    InvalidPlan,
    NotEnoughCoin,
    /// <summary>Bàn không còn đủ Blueprint hoặc nguyên liệu như kế hoạch.</summary>
    MissingItems,
    /// <summary>Forge: món cần sửa không còn trong bàn.</summary>
    TargetMissing,
    /// <summary>Craft: kho nhận thành phẩm hết chỗ.</summary>
    NoSpace,
    /// <summary>Không bốc được Affix/Influ (pool rỗng) hoặc roll Base không áp dụng được.</summary>
    RollFailed,
    /// <summary>Influ của Material không gắn được lên ô của món.</summary>
    InfluNotAllowed,
}

/// <summary>Kết quả một lần Craft/Forge. Item: món craft ra (Craft) hoặc món đã sửa (Forge).</summary>
public readonly struct Craft_Result
{
    public readonly bool Success;
    public readonly Craft_Error Error;
    public readonly Item_Instance Item;

    public Craft_Result(bool success, Craft_Error error, Item_Instance item)
    {
        Success = success;
        Error = error;
        Item = item;

    }

    public static Craft_Result Fail(Craft_Error error) => new Craft_Result(false, error, null);
    public static Craft_Result Ok(Item_Instance item) => new Craft_Result(true, Craft_Error.None, item);

    public override string ToString() => Success ? "OK" : "Lỗi: " + Error;
}

/// <summary>
/// Thực thi Craft/Forge NGUYÊN TỬ theo kế hoạch của Craft_Filter: hoặc xong tất cả, hoặc không đổi gì.
/// Thứ tự: kiểm tra (Coin, nguyên liệu, chỗ, bốc trước Affix/Influ) -> trừ Coin -> trừ nguyên liệu/Blueprint -> nhận thành phẩm hoặc áp thay đổi.
/// Lỗi ở bước nào thì hoàn lại Coin và nguyên liệu đã trừ. Chỉ trừ đúng phần kế hoạch cần, phần dư trong bàn giữ nguyên.
/// Làm việc qua IItem_Container nên dùng được với bàn lưới, Stash hay Inventory.
/// Craft nhận thành phẩm vào destination: nếu destination chính là bàn thì chỗ nguyên liệu vừa trống được tính (hoàn tác nếu vẫn không vừa).
/// </summary>
public static class Craft_Service
{
    // ------------------------------------------------------------------
    // CRAFT
    // ------------------------------------------------------------------

    public static Craft_Result TryCraft(Craft_Plan plan, IItem_Container table, IItem_Container destination, Player_Wallet wallet, System.Random rng)
    {
        if (plan == null || plan.Recipe == null || plan.Recipe.Result == null || plan.Blueprint == null || table == null || destination == null)
        {
            return Craft_Result.Fail(Craft_Error.InvalidPlan);
        }

        if (!CanPay(plan.CoinCost, wallet)) return Craft_Result.Fail(Craft_Error.NotEnoughCoin);
        if (!table.Has(plan.Blueprint, 1) || !HasMaterials(table, plan.ConsumedMaterials)) return Craft_Result.Fail(Craft_Error.MissingItems);

        // Dựng thành phẩm trước (chưa ai thấy): Tier theo kế hoạch, Base roll theo Tier đó.
        Item_Instance item = Item_Instance.Create(plan.Recipe.Result);
        item.Tier = plan.Tier;
        Roll_Rules.RollBase(item, plan.Tier, rng, allGroups: true); // Món mới: mọi dòng Base theo Tier craft

        bool sameContainer = ReferenceEquals(destination, table);
        if (!sameContainer && !destination.CanAddInstance(item)) return Craft_Result.Fail(Craft_Error.NoSpace);

        var removed = new List<KeyValuePair<Item_Data, int>>();
        bool spent = false;

        if (plan.CoinCost > 0)
        {
            if (!wallet.TrySpend(plan.CoinCost)) return Craft_Result.Fail(Craft_Error.NotEnoughCoin);
            spent = true;
        }

        if (!TryRemoveAll(table, plan.Blueprint, 1, plan.ConsumedMaterials, removed))
        {
            Rollback(table, removed, wallet, spent ? plan.CoinCost : 0);
            return Craft_Result.Fail(Craft_Error.MissingItems);
        }

        if (!destination.AddInstance(item))
        {
            Rollback(table, removed, wallet, spent ? plan.CoinCost : 0);
            return Craft_Result.Fail(Craft_Error.NoSpace);
        }

        return Craft_Result.Ok(item);
    }

    // ------------------------------------------------------------------
    // FORGE
    // ------------------------------------------------------------------

    /// <summary>Forge món target (đang nằm trong bàn) theo kế hoạch. Món được sửa tại chỗ (cùng instance, OnChanged báo cho ai đang nghe).</summary>
    public static Craft_Result TryForge(Craft_Plan plan, Item_Instance target, IItem_Container table, Player_Wallet wallet, Affix_Database affixDatabase,
        System.Random rng)
    {
        if (plan == null || plan.Operation == null || target == null || table == null) return Craft_Result.Fail(Craft_Error.InvalidPlan);
        if (!table.HasInstance(target)) return Craft_Result.Fail(Craft_Error.TargetMissing);

        Forge_Operation op = plan.Operation;
        if (op.NeedsMaterial && plan.EffectMaterial == null) return Craft_Result.Fail(Craft_Error.InvalidPlan);

        if (!CanPay(plan.CoinCost, wallet)) return Craft_Result.Fail(Craft_Error.NotEnoughCoin);
        if (!HasMaterials(table, plan.ConsumedMaterials)) return Craft_Result.Fail(Craft_Error.MissingItems);

        // Bốc trước những gì có thể thất bại (chưa đụng tới món): sau khi trừ nguyên liệu chỉ còn bước áp, không thể lỗi.
        Roll_Rules.Affix_Roll affixRoll = default;
        Influ_Data newInflu = null;
        float influRoll = 1f;
        int influVariant = -1;

        switch (op.Type)
        {
            case Forge_Operation_Type.RollAffix:
                if (!Roll_Rules.TryRollAffix(plan.EffectMaterial, target, affixDatabase, rng, out affixRoll)) return Craft_Result.Fail(Craft_Error.RollFailed);
                break;

            case Forge_Operation_Type.ChangeInflu:
                if (!Roll_Rules.HasApplicableInflu(plan.EffectMaterial, target.Base.EquipSlot)) return Craft_Result.Fail(Craft_Error.InfluNotAllowed);
                if (!Roll_Rules.TryRollInflu(plan.EffectMaterial, rng, out newInflu, out influRoll, out influVariant, target.Base.EquipSlot)) return Craft_Result.Fail(Craft_Error.RollFailed);
                break;

            case Forge_Operation_Type.RollBase:
                if (!(target.Base is Equippable_Item_Data asset) || asset.BaseRolls.Count == 0) return Craft_Result.Fail(Craft_Error.RollFailed);
                break;

            case Forge_Operation_Type.RaiseTier:
                if (plan.Tier <= target.Tier) return Craft_Result.Fail(Craft_Error.InvalidPlan);
                break;

            case Forge_Operation_Type.RemoveInflu:
                if (target.Influ == null) return Craft_Result.Fail(Craft_Error.InvalidPlan);
                break;
        }

        var removed = new List<KeyValuePair<Item_Data, int>>();
        bool spent = false;

        if (plan.CoinCost > 0)
        {
            if (!wallet.TrySpend(plan.CoinCost)) return Craft_Result.Fail(Craft_Error.NotEnoughCoin);
            spent = true;
        }

        if (!TryRemoveAll(table, null, 0, plan.ConsumedMaterials, removed))
        {
            Rollback(table, removed, wallet, spent ? plan.CoinCost : 0);
            return Craft_Result.Fail(Craft_Error.MissingItems);
        }

        // Áp thay đổi (không thể lỗi nữa).
        switch (op.Type)
        {
            case Forge_Operation_Type.RollBase:
                Roll_Rules.RollBase(target, plan.EffectMaterial.RarityTier, rng);
                break;
            case Forge_Operation_Type.RollAffix:
                target.ApplyAffix(affixRoll.line, affixRoll.replaceIndex);
                break;
            case Forge_Operation_Type.RaiseTier:
                target.Tier = plan.Tier;
                break;
            case Forge_Operation_Type.ChangeInflu:
                target.SetInflu(newInflu, influRoll, influVariant);
                break;
            case Forge_Operation_Type.RemoveInflu:
                target.SetInflu(null, 1f);
                break;
        }

        return Craft_Result.Ok(target);
    }

    // ------------------------------------------------------------------
    // NỘI BỘ
    // ------------------------------------------------------------------

    private static bool CanPay(int cost, Player_Wallet wallet)
    {
        return cost <= 0 || (wallet != null && wallet.CanAfford(cost));
    }

    private static bool HasMaterials(IItem_Container table, IReadOnlyList<Material_Stack> materials)
    {
        foreach (Material_Stack m in materials)
        {
            if (!table.Has(m.material, m.count)) return false;
        }

        return true;
    }

    // Trừ blueprint (nếu có) rồi từng nguyên liệu, ghi lại cái đã trừ để hoàn lại khi lỗi.
    private static bool TryRemoveAll(IItem_Container table, Item_Data blueprint, int blueprintCount, IReadOnlyList<Material_Stack> materials,
        List<KeyValuePair<Item_Data, int>> removed)
    {
        if (blueprint != null && blueprintCount > 0)
        {
            if (!table.TryRemove(blueprint, blueprintCount)) return false;
            removed.Add(new KeyValuePair<Item_Data, int>(blueprint, blueprintCount));
        }

        foreach (Material_Stack m in materials)
        {
            if (!table.TryRemove(m.material, m.count)) return false;
            removed.Add(new KeyValuePair<Item_Data, int>(m.material, m.count));
        }

        return true;
    }

    private static void Rollback(IItem_Container table, List<KeyValuePair<Item_Data, int>> removed, Player_Wallet wallet, int refund)
    {
        foreach (KeyValuePair<Item_Data, int> r in removed) table.Add(r.Key, r.Value);
        if (refund > 0 && wallet != null) wallet.Add(refund);
    }
}
