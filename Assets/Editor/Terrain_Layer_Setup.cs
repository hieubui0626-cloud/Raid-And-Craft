using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tự setup Terrain Layer cho các bộ texture Fab/Megascans.
/// Chọn folder trong Project (một bộ hoặc folder cha chứa nhiều bộ),
/// chuột phải > Terrain > Setup Terrain Layers.
/// Chạy lại được nhiều lần: layer đã có thì giữ nguyên Tiling Size và các thông số đã chỉnh.
/// </summary>
public static class Terrain_Layer_Setup
{
    private const string MenuPath = "Assets/Terrain/Setup Terrain Layers";
    private const string MaskSuffix = "_MaskMap";
    private const float DefaultTileSize = 2f;

    private enum Map { BaseColor, Normal, NormalDX, AO, Displacement, Gloss, Roughness }

    // Hậu tố tên file (không phân biệt hoa thường). Chỉ nhận png/jpg.
    private static readonly (string suffix, Map map)[] Suffixes =
    {
        ("_BaseColor", Map.BaseColor), ("_Albedo", Map.BaseColor),
        ("_NormalDX", Map.NormalDX), ("_NormalGL", Map.Normal), ("_Normal", Map.Normal),
        ("_AO", Map.AO), ("_AmbientOcclusion", Map.AO),
        ("_Displacement", Map.Displacement), ("_Height", Map.Displacement),
        ("_Gloss", Map.Gloss),
        ("_Roughness", Map.Roughness),
    };

    private class TextureSet
    {
        public string folder;
        public string name;
        public readonly Dictionary<Map, string> maps = new Dictionary<Map, string>();
    }

    [MenuItem(MenuPath, true)]
    private static bool CanRun() => SelectedFolders().Length > 0;

    [MenuItem(MenuPath, false, 2000)]
    private static void Run() => Setup(SelectedFolders());

    [MenuItem("RAC/Environment/Setup Terrain Layers", true)]
    private static bool CanRunFromMainMenu() => CanRun();

    [MenuItem("RAC/Environment/Setup Terrain Layers")]
    private static void RunFromMainMenu() => Run();

    private static string[] SelectedFolders()
    {
        return Selection.GetFiltered<UnityEngine.Object>(SelectionMode.Assets)
            .Select(AssetDatabase.GetAssetPath)
            .Where(AssetDatabase.IsValidFolder)
            .ToArray();
    }

    public static void Setup(params string[] folders)
    {
        List<TextureSet> sets = FindSets(folders);
        if (sets.Count == 0)
        {
            Debug.LogWarning("[TerrainLayer] Không tìm thấy bộ texture nào (cần file *_BaseColor.png/jpg).");
            return;
        }

        int done = 0;
        try
        {
            for (int i = 0; i < sets.Count; i++)
            {
                TextureSet set = sets[i];
                EditorUtility.DisplayProgressBar("Setup Terrain Layers", set.name, (float)i / sets.Count);
                try
                {
                    SetupSet(set, sets.Count(s => s.folder == set.folder) == 1);
                    done++;
                }
                catch (Exception e)
                {
                    Debug.LogError($"[TerrainLayer] Lỗi ở bộ {set.name}: {e}");
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
        }

        Debug.Log($"[TerrainLayer] Đã setup {done}/{sets.Count} bộ.");
    }

    private static List<TextureSet> FindSets(string[] folders)
    {
        var sets = new Dictionary<string, TextureSet>(StringComparer.OrdinalIgnoreCase);

        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", folders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;

            string fileName = Path.GetFileNameWithoutExtension(path);
            foreach (var (suffix, map) in Suffixes)
            {
                if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;

                string folder = Path.GetDirectoryName(path).Replace('\\', '/');
                string name = fileName.Substring(0, fileName.Length - suffix.Length);
                string key = folder + "/" + name;

                if (!sets.TryGetValue(key, out TextureSet set))
                    sets[key] = set = new TextureSet { folder = folder, name = name };

                set.maps[map] = path;
                break;
            }
        }

        return sets.Values.Where(s => s.maps.ContainsKey(Map.BaseColor)).OrderBy(s => s.name).ToList();
    }

    private static void SetupSet(TextureSet set, bool onlySetInFolder)
    {
        Configure(set.maps[Map.BaseColor], TextureImporterType.Default, true);

        // Ưu tiên normal OpenGL; bản DirectX thì phải lật kênh xanh.
        string normalPath = null;
        bool isDirectX = false;
        if (!set.maps.TryGetValue(Map.Normal, out normalPath) && set.maps.TryGetValue(Map.NormalDX, out normalPath))
            isDirectX = true;
        if (normalPath != null)
            Configure(normalPath, TextureImporterType.NormalMap, false, isDirectX ? true : (bool?)null);

        foreach (Map map in new[] { Map.AO, Map.Displacement, Map.Gloss, Map.Roughness })
            if (set.maps.TryGetValue(map, out string path))
                Configure(path, TextureImporterType.Default, false);

        string maskPath = BuildMaskMap(set);
        TerrainLayer layer = FindOrCreateLayer(set, onlySetInFolder);

        layer.diffuseTexture = Load(set.maps[Map.BaseColor]);
        layer.normalMapTexture = normalPath != null ? Load(normalPath) : null;
        layer.maskMapTexture = Load(maskPath);
        EditorUtility.SetDirty(layer);

        Debug.Log($"[TerrainLayer] {set.name} -> {AssetDatabase.GetAssetPath(layer)}", layer);
    }

    private static Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

    private static void Configure(string path, TextureImporterType type, bool sRGB, bool? flipGreen = null)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        bool changed = false;

        if (importer.textureType != type)
        {
            importer.textureType = type;
            changed = true;
        }
        if (type == TextureImporterType.Default && importer.sRGBTexture != sRGB)
        {
            importer.sRGBTexture = sRGB;
            changed = true;
        }
        if (flipGreen.HasValue && importer.flipGreenChannel != flipGreen.Value)
        {
            importer.flipGreenChannel = flipGreen.Value;
            changed = true;
        }

        if (changed) importer.SaveAndReimport();
    }

    // Mask map của URP Terrain Lit: R = Metallic, G = AO, B = Height, A = Smoothness.
    private static string BuildMaskMap(TextureSet set)
    {
        Texture2D ao = ReadSource(set, Map.AO);
        Texture2D height = ReadSource(set, Map.Displacement);
        Texture2D gloss = ReadSource(set, Map.Gloss);
        Texture2D rough = gloss == null ? ReadSource(set, Map.Roughness) : null;
        Texture2D[] sources = { ao, height, gloss, rough };

        try
        {
            Texture2D[] found = sources.Where(t => t != null).ToArray();
            int width = found.Length > 0 ? found.Max(t => t.width) : 4;
            int heightPx = found.Length > 0 ? found.Max(t => t.height) : 4;

            Color32[] aoPx = Pixels(ao, width, heightPx);
            Color32[] heightData = Pixels(height, width, heightPx);
            Color32[] glossPx = Pixels(gloss, width, heightPx);
            Color32[] roughPx = Pixels(rough, width, heightPx);

            var pixels = new Color32[width * heightPx];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte smoothness = glossPx != null ? glossPx[i].r
                    : roughPx != null ? (byte)(255 - roughPx[i].r)
                    : (byte)0;

                pixels[i] = new Color32(
                    0,
                    aoPx != null ? aoPx[i].r : (byte)255,
                    heightData != null ? heightData[i].r : (byte)128,
                    smoothness);
            }

            var mask = new Texture2D(width, heightPx, TextureFormat.RGBA32, false, true);
            mask.SetPixels32(pixels);
            string path = $"{set.folder}/{set.name}{MaskSuffix}.tga";
            File.WriteAllBytes(path, mask.EncodeToTGA());
            UnityEngine.Object.DestroyImmediate(mask);

            AssetDatabase.ImportAsset(path);
            Configure(path, TextureImporterType.Default, false);
            return path;
        }
        finally
        {
            foreach (Texture2D t in sources)
                if (t != null) UnityEngine.Object.DestroyImmediate(t);
        }
    }

    // Đọc thẳng từ file nên không cần bật Read/Write trên texture gốc.
    private static Texture2D ReadSource(TextureSet set, Map map)
    {
        if (!set.maps.TryGetValue(map, out string path)) return null;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        if (!texture.LoadImage(File.ReadAllBytes(path)))
            throw new IOException("Không đọc được " + path);
        return texture;
    }

    private static Color32[] Pixels(Texture2D texture, int width, int height)
    {
        if (texture == null) return null;
        if (texture.width == width && texture.height == height) return texture.GetPixels32();

        var result = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                result[y * width + x] = texture.GetPixelBilinear((x + 0.5f) / width, (y + 0.5f) / height);
        return result;
    }

    private static TerrainLayer FindOrCreateLayer(TextureSet set, bool onlySetInFolder)
    {
        string path = $"{set.folder}/{set.name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer != null) return layer;

        // Folder chỉ có một bộ và một layer (vd. NewLayer tạo tay) thì dùng lại layer đó.
        if (onlySetInFolder)
        {
            string[] existing = AssetDatabase.FindAssets("t:TerrainLayer", new[] { set.folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == set.folder)
                .ToArray();
            if (existing.Length == 1)
                return AssetDatabase.LoadAssetAtPath<TerrainLayer>(existing[0]);
        }

        layer = new TerrainLayer { tileSize = ReadTileSize(set.folder), smoothness = 0f, metallic = 0f };
        AssetDatabase.CreateAsset(layer, path);
        return layer;
    }

    // Kích thước thật (mét) lấy từ "physicalSize": "2x2" trong file JSON đi kèm bộ texture.
    private static Vector2 ReadTileSize(string folder)
    {
        foreach (string file in Directory.GetFiles(folder, "*.json"))
        {
            Match match = Regex.Match(File.ReadAllText(file), "\"physicalSize\"\\s*:\\s*\"([\\d.]+)x([\\d.]+)\"");
            if (match.Success)
                return new Vector2(
                    float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                    float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
        }
        return new Vector2(DefaultTileSize, DefaultTileSize);
    }
}
