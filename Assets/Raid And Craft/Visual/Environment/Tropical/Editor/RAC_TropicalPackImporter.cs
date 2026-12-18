#if UNITY_EDITOR
// Cấu hình import cho Tropical Env Pack (Megascans -> Blender -> Unity, URP 17 / Unity 6.1).
// Menu: RAC/Env/Tropical Pack/...  Chạy "Run All" sau khi đã copy Models + Textures + manifest.json vào Root.
// Quy ước texture: _BC = BaseColor (+alpha cutout với cây), _N = Normal, _MS = Mask (R Metal, G AO, A Smooth),
//                  _BB_BC = BaseColor billboard (LOD cuối của cây).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RAC.EnvPack
{
    public static class TropicalPackImporter
    {
        const string Root = "Assets/Raid And Craft/Visual/Environment/Tropical";
        const string FoliageShader = "RAC/Env/Foliage_Wind";
        const string MossShader = "RAC/Env/Lit_Moss";

        [Serializable] class Entry
        {
            public string fbx, kind, asset, variant, shader;
            public string[] materials;
            public float[] size_m;
            public int[] tris_lod;
        }
        [Serializable] class Manifest { public Entry[] entries; }

        static Manifest LoadManifest()
        {
            string p = $"{Root}/manifest.json";
            if (!File.Exists(p)) { Debug.LogError($"[TropicalPack] Không thấy {p}"); return null; }
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(p));
        }

        [MenuItem("RAC/Env/Tropical Pack/Run All")]
        public static void RunAll()
        {
            var m = LoadManifest(); if (m == null) return;
            ConfigureTextures(m);
            CreateMaterials(m);
            ConfigureModels(m);
            Validate(m);
        }

        [MenuItem("RAC/Env/Tropical Pack/1 Configure Textures")]
        static void MenuTex() { var m = LoadManifest(); if (m != null) ConfigureTextures(m); }
        [MenuItem("RAC/Env/Tropical Pack/2 Create Materials")]
        static void MenuMat() { var m = LoadManifest(); if (m != null) CreateMaterials(m); }
        [MenuItem("RAC/Env/Tropical Pack/3 Configure Models")]
        static void MenuMod() { var m = LoadManifest(); if (m != null) ConfigureModels(m); }
        [MenuItem("RAC/Env/Tropical Pack/4 Validate")]
        static void MenuVal() { var m = LoadManifest(); if (m != null) Validate(m); }

        // ---------------------------------------------------------------- Textures
        static void ConfigureTextures(Manifest m)
        {
            var plantAssets = new HashSet<string>(m.entries.Where(e => e.kind == "Plants").Select(e => e.asset));
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{Root}/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                ti.mipmapEnabled = true;
                ti.streamingMipmaps = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 4;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = false;
                if (name.EndsWith("_N"))
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.maxTextureSize = 1024;
                }
                else if (name.EndsWith("_MS"))
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = false;
                    ti.maxTextureSize = 512;
                }
                else // _BC hoặc _BB_BC
                {
                    bool billboard = name.EndsWith("_BB_BC");
                    string asset = name.Substring(2, name.Length - 2 - (billboard ? 6 : 3)); // bỏ "T_" và "_BC"/"_BB_BC"
                    bool cutout = plantAssets.Contains(asset);
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = true;
                    ti.maxTextureSize = billboard ? 512 : 1024;
                    ti.alphaSource = cutout ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                    ti.alphaIsTransparency = cutout;
                    // Cây alpha-cutout: giữ độ phủ alpha qua các mip để lá không "mỏng dần" khi ở xa.
                    ti.mipMapsPreserveCoverage = cutout;
                    if (cutout) ti.alphaTestReferenceValue = 0.5f;
                }
                ti.SaveAndReimport(); n++;
            }
            Debug.Log($"[TropicalPack] Texture đã cấu hình: {n}");
        }

        // ---------------------------------------------------------------- Materials
        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{name}.png");

        static void CreateMaterials(Manifest m)
        {
            Directory.CreateDirectory($"{Root}/Materials");
            var seen = new HashSet<string>(); int n = 0;
            foreach (var e in m.entries)
                foreach (string matName in e.materials)
                {
                    if (!seen.Add(matName)) continue;
                    bool plant = e.kind == "Plants";
                    bool billboard = matName.EndsWith("_BB");
                    string asset = matName.Substring(2, matName.Length - 2 - (billboard ? 3 : 0));
                    var shader = Shader.Find(plant ? FoliageShader : MossShader);
                    if (shader == null) { Debug.LogError($"[TropicalPack] Không tìm thấy shader {(plant ? FoliageShader : MossShader)}"); return; }

                    string path = $"{Root}/Materials/{matName}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                    else mat.shader = shader;

                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_WorkflowMode", 1f);
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_Metallic", 0f);

                    if (billboard)
                    {
                        mat.SetTexture("_BaseMap", Tex($"T_{asset}_BB_BC"));
                        mat.SetFloat("_Smoothness", 0.2f);
                    }
                    else
                    {
                        mat.SetTexture("_BaseMap", Tex($"T_{asset}_BC"));
                        mat.SetTexture("_BumpMap", Tex($"T_{asset}_N"));
                        var ms = Tex($"T_{asset}_MS");
                        mat.SetTexture("_MetallicGlossMap", ms);   // R metal, A smooth
                        mat.SetTexture("_OcclusionMap", ms);       // G AO
                        mat.SetFloat("_Smoothness", 1f);           // smoothness = alpha của map x 1
                        mat.SetFloat("_OcclusionStrength", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        mat.EnableKeyword("_OCCLUSIONMAP");
                    }
                    if (plant)
                    {
                        mat.SetFloat("_Cutoff", 0.5f);
                        mat.SetFloat("_AlphaClip", 1f);
                        mat.SetFloat("_Cull", 0f);
                        mat.EnableKeyword("_ALPHATEST_ON");
                        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    }
                    else
                    {
                        mat.SetFloat("_AlphaClip", 0f);
                        mat.SetFloat("_Cull", 2f);
                        mat.DisableKeyword("_ALPHATEST_ON");
                    }
                    EditorUtility.SetDirty(mat); n++;
                }
            AssetDatabase.SaveAssets();
            Debug.Log($"[TropicalPack] Material đã tạo/cập nhật: {n}");
        }

        // ---------------------------------------------------------------- Models
        static void ConfigureModels(Manifest m)
        {
            int n = 0;
            foreach (var e in m.entries)
            {
                string path = $"{Root}/Models/{e.fbx}";
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) { Debug.LogWarning($"[TropicalPack] Thiếu model: {path}"); continue; }
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.importBlendShapes = false;
                mi.importVisibility = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.meshCompression = ModelImporterMeshCompression.Low;
                mi.isReadable = false;
                mi.optimizeMeshPolygons = true;
                mi.optimizeMeshVertices = true;
                mi.weldVertices = true;
                mi.addCollider = false;
                mi.generateSecondaryUV = false;            // cây/đá dùng light probe; bật nếu muốn bake lightmap
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                mi.SaveAndReimport(); n++;
            }
            Debug.Log($"[TropicalPack] Model đã cấu hình: {n}/{m.entries.Length}");
        }

        // ---------------------------------------------------------------- Validate
        static void Validate(Manifest m)
        {
            int ok = 0, warn = 0;
            foreach (var e in m.entries)
            {
                string path = $"{Root}/Models/{e.fbx}";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[TropicalPack] Không load được {path}"); warn++; continue; }

                var lods = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.Contains("_LOD")).OrderBy(f => f.name).ToArray();
                var lod0 = lods.FirstOrDefault(f => f.name.EndsWith("_LOD0"));
                bool good = true;
                if (lod0 == null) { Debug.LogWarning($"[TropicalPack] {e.fbx}: không có mesh _LOD0"); good = false; }
                else
                {
                    // Blender (X, Y, Z-up) -> Unity (Y-up): so sánh theo thứ tự đã sắp xếp để không phụ thuộc trục.
                    var u = lod0.sharedMesh.bounds.size; var a = new[] { u.x, u.y, u.z }; Array.Sort(a);
                    var b = (float[])e.size_m.Clone(); Array.Sort(b);
                    for (int i = 0; i < 3; i++)
                        if (Mathf.Abs(a[i] - b[i]) > Mathf.Max(0.02f, 0.05f * b[i])) { good = false; break; }
                    if (!good) Debug.LogWarning($"[TropicalPack] {e.fbx}: kích thước lệch (Unity {u} / manifest {e.size_m[0]},{e.size_m[1]},{e.size_m[2]}) -> kiểm tra scale import");
                }
                if (go.GetComponent<LODGroup>() == null && e.tris_lod.Length > 1) { Debug.LogWarning($"[TropicalPack] {e.fbx}: không tự tạo LODGroup (kiểm tra tên _LOD0/_LOD1)"); good = false; }
                if (good) ok++; else warn++;
            }
            Debug.Log($"[TropicalPack] Validate: OK {ok}, cảnh báo {warn} / {m.entries.Length}");
        }
    }
}
#endif
