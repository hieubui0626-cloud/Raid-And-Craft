#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Inspector của Craft_Catalog: 2 nút.
/// - "Sinh / cập nhật asset": tạo hoặc cập nhật Material, Material_Family, Item (Armor/Weapon/Jewelry), Blueprint, Recipe theo bảng,
///   rồi thêm vào mọi Item_Database / Recipe_Database. Chạy lại an toàn: tìm theo đường dẫn {Output Folder}/.../{id}.asset.
/// - "Điền Affix theo họ": chia Affix hiện có vào từng họ và Elemental Dust (ghi vào nguyên liệu khi Sinh asset).
/// </summary>
[CustomEditor(typeof(Craft_Catalog))]
public class Craft_Catalog_Editor : Editor
{
    public override void OnInspectorGUI()
    {
        var catalog = (Craft_Catalog)target;

        EditorGUILayout.HelpBox(
            "1. Kéo họ đã có vào Families (ví dụ Iron_Material_Family vào dòng Metal), kéo Elemental Dust vào Elemental Dust.\n" +
            "2. Bấm 'Sinh / cập nhật asset'.\n" +
            "Affix: 'Điền Affix theo họ' chia Affix hiện có vào từng họ (sửa tay được), rồi bấm lại 'Sinh / cập nhật asset' để ghi vào nguyên liệu.",
            MessageType.Info);

        if (GUILayout.Button("Sinh / cập nhật asset", GUILayout.Height(28))) Craft_Catalog_Generator.Generate(catalog);
        if (GUILayout.Button("Điền Affix theo họ (đề xuất)")) Craft_Catalog_Generator.FillDefaultAffixPools(catalog);
        if (GUILayout.Button("Cập nhật mô tả nguyên liệu")) Craft_Catalog_Generator.UpdateAllMaterialDescriptions();

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }
}

public static class Craft_Catalog_Generator
{
    // Thư mục sinh cũ (Item/Generated) để dời asset sang tên theo quy chuẩn.
    private static string legacyRoot;
    private static readonly HashSet<string> usedIds = new HashSet<string>();

    // ------------------------------------------------------------------
    // SINH ASSET
    // ------------------------------------------------------------------

    public static void Generate(Craft_Catalog catalog)
    {
        if (catalog == null) return;

        string root = Asset_Naming.Root(catalog);
        legacyRoot = Asset_Naming.LegacyRoot(root);
        EnsureFolder(root);
        usedIds.Clear();

        var created = new List<Object>();
        var recipes = new List<Craft_Recipe>();
        var log = new StringBuilder();

        {
            // 1) Họ Material
            foreach (Craft_Catalog.Family_Row row in catalog.families)
            {
                if (row == null || string.IsNullOrEmpty(row.key)) continue;
                BuildFamily(catalog, root, row, created);
            }
        }

        // Affix Pool theo họ (Elemental Dust: chỉ Affix).
        foreach (Craft_Catalog.Family_Row row in catalog.families)
            if (row != null) ApplyAffixPool(row.family, row.affixPool, true);
        if (catalog.dustAffixPool != null && catalog.dustAffixPool.Count > 0)
            ApplyAffixPool(catalog.elementalDust, catalog.dustAffixPool, false);

        // Họ mới phải được lưu xong (có đường dẫn) trước khi recipe tham chiếu tới.
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        {
            // 2) Đồ phòng thủ: 4 ô x 10 loại Base
            foreach (Craft_Catalog.Armor_Slot_Row slot in catalog.armorSlots)
            {
                if (slot == null) continue;

                foreach (Armor_Base_Type type in Enum.GetValues(typeof(Armor_Base_Type)))
                {
                    BuildArmor(catalog, root, slot, type, created, recipes, log);
                }
            }

            // 3) Khiên
            Weapon_Data shieldTemplate = FindTemplate(null, "Shield");
            foreach (Craft_Catalog.Shield_Row row in catalog.shields)
            {
                if (row != null) BuildShield(catalog, root, row, shieldTemplate, created, recipes, log);
            }

            // 4) Vũ khí
            foreach (Craft_Catalog.Weapon_Row row in catalog.weapons)
            {
                if (row != null) BuildWeapon(catalog, root, row, created, recipes, log);
            }

            // 5) Trang sức
            foreach (Craft_Catalog.Jewelry_Row row in catalog.jewelry)
            {
                if (row != null) BuildJewelry(catalog, root, row, created, recipes, log);
            }
        }

        AssetDatabase.SaveAssets();

        // 6) Database
        int addedItems = AddToItemDatabases(created);
        int addedRecipes = AddToRecipeDatabases(recipes);

        int removedFolders = Asset_Naming.DeleteEmptyFolders(legacyRoot);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (removedFolders > 0) log.AppendLine($"- Đã xoá {removedFolders} thư mục cũ rỗng trong {legacyRoot}.");
        Debug.Log($"[Craft_Catalog] Xong: {created.Count} vật phẩm, {recipes.Count} recipe. " +
                  $"Thêm mới vào Item_Database: {addedItems}, Recipe_Database: {addedRecipes}.\n{log}", catalog);
    }

    // ---------------- Họ Material ----------------

    private static void BuildFamily(Craft_Catalog catalog, string root, Craft_Catalog.Family_Row row, List<Object> created)
    {
        string name = string.IsNullOrEmpty(row.displayName) ? row.key : row.displayName;

        // Họ do generator sinh trước đây (Item/Generated/Materials) thì sinh lại để dời sang tên mới; họ làm tay (Iron...) giữ nguyên.
        bool generatedBefore = row.family != null &&
                               AssetDatabase.GetAssetPath(row.family).StartsWith($"{legacyRoot}/Materials/");
        if (row.family != null && !generatedBefore)
        {
            // Họ có sẵn (Iron -> Metal): giữ itemId, chỉ đổi tên hiển thị.
            foreach (Material_Item_Data m in row.family.Items)
            {
                if (m == null) continue;
                SetField(m, "displayName", $"{name} T{m.RarityTier}");
                EditorUtility.SetDirty(m);
                created.Add(m);
            }

            return;
        }

        string familyName = Asset_Naming.Pascal(row.key);
        string folder = $"{root}/Material/{familyName}";
        EnsureFolder(folder);

        var items = new List<Material_Item_Data>();
        for (int tier = 1; tier <= Craft_Catalog.TierCount; tier++)
        {
            string id = $"Mat_{familyName}_T{tier}";
            Material_Item_Data m = LoadOrCreate<Material_Item_Data>($"{folder}/{id}.asset", null,
                $"{legacyRoot}/Materials/{row.key}/{row.key}_T{tier}.asset");

            SetField(m, "itemId", id);
            SetField(m, "displayName", $"{name} T{tier}");
            SetField(m, "rarityTier", tier);
            SetField(m, "craftRole", Material_Item_Data.Craft_Role.Base);
            SetField(m, "stackType", Item_Stack_Type.Stackable);
            if (m.MaxStack <= 1) SetField(m, "maxStack", 99);

            EditorUtility.SetDirty(m);
            items.Add(m);
            created.Add(m);
        }

        Material_Family family = LoadOrCreate<Material_Family>($"{folder}/Mat_{familyName}.asset", null,
            $"{legacyRoot}/Materials/{row.key}/Family_{row.key}.asset");
        SetField(family, "items", items);
        EditorUtility.SetDirty(family);
        row.family = family;
    }

    // ---------------- Đồ phòng thủ ----------------

    private static void BuildArmor(Craft_Catalog catalog, string root, Craft_Catalog.Armor_Slot_Row slot, Armor_Base_Type type,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        Craft_Catalog.SplitArmorBase(type, out Armor_Base_Type first, out Armor_Base_Type second);
        bool hybrid = first != second;

        string f1 = Craft_Catalog.ArmorFamilyKey(first);
        string f2 = Craft_Catalog.ArmorFamilyKey(second);
        string n1 = FamilyName(catalog, f1);
        string n2 = FamilyName(catalog, f2);

        string legacyId = $"{slot.slot.ToString().ToLowerInvariant()}_{type.ToString().ToLowerInvariant()}";
        string id = Asset_Naming.Equip("Armor", slot.slot.ToString(), type.ToString());
        string displayName = hybrid ? $"{n1}-{n2} {slot.nameSuffix}" : $"{n1} {slot.nameSuffix}";

        var stats = new List<Craft_Catalog.Stat_Row>();
        float share = hybrid ? catalog.hybridShare : 1f;
        stats.Add(new Craft_Catalog.Stat_Row(Craft_Catalog.ArmorStat(first), catalog.ArmorT1(first) * slot.valuePercent * share));
        if (hybrid) stats.Add(new Craft_Catalog.Stat_Row(Craft_Catalog.ArmorStat(second), catalog.ArmorT1(second) * slot.valuePercent * share));

        var materials = hybrid
            ? new List<Craft_Catalog.Material_Count> { new Craft_Catalog.Material_Count(f1, slot.hybridMajor), new Craft_Catalog.Material_Count(f2, slot.hybridMinor) }
            : new List<Craft_Catalog.Material_Count> { new Craft_Catalog.Material_Count(f1, slot.pureCount) };

        Armor_Data item = LoadOrCreate<Armor_Data>($"{root}/Equipment/Armor/{id}.asset", null, $"{legacyRoot}/Armor/{legacyId}.asset");
        item.baseType = type;
        SetupEquippable(catalog, item, id, displayName, slot.slot, slot.gridSize, stats, null);
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, legacyId, displayName, item, materials, slot.coin, created, recipes, log);
    }

    // ---------------- Khiên ----------------

    private static void BuildShield(Craft_Catalog catalog, string root, Craft_Catalog.Shield_Row row, Weapon_Data template,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string legacyId = $"shield_{row.key}";
        string id = Asset_Naming.Equip("Armor", "Shield", row.key);

        float main = MainArmorT1(catalog, row.mainStat) * catalog.shieldValuePercent;
        var stats = new List<Craft_Catalog.Stat_Row>
        {
            new Craft_Catalog.Stat_Row(row.mainStat, main),
            new Craft_Catalog.Stat_Row(Player_Stat_Type.BlockChance, catalog.shieldBlockT1, true),
        };

        Weapon_Data item = LoadOrCreate($"{root}/Equipment/Armor/{id}.asset", template, $"{legacyRoot}/Shield/{legacyId}.asset");
        item.weaponKind = Weapon_Kind.Shield;
        item.handType = Weapon_Hand_Type.OneHand;
        SetupEquippable(catalog, item, id, row.displayName, Equipment_Slot.OffHand, catalog.shieldGridSize, stats, null);
        created.Add(item);

        var materials = new List<Craft_Catalog.Material_Count>
        {
            new Craft_Catalog.Material_Count("Wood", row.woodCount),
            new Craft_Catalog.Material_Count(row.familyKey, row.otherCount),
        };

        BuildBlueprintAndRecipe(catalog, root, id, legacyId, row.displayName, item, materials, row.coin, created, recipes, log);
    }

    private static float MainArmorT1(Craft_Catalog catalog, Player_Stat_Type stat)
    {
        switch (stat)
        {
            case Player_Stat_Type.Evade: return catalog.evadeT1;
            case Player_Stat_Type.MaxHealth: return catalog.healthT1;
            case Player_Stat_Type.MagicResistance: return catalog.magicResistT1;
            default: return catalog.armorT1;
        }
    }

    // ---------------- Vũ khí ----------------

    private static void BuildWeapon(Craft_Catalog catalog, string root, Craft_Catalog.Weapon_Row row,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string legacyId = $"weapon_{row.key}";
        string kindName = row.kind == Weapon_Kind.Unclassified || row.kind == Weapon_Kind.Other
            ? Asset_Naming.StripHandSuffix(row.key) : row.kind.ToString();
        string id = Asset_Naming.Equip("Weapon", kindName, row.hand == Weapon_Hand_Type.TwoHand ? "2H" : "1H");
        if (!usedIds.Add(id))
        {
            log.AppendLine($"- {row.key}: trùng tên {id} với dòng khác (cùng Kind + số tay), thêm key vào tên.");
            id = Asset_Naming.Equip("Weapon", kindName, (row.hand == Weapon_Hand_Type.TwoHand ? "2H_" : "1H_") + row.key);
        }

        Player_Stat_Type minStat = row.magic ? Player_Stat_Type.MagicDamageMin : Player_Stat_Type.PhysicDamageMin;
        Player_Stat_Type maxStat = row.magic ? Player_Stat_Type.MagicDamageMax : Player_Stat_Type.PhysicDamageMax;

        var stats = new List<Craft_Catalog.Stat_Row>
        {
            new Craft_Catalog.Stat_Row(minStat, row.damageMinT1),
            new Craft_Catalog.Stat_Row(maxStat, row.damageMaxT1),
        };
        // Vũ khí lai (Weight Map): thêm cặp sát thương loại còn lại.
        if (row.secondaryDamageMinT1 > 0f || row.secondaryDamageMaxT1 > 0f)
        {
            stats.Add(new Craft_Catalog.Stat_Row(row.magic ? Player_Stat_Type.PhysicDamageMin : Player_Stat_Type.MagicDamageMin, row.secondaryDamageMinT1));
            stats.Add(new Craft_Catalog.Stat_Row(row.magic ? Player_Stat_Type.PhysicDamageMax : Player_Stat_Type.MagicDamageMax, row.secondaryDamageMaxT1));
        }
        stats.AddRange(row.signatureStats);

        // Tốc độ đánh: dòng cố định (không roll).
        var fixedLines = new List<Stat_Modifier_Entry>();
        if (!Mathf.Approximately(row.attackSpeed, 1f))
        {
            fixedLines.Add(new Stat_Modifier_Entry
            {
                stat = Player_Stat_Type.ActionSpeed,
                modifierType = Player_Stat_Modifier_Type.PercentMult,
                value = (float)Math.Round(row.attackSpeed - 1f, 3),
            });
        }

        Weapon_Data template = FindTemplate(row.template, TemplateName(row.kind));
        Weapon_Data item = LoadOrCreate($"{root}/Equipment/Weapon/{id}.asset", template, $"{legacyRoot}/Weapon/{legacyId}.asset");
        item.weaponKind = row.kind;
        item.handType = row.hand;
        item.weaponClass = row.weaponClass;
        item.damageMultiplier = 1f; // sức mạnh đã nằm trong dòng sát thương (Weight Map); không giữ hệ số riêng của mẫu
        ApplyAttackMode(item, row);
        SetupEquippable(catalog, item, id, row.displayName, Equipment_Slot.MainHand, row.gridSize, stats, fixedLines,
            row.magic ? "MagicDamage" : "PhysicalDamage");
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, legacyId, row.displayName, item, row.materials, row.coin, created, recipes, log);
    }

    /// <summary>Ghi kiểu đánh + tầm từ Catalog (Weight Map) vào Attack Delivery. Bản sao delivery để không sửa mẫu.</summary>
    private static void ApplyAttackMode(Weapon_Data item, Craft_Catalog.Weapon_Row row)
    {
        if (row.attackMode == Weapon_Attack_Mode.Unspecified) return;
        item.attackMode = row.attackMode;

        Skill_Delivery d = CopyDelivery(item.attackDelivery);
        if (row.attackMode == Weapon_Attack_Mode.Ranged)
        {
            d.type = Skill_Delivery_Type.Projectile;
            if (row.range > 0f) d.projectileLifetime = row.range / Mathf.Max(0.1f, d.projectileSpeed);
        }
        else
        {
            d.type = Skill_Delivery_Type.Melee_Arc;
            if (row.range > 0f) d.range = row.range;
        }
        item.attackDelivery = d;

        Skill_Delivery r = CopyDelivery(item.rangedDelivery);
        r.type = Skill_Delivery_Type.Projectile;
        if (row.attackMode == Weapon_Attack_Mode.Hybrid && row.rangedRange > 0f)
            r.projectileLifetime = row.rangedRange / Mathf.Max(0.1f, r.projectileSpeed);
        item.rangedDelivery = r;
    }

    private static Skill_Delivery CopyDelivery(Skill_Delivery d)
    {
        if (d == null) return new Skill_Delivery();
        return new Skill_Delivery
        {
            type = d.type, range = d.range, arcAngle = d.arcAngle, maxTargets = d.maxTargets,
            sweepDuration = d.sweepDuration, sweepOrder = d.sweepOrder,
            projectilePrefab = d.projectilePrefab, projectileSpeed = d.projectileSpeed,
            projectileLifetime = d.projectileLifetime, projectileSpeedFalloff = d.projectileSpeedFalloff,
            pierce = d.pierce,
        };
    }

    // Vũ khí mới chưa có asset mẫu thì mượn loại gần nhất.
    private static string TemplateName(Weapon_Kind kind)
    {
        switch (kind)
        {
            case Weapon_Kind.Axe:
            case Weapon_Kind.Spear: return "Axe";
            case Weapon_Kind.Bow:
            case Weapon_Kind.Arquebus:
            case Weapon_Kind.Wrist_Bow: return "Bow";
            case Weapon_Kind.Staff:
            case Weapon_Kind.Wand:
            case Weapon_Kind.Cudgel: return "Staff";
            case Weapon_Kind.Shield: return "Shield";
            default: return "Sword";
        }
    }

    // ---------------- Trang sức ----------------

    private static void BuildJewelry(Craft_Catalog catalog, string root, Craft_Catalog.Jewelry_Row row,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string legacyId = $"jewelry_{row.key}";
        string id = Asset_Naming.Equip("Jewelry", row.kind.ToString(), Asset_Naming.StripPrefix(row.key, row.kind.ToString()));

        Jewelry_Data item = LoadOrCreate<Jewelry_Data>($"{root}/Equipment/Jewelry/{id}.asset", null, $"{legacyRoot}/Jewelry/{legacyId}.asset");
        item.kind = row.kind;
        SetupEquippable(catalog, item, id, row.displayName, row.slot, row.gridSize, row.stats, null);
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, legacyId, row.displayName, item, row.materials, row.coin, created, recipes, log);
    }

    // ---------------- Chung ----------------

    /// <summary>
    /// Ghi itemId, tên, ô, kích thước lưới, Stat Modifiers (giá trị giữa T1) và Base Rolls (khoảng theo 5 Tier).
    /// fixedLines: dòng cố định không roll (tốc độ đánh). damageGroup: nhóm roll chung cho cặp sát thương Min/Max.
    /// </summary>
    private static void SetupEquippable(Craft_Catalog catalog, Equippable_Item_Data item, string id, string displayName,
        Equipment_Slot slot, Vector2Int gridSize, List<Craft_Catalog.Stat_Row> stats, List<Stat_Modifier_Entry> fixedLines,
        string damageGroup = null)
    {
        SetField(item, "itemId", id);
        SetField(item, "displayName", displayName);
        SetField(item, "equipSlot", slot);
        SetField(item, "stackType", Item_Stack_Type.NonStackable);
        SetField(item, "gridSize", gridSize);

        var modifiers = new List<Stat_Modifier_Entry>();
        var rolls = new List<Equippable_Item_Data.Base_Roll_Line>();

        foreach (Craft_Catalog.Stat_Row s in stats)
        {
            modifiers.Add(new Stat_Modifier_Entry { stat = s.stat, modifierType = s.modifierType, value = Round(s.t1Value, s.wholeNumber) });

            bool isDamage = s.stat == Player_Stat_Type.PhysicDamageMin || s.stat == Player_Stat_Type.PhysicDamageMax ||
                            s.stat == Player_Stat_Type.MagicDamageMin || s.stat == Player_Stat_Type.MagicDamageMax;

            var ranges = new List<Affix_Data.Tier_Range>();
            for (int tier = 1; tier <= Craft_Catalog.TierCount; tier++)
            {
                float mid = s.t1Value * catalog.TierMultiplier(tier, s.signature);
                ranges.Add(new Affix_Data.Tier_Range
                {
                    tier = tier,
                    min = Round(mid * (1f - catalog.rollSpread), s.wholeNumber),
                    max = Round(mid * (1f + catalog.rollSpread), s.wholeNumber),
                });
            }

            rolls.Add(new Equippable_Item_Data.Base_Roll_Line
            {
                stat = s.stat,
                modifierType = s.modifierType,
                rollGroup = isDamage && !string.IsNullOrEmpty(damageGroup) ? damageGroup : string.Empty,
                wholeNumber = s.wholeNumber,
                ranges = ranges,
            });
        }

        if (fixedLines != null) modifiers.AddRange(fixedLines);

        item.statModifiers = modifiers;
        SetField(item, "baseRolls", rolls);

        // Món craft phải Forge được: mẫu vũ khí cũ chỉ bật Equip, bản sao kế thừa nên luôn bật thêm Crafting.
        SetField(item, "allowedUsage", item.AllowedUsage | Item_Usage.Equip | Item_Usage.Crafting);
        EditorUtility.SetDirty(item);
    }

    private static void BuildBlueprintAndRecipe(Craft_Catalog catalog, string root, string id, string legacyId, string displayName,
        Equippable_Item_Data result, List<Craft_Catalog.Material_Count> materials, int coin,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string bpId = Asset_Naming.Blueprint(id);
        Blueprint_Item_Data bp = LoadOrCreate<Blueprint_Item_Data>($"{root}/Blueprint/{bpId}.asset", null, $"{legacyRoot}/Blueprint/bp_{legacyId}.asset");
        SetField(bp, "itemId", bpId);
        SetField(bp, "displayName", $"Blueprint: {displayName}");
        SetField(bp, "stackType", Item_Stack_Type.Stackable);
        if (bp.MaxStack <= 1) SetField(bp, "maxStack", 20);
        SetField(bp, "craftedBase", result);
        EditorUtility.SetDirty(bp);
        created.Add(bp);

        var requirements = new List<Craft_Recipe.Material_Requirement>();
        foreach (Craft_Catalog.Material_Count m in materials)
        {
            Craft_Catalog.Family_Row family = catalog.FindFamily(m.familyKey);
            if (family == null || family.family == null)
            {
                log.AppendLine($"- {id}: không tìm thấy họ '{m.familyKey}' (thiếu dòng trong Families?).");
                continue;
            }

            requirements.Add(new Craft_Recipe.Material_Requirement { family = family.family, count = m.count });
        }

        string recipeId = Asset_Naming.Recipe(id);
        Craft_Recipe recipe = LoadOrCreate<Craft_Recipe>($"{root}/Recipe/{recipeId}.asset", null, $"{legacyRoot}/Recipe/recipe_{legacyId}.asset");
        SetField(recipe, "recipeId", recipeId);
        SetField(recipe, "blueprint", bp);
        SetField(recipe, "requirements", requirements);
        SetField(recipe, "result", result);
        SetField(recipe, "maxTier", Mathf.Max(1, catalog.recipeMaxTier));
        SetField(recipe, "coinCost", coin);
        EditorUtility.SetDirty(recipe);
        recipes.Add(recipe);
    }

    private static string FamilyName(Craft_Catalog catalog, string key)
    {
        Craft_Catalog.Family_Row row = catalog.FindFamily(key);
        return row != null && !string.IsNullOrEmpty(row.displayName) ? row.displayName : key;
    }

    private static Weapon_Data FindTemplate(Weapon_Data assigned, string assetName)
    {
        if (assigned != null) return assigned;

        foreach (string guid in AssetDatabase.FindAssets($"{assetName} t:Weapon_Data"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == assetName)
                return AssetDatabase.LoadAssetAtPath<Weapon_Data>(path);
        }

        return null;
    }

    private static float Round(float value, bool whole)
    {
        return whole ? Mathf.Max(1f, Mathf.Round(value)) : (float)Math.Round(value, 2);
    }

    // Đề xuất chia Affix theo họ (theo tên asset Affix): sắt = giáp/vật lý/chặn/Str, da = né/chính xác/chí mạng/Agi,
    // gỗ = sát thương chí mạng/tốc độ, vải = máu/hồi phục, tinh thể = phép/mana/Int, đá quý = thuộc tính đôi/tất cả,
    // Elemental Dust = sát thương nguyên tố.
    private static readonly string[][] DefaultAffixMap =
    {
        new[] { "Metal", "Add_Armor_Affix", "Add_Physical Damage_Affix", "Increase_Physical Damage_Affix", "Add_Block_Chance_Affix", "Add_Str_Attribute_Affix", "Add_StrAgi_Attribute_Affix" },
        new[] { "Leather", "Add_Evade_Affix", "Add_Accuracy_Affix", "Incrase_Critical_Chance_Affix", "Add_Agi_Attribute_Affix" },
        new[] { "Wood", "Incrased_Critical_Damage_Affix", "Increase_Action_Speed_Affix" },
        new[] { "Cloth", "Add_Maximum_Heath_Affix", "Increase_Maximum_Heath_Affix", "Add_Regen_Heath_Affix", "Add_Regen_Mana_Affix" },
        new[] { "Crystal", "Add_Magic_Damage_Affix", "Increase_Magic_Damage_Affix", "Add Maximum Mana Affix", "Increase_Maximum_Mana_Affix", "Add_Int_Attribute_Affix" },
        new[] { "Gem", "Add_All_Attribute_Affix", "Add_AgiInt_Attribute_Affix", "Add_StrInt_Attribute_Affix" },
        new[] { "Dust", "Add_Fire_Damage_Affix", "Add_Cold_Damage_Affix", "Add_Lighting_Damage_Affix", "Increase_Fire_Damage_Affix",
                "Increase_Cold_Damage_Affix", "Increase_Lighting_Damage_Affix", "Increase_All_Elemental_Damage_Affix",
                "Add_Fire_Resistance_Affix", "Add_Cold_Resistance_Affix", "Add_Lightning_Resistance_Affix", "Add_Chaos_Resistance_Affix",
                "Add_All_Elemental_Resistance_Affix" },
    };

    // Ô roll được kháng: Khiên + đồ phòng thủ + trang sức (không vũ khí).
    private static readonly Equipment_Slot[] ResistSlots =
    {
        Equipment_Slot.OffHand, Equipment_Slot.Head, Equipment_Slot.Body, Equipment_Slot.Gloves, Equipment_Slot.Boots,
        Equipment_Slot.Belt, Equipment_Slot.Amulet, Equipment_Slot.Ring_R, Equipment_Slot.Ring_L,
    };

    // Khoảng roll kháng (%) theo Tier: một nguyên tố / tất cả nguyên tố.
    private static readonly float[,] SingleResist = { { 3, 6 }, { 6, 10 }, { 10, 14 }, { 14, 18 }, { 18, 24 } };
    private static readonly float[,] AllResist = { { 2, 3 }, { 3, 5 }, { 5, 7 }, { 7, 9 }, { 9, 12 } };

    /// <summary>Tạo (nếu chưa có) các Affix kháng nguyên tố cho Elemental Dust, thêm vào Affix_Database.</summary>
    private static void EnsureResistanceAffixes(Craft_Catalog catalog)
    {
        string root = Asset_Naming.Root(catalog);
        string folder = root + "/Affix_Data/Resistance_Affix";
        legacyRoot = Asset_Naming.LegacyRoot(root);
        var created = new List<Affix_Data>
        {
            EnsureAffix(folder, "Add_Fire_Resistance_Affix", "Add Fire Resistance", "Add {0} to Fire Resistance", "Fire Resistance", SingleResist, false, Player_Stat_Type.FireResistance),
            EnsureAffix(folder, "Add_Cold_Resistance_Affix", "Add Cold Resistance", "Add {0} to Cold Resistance", "Cold Resistance", SingleResist, false, Player_Stat_Type.ColdResistance),
            EnsureAffix(folder, "Add_Lightning_Resistance_Affix", "Add Lightning Resistance", "Add {0} to Lightning Resistance", "Lightning Resistance", SingleResist, false, Player_Stat_Type.LightningResistance),
            EnsureAffix(folder, "Add_Chaos_Resistance_Affix", "Add Chaos Resistance", "Add {0} to Chaos Resistance", "Chaos Resistance", SingleResist, false, Player_Stat_Type.ChaosResistance),
            EnsureAffix(folder, "Add_All_Elemental_Resistance_Affix", "Add All Elemental Resistances", "Add {0} to all Elemental Resistances", "All Elemental Resistance", AllResist, true,
                Player_Stat_Type.FireResistance, Player_Stat_Type.ColdResistance, Player_Stat_Type.LightningResistance),
        };

        foreach (Affix_Database db in LoadAll<Affix_Database>())
        {
            var list = GetField(db, "affixes") as List<Affix_Data>;
            if (list == null) continue;
            foreach (Affix_Data a in created) if (a != null && !list.Contains(a)) list.Add(a);
            EditorUtility.SetDirty(db);
        }

        AssetDatabase.SaveAssets();
    }

    private static Affix_Data EnsureAffix(string folder, string fileName, string displayName, string format, string group,
        float[,] ranges, bool shared, params Player_Stat_Type[] stats)
    {
        Affix_Data affix = LoadOrCreate<Affix_Data>($"{folder}/{fileName}.asset", null, $"{legacyRoot}/Affix/{fileName}.asset");

        var components = new List<Affix_Data.Affix_Component>();
        foreach (Player_Stat_Type stat in stats)
        {
            var c = new Affix_Data.Affix_Component { stat = stat, modifierType = Player_Stat_Modifier_Type.Flat, wholeNumber = true, ranges = new List<Affix_Data.Tier_Range>() };
            for (int t = 0; t < ranges.GetLength(0); t++)
                c.ranges.Add(new Affix_Data.Tier_Range { tier = t + 1, min = ranges[t, 0], max = ranges[t, 1] });
            components.Add(c);
        }

        SetField(affix, "affixId", fileName);
        SetField(affix, "displayName", displayName);
        SetField(affix, "components", components);
        SetField(affix, "sharedRoll", shared);
        SetField(affix, "format", format);
        SetField(affix, "exclusionGroup", group);
        SetField(affix, "allowedSlots", new List<Equipment_Slot>(ResistSlots));
        EditorUtility.SetDirty(affix);
        return affix;
    }

    /// <summary>Điền Affix Pool của từng họ và Elemental Dust theo bảng đề xuất. Affix không có trong bảng được báo ở Console.</summary>
    public static void FillDefaultAffixPools(Craft_Catalog catalog)
    {
        if (catalog == null) return;

        EnsureResistanceAffixes(catalog);

        var byName = new Dictionary<string, Affix_Data>(StringComparer.OrdinalIgnoreCase);
        foreach (Affix_Data a in LoadAll<Affix_Data>()) byName[a.name] = a;

        var used = new HashSet<Affix_Data>();
        var log = new StringBuilder();

        foreach (string[] row in DefaultAffixMap)
        {
            var pool = new List<Affix_Data>();
            for (int i = 1; i < row.Length; i++)
            {
                if (byName.TryGetValue(row[i], out Affix_Data a)) { pool.Add(a); used.Add(a); }
                else log.AppendLine($"- Không thấy Affix '{row[i]}' (đổi tên?).");
            }

            if (row[0] == "Dust")
            {
                catalog.dustAffixPool = pool;
                continue;
            }

            Craft_Catalog.Family_Row family = catalog.FindFamily(row[0]);
            if (family != null) family.affixPool = pool;
        }

        foreach (Affix_Data a in byName.Values)
            if (!used.Contains(a)) log.AppendLine($"- Affix '{a.name}' chưa thuộc họ nào: kéo tay vào Affix Pool của họ phù hợp.");

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Craft_Catalog] Đã điền Affix theo họ ({used.Count} Affix). Bấm 'Sinh / cập nhật asset' để ghi vào nguyên liệu.\n{log}", catalog);
    }

    // Ghi Affix Pool vào mọi nguyên liệu của họ. Có Affix = vai trò Base + Affix, không có = chỉ Base (giữ Influ nếu có).
    private static void ApplyAffixPool(Material_Family family, List<Affix_Data> pool, bool keepBase)
    {
        if (family == null) return;

        foreach (Material_Item_Data m in family.Items)
        {
            if (m == null) continue;

            var list = GetField(m, "affixPool") as List<Affix_Data>;
            if (list == null) continue;

            list.Clear();
            if (pool != null) foreach (Affix_Data a in pool) if (a != null && !list.Contains(a)) list.Add(a);

            Material_Item_Data.Craft_Role role = m.Role & Material_Item_Data.Craft_Role.Influ;
            if (keepBase) role |= Material_Item_Data.Craft_Role.Base;
            if (list.Count > 0) role |= Material_Item_Data.Craft_Role.Affix;
            SetField(m, "craftRole", role);
            UpdateMaterialDescription(m);
            EditorUtility.SetDirty(m);
        }
    }

    // ------------------------------------------------------------------
    // MÔ TẢ NGUYÊN LIỆU
    // ------------------------------------------------------------------

    private const string MaterialDescriptionHeader = "Material for crafting";

    /// <summary>Ghi lại mô tả của mọi nguyên liệu theo mẫu (gọi lại sau khi sửa tay Affix Pool / Influ của nguyên liệu).</summary>
    [MenuItem("RAC/Tools/Craft/Cập nhật mô tả nguyên liệu")]
    public static void UpdateAllMaterialDescriptions()
    {
        int changed = 0, total = 0;
        foreach (Material_Item_Data m in LoadAll<Material_Item_Data>())
        {
            total++;
            if (UpdateMaterialDescription(m)) changed++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Craft_Catalog] Đã cập nhật mô tả {changed}/{total} nguyên liệu.");
    }

    /// <summary>
    /// Mô tả theo mẫu: "Material for crafting", rồi danh sách Affix craft ra được (Affix Pool, trọng số > 0)
    /// và Influ roll được (nếu có). True nếu mô tả thay đổi.
    /// </summary>
    public static bool UpdateMaterialDescription(Material_Item_Data m)
    {
        if (m == null) return false;

        var sb = new StringBuilder(MaterialDescriptionHeader);

        if (m.HasRole(Material_Item_Data.Craft_Role.Affix))
        {
            var seen = new HashSet<Affix_Data>();
            bool header = false;
            foreach (Affix_Data a in m.AffixPool)
            {
                if (a == null || a.Weight <= 0 || !seen.Add(a)) continue;
                if (!header) { sb.Append("\nCraftable Affixes:"); header = true; }
                sb.Append("\n- ").Append(AffixLabel(a));
            }
        }

        var influs = new List<Material_Item_Data.Influ_Option>();
        m.GetInfluOptions(influs);
        if (influs.Count > 0)
        {
            sb.Append("\nCraftable Influ:");
            foreach (Material_Item_Data.Influ_Option o in influs) sb.Append("\n- ").Append(o.influ.DisplayName.Trim());
        }

        string text = sb.ToString();
        if (m.Description == text) return false;

        SetField(m, "description", text);
        EditorUtility.SetDirty(m);
        return true;
    }

    // Tên Affix gọn cho mô tả: bỏ khoảng trắng thừa và hậu tố " Affix".
    private static string AffixLabel(Affix_Data a)
    {
        string label = a.DisplayName.Trim();
        if (label.EndsWith(" Affix", StringComparison.OrdinalIgnoreCase)) label = label.Substring(0, label.Length - " Affix".Length).TrimEnd();
        return label;
    }

    // ------------------------------------------------------------------
    // DATABASE
    // ------------------------------------------------------------------

    private static int AddToItemDatabases(List<Object> items)
    {
        int added = 0;
        foreach (Item_Database db in LoadAll<Item_Database>())
        {
            var list = GetField(db, "items") as List<Item_Data>;
            if (list == null) continue;

            foreach (Object o in items)
            {
                if (o is Item_Data item && !list.Contains(item)) { list.Add(item); added++; }
            }

            EditorUtility.SetDirty(db);
        }

        return added;
    }

    private static int AddToRecipeDatabases(List<Craft_Recipe> recipes)
    {
        int added = 0;
        foreach (Recipe_Database db in LoadAll<Recipe_Database>())
        {
            var list = GetField(db, "craftRecipes") as List<Craft_Recipe>;
            if (list == null) continue;

            foreach (Craft_Recipe r in recipes)
            {
                if (r != null && !list.Contains(r)) { list.Add(r); added++; }
            }

            EditorUtility.SetDirty(db);
        }

        return added;
    }

    // ------------------------------------------------------------------
    // TIỆN ÍCH
    // ------------------------------------------------------------------

    /// <summary>
    /// Nạp asset ở path, chưa có thì tạo. legacyPath: đường dẫn theo cách đặt tên cũ; nếu còn thì DỜI + ĐỔI TÊN sang path
    /// (giữ GUID nên mọi tham chiếu trong Database, Scene, Prefab vẫn đúng).
    /// </summary>
    private static T LoadOrCreate<T>(string path, T template, string legacyPath = null) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;

        EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));

        if (!string.IsNullOrEmpty(legacyPath) && AssetDatabase.LoadAssetAtPath<T>(legacyPath) != null)
        {
            string error = AssetDatabase.MoveAsset(legacyPath, path);
            if (string.IsNullOrEmpty(error)) return AssetDatabase.LoadAssetAtPath<T>(path);
            Debug.LogWarning($"[Craft_Catalog] Không dời được {legacyPath} -> {path}: {error}");
        }

        T asset = template != null ? Object.Instantiate(template) : ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        string leaf = System.IO.Path.GetFileName(folder);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static IEnumerable<T> LoadAll<T>() where T : Object
    {
        foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) yield return asset;
        }
    }

    private static FieldInfo FindField(Type type, string name)
    {
        for (Type t = type; t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }

        return null;
    }

    private static object GetField(object target, string name)
    {
        FieldInfo f = FindField(target.GetType(), name);
        if (f == null) Debug.LogError($"[Craft_Catalog] Không thấy field '{name}' trên {target.GetType().Name}.");
        return f?.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo f = FindField(target.GetType(), name);
        if (f == null)
        {
            Debug.LogError($"[Craft_Catalog] Không thấy field '{name}' trên {target.GetType().Name}.");
            return;
        }

        // List<T> khác kiểu khai báo (IList) vẫn gán được nếu cùng kiểu thực.
        if (value is IList && !f.FieldType.IsInstanceOfType(value))
        {
            Debug.LogError($"[Craft_Catalog] Field '{name}' kiểu {f.FieldType.Name} không nhận {value.GetType().Name}.");
            return;
        }

        f.SetValue(target, value);
    }
}
#endif
