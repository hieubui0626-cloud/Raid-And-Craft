using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Nhóm vật phẩm để một tab con tự nhận (ngoài các ô cố định đã liệt kê).</summary>
public enum Stash_Filter
{
    None = 0,
    /// <summary>Nguyên liệu vai trò Base/Affix (Metal, Wood..., Elemental Dust).</summary>
    MaterialBase = 1,
    /// <summary>Nguyên liệu vai trò Influ (Saint Soul...).</summary>
    MaterialInflu = 2,
    StatRune = 3,
    SkillRune = 4,
    Blueprint = 5,
    Relic = 6,
    Consumable = 7,
    /// <summary>Mọi vật phẩm xếp chồng (không phải trang bị).</summary>
    AnyStackable = 8,
}

/// <summary>Một nhóm ô cố định trong tab con (ví dụ một họ nguyên liệu T1..T5). Label trống = không hiện tên.</summary>
[Serializable]
public class Stash_Section
{
    public string label;
    public List<Item_Data> items = new List<Item_Data>();
}

/// <summary>
/// Tab con. Hiện các Section (ô cố định, luôn có chỗ dù số lượng 0) rồi tới lưới "stack lớn":
/// mọi món khớp Filter mà không nằm trong Section nào (xếp theo thứ tự gửi vào).
/// Tab con chỉ có Filter, không có Section = kiểu lưới như Influ.
/// </summary>
[Serializable]
public class Stash_Sub_Tab
{
    public string name = "New";
    public Stash_Filter filter = Stash_Filter.None;
    public List<Stash_Section> sections = new List<Stash_Section>();
}

[Serializable]
public class Stash_Tab
{
    public string name = "New";
    public List<Stash_Sub_Tab> subTabs = new List<Stash_Sub_Tab>();
}

/// <summary>
/// Bố cục Stash đặc biệt (Q6b): tab lớn (Material, Rune, Blueprint, Relic) -> tab con (Base, Influ...) -> ô.
/// Mỗi món có đúng một chỗ: ô cố định trong Section đầu tiên chứa nó, không thì tab con đầu tiên có Filter khớp.
/// Món không có chỗ nào (trang bị, thứ chưa phân loại) đi vào Stash thường (lưới Q6a).
/// Tạo asset: Create -> Raid And Craft -> Items -> Stash Layout, gán Craft Catalog + Item Database rồi chuột phải "Tự điền mặc định".
/// Đặt tên "Stash_Layout" trong thư mục Resources thì Special_Stash_UI tự tìm.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Stash Layout", fileName = "Stash_Layout")]
public class Stash_Layout : ScriptableObject
{
    [Tooltip("Số cột của lưới ô (mỗi họ nguyên liệu T1..T5 = một hàng khi để 5).")]
    [Min(1)] public int columns = 5;

    public List<Stash_Tab> tabs = new List<Stash_Tab>();

    [Header("Nguồn để Tự điền mặc định (chỉ dùng trong Editor)")]
    public Craft_Catalog catalog;
    public Item_Database database;

    /// <summary>Chỗ của món: tab, tab con. False = không có chỗ (đi vào Stash thường).</summary>
    public bool TryFind(Item_Data item, out int tab, out int sub)
    {
        tab = sub = -1;
        if (item == null || item.UsesInstance) return false;

        for (int t = 0; t < tabs.Count; t++)
            for (int s = 0; s < tabs[t].subTabs.Count; s++)
                foreach (Stash_Section sec in tabs[t].subTabs[s].sections)
                    if (sec != null && sec.items.Contains(item)) { tab = t; sub = s; return true; }

        for (int t = 0; t < tabs.Count; t++)
            for (int s = 0; s < tabs[t].subTabs.Count; s++)
                if (Matches(tabs[t].subTabs[s].filter, item)) { tab = t; sub = s; return true; }

        return false;
    }

    /// <summary>Món có nằm trong Section nào của tab con này không.</summary>
    public static bool InSections(Stash_Sub_Tab subTab, Item_Data item)
    {
        foreach (Stash_Section sec in subTab.sections) if (sec != null && sec.items.Contains(item)) return true;
        return false;
    }

    public static bool Matches(Stash_Filter filter, Item_Data item)
    {
        if (item == null || item.UsesInstance) return false;
        switch (filter)
        {
            case Stash_Filter.MaterialBase:
                return item is Material_Item_Data m && !m.HasRole(Material_Item_Data.Craft_Role.Influ);
            case Stash_Filter.MaterialInflu:
                return item is Material_Item_Data mi && mi.HasRole(Material_Item_Data.Craft_Role.Influ);
            case Stash_Filter.StatRune: return item is Rune_Data;
            case Stash_Filter.SkillRune: return item is Skill_Rune_Data;
            case Stash_Filter.Blueprint: return item is Blueprint_Item_Data;
            case Stash_Filter.Relic: return item is Relic_Item_Data;
            case Stash_Filter.Consumable: return item is Consumable_Item_Data;
            case Stash_Filter.AnyStackable: return true;
            default: return false;
        }
    }

    // ------------------------------------------------------------------
    // TỰ ĐIỀN MẶC ĐỊNH
    // ------------------------------------------------------------------

    // Nhóm Stat Rune theo tên asset (chỉnh lại trong Inspector nếu muốn). Rune không khớp nhóm nào nằm ở lưới cuối tab.
    private static readonly (string label, string[] keys)[] RuneGroups =
    {
        ("Attribute", new[] { "Strength", "Agility", "Intel", "Wisdom", "Vitality" }),
        ("Offense",   new[] { "Might", "Fury", "Precision", "Haste", "Swiftness" }),
        ("Elemental", new[] { "Flame", "Storm", "Sorcery" }),
        ("Defense",   new[] { "Bulwark", "Evasion", "Warding", "Elemental_Ward", "Void_Ward" }),
    };

    [ContextMenu("Tự điền mặc định")]
    public void FillDefaults()
    {
        tabs = new List<Stash_Tab>();

        // Material: Base = mỗi họ một hàng T1..T5 (theo Craft Catalog, thêm họ Base/Affix khác như Elemental Dust); Influ = lưới.
        var baseSub = new Stash_Sub_Tab { name = "Base", filter = Stash_Filter.MaterialBase };
        var usedFamilies = new HashSet<Material_Family>();
        if (catalog != null)
            foreach (Craft_Catalog.Family_Row row in catalog.families)
                if (row != null && row.family != null && usedFamilies.Add(row.family))
                    baseSub.sections.Add(FamilySection(string.IsNullOrEmpty(row.displayName) ? row.key : row.displayName, row.family));

        if (database != null)
        {
            // Họ khác (ví dụ Elemental Dust) tìm từ nguyên liệu Base/Affix chưa có chỗ: gom theo tên trước " T<số>".
            var extra = new Dictionary<string, List<Item_Data>>();
            var order = new List<string>();
            foreach (Item_Data item in database.Items)
            {
                if (!Matches(Stash_Filter.MaterialBase, item) || InSections(baseSub, item)) continue;
                string key = FamilyKey(item.DisplayName);
                if (!extra.TryGetValue(key, out List<Item_Data> list)) { extra[key] = list = new List<Item_Data>(); order.Add(key); }
                list.Add(item);
            }
            foreach (string key in order)
            {
                List<Item_Data> list = extra[key];
                if (list.Count < 2) continue; // món lẻ: để lưới cuối tab
                list.Sort((a, b) => ((Material_Item_Data)a).RarityTier.CompareTo(((Material_Item_Data)b).RarityTier));
                baseSub.sections.Add(new Stash_Section { label = key, items = list });
            }
        }

        tabs.Add(new Stash_Tab
        {
            name = "Material",
            subTabs = { baseSub, new Stash_Sub_Tab { name = "Influ", filter = Stash_Filter.MaterialInflu } },
        });

        // Rune: Stats = theo nhóm; Skill = lưới.
        var statSub = new Stash_Sub_Tab { name = "Stats", filter = Stash_Filter.StatRune };
        if (database != null)
        {
            foreach ((string label, string[] keys) in RuneGroups)
            {
                var sec = new Stash_Section { label = label };
                foreach (string k in keys)
                    foreach (Item_Data item in database.Items)
                        if (item is Rune_Data && !sec.items.Contains(item) && !InSections(statSub, item)
                            && item.name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                            sec.items.Add(item);
                if (sec.items.Count > 0) statSub.sections.Add(sec);
            }
        }
        tabs.Add(new Stash_Tab
        {
            name = "Rune",
            subTabs = { statSub, new Stash_Sub_Tab { name = "Skill", filter = Stash_Filter.SkillRune } },
        });

        // Chưa phân loại rõ: lưới stack lớn (nâng cấp sau).
        tabs.Add(new Stash_Tab { name = "Blueprint", subTabs = { new Stash_Sub_Tab { name = "All", filter = Stash_Filter.Blueprint } } });
        tabs.Add(new Stash_Tab { name = "Relic", subTabs = { new Stash_Sub_Tab { name = "All", filter = Stash_Filter.Relic } } });
        tabs.Add(new Stash_Tab { name = "Other", subTabs = { new Stash_Sub_Tab { name = "Consumable", filter = Stash_Filter.Consumable } } });

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private static Stash_Section FamilySection(string label, Material_Family family)
    {
        var sec = new Stash_Section { label = label };
        var list = new List<Material_Item_Data>();
        foreach (Material_Item_Data m in family.Items) if (m != null) list.Add(m);
        list.Sort((a, b) => a.RarityTier.CompareTo(b.RarityTier));
        foreach (Material_Item_Data m in list) sec.items.Add(m);
        return sec;
    }

    // "Elemental Dust T3" -> "Elemental Dust".
    private static string FamilyKey(string displayName)
    {
        if (string.IsNullOrEmpty(displayName)) return "Other";
        int i = displayName.LastIndexOf(" T", StringComparison.Ordinal);
        return i > 0 ? displayName.Substring(0, i).Trim() : displayName;
    }
}
