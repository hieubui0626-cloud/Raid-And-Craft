using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public enum Env_Collider_Mode { None, Box, Capsule }

/// <summary>Thông số một lượt nhập pack. Serialize được để cửa sổ giữ lại sau khi compile.</summary>
[Serializable]
public class Env_Import_Job
{
    public string pack = "NewPack";
    public string folder = "";                       // thư mục pack trong Project (chứa Models/, Textures/)
    public Env_Category category = Env_Category.Plant;
    public string tags = "";
    public Vector2 scaleRange = Vector2.one;
    public Env_Collider_Mode collider = Env_Collider_Mode.None;
    public List<string> prefabs = new List<string>(); // prefab đã tạo ở bước 4
}

/// <summary>
/// Quy trình nhập tài nguyên mới. Quy ước tên (cùng quy ước pack Tropical):
///  Model  : SM_[Tên].fbx hoặc SM_[Tên]_VarA.fbx, mesh con _LOD0.._LOD3 (Unity tự tạo LODGroup); đơn vị mét, pivot ở đáy.
///  Material trong FBX: M_[Tên]   |  billboard: M_[Tên]_BB
///  Texture: T_[Tên]_BC (màu, +alpha với cây) · T_[Tên]_N (normal OpenGL) · T_[Tên]_MS (R metal, G AO, A smoothness) · T_[Tên]_BB_BC
/// </summary>
public static class Env_Asset_Pipeline
{
    // ------------------------------------------------------------------ bước 0: nguồn
    public static string CopyExternal(string srcFolder, Env_Import_Job j, Env_Library lib)
    {
        j.folder = lib.packsFolder + "/" + j.pack;
        string models = j.folder + "/Models", tex = j.folder + "/Textures";
        Env_Library.EnsureFolder(models); Env_Library.EnsureFolder(tex);
        int m = 0, t = 0;
        foreach (var f in Directory.GetFiles(srcFolder, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            if (ext == ".fbx") { File.Copy(f, models + "/" + Path.GetFileName(f), true); m++; }
            else if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga") { File.Copy(f, tex + "/" + Path.GetFileName(f), true); t++; }
        }
        AssetDatabase.Refresh();
        return $"Đã copy {m} FBX, {t} texture vào {j.folder}";
    }

    public static List<string> ModelPaths(Env_Import_Job j)
        => string.IsNullOrEmpty(j.folder) ? new List<string>()
           : AssetDatabase.FindAssets("t:Model", new[] { j.folder }).Select(AssetDatabase.GUIDToAssetPath)
             .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToList();

    public static string Scan(Env_Import_Job j)
    {
        var models = ModelPaths(j);
        var tex = string.IsNullOrEmpty(j.folder) ? new string[0] : AssetDatabase.FindAssets("t:Texture2D", new[] { j.folder });
        var names = tex.Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))).ToList();
        int bc = names.Count(n => n.EndsWith("_BC")), nm = names.Count(n => n.EndsWith("_N")), ms = names.Count(n => n.EndsWith("_MS"));
        int badName = models.Count(p => !Path.GetFileNameWithoutExtension(p).StartsWith("SM_"));
        return $"{models.Count} model ({badName} sai tên SM_), {names.Count} texture (BC {bc} · N {nm} · MS {ms})";
    }

    // ------------------------------------------------------------------ bước 1: texture
    public static string ConfigureTextures(Env_Import_Job j, Env_Library lib)
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { j.folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            ti.mipmapEnabled = true; ti.streamingMipmaps = true;
            ti.wrapMode = TextureWrapMode.Repeat; ti.filterMode = FilterMode.Bilinear; ti.anisoLevel = 4;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.crunchedCompression = false;
            if (name.EndsWith("_N")) { ti.textureType = TextureImporterType.NormalMap; ti.maxTextureSize = lib.maxTextureSize; }
            else if (name.EndsWith("_MS"))
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
                ti.maxTextureSize = lib.maskTextureSize;
            }
            else
            {
                bool billboard = name.EndsWith("_BB_BC");
                bool cutout = j.category == Env_Category.Plant && ti.DoesSourceTextureHaveAlpha();
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true;
                ti.maxTextureSize = billboard ? lib.maskTextureSize : lib.maxTextureSize;
                ti.alphaSource = cutout ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = cutout;
                ti.mipMapsPreserveCoverage = cutout;       // giữ độ phủ alpha qua các mip để lá không mỏng dần khi ở xa
                if (cutout) ti.alphaTestReferenceValue = 0.5f;
            }
            ti.SaveAndReimport(); n++;
        }
        return $"Texture đã cấu hình: {n}";
    }

    // ------------------------------------------------------------------ bước 2: model
    public static string ConfigureModels(Env_Import_Job j)
    {
        int n = 0;
        foreach (string path in ModelPaths(j))
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter; if (mi == null) continue;
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importBlendShapes = false; mi.importVisibility = false; mi.importCameras = false; mi.importLights = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.meshCompression = ModelImporterMeshCompression.Low; mi.isReadable = false;
            mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true; mi.weldVertices = true;
            mi.addCollider = false; mi.generateSecondaryUV = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.SaveAndReimport(); n++;
        }
        return $"Model đã cấu hình: {n}";
    }

    // ------------------------------------------------------------------ bước 3: material
    static Texture2D Tex(Env_Import_Job j, string name)
    {
        foreach (string g in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { j.folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    static IEnumerable<string> MaterialNames(string modelPath)
    {
        var names = new HashSet<string>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(modelPath)) if (o is Material m) names.Add(m.name);
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (go != null)
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) if (m != null) names.Add(m.name);
        return names;
    }

    public static string CreateMaterials(Env_Import_Job j, Env_Library lib)
    {
        string dir = j.folder + "/Materials"; Env_Library.EnsureFolder(dir);
        bool plant = j.category == Env_Category.Plant;
        var shader = Shader.Find(plant ? lib.foliageShader : lib.solidShader);
        if (shader == null) return $"LỖI: không tìm thấy shader {(plant ? lib.foliageShader : lib.solidShader)}";
        var seen = new HashSet<string>(); int created = 0, missing = 0;
        var models = ModelPaths(j);
        foreach (string mp in models)
            foreach (string matName in MaterialNames(mp))
            {
                if (!seen.Add(matName)) continue;
                bool bb = matName.EndsWith("_BB");
                string asset = matName.StartsWith("M_") ? matName.Substring(2) : matName;   // có thể là "Fern_BB"
                string path = $"{dir}/{matName}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); created++; }
                else mat.shader = shader;
                var bc = Tex(j, $"T_{asset}_BC");
                if (bc == null) { missing++; Debug.LogWarning($"[Env] Thiếu texture T_{asset}_BC cho {matName}"); }
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_WorkflowMode", 1f); mat.SetFloat("_Surface", 0f); mat.SetFloat("_Metallic", 0f);
                mat.SetTexture("_BaseMap", bc);
                if (bb) mat.SetFloat("_Smoothness", 0.2f);
                else
                {
                    var n = Tex(j, $"T_{asset}_N"); var ms = Tex(j, $"T_{asset}_MS");
                    mat.SetTexture("_BumpMap", n); mat.SetTexture("_MetallicGlossMap", ms); mat.SetTexture("_OcclusionMap", ms);
                    mat.SetFloat("_Smoothness", ms != null ? 1f : 0.2f); mat.SetFloat("_OcclusionStrength", 1f);
                    SetKw(mat, "_NORMALMAP", n != null); SetKw(mat, "_METALLICSPECGLOSSMAP", ms != null); SetKw(mat, "_OCCLUSIONMAP", ms != null);
                }
                if (plant)
                {
                    mat.SetFloat("_Cutoff", 0.5f); mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cull", 0f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                else { mat.SetFloat("_AlphaClip", 0f); mat.SetFloat("_Cull", 2f); mat.DisableKeyword("_ALPHATEST_ON"); }
                EditorUtility.SetDirty(mat);
            }
        AssetDatabase.SaveAssets();
        // gán material vừa tạo vào model theo tên
        foreach (string mp in models)
        {
            var mi = AssetImporter.GetAtPath(mp) as ModelImporter; if (mi == null) continue;
            mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
            mi.SaveAndReimport();
        }
        return $"Material: tạo {created}, tổng {seen.Count}, thiếu texture màu {missing}";
    }

    static void SetKw(Material m, string kw, bool on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }

    // ------------------------------------------------------------------ bước 4: prefab
    public static Mesh Lod0Mesh(GameObject fbx)
    {
        var mfs = fbx.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null).ToList();
        var lod0 = mfs.FirstOrDefault(m => m.name.EndsWith("_LOD0")) ?? mfs.FirstOrDefault();
        return lod0 != null ? lod0.sharedMesh : null;
    }

    public static string CreatePrefabs(Env_Import_Job j, Env_Library lib)
    {
        string dir = lib.prefabFolder + "/" + j.category; Env_Library.EnsureFolder(dir);
        j.prefabs.Clear(); int n = 0;
        foreach (string mp in ModelPaths(j))
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(mp);
            var mesh = fbx != null ? Lod0Mesh(fbx) : null;
            if (mesh == null) { Debug.LogWarning($"[Env] {mp}: không có mesh"); continue; }
            var b = mesh.bounds;
            string baseName = Path.GetFileNameWithoutExtension(mp); if (baseName.StartsWith("SM_")) baseName = baseName.Substring(3);
            var root = new GameObject("Env_" + baseName);
            var child = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            float dy = -b.min.y; if (j.category == Env_Category.Plant) dy = Mathf.Clamp(dy, -0.3f, 0.3f);   // chạm đất; cây có lá rủ thì giới hạn
            child.transform.localPosition = new Vector3(0f, dy - 0.01f, 0f);
            Vector3 c = new Vector3(b.center.x, b.center.y + dy, b.center.z);
            if (j.collider == Env_Collider_Mode.Box) { var bc = root.AddComponent<BoxCollider>(); bc.center = c; bc.size = b.size; }
            else if (j.collider == Env_Collider_Mode.Capsule)
            {
                var cc = root.AddComponent<CapsuleCollider>();
                cc.center = c; cc.height = b.size.y; cc.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.6f;
            }
            string pp = $"{dir}/Env_{baseName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, pp);
            UnityEngine.Object.DestroyImmediate(root);
            j.prefabs.Add(pp); n++;
        }
        AssetDatabase.SaveAssets();
        return $"Prefab đã tạo: {n} (trong {dir})";
    }

    // ------------------------------------------------------------------ bước 5: đăng ký
    public static string IdFromPrefab(string prefabPath)
    {
        string n = Path.GetFileNameWithoutExtension(prefabPath);
        if (n.StartsWith("Env_")) n = n.Substring(4);
        if (n.StartsWith("SM_")) n = n.Substring(3);
        return n;
    }

    static string AssetToken(string id)
    {
        int v = id.IndexOf("_Var", StringComparison.Ordinal);
        return (v > 0 ? id.Substring(0, v) : id).ToLowerInvariant();
    }

    public static Env_Entry Measure(Env_Library lib, string prefabPath, Env_Category cat, string tags, Vector2 scale, string pack)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); if (prefab == null) return null;
        string id = IdFromPrefab(prefabPath);
        var e = lib.Find(id);
        if (e == null) { e = new Env_Entry { id = id }; lib.entries.Add(e); }
        e.prefab = prefab; e.category = cat; e.pack = pack; e.scaleRange = scale;
        string token = AssetToken(id);
        var tg = new HashSet<string>((tags ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToLowerInvariant())) { token };
        e.tags = string.Join(",", tg);
        var mesh = Lod0Mesh(prefab);
        if (mesh != null) { e.lod0Tris = mesh.triangles.Length / 3; e.size = mesh.bounds.size; }
        var lg = prefab.GetComponentInChildren<LODGroup>(true);
        e.lodCount = lg != null ? lg.lodCount : 1;
        return e;
    }

    public static string Register(Env_Import_Job j, Env_Library lib)
    {
        int n = 0;
        foreach (string pp in j.prefabs) if (Measure(lib, pp, j.category, j.tags, j.scaleRange, j.pack) != null) n++;
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return $"Đã đăng ký {n} asset vào thư viện";
    }

    /// <summary>Quét một thư mục prefab có sẵn và đăng ký những prefab chưa có (đoán category theo tên).</summary>
    public static int RegisterExisting(Env_Library lib, string folder)
    {
        int n = 0;
        foreach (string g in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (lib.Find(IdFromPrefab(p)) != null) continue;
            string low = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            var cat = low.Contains("tree") ? Env_Category.Tree
                    : low.Contains("trunk") || low.Contains("log") ? Env_Category.Log
                    : low.Contains("rock") || low.Contains("boulder") || low.Contains("stone") ? Env_Category.Rock
                    : Env_Category.Plant;
            if (Measure(lib, p, cat, "", Vector2.one, "") != null) n++;
        }
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return n;
    }
}
