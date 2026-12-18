using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import asset Megascans (tải từ Fab, bản FBX) thành material + prefab dùng shader RAC/Env/*.
/// Mỗi thư mục con = 1 asset (chứa FBX + texture). Tool:
///  1) Nhận texture theo hậu tố: Albedo/BaseColor, Normal, ORM hoặc Roughness + AO (+ Metalness), Opacity.
///  2) Ghép Mask (R = Metal, G = AO, A = Smoothness = 1 - Roughness) cho URP, giới hạn kích thước texture.
///  3) Normal DirectX (bản cho Unreal) thì bật Flip Green Channel.
///  4) Tạo material: có Opacity = Foliage_Wind (alpha clip, 2 mặt), không có = Lit_Moss (đá, gỗ, đất).
///  5) Remap material của FBX, tạo prefab; tuỳ chọn bỏ LOD0 (camera top-down không cần LOD0 nặng).
/// Menu: RAC/Environment/Megascans Importer. Chọn thư mục trong Project rồi bấm Import.
/// </summary>
public class Env_Megascans_Importer : EditorWindow
{
    private enum Kind { Auto, Rock_Or_Prop, Foliage }
    private enum Normal_Mode { Auto, OpenGL, DirectX }

    private int maxSize = 2048;
    private Kind kind = Kind.Auto;
    private Normal_Mode normalMode = Normal_Mode.Auto;
    private bool skipLod0 = true;
    private bool createPrefab = true;

    private static readonly string[] AlbedoKeys = { "albedo", "basecolor", "base", "diffuse", "color", "col", "b", "d" };
    private static readonly string[] NormalKeys = { "normal", "normalgl", "normaldx", "nrm", "nor", "n" };
    private static readonly string[] OrmKeys = { "orm", "arm" };
    private static readonly string[] RoughKeys = { "roughness", "rough", "r" };
    private static readonly string[] AoKeys = { "ao", "occlusion", "ambientocclusion", "cavity" };
    private static readonly string[] MetalKeys = { "metalness", "metallic", "metal", "m" };
    private static readonly string[] OpacityKeys = { "opacity", "alpha", "op", "o", "mask" };

    [MenuItem("RAC/Environment/Megascans Importer")]
    public static void Open() => GetWindow<Env_Megascans_Importer>("Megascans Importer");

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Chọn 1 hoặc nhiều thư mục trong Project (mỗi thư mục con = 1 asset Megascans có FBX + texture), rồi bấm Import.", MessageType.Info);
        maxSize = EditorGUILayout.IntPopup("Max texture", maxSize, new[] { "512", "1024", "2048", "4096" }, new[] { 512, 1024, 2048, 4096 });
        kind = (Kind)EditorGUILayout.EnumPopup("Loại", kind);
        normalMode = (Normal_Mode)EditorGUILayout.EnumPopup("Normal map", normalMode);
        skipLod0 = EditorGUILayout.Toggle(new GUIContent("Bỏ LOD0", "Camera ARPG nhìn xa: LOD0 của scan thường 20k-100k+ tris, bỏ đi tiết kiệm nhiều"), skipLod0);
        createPrefab = EditorGUILayout.Toggle("Tạo prefab", createPrefab);

        var folders = SelectedFolders();
        EditorGUILayout.LabelField("Thư mục đang chọn: " + folders.Count);
        using (new EditorGUI.DisabledScope(folders.Count == 0))
        {
            if (GUILayout.Button("Import", GUILayout.Height(30)))
            {
                int n = 0;
                foreach (var root in folders)
                    foreach (var f in AssetFolders(root))
                        if (ImportFolder(f)) n++;
                AssetDatabase.SaveAssets();
                Debug.Log($"[Megascans Importer] Xong {n} asset.");
            }
        }
    }

    private static List<string> SelectedFolders()
    {
        return Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(AssetDatabase.IsValidFolder).ToList();
    }

    /// <summary>Thư mục chứa texture (chính nó hoặc thư mục con).</summary>
    private static IEnumerable<string> AssetFolders(string root)
    {
        var list = new List<string> { root };
        list.AddRange(AssetDatabase.GetSubFolders(root).SelectMany(s => AssetFolders(s)));
        return list.Distinct().Where(f => Directory.GetFiles(f).Any(IsTexture));
    }

    private static bool IsTexture(string p)
    {
        string e = Path.GetExtension(p).ToLowerInvariant();
        return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".tga" || e == ".exr" || e == ".tif" || e == ".tiff";
    }

    private bool ImportFolder(string folder)
    {
        var texPaths = Directory.GetFiles(folder).Where(IsTexture).Select(p => p.Replace('\\', '/'))
            .Where(p => !Path.GetFileNameWithoutExtension(p).EndsWith("_RACMask") && !Path.GetFileNameWithoutExtension(p).EndsWith("_RACAlbedo")).ToList();
        string albedo = Find(texPaths, AlbedoKeys);
        if (albedo == null) { Debug.LogWarning("[Megascans Importer] Không thấy Albedo trong " + folder); return false; }
        string normal = Find(texPaths, NormalKeys);
        string orm = Find(texPaths, OrmKeys);
        string rough = orm == null ? Find(texPaths, RoughKeys) : null;
        string ao = orm == null ? Find(texPaths, AoKeys) : null;
        string metal = orm == null ? Find(texPaths, MetalKeys) : null;
        string opacity = Find(texPaths, OpacityKeys);

        bool foliage = kind == Kind.Foliage || (kind == Kind.Auto && opacity != null);
        string assetName = new DirectoryInfo(folder).Name;

        // ---- Albedo (+ alpha) ----
        SetupImporter(albedo, true, false);
        Texture2D baseMap;
        if (opacity != null)
        {
            SetupImporter(opacity, false, false);
            string outPath = $"{folder}/{assetName}_RACAlbedo.png";
            Compose(outPath, true, (int x, int y, int w, int h, Color a, Color b, Color c, Color d) => new Color(a.r, a.g, a.b, b.r),
                albedo, opacity, null, null);
            SetupImporter(outPath, true, false);
            baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }
        else baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);

        // ---- Normal ----
        Texture2D normalMap = null;
        if (normal != null)
        {
            bool dx = normalMode == Normal_Mode.DirectX ||
                      (normalMode == Normal_Mode.Auto && (normal.ToLowerInvariant().Contains("normaldx") || Path.GetFileNameWithoutExtension(normal).StartsWith("T_")));
            SetupImporter(normal, false, true, dx);
            normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        }

        // ---- Mask: R Metal, G AO, A Smoothness ----
        Texture2D mask = null;
        if (orm != null || rough != null || ao != null)
        {
            foreach (var p in new[] { orm, rough, ao, metal }) if (p != null) SetupImporter(p, false, false);
            string maskPath = $"{folder}/{assetName}_RACMask.png";
            if (orm != null)
                Compose(maskPath, false, (x, y, w, h, a, b, c, d) => new Color(a.b, a.r, 0f, 1f - a.g), orm, null, null, null);
            else
                Compose(maskPath, false, (x, y, w, h, a, b, c, d) => new Color(c.r, b.r, 0f, 1f - a.r),
                    rough ?? ao, ao, metal, null, defaultB: Color.white, defaultC: Color.black, aIsRough: rough != null);
            SetupImporter(maskPath, false, false);
            mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
        }

        // ---- Material ----
        string matPath = $"{folder}/Mat_Env_{assetName}.mat";
        Shader shader = Shader.Find(foliage ? "RAC/Env/Foliage_Wind" : "RAC/Env/Lit_Moss");
        if (shader == null) { Debug.LogError("[Megascans Importer] Không tìm thấy shader RAC/Env/* (lỗi compile shader?)"); return false; }
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTexture("_BumpMap", normalMap);
        mat.SetTexture("_MetallicGlossMap", mask);
        mat.SetTexture("_OcclusionMap", mask);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_AlphaClip", foliage ? 1f : 0f);
        mat.SetFloat("_Cutoff", 0.4f);
        mat.SetFloat("_Cull", foliage ? 0f : 2f);
        if (!foliage && mask == null) mat.SetFloat("_Smoothness", 0.25f);
        Env_Lit_Shader_GUI.SyncKeywords(mat);
        EditorUtility.SetDirty(mat);

        // ---- FBX: remap material + prefab ----
        foreach (string fbx in Directory.GetFiles(folder, "*.fbx").Select(p => p.Replace('\\', '/')))
        {
            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (mi == null) continue;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            // Megascans có thể chứa material tên khác sau lần import đầu: remap theo danh sách gốc
            {
                var so = new SerializedObject(mi);
                var mats = so.FindProperty("m_Materials");
                if (mats != null)
                    for (int i = 0; i < mats.arraySize; i++)
                    {
                        var nameProp = mats.GetArrayElementAtIndex(i).FindPropertyRelative("name");
                        if (nameProp != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nameProp.stringValue), mat);
                    }
            }
            mi.SaveAndReimport();

            if (createPrefab) MakePrefab(fbx, folder, foliage);
        }
        return true;
    }

    private void MakePrefab(string fbx, string folder, bool foliage)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (model == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

        var lodGroup = go.GetComponentInChildren<LODGroup>();
        if (lodGroup != null && skipLod0)
        {
            var lods = lodGroup.GetLODs();
            if (lods.Length >= 2)
            {
                foreach (var r in lods[0].renderers) if (r != null) DestroyImmediate(r.gameObject);
                var newLods = new LOD[lods.Length - 1];
                for (int i = 1; i < lods.Length; i++)
                {
                    newLods[i - 1] = lods[i];
                    newLods[i - 1].renderers = lods[i].renderers;
                }
                // Ngưỡng chuyển LOD hợp với camera ARPG (vật thể chiếm phần nhỏ màn hình)
                float[] t = { 0.12f, 0.05f, 0.02f, 0.008f, 0.003f };
                for (int i = 0; i < newLods.Length; i++) newLods[i].screenRelativeTransitionHeight = t[Mathf.Min(i, t.Length - 1)];
                lodGroup.SetLODs(newLods);
                lodGroup.RecalculateBounds();
            }
        }

        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (foliage) r.receiveGI = ReceiveGI.LightProbes;
        }

        string prefabDir = folder + "/Prefabs";
        if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder(folder, "Prefabs");
        string path = $"{prefabDir}/Env_{Path.GetFileNameWithoutExtension(fbx)}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        DestroyImmediate(go);
    }

    // ------------------------------------------------------------------
    private static string Find(List<string> paths, string[] keys)
    {
        // Ưu tiên token cuối (bỏ token độ phân giải 2K/4K/8K), sau đó tới bất kỳ token nào
        foreach (string k in keys)
            foreach (string p in paths)
            {
                var tokens = Tokens(p);
                string last = tokens.LastOrDefault(t => !IsResToken(t));
                if (last == k) return p;
            }
        foreach (string k in keys)
        {
            if (k.Length <= 2) continue; // token 1-2 ký tự dễ nhầm, chỉ khớp ở vị trí cuối
            foreach (string p in paths) if (Tokens(p).Contains(k)) return p;
        }
        return null;
    }

    private static List<string> Tokens(string p) =>
        Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Split('_', '-', ' ', '.').Where(t => t.Length > 0).ToList();

    private static bool IsResToken(string t) => t.Length >= 2 && t.EndsWith("k") && t.Substring(0, t.Length - 1).All(char.IsDigit);

    private void SetupImporter(string path, bool srgb, bool isNormal, bool flipGreen = false)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb && !isNormal;
        ti.maxTextureSize = maxSize;
        ti.mipmapEnabled = true;
        ti.alphaIsTransparency = false;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
        if (isNormal)
        {
            // Flip Green Channel (normal DirectX -> OpenGL). Đặt qua SerializedObject để không phụ thuộc phiên bản API.
            var so = new SerializedObject(ti);
            var flip = so.FindProperty("m_FlipGreenChannel");
            if (flip != null && flip.boolValue != flipGreen)
            {
                flip.boolValue = flipGreen;
                so.ApplyModifiedPropertiesWithoutUndo();
                ti.SaveAndReimport();
            }
            else if (flip == null && flipGreen)
                Debug.LogWarning("[Megascans Importer] Không đặt được Flip Green Channel cho " + path + " - bật tay trong Inspector.");
        }
    }

    private delegate Color Combine(int x, int y, int w, int h, Color a, Color b, Color c, Color d);

    /// <summary>Đọc tối đa 4 texture (qua RenderTexture, nên không cần Read/Write) và ghép thành PNG kích thước maxSize.</summary>
    private void Compose(string outPath, bool srgbOut, Combine fn, string a, string b, string c, string d,
        Color? defaultB = null, Color? defaultC = null, bool aIsRough = true)
    {
        var srcA = Read(a, srgbOut);
        int w = srcA != null ? srcA.width : maxSize, h = srcA != null ? srcA.height : maxSize;
        var srcB = b != null ? Read(b, false, w, h) : null;
        var srcC = c != null ? Read(c, false, w, h) : null;
        var srcD = d != null ? Read(d, false, w, h) : null;

        var pa = srcA?.GetPixels();
        var pb = srcB?.GetPixels();
        var pc = srcC?.GetPixels();
        var pd = srcD?.GetPixels();
        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, true, !srgbOut);
        var px = new Color[w * h];
        Color db = defaultB ?? Color.white, dc = defaultC ?? Color.black;
        for (int i = 0; i < px.Length; i++)
        {
            Color ca = pa != null ? pa[i] : (aIsRough ? new Color(0.6f, 0.6f, 0.6f) : Color.white);
            // Không có roughness: a là AO, smoothness mặc định 0.35
            if (!aIsRough && pa != null) ca = new Color(0.65f, 0.65f, 0.65f);
            Color cb = pb != null ? pb[i] : db;
            Color cc = pc != null ? pc[i] : dc;
            Color cd = pd != null ? pd[i] : Color.white;
            px[i] = fn(i % w, i / w, w, h, ca, cb, cc, cd);
        }
        outTex.SetPixels(px);
        outTex.Apply();
        File.WriteAllBytes(outPath, outTex.EncodeToPNG());
        DestroyImmediate(outTex);
        foreach (var t in new[] { srcA, srcB, srcC, srcD }) if (t != null) DestroyImmediate(t);
        AssetDatabase.ImportAsset(outPath);
    }

    private Texture2D Read(string path, bool srgb, int w = 0, int h = 0)
    {
        var src = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (src == null) return null;
        if (w == 0) { w = Mathf.Min(src.width, maxSize); h = Mathf.Min(src.height, maxSize); }
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }
}
