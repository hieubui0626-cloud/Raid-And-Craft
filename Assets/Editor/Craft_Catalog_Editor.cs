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
/// - "Dọn họ cũ": chuyển Affix Pool của nguyên liệu Base sang Elemental Dust, gỡ họ Copper/Aluminum/Steel khỏi Recipe,
///   Scene_Rules, Item_Database rồi xoá asset của chúng.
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
            "3. Bấm 'Dọn họ cũ' (một lần) để xoá Copper, Aluminum, Steel và chuyển Affix sang Elemental Dust.",
            MessageType.Info);

        if (GUILayout.Button("Sinh / cập nhật asset", GUILayout.Height(28))) Craft_Catalog_Generator.Generate(catalog);
        if (GUILayout.Button("Dọn họ cũ (Copper, Aluminum, Steel)")) Craft_Catalog_Generator.CleanupOldFamilies(catalog);
        if (GUILayout.Button("Gom mọi Affix vào Elemental Dust")) Craft_Catalog_Generator.AddAllAffixesToDust(catalog);

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }
}

public static class Craft_Catalog_Generator
{
    private static readonly string[] OldFamilyNames = { "Copper", "Aluminum", "Steel" };

    // ------------------------------------------------------------------
    // SINH ASSET
    // ------------------------------------------------------------------

    public static void Generate(Craft_Catalog catalog)
    {
        if (catalog == null) return;

        string root = catalog.outputFolder.TrimEnd('/');
        EnsureFolder(root);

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

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Craft_Catalog] Xong: {created.Count} vật phẩm, {recipes.Count} recipe. " +
                  $"Thêm mới vào Item_Database: {addedItems}, Recipe_Database: {addedRecipes}.\n{log}", catalog);
    }

    // ---------------- Họ Material ----------------

    private static void BuildFamily(Craft_Catalog catalog, string root, Craft_Catalog.Family_Row row, List<Object> created)
    {
        string name = string.IsNullOrEmpty(row.displayName) ? row.key : row.displayName;

        if (row.family != null)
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

        string folder = $"{root}/Materials/{row.key}";
        EnsureFolder(folder);

        var items = new List<Material_Item_Data>();
        for (int tier = 1; tier <= Craft_Catalog.TierCount; tier++)
        {
            string id = $"{row.key.ToLowerInvariant()}_T{tier}";
            Material_Item_Data m = LoadOrCreate<Material_Item_Data>($"{folder}/{row.key}_T{tier}.asset", null);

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

        Material_Family family = LoadOrCreate<Material_Family>($"{folder}/Family_{row.key}.asset", null);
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

        string id = $"{slot.slot.ToString().ToLowerInvariant()}_{type.ToString().ToLowerInvariant()}";
        string displayName = hybrid ? $"{n1}-{n2} {slot.nameSuffix}" : $"{n1} {slot.nameSuffix}";

        var stats = new List<Craft_Catalog.Stat_Row>();
        float share = hybrid ? catalog.hybridShare : 1f;
        stats.Add(new Craft_Catalog.Stat_Row(Craft_Catalog.ArmorStat(first), catalog.ArmorT1(first) * slot.valuePercent * share));
        if (hybrid) stats.Add(new Craft_Catalog.Stat_Row(Craft_Catalog.ArmorStat(second), catalog.ArmorT1(second) * slot.valuePercent * share));

        var materials = hybrid
            ? new List<Craft_Catalog.Material_Count> { new Craft_Catalog.Material_Count(f1, slot.hybridMajor), new Craft_Catalog.Material_Count(f2, slot.hybridMinor) }
            : new List<Craft_Catalog.Material_Count> { new Craft_Catalog.Material_Count(f1, slot.pureCount) };

        Armor_Data item = LoadOrCreate<Armor_Data>($"{root}/Armor/{id}.asset", null);
        item.baseType = type;
        SetupEquippable(catalog, item, id, displayName, slot.slot, slot.gridSize, stats, null);
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, displayName, item, materials, slot.coin, created, recipes, log);
    }

    // ---------------- Khiên ----------------

    private static void BuildShield(Craft_Catalog catalog, string root, Craft_Catalog.Shield_Row row, Weapon_Data template,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string id = $"shield_{row.key}";

        float main = MainArmorT1(catalog, row.mainStat) * catalog.shieldValuePercent;
        var stats = new List<Craft_Catalog.Stat_Row>
        {
            new Craft_Catalog.Stat_Row(row.mainStat, main),
            new Craft_Catalog.Stat_Row(Player_Stat_Type.BlockChance, catalog.shieldBlockT1, true),
        };

        Weapon_Data item = LoadOrCreate($"{root}/Shield/{id}.asset", template);
        item.weaponKind = Weapon_Kind.Shield;
        item.handType = Weapon_Hand_Type.OneHand;
        SetupEquippable(catalog, item, id, row.displayName, Equipment_Slot.OffHand, catalog.shieldGridSize, stats, null);
        created.Add(item);

        var materials = new List<Craft_Catalog.Material_Count>
        {
            new Craft_Catalog.Material_Count("Wood", row.woodCount),
            new Craft_Catalog.Material_Count(row.familyKey, row.otherCount),
        };

        BuildBlueprintAndRecipe(catalog, root, id, row.displayName, item, materials, row.coin, created, recipes, log);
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
        string id = $"weapon_{row.key}";

        Player_Stat_Type minStat = row.magic ? Player_Stat_Type.MagicDamageMin : Player_Stat_Type.PhysicDamageMin;
        Player_Stat_Type maxStat = row.magic ? Player_Stat_Type.MagicDamageMax : Player_Stat_Type.PhysicDamageMax;

        var stats = new List<Craft_Catalog.Stat_Row>
        {
            new Craft_Catalog.Stat_Row(minStat, row.damageMinT1),
            new Craft_Catalog.Stat_Row(maxStat, row.damageMaxT1),
        };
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
        Weapon_Data item = LoadOrCreate($"{root}/Weapon/{id}.asset", template);
        item.weaponKind = row.kind;
        item.handType = row.hand;
        item.weaponFamily = row.family;
        SetupEquippable(catalog, item, id, row.displayName, Equipment_Slot.MainHand, row.gridSize, stats, fixedLines,
            row.magic ? "MagicDamage" : "PhysicalDamage");
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, row.displayName, item, row.materials, row.coin, created, recipes, log);
    }

    // Vũ khí mới chưa có asset mẫu thì mượn loại gần nhất.
    private static string TemplateName(Weapon_Kind kind)
    {
        switch (kind)
        {
            case Weapon_Kind.Axe:
            case Weapon_Kind.Spear: return "Axe";
            case Weapon_Kind.Bow: return "Bow";
            case Weapon_Kind.Staff:
            case Weapon_Kind.Wand: return "Staff";
            case Weapon_Kind.Shield: return "Shield";
            default: return "Sword";
        }
    }

    // ---------------- Trang sức ----------------

    private static void BuildJewelry(Craft_Catalog catalog, string root, Craft_Catalog.Jewelry_Row row,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        string id = $"jewelry_{row.key}";

        Jewelry_Data item = LoadOrCreate<Jewelry_Data>($"{root}/Jewelry/{id}.asset", null);
        item.kind = row.kind;
        SetupEquippable(catalog, item, id, row.displayName, row.slot, row.gridSize, row.stats, null);
        created.Add(item);

        BuildBlueprintAndRecipe(catalog, root, id, row.displayName, item, row.materials, row.coin, created, recipes, log);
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
        EditorUtility.SetDirty(item);
    }

    private static void BuildBlueprintAndRecipe(Craft_Catalog catalog, string root, string id, string displayName,
        Equippable_Item_Data result, List<Craft_Catalog.Material_Count> materials, int coin,
        List<Object> created, List<Craft_Recipe> recipes, StringBuilder log)
    {
        Blueprint_Item_Data bp = LoadOrCreate<Blueprint_Item_Data>($"{root}/Blueprint/bp_{id}.asset", null);
        SetField(bp, "itemId", $"bp_{id}");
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

        Craft_Recipe recipe = LoadOrCreate<Craft_Recipe>($"{root}/Recipe/recipe_{id}.asset", null);
        SetField(recipe, "recipeId", $"recipe_{id}");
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

    // ------------------------------------------------------------------
    // DỌN HỌ CŨ
    // ------------------------------------------------------------------

    public static void CleanupOldFamilies(Craft_Catalog catalog)
    {
        if (catalog == null) return;

        List<Material_Family> remove = new List<Material_Family>();
        foreach (Material_Family f in catalog.removeFamilies) if (f != null) remove.Add(f);
        if (remove.Count == 0) remove = FindOldFamilies();

        var names = new StringBuilder();
        foreach (Material_Family f in remove) names.Append(f.name).Append(", ");

        if (!EditorUtility.DisplayDialog("Dọn họ cũ",
                $"Sẽ chuyển Affix Pool của nguyên liệu Base sang Elemental Dust, rồi XOÁ các họ: {names}\n" +
                "và gỡ chúng khỏi Recipe, Scene_Rules, Item_Database.\n\nCó thể khôi phục bằng git nếu cần. Tiếp tục?",
                "Dọn", "Huỷ"))
        {
            return;
        }

        var log = new StringBuilder();

        // 1) Affix Pool -> Elemental Dust
        MoveAffixPoolsToDust(catalog, log);

        // 2) Gỡ tham chiếu
        var removedFamilies = new HashSet<Material_Family>(remove);
        var removedItems = new HashSet<Object>();
        foreach (Material_Family f in remove)
            foreach (Material_Item_Data m in f.Items)
                if (m != null) removedItems.Add(m);

        foreach (Craft_Recipe recipe in LoadAll<Craft_Recipe>())
        {
            var list = GetField(recipe, "requirements") as List<Craft_Recipe.Material_Requirement>;
            if (list == null) continue;

            int before = list.Count;
            list.RemoveAll(r => r.family != null && removedFamilies.Contains(r.family));
            if (list.Count == before) continue;

            EditorUtility.SetDirty(recipe);
            log.AppendLine($"- Recipe '{recipe.name}': gỡ {before - list.Count} dòng họ cũ. Kiểm tra lại hoặc xoá recipe này.");
        }

        foreach (Scene_Rules rules in LoadAll<Scene_Rules>())
        {
            var list = GetField(rules, "materialFamilies") as List<Scene_Family_Entry>;
            if (list == null) continue;

            int before = list.Count;
            list.RemoveAll(e => e.family != null && removedFamilies.Contains(e.family));
            if (list.Count == before) continue;

            EditorUtility.SetDirty(rules);
            log.AppendLine($"- Scene_Rules '{rules.name}': gỡ {before - list.Count} họ cũ. Nhớ thêm họ mới (Metal, Wood...).");
        }

        foreach (Item_Database db in LoadAll<Item_Database>())
        {
            var list = GetField(db, "items") as List<Item_Data>;
            if (list == null) continue;

            int before = list.Count;
            list.RemoveAll(i => i == null || removedItems.Contains(i));
            if (list.Count == before) continue;

            EditorUtility.SetDirty(db);
            log.AppendLine($"- Item_Database '{db.name}': gỡ {before - list.Count} món.");
        }

        AssetDatabase.SaveAssets();

        // 3) Xoá asset
        int deleted = 0;
        foreach (Object o in removedItems)
            if (AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(o))) deleted++;
        foreach (Material_Family f in remove)
            if (AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(f))) deleted++;

        catalog.removeFamilies.Clear();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Craft_Catalog] Dọn xong: xoá {deleted} asset.\n{log}", catalog);
    }

    private static List<Material_Family> FindOldFamilies()
    {
        var result = new List<Material_Family>();
        foreach (Material_Family f in LoadAll<Material_Family>())
        {
            foreach (string n in OldFamilyNames)
            {
                if (f.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) { result.Add(f); break; }
            }
        }

        return result;
    }

    /// <summary>Gộp Affix Pool của mọi nguyên liệu có vai trò Base vào từng món Elemental Dust; nguyên liệu Base chỉ còn vai trò Base.</summary>
    private static void MoveAffixPoolsToDust(Craft_Catalog catalog, StringBuilder log)
    {
        if (catalog.elementalDust == null)
        {
            log.AppendLine("- Chưa gán Elemental Dust: bỏ qua bước chuyển Affix Pool.");
            return;
        }

        var dust = new HashSet<Material_Item_Data>();
        foreach (Material_Item_Data m in catalog.elementalDust.Items) if (m != null) dust.Add(m);

        var union = new List<Affix_Data>();
        var changedBase = new List<Material_Item_Data>();

        foreach (Material_Item_Data m in LoadAll<Material_Item_Data>())
        {
            if (dust.Contains(m) || !m.HasRole(Material_Item_Data.Craft_Role.Base)) continue;

            var pool = GetField(m, "affixPool") as List<Affix_Data>;
            if (pool != null)
            {
                foreach (Affix_Data a in pool) if (a != null && !union.Contains(a)) union.Add(a);
                pool.Clear();
            }

            if (m.Role != Material_Item_Data.Craft_Role.Base)
            {
                // Giữ vai trò Influ nếu có, bỏ Affix.
                SetField(m, "craftRole", m.Role & ~Material_Item_Data.Craft_Role.Affix);
            }

            EditorUtility.SetDirty(m);
            changedBase.Add(m);
        }

        int added = 0;
        foreach (Material_Item_Data d in dust)
        {
            var pool = GetField(d, "affixPool") as List<Affix_Data>;
            if (pool == null) continue;

            foreach (Affix_Data a in union)
            {
                if (pool.Contains(a)) continue;
                pool.Add(a);
                added++;
            }

            if (!d.HasRole(Material_Item_Data.Craft_Role.Affix)) SetField(d, "craftRole", d.Role | Material_Item_Data.Craft_Role.Affix);
            EditorUtility.SetDirty(d);
        }

        log.AppendLine($"- Affix Pool: gom {union.Count} Affix từ {changedBase.Count} nguyên liệu Base, thêm {added} dòng vào Elemental Dust.");
    }

    /// <summary>
    /// Elemental Dust mở pool Affix cho MỌI loại trang bị: thêm mọi Affix_Data trong project vào từng món Dust.
    /// Ô nào roll được dòng nào vẫn do Allowed Slots của từng Affix quyết định.
    /// </summary>
    public static void AddAllAffixesToDust(Craft_Catalog catalog)
    {
        if (catalog == null || catalog.elementalDust == null)
        {
            Debug.LogWarning("[Craft_Catalog] Chưa gán Elemental Dust.", catalog);
            return;
        }

        var all = new List<Affix_Data>(LoadAll<Affix_Data>());
        int added = 0;

        foreach (Material_Item_Data d in catalog.elementalDust.Items)
        {
            if (d == null) continue;

            var pool = GetField(d, "affixPool") as List<Affix_Data>;
            if (pool == null) continue;

            foreach (Affix_Data a in all)
            {
                if (a == null || pool.Contains(a)) continue;
                pool.Add(a);
                added++;
            }

            if (!d.HasRole(Material_Item_Data.Craft_Role.Affix)) SetField(d, "craftRole", d.Role | Material_Item_Data.Craft_Role.Affix);
            EditorUtility.SetDirty(d);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Craft_Catalog] Elemental Dust: thêm {added} dòng Affix ({all.Count} Affix trong project).", catalog);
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

    private static T LoadOrCreate<T>(string path, T template) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;

        EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));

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
