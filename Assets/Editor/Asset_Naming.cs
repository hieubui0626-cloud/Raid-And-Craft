#if UNITY_EDITOR
using System.Text;
using UnityEditor;

/// <summary>
/// Quy chuẩn đặt tên asset của dự án (chốt 13/12):
/// Domain > Category > Slot (Equipment) / Family (Material, Unit) > Kind > Variant.
/// Tên asset = Category_Slot_Kind_Variant, ví dụ Equip_Weapon_Bow_2H, Mat_Metal_T3, Blueprint_Weapon_Bow_2H.
/// Thư mục theo cấp 1 → 3: Item/Equipment/Weapon, Item/Material/Metal.
/// </summary>
public static class Asset_Naming
{
    public const string LegacyFolderName = "Generated";

    /// <summary>"wrist_bow" / "Wrist_Bow" / "armor evade" → "WristBow" / "ArmorEvade".</summary>
    public static string Pascal(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new StringBuilder();
        foreach (string part in value.Split('_', ' ', '-'))
        {
            if (part.Length == 0) continue;
            sb.Append(char.ToUpperInvariant(part[0]));
            if (part.Length > 1) sb.Append(part.Substring(1));
        }
        return sb.ToString();
    }

    /// <summary>Equip_{Slot}_{Kind}[_{Variant}].</summary>
    public static string Equip(string slot, string kind, string variant = null)
    {
        string name = $"Equip_{Pascal(slot)}_{Pascal(kind)}";
        string v = Pascal(variant);
        return string.IsNullOrEmpty(v) ? name : $"{name}_{v}";
    }

    public static string Blueprint(string equipId) => "Blueprint_" + WithoutCategory(equipId);
    public static string Recipe(string equipId) => "Recipe_" + WithoutCategory(equipId);

    private static string WithoutCategory(string id) => id.StartsWith("Equip_") ? id.Substring("Equip_".Length) : id;

    /// <summary>"axe_2H" → "axe".</summary>
    public static string StripHandSuffix(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        string lower = key.ToLowerInvariant();
        return lower.EndsWith("_1h") || lower.EndsWith("_2h") ? key.Substring(0, key.Length - 3) : key;
    }

    /// <summary>"ring_fire", "Ring" → "fire"; "belt", "Belt" → "".</summary>
    public static string StripPrefix(string key, string prefix)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        if (key.ToLowerInvariant().StartsWith(prefix.ToLowerInvariant())) key = key.Substring(prefix.Length);
        return key.Trim('_', ' ');
    }

    /// <summary>
    /// Thư mục gốc Domain Item. Catalog cũ trỏ vào Item/Generated thì tự chuyển lên Item (và lưu lại).
    /// </summary>
    public static string Root(Craft_Catalog catalog)
    {
        string root = catalog.outputFolder.TrimEnd('/');
        if (root.EndsWith("/" + LegacyFolderName))
        {
            root = root.Substring(0, root.Length - LegacyFolderName.Length - 1);
            Undo.RecordObject(catalog, "Asset Naming: đổi thư mục gốc");
            catalog.outputFolder = root;
            EditorUtility.SetDirty(catalog);
        }
        return root;
    }

    public static string LegacyRoot(string root) => $"{root}/{LegacyFolderName}";

    /// <summary>Xoá các thư mục rỗng (không còn asset) trong folder, kể cả chính nó. Trả về số thư mục đã xoá.</summary>
    public static int DeleteEmptyFolders(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return 0;

        int removed = 0;
        foreach (string sub in AssetDatabase.GetSubFolders(folder)) removed += DeleteEmptyFolders(sub);

        if (AssetDatabase.FindAssets(string.Empty, new[] { folder }).Length == 0 && AssetDatabase.DeleteAsset(folder)) removed++;
        return removed;
    }
}
#endif
