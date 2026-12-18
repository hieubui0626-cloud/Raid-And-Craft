using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public enum Env_Category { Tree, Plant, Rock, Log, Ground, Prop }

/// <summary>Một tài nguyên môi trường đã đăng ký trong thư viện (prefab + thông số dùng khi rải / vẽ).</summary>
[Serializable]
public class Env_Entry
{
    public string id;
    public Env_Category category = Env_Category.Plant;
    public GameObject prefab;
    [Tooltip("Tag phân tách bằng dấu phẩy, ví dụ: fern,small. Layer rải lọc theo tag này.")]
    public string tags = "";
    [Tooltip("Hệ số scale riêng của asset, nhân với scale của layer.")]
    public Vector2 scaleRange = Vector2.one;
    public string pack = "";
    public bool enabled = true;

    [Header("Đo lúc đăng ký (chỉ đọc)")]
    public int lod0Tris;
    public int lodCount;
    public Vector3 size;

    public bool HasAnyTag(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return true;
        var mine = (tags ?? "").ToLowerInvariant().Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var t in csv.ToLowerInvariant().Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            if (mine.Contains(t)) return true;
        return false;
    }
}

/// <summary>
/// Thư viện tài nguyên môi trường + cấu hình chung của Env Manager (thư mục, shader, ngân sách hiệu năng).
/// Một asset duy nhất tại AssetPath, tự tạo lần đầu mở Env Manager.
/// </summary>
public class Env_Library : ScriptableObject
{
    public const string AssetPath = "Assets/Raid And Craft/Visual/Environment/Env_Library.asset";

    public List<Env_Entry> entries = new List<Env_Entry>();

    [Header("Thư mục")]
    public string packsFolder = "Assets/Raid And Craft/Visual/Environment/Packs";
    public string prefabFolder = "Assets/Raid And Craft/Visual/Environment/Prefabs";

    [Header("Shader")]
    public string foliageShader = "RAC/Env/Foliage_Wind";
    public string solidShader = "RAC/Env/Lit_Moss";

    [Header("Ngân sách (tris LOD0 / 1 asset)")]
    public int maxTrisTree = 8000;
    public int maxTrisPlant = 3000;
    public int maxTrisRock = 4000;
    public int maxTrisLog = 4000;
    public int maxTrisOther = 4000;

    [Header("Ngân sách texture & scene")]
    public int maxTextureSize = 1024;
    public int maskTextureSize = 512;
    [Tooltip("Tổng tris LOD0 nếu mọi instance hiện hết (trường hợp xấu nhất), chỉ để cảnh báo.")]
    public int maxSceneTris = 1500000;

    public static Env_Library Get()
    {
        var lib = AssetDatabase.LoadAssetAtPath<Env_Library>(AssetPath);
        if (lib != null) return lib;
        lib = CreateInstance<Env_Library>();
        AssetDatabase.CreateAsset(lib, AssetPath);
        AssetDatabase.SaveAssets();
        return lib;
    }

    public int MaxTris(Env_Category c)
    {
        switch (c)
        {
            case Env_Category.Tree: return maxTrisTree;
            case Env_Category.Plant: return maxTrisPlant;
            case Env_Category.Rock: return maxTrisRock;
            case Env_Category.Log: return maxTrisLog;
            default: return maxTrisOther;
        }
    }

    public Env_Entry Find(string id) => entries.FirstOrDefault(e => e.id == id);

    public IEnumerable<Env_Entry> Pool(Env_Category c, string tagFilter)
        => entries.Where(e => e.enabled && e.prefab != null && e.category == c && e.HasAnyTag(tagFilter));

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
