#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu RAC -> Tools -> Self Test -> Craft Filter: tạo asset tạm trong bộ nhớ (không ghi vào project) rồi kiểm tra Craft_Filter:
/// lọc dần theo nguyên liệu/Blueprint, nguyên liệu dư, trừ Tier thấp trước, Tier món, Coin, các thao tác Forge và điều kiện ẩn.
/// Kết quả ở Console.
/// </summary>
public static class Craft_Filter_SelfTest
{
    private static int failed;
    private static readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

    [MenuItem("RAC/Tools/Self Test/Craft Filter")]
    public static void Run()
    {
        failed = 0;
        created.Clear();

        try
        {
            TestCraft();
            TestForge();
            TestService();
        }
        finally
        {
            foreach (UnityEngine.Object o in created)
            {
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            }
        }

        if (failed == 0) Debug.Log("[Craft_Filter_SelfTest] Tất cả kiểm tra đạt.");
        else Debug.LogError($"[Craft_Filter_SelfTest] {failed} kiểm tra lỗi.");
    }

    // ------------------------------------------------------------------

    private static void TestCraft()
    {
        Material_Item_Data ore = MakeMaterial("ore", 1, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data raw = MakeMaterial("raw", 2, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data refined = MakeMaterial("refined", 3, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data wood = MakeMaterial("wood", 1, Material_Item_Data.Craft_Role.Base);

        Material_Family iron = Family(ore, raw, refined);
        Material_Family timber = Family(wood);

        Weapon_Data sword = Make<Weapon_Data>("sword");
        Weapon_Data bow = Make<Weapon_Data>("bow");
        Blueprint_Item_Data bpSword = Make<Blueprint_Item_Data>("bp_sword", ("craftedBase", sword));
        Blueprint_Item_Data bpBow = Make<Blueprint_Item_Data>("bp_bow", ("craftedBase", bow));

        Craft_Recipe swordRecipe = Recipe("r_sword", bpSword, sword, 3, 100, (iron, 3));
        Craft_Recipe bowRecipe = Recipe("r_bow", bpBow, bow, 2, 50, (timber, 2));
        var recipes = new List<Craft_Recipe> { swordRecipe, bowRecipe };
        var matches = new List<Craft_Recipe>();

        // Lọc dần
        Craft_Filter.FilterCraft(new Craft_Inputs(), recipes, matches);
        Check("Bàn trống: mọi công thức", matches.Count == 2);

        var inOre = new Craft_Inputs(); inOre.AddMaterial(ore, 1);
        Craft_Filter.FilterCraft(inOre, recipes, matches);
        Check("Bỏ quặng sắt: chỉ còn kiếm", matches.Count == 1 && matches[0] == swordRecipe);

        var inWood = new Craft_Inputs(); inWood.AddMaterial(wood, 1);
        Craft_Filter.FilterCraft(inWood, recipes, matches);
        Check("Bỏ gỗ: chỉ còn cung", matches.Count == 1 && matches[0] == bowRecipe);

        var inMix = new Craft_Inputs(); inMix.AddMaterial(ore, 1); inMix.AddMaterial(wood, 1);
        Craft_Filter.FilterCraft(inMix, recipes, matches);
        Check("Quặng + gỗ: không công thức nào", matches.Count == 0);

        var inBp = new Craft_Inputs(); inBp.SetBlueprint(bpSword);
        Craft_Filter.FilterCraft(inBp, recipes, matches);
        Check("Blueprint kiếm: chỉ còn kiếm", matches.Count == 1 && matches[0] == swordRecipe);

        var inBpWrong = new Craft_Inputs(); inBpWrong.SetBlueprint(bpBow); inBpWrong.AddMaterial(ore, 1);
        Craft_Filter.FilterCraft(inBpWrong, recipes, matches);
        Check("Blueprint cung + quặng sắt: không có", matches.Count == 0);

        var inEquip = new Craft_Inputs(); inEquip.SetEquipment(Item_Instance.Create(sword));
        Craft_Filter.FilterCraft(inEquip, recipes, matches);
        Check("Bàn Craft có món trang bị: không có", matches.Count == 0);

        // Nhiều kết quả chưa chọn / đã chọn
        Craft_Filter.FilterCraft(new Craft_Inputs(), recipes, matches);
        Check("Nhiều kết quả chưa chọn = Multiple",
            Craft_Filter.EvaluateCraft(matches, new Craft_Inputs(), 999, null, out _, out _) == Craft_Status.Multiple);
        Check("Nhiều kết quả, chọn dòng = chốt được (thiếu nguyên liệu)",
            Craft_Filter.EvaluateCraft(matches, new Craft_Inputs(), 999, swordRecipe, out Craft_Recipe sel, out _) == Craft_Status.NeedMaterials && sel == swordRecipe);

        // Đủ nguyên liệu, Tier trung bình
        var full = new Craft_Inputs(); full.SetBlueprint(bpSword);
        full.AddMaterial(ore, 1); full.AddMaterial(raw, 1); full.AddMaterial(refined, 1);
        Craft_Filter.FilterCraft(full, recipes, matches);
        Craft_Status st = Craft_Filter.EvaluateCraft(matches, full, 100, null, out _, out Craft_Plan plan);
        Check("Đủ nguyên liệu + đủ Coin = Ready, Tier 2", st == Craft_Status.Ready && plan != null && plan.Tier == 2 && plan.CoinCost == 100);
        Check("Thiếu Coin = NeedCoin", Craft_Filter.EvaluateCraft(matches, full, 99, null, out _, out _) == Craft_Status.NeedCoin);

        // Thiếu Blueprint
        var noBp = new Craft_Inputs(); noBp.AddMaterial(ore, 3);
        Craft_Filter.FilterCraft(noBp, recipes, matches);
        Check("Đủ quặng nhưng thiếu Blueprint = NeedMaterials",
            Craft_Filter.EvaluateCraft(matches, noBp, 999, null, out _, out _) == Craft_Status.NeedMaterials);

        // Dư nguyên liệu: chỉ trừ phần cần
        var over = new Craft_Inputs(); over.SetBlueprint(bpSword); over.AddMaterial(ore, 5);
        Check("Dư quặng: trừ đúng 3", Craft_Filter.TryBuildCraftPlan(swordRecipe, over, out Craft_Plan overPlan)
            && overPlan.ConsumedMaterials.Count == 1 && overPlan.ConsumedMaterials[0].count == 3 && overPlan.Tier == 1);

        // Trừ Tier thấp trước
        var mix = new Craft_Inputs(); mix.SetBlueprint(bpSword); mix.AddMaterial(refined, 5); mix.AddMaterial(ore, 1);
        Check("Trừ T1 trước rồi T3: (1 + 3x2)/3 = 2.33 -> Tier 2",
            Craft_Filter.TryBuildCraftPlan(swordRecipe, mix, out Craft_Plan mixPlan) && mixPlan.Tier == 2
            && mixPlan.ConsumedMaterials.Count == 2 && mixPlan.ConsumedMaterials[0].material == ore && mixPlan.ConsumedMaterials[1].count == 2);

        // Kẹp maxTier
        Craft_Recipe capped = Recipe("r_cap", bpSword, sword, 2, 0, (iron, 3));
        var high = new Craft_Inputs(); high.SetBlueprint(bpSword); high.AddMaterial(refined, 3);
        Check("Tier kẹp bởi maxTier", Craft_Filter.TryBuildCraftPlan(capped, high, out Craft_Plan capPlan) && capPlan.Tier == 2);

        // Hai Blueprint khác nhau = xung đột
        var conflict = new Craft_Inputs(); conflict.SetBlueprint(bpSword); conflict.SetBlueprint(bpBow);
        Craft_Filter.FilterCraft(conflict, recipes, matches);
        Check("Hai Blueprint khác nhau: không có kết quả", matches.Count == 0);
    }

    // ------------------------------------------------------------------

    private static void TestForge()
    {
        Weapon_Data sword = Make<Weapon_Data>("f_sword");
        var rollLine = new Equippable_Item_Data.Base_Roll_Line
        {
            stat = Player_Stat_Type.PhysicDamageMin,
            modifierType = Player_Stat_Modifier_Type.Flat,
            ranges = new List<Affix_Data.Tier_Range> { new Affix_Data.Tier_Range { tier = 1, min = 1, max = 2 } },
        };
        SetField(sword, "baseRolls", new List<Equippable_Item_Data.Base_Roll_Line> { rollLine });

        Forge_Operation rollBase = Forge("op_base", Forge_Operation_Type.RollBase, 1, 10);
        Forge_Operation rollAffix = Forge("op_affix", Forge_Operation_Type.RollAffix, 1, 20);
        Forge_Operation raiseTier = Forge("op_tier", Forge_Operation_Type.RaiseTier, 1, 30);
        Forge_Operation changeInflu = Forge("op_influ", Forge_Operation_Type.ChangeInflu, 1, 40);
        Forge_Operation removeInflu = Forge("op_remove", Forge_Operation_Type.RemoveInflu, 1, 5);
        var ops = new List<Forge_Operation> { rollBase, rollAffix, raiseTier, changeInflu, removeInflu };
        var matches = new List<Forge_Operation>();

        Material_Item_Data baseT1 = MakeMaterial("fb1", 1, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data baseT3 = MakeMaterial("fb3", 3, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data emptyAffix = MakeMaterial("fa_empty", 2, Material_Item_Data.Craft_Role.Affix);
        // Nâng Tier dùng công thức của chính món: 1 đơn vị nguyên liệu thuộc họ (T1, T3), Tier cao nhất 5.
        var forgeRecipes = new List<Craft_Recipe> { Recipe("f_recipe", Make<Blueprint_Item_Data>("f_rbp"), sword, 5, 0, (Family(baseT1, baseT3), 1)) };

        Stat_Influ_Data influ = Make<Stat_Influ_Data>("influ");
        var option = new Material_Item_Data.Influ_Option { influ = influ, minRoll = 1, maxRoll = 1, weight = 10 };
        Material_Item_Data influMat = MakeMaterial("fi", 2, Material_Item_Data.Craft_Role.Influ);
        SetField(influMat, "influOptions", new List<Material_Item_Data.Influ_Option> { option });

        Item_Instance item = Item_Instance.Create(sword);
        item.Tier = 2;

        // Chỉ có món: mọi thao tác trừ Gỡ Influ (món chưa có Influ)
        var onlyItem = new Craft_Inputs(); onlyItem.SetEquipment(item);
        Craft_Filter.FilterForge(onlyItem, ops, null, forgeRecipes, matches);
        Check("Chỉ có món: 4 thao tác, không có Gỡ Influ", matches.Count == 4 && !matches.Contains(removeInflu));

        // Món có Influ: hiện Gỡ Influ, đủ điều kiện không cần Material
        item.SetInflu(influ, 1f);
        Craft_Filter.FilterForge(onlyItem, ops, null, forgeRecipes, matches);
        Check("Món có Influ: hiện Gỡ Influ", matches.Contains(removeInflu));
        Check("Gỡ Influ không cần Material, chỉ tốn Coin",
            Craft_Filter.TryBuildForgePlan(removeInflu, onlyItem, null, forgeRecipes, out Craft_Plan removePlan) && removePlan.CoinCost == 5
            && Craft_Filter.EvaluateForge(new List<Forge_Operation> { removeInflu }, onlyItem, null, forgeRecipes, 4, null, out _, out _) == Craft_Status.NeedCoin);
        item.SetInflu(null, 1f);

        // Bỏ Material Influ: chỉ còn Đổi Influ
        var withInflu = new Craft_Inputs(); withInflu.SetEquipment(item); withInflu.AddMaterial(influMat, 1);
        Craft_Filter.FilterForge(withInflu, ops, null, forgeRecipes, matches);
        Check("Material Influ: chỉ còn Đổi Influ", matches.Count == 1 && matches[0] == changeInflu);
        Check("Đổi Influ đủ nguyên liệu = Ready",
            Craft_Filter.EvaluateForge(matches, withInflu, null, forgeRecipes, 40, null, out _, out Craft_Plan influPlan) == Craft_Status.Ready && influPlan.EffectMaterial == influMat);

        // Material Base T3 trên món Tier 2: Roll Base + Nâng Tier ((2+3)/2 = 2.5 -> 3)
        var withBase3 = new Craft_Inputs(); withBase3.SetEquipment(item); withBase3.AddMaterial(baseT3, 1);
        Craft_Filter.FilterForge(withBase3, ops, null, forgeRecipes, matches);
        Check("Material Base T3: Roll Base + Nâng Tier", matches.Count == 2 && matches.Contains(rollBase) && matches.Contains(raiseTier));
        Check("Nâng Tier ra Tier 3",
            Craft_Filter.TryBuildForgePlan(raiseTier, withBase3, null, forgeRecipes, out Craft_Plan tierPlan) && tierPlan.Tier == 3);

        // Material Base T1 trên món Tier 2: Material thấp hơn Tier món không dùng được => không có thao tác nào
        var withBase1 = new Craft_Inputs(); withBase1.SetEquipment(item); withBase1.AddMaterial(baseT1, 1);
        Craft_Filter.FilterForge(withBase1, ops, null, forgeRecipes, matches);
        Check("Material Base T1 trên món Tier 2: không dùng được", matches.Count == 0);
        Check("HasLowerTierMaterial báo đúng", Craft_Filter.HasLowerTierMaterial(withBase1) && !Craft_Filter.HasLowerTierMaterial(withBase3));

        // Material Affix có pool rỗng: ẩn Roll Affix
        var withAffix = new Craft_Inputs(); withAffix.SetEquipment(item); withAffix.AddMaterial(emptyAffix, 1);
        Craft_Filter.FilterForge(withAffix, ops, null, forgeRecipes, matches);
        Check("Material Affix pool rỗng: không có thao tác", matches.Count == 0);

        // Nâng Tier chỉ nhận Material Tier CAO HƠN món: món Tier 3 + Material T3 không nâng được
        Item_Instance item3 = Item_Instance.Create(sword); item3.Tier = 3;
        var sameTier = new Craft_Inputs(); sameTier.SetEquipment(item3); sameTier.AddMaterial(baseT3, 1);
        Craft_Filter.FilterForge(sameTier, ops, null, forgeRecipes, matches);
        Check("Material cùng Tier món: ẩn Nâng Tier", !matches.Contains(raiseTier) && matches.Contains(rollBase));

        // Món không có công thức: không Nâng Tier
        Check("Không có công thức của món: ẩn Nâng Tier", Craft_Filter.FindRecipeFor(Make<Weapon_Data>("f_other"), forgeRecipes) == null);

        // Bàn Forge có Blueprint: không kết quả
        var withBp = new Craft_Inputs(); withBp.SetEquipment(item); withBp.SetBlueprint(Make<Blueprint_Item_Data>("fbp"));
        Craft_Filter.FilterForge(withBp, ops, null, forgeRecipes, matches);
        Check("Bàn Forge có Blueprint: không có", matches.Count == 0);

        // Thiếu Material: Roll Base cần 2 đơn vị nhưng chỉ có 1 (T3)
        Forge_Operation rollBase2 = Forge("op_base2", Forge_Operation_Type.RollBase, 2, 10);
        Check("Thiếu Material (cần 2, có 1) = NeedMaterials",
            Craft_Filter.EvaluateForge(new List<Forge_Operation> { rollBase2 }, withBase3, null, forgeRecipes, 999, null, out _, out _) == Craft_Status.NeedMaterials);
    }

    // ------------------------------------------------------------------
    // CRAFT_SERVICE (kho giả trong bộ nhớ + ví tạm)
    // ------------------------------------------------------------------

    private static void TestService()
    {
        var go = new GameObject("Craft_Service_Test") { hideFlags = HideFlags.HideAndDontSave };
        Player_Wallet wallet = go.AddComponent<Player_Wallet>();
        created.Add(go);

        Material_Item_Data ore = MakeMaterial("s_ore", 1, Material_Item_Data.Craft_Role.Base);
        Material_Item_Data baseT3 = MakeMaterial("s_b3", 3, Material_Item_Data.Craft_Role.Base);
        Material_Family iron = Family(ore);
        Weapon_Data sword = Make<Weapon_Data>("s_sword");
        Blueprint_Item_Data bp = Make<Blueprint_Item_Data>("s_bp", ("craftedBase", sword));
        Craft_Recipe recipe = Recipe("s_recipe", bp, sword, 3, 100, (iron, 3));
        var recipes = new List<Craft_Recipe> { recipe };
        var matches = new List<Craft_Recipe>();
        var forgeRecipes = new List<Craft_Recipe> { Recipe("s_forge", Make<Blueprint_Item_Data>("s_fbp"), sword, 5, 0, (Family(ore, baseT3), 1)) };

        // Craft thành công: trừ đúng Blueprint + 3 quặng (dư 2 giữ nguyên), trừ 100 Coin
        var table = new Fake_Container();
        table.stacks[bp] = 1; table.stacks[ore] = 5;
        wallet.SetCoins(150);
        Craft_Inputs inputs = Craft_Inputs.From(table.Placements());
        Craft_Filter.FilterCraft(inputs, recipes, matches);
        Craft_Filter.EvaluateCraft(matches, inputs, wallet.Coins, null, out _, out Craft_Plan plan);
        var dest = new Fake_Container();
        Craft_Result r = Craft_Service.TryCraft(plan, table, dest, wallet, new System.Random(1));
        Check("Craft thành công", r.Success && dest.instances.Count == 1 && dest.instances[0].Base == sword && dest.instances[0].Tier == 1);
        Check("Craft trừ đúng: hết Blueprint, quặng còn 2, Coin còn 50", table.CountOf(bp) == 0 && table.CountOf(ore) == 2 && wallet.Coins == 50);

        // Craft thiếu Coin: không đổi gì
        table = new Fake_Container(); table.stacks[bp] = 1; table.stacks[ore] = 3;
        wallet.SetCoins(50);
        Craft_Filter.EvaluateCraft(matches, Craft_Inputs.From(table.Placements()), 999, null, out _, out plan);
        r = Craft_Service.TryCraft(plan, table, new Fake_Container(), wallet, new System.Random(1));
        Check("Craft thiếu Coin: lỗi, không đổi gì", !r.Success && r.Error == Craft_Error.NotEnoughCoin && table.CountOf(ore) == 3 && table.CountOf(bp) == 1 && wallet.Coins == 50);

        // Craft hết chỗ nhận: hoàn tác sạch (kho khác)
        wallet.SetCoins(150);
        var full = new Fake_Container { maxInstances = 0 };
        r = Craft_Service.TryCraft(plan, table, full, wallet, new System.Random(1));
        Check("Craft hết chỗ: lỗi NoSpace, bàn và Coin giữ nguyên", !r.Success && r.Error == Craft_Error.NoSpace && table.CountOf(ore) == 3 && table.CountOf(bp) == 1 && wallet.Coins == 150);

        // Craft hết chỗ ngay trong bàn (destination = bàn): hoàn tác sau khi đã trừ
        table.maxInstances = 0;
        r = Craft_Service.TryCraft(plan, table, table, wallet, new System.Random(1));
        Check("Craft hết chỗ trong bàn: hoàn lại nguyên liệu và Coin", !r.Success && r.Error == Craft_Error.NoSpace && table.CountOf(ore) == 3 && table.CountOf(bp) == 1 && wallet.Coins == 150);

        // Craft mất nguyên liệu giữa chừng
        table.maxInstances = 10;
        table.stacks[ore] = 1;
        r = Craft_Service.TryCraft(plan, table, new Fake_Container(), wallet, new System.Random(1));
        Check("Craft thiếu nguyên liệu so với kế hoạch: lỗi, không đổi gì", !r.Success && r.Error == Craft_Error.MissingItems && table.CountOf(ore) == 1 && wallet.Coins == 150);

        // ---- Forge ----
        Forge_Operation raise = Forge("sv_tier", Forge_Operation_Type.RaiseTier, 1, 30);
        Forge_Operation remove = Forge("sv_remove", Forge_Operation_Type.RemoveInflu, 1, 5);
        Forge_Operation change = Forge("sv_influ", Forge_Operation_Type.ChangeInflu, 1, 40);
        Forge_Operation affixOp = Forge("sv_affix", Forge_Operation_Type.RollAffix, 1, 20);

        Item_Instance item = Item_Instance.Create(sword);
        item.Tier = 2;
        var ftable = new Fake_Container();
        ftable.instances.Add(item);
        ftable.stacks[baseT3] = 2;
        wallet.SetCoins(100);

        var ops = new List<Forge_Operation> { raise };
        var fmatches = new List<Forge_Operation>();
        Craft_Inputs finputs = Craft_Inputs.From(ftable.Placements());
        Craft_Filter.FilterForge(finputs, ops, null, forgeRecipes, fmatches);
        Craft_Filter.EvaluateForge(fmatches, finputs, null, forgeRecipes, wallet.Coins, null, out _, out Craft_Plan fplan);
        r = Craft_Service.TryForge(fplan, item, ftable, wallet, null, new System.Random(1));
        Check("Forge Nâng Tier: Tier 3, trừ 1 nguyên liệu và 30 Coin", r.Success && item.Tier == 3 && ftable.CountOf(baseT3) == 1 && wallet.Coins == 70);

        // Món rời bàn: lỗi TargetMissing
        r = Craft_Service.TryForge(fplan, Item_Instance.Create(sword), ftable, wallet, null, new System.Random(1));
        Check("Forge món không có trong bàn: TargetMissing", !r.Success && r.Error == Craft_Error.TargetMissing);

        // Đổi Influ rồi Gỡ Influ (bàn chỉ còn Material Influ: Material Base còn dư phải lấy ra, vì bàn lẫn vai trò thì thao tác bị ẩn)
        ftable.stacks.Remove(baseT3);
        Stat_Influ_Data influ = Make<Stat_Influ_Data>("sv_influ_asset");
        var option = new Material_Item_Data.Influ_Option { influ = influ, minRoll = 1, maxRoll = 1, weight = 10 };
        Material_Item_Data influMat = MakeMaterial("sv_im", 3, Material_Item_Data.Craft_Role.Influ);
        SetField(influMat, "influOptions", new List<Material_Item_Data.Influ_Option> { option });
        ftable.stacks[influMat] = 1;
        wallet.SetCoins(100);

        finputs = Craft_Inputs.From(ftable.Placements());
        var changeOnly = new List<Forge_Operation> { change };
        Craft_Filter.FilterForge(finputs, changeOnly, null, forgeRecipes, fmatches);
        Craft_Filter.EvaluateForge(fmatches, finputs, null, forgeRecipes, wallet.Coins, null, out _, out fplan);
        r = Craft_Service.TryForge(fplan, item, ftable, wallet, null, new System.Random(1));
        Check("Forge Đổi Influ: món có Influ, trừ Material và 40 Coin", r.Success && item.Influ == influ && ftable.CountOf(influMat) == 0 && wallet.Coins == 60);

        // Gỡ Influ: chỉ tốn Coin (bàn không được có Material)
        var removeOnly = new List<Forge_Operation> { remove };
        finputs = Craft_Inputs.From(ftable.Placements());
        Craft_Filter.FilterForge(finputs, removeOnly, null, forgeRecipes, fmatches);
        Craft_Filter.EvaluateForge(fmatches, finputs, null, forgeRecipes, wallet.Coins, null, out _, out fplan);
        r = Craft_Service.TryForge(fplan, item, ftable, wallet, null, new System.Random(1));
        Check("Forge Gỡ Influ: món hết Influ, chỉ trừ 5 Coin", r.Success && item.Influ == null && wallet.Coins == 55);

        // Roll Affix thật: Affix_Data một thành phần, Material Affix có pool
        var comp = new Affix_Data.Affix_Component
        {
            stat = Player_Stat_Type.PhysicDamageMin,
            modifierType = Player_Stat_Modifier_Type.Flat,
            wholeNumber = true,
            ranges = new List<Affix_Data.Tier_Range> { new Affix_Data.Tier_Range { tier = 1, min = 3, max = 5 } },
        };
        Affix_Data affix = Make<Affix_Data>("sv_affix_asset", ("components", new List<Affix_Data.Affix_Component> { comp }));
        Material_Item_Data affixMat = MakeMaterial("sv_am", 3, Material_Item_Data.Craft_Role.Affix);
        SetField(affixMat, "affixPool", new List<Affix_Data> { affix });
        ftable.stacks[affixMat] = 1;
        wallet.SetCoins(100);

        finputs = Craft_Inputs.From(ftable.Placements());
        var affixOnly = new List<Forge_Operation> { affixOp };
        Craft_Filter.FilterForge(finputs, affixOnly, null, forgeRecipes, fmatches);
        Craft_Filter.EvaluateForge(fmatches, finputs, null, forgeRecipes, wallet.Coins, null, out _, out fplan);
        r = Craft_Service.TryForge(fplan, item, ftable, wallet, null, new System.Random(1));
        Check("Forge Roll Affix: thêm 1 dòng trong khoảng 3-5, trừ Material và 20 Coin",
            r.Success && item.AffixLines.Count == 1 && item.AffixLines[0].Modifiers[0].value >= 3 && item.AffixLines[0].Modifiers[0].value <= 5
            && ftable.CountOf(affixMat) == 0 && wallet.Coins == 80);
    }

    private sealed class Fake_Container : IItem_Container
    {
        public event Action OnContainerChanged;
        public readonly Dictionary<Item_Data, int> stacks = new Dictionary<Item_Data, int>();
        public readonly List<Item_Instance> instances = new List<Item_Instance>();
        public int maxInstances = 10;

        public IEnumerable<Grid_Placement> Placements()
        {
            foreach (KeyValuePair<Item_Data, int> kv in stacks)
            {
                if (kv.Value > 0) yield return new Grid_Placement(kv.Key, null, kv.Value, Vector2Int.zero);
            }

            foreach (Item_Instance i in instances) yield return new Grid_Placement(i.Base, i, 1, Vector2Int.zero);
        }

        public int CountOf(Item_Data item)
        {
            if (item.UsesInstance) return instances.Count(i => i.Base == item);
            return stacks.TryGetValue(item, out int c) ? c : 0;
        }

        public bool Has(Item_Data item, int count = 1) => CountOf(item) >= count;
        public bool CanAdd(Item_Data item, int count = 1) => true;
        public bool CanAddAll(IReadOnlyList<Item_Data> toAdd) => true;

        public int Add(Item_Data item, int count = 1)
        {
            stacks[item] = CountOf(item) + count;
            OnContainerChanged?.Invoke();
            return 0;
        }

        public bool TryRemove(Item_Data item, int count = 1)
        {
            if (CountOf(item) < count) return false;

            stacks[item] = CountOf(item) - count;
            OnContainerChanged?.Invoke();
            return true;
        }

        public bool HasInstance(Item_Instance instance) => instances.Contains(instance);
        public bool CanAddInstance(Item_Instance instance) => instances.Count < maxInstances;

        public bool AddInstance(Item_Instance instance)
        {
            if (!CanAddInstance(instance)) return false;

            instances.Add(instance);
            OnContainerChanged?.Invoke();
            return true;
        }

        public bool TryRemoveInstance(Item_Instance instance) => instances.Remove(instance);
        public bool CanReplaceInstance(Item_Instance take, Item_Instance give) => instances.Contains(take);

        public bool TryReplaceInstance(Item_Instance take, Item_Instance give)
        {
            int index = instances.IndexOf(take);
            if (index < 0) return false;

            instances[index] = give;
            return true;
        }
    }

    // ------------------------------------------------------------------
    // TẠO ASSET TẠM
    // ------------------------------------------------------------------

    private static T Make<T>(string name, params (string field, object value)[] sets) where T : ScriptableObject
    {
        T obj = ScriptableObject.CreateInstance<T>();
        obj.name = name;
        created.Add(obj);
        foreach ((string field, object value) in sets) SetField(obj, field, value);
        return obj;
    }

    private static Material_Item_Data MakeMaterial(string name, int tier, Material_Item_Data.Craft_Role role)
    {
        return Make<Material_Item_Data>(name, ("rarityTier", tier), ("craftRole", role));
    }

    private static Material_Family Family(params Material_Item_Data[] items)
    {
        return Make<Material_Family>("family_" + items[0].name, ("items", new List<Material_Item_Data>(items)));
    }

    private static Craft_Recipe Recipe(string name, Blueprint_Item_Data bp, Equippable_Item_Data result, int maxTier, int coin,
        params (Material_Family family, int count)[] reqs)
    {
        var list = new List<Craft_Recipe.Material_Requirement>();
        foreach ((Material_Family family, int count) in reqs) list.Add(new Craft_Recipe.Material_Requirement { family = family, count = count });

        return Make<Craft_Recipe>(name, ("blueprint", bp), ("result", result), ("maxTier", maxTier), ("coinCost", coin), ("requirements", list));
    }

    private static Forge_Operation Forge(string name, Forge_Operation_Type type, int materialCount, int coin)
    {
        return Make<Forge_Operation>(name, ("type", type), ("materialCount", materialCount), ("coinCost", coin));
    }

    private static void SetField(object obj, string name, object value)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (f != null)
            {
                f.SetValue(obj, value);
                return;
            }
        }

        throw new MissingFieldException(obj.GetType().Name, name);
    }

    private static void Check(string name, bool ok)
    {
        if (ok) return;

        failed++;
        Debug.LogError($"[Craft_Filter_SelfTest] LỖI: {name}");
    }
}
#endif
