using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// W_0-1 v6.1 "đường rừng đêm mưa": tạo 2 scene MỚI từ bản sao của W_0-1.unity (scene gốc không bị sửa).
///  - W_0-1_v61_Full    : terrain + suối + vách, cây, đá, gỗ, cầu log, ma trơi, đom đóm, mưa, ánh sáng đêm lạnh.
///  - W_0-1_v61_Terrain : chỉ terrain + mặt suối + lối đi/NavMesh + điểm gameplay, để tự dựng lại.
/// Mỗi scene có TerrainData, mesh lối đi và NavMesh riêng nên sửa bản này không ảnh hưởng bản kia.
/// Dữ liệu trong W01v61_Data do script Python sinh: layout.json, placements.json, heightmap, splat, mask lối đi.
/// Menu: RAC/Environment/W_0-1 v6.1 (đêm mưa).
/// </summary>
public class W01_V61_Builder : EditorWindow
{
    const string SceneDir = "Assets/Scenes/W_0/W_0_1";
    const string SourceScene = SceneDir + "/W_0-1.unity";
    const string DataDir = SceneDir + "/W01v61_Data";
    const string PacksDir = "Assets/Raid And Craft/Visual/Environment/Packs";
    const string RootName = "W01_Built";
    const string GameplayRoot = "W01_Gameplay";
    const float MapW = 120f, MapH = 70f;
    const int MaskPpm = 10;
    const int NavLayer = 2;     // Ignore Raycast: click-to-move không bắn trúng mesh lối đi

    // Decor của bản cũ, bị xoá khỏi scene BẢN SAO sau khi đã dời object gameplay và đèn ra ngoài
    static readonly string[] OldRoots = { "Layout", "Blockout_Old", "W_0-1_Ground", "Ground", "Ground_Walkable", "Decor_Outside",
                                          "Decor_Tropical", "Props", "Props_Tropical", "Boundary", "Backdrop_Plane", "Env_Generated",
                                          "W01_Built", "W01_Terrain" };

    static readonly string[] Layers = { "NatForest", "NatTrail", "NatMud", "NatGravel", "NatLeaves", "NatRock" };

    [SerializeField] bool flipCliffs;
    Vector2 scroll;
    readonly List<string> log = new List<string>();
    static Action<string> Log = Debug.Log;

    [MenuItem("RAC/Environment/W_0-1 v6.1 (đêm mưa)")]
    static void Open() => GetWindow<W01_V61_Builder>("W_0-1 v6.1");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Bấm 1 một lần để nhập model + texture, sau đó bấm 2 và/hoặc 3. Mỗi nút tạo một scene mới; W_0-1.unity gốc giữ nguyên.\n" +
                                "Bấm lại 2 hoặc 3 sẽ hỏi trước khi ghi đè scene đó (mất phần bạn đã sửa trong nó).", MessageType.Info);
        flipCliffs = EditorGUILayout.Toggle(new GUIContent("Quay vách 180°", "Bật rồi tạo lại nếu vách đá quay lưng vào lối đi."), flipCliffs);
        EditorGUILayout.Space();
        if (GUILayout.Button("1. Nhập model + texture")) Run(ImportKit);
        if (GUILayout.Button("2. Tạo scene ĐẦY ĐỦ", GUILayout.Height(28))) Run(() => BuildScene("Full", true));
        if (GUILayout.Button("3. Tạo scene CHỈ TERRAIN", GUILayout.Height(28))) Run(() => BuildScene("Terrain", false));
        EditorGUILayout.Space();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var l in log) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedLabel);
        EditorGUILayout.EndScrollView();
    }

    void Run(Action a)
    {
        log.Clear(); Log = log.Add;
        layout = null; placements = null; walk = null; prefabCache.Clear();
        try { a(); }
        catch (Exception e) { log.Add("LỖI: " + e.Message); Debug.LogException(e); }
        finally { EditorUtility.ClearProgressBar(); }
        Repaint();
    }

    // =====================================================================================================  dữ liệu
    static Dictionary<string, object> layout, placements;
    static bool[] walk; static int walkW, walkH;

    static Dictionary<string, object> ReadJson(string file)
    {
        string p = DataDir + "/" + file;
        if (!File.Exists(p)) throw new Exception("Thiếu " + p);
        return (Dictionary<string, object>)W01_Mini_Json.Parse(File.ReadAllText(p));
    }
    static Dictionary<string, object> Layout => layout ?? (layout = ReadJson("layout.json"));
    static Dictionary<string, object> Placements => placements ?? (placements = ReadJson("placements.json"));
    static Dictionary<string, object> D(object o) => (Dictionary<string, object>)o;
    static List<object> Lst(object o) => (List<object>)o;
    static float F(object o) => Convert.ToSingle(o);
    static Vector2 V(object o) { var l = Lst(o); return new Vector2(F(l[0]), F(l[1])); }
    static float WaterY => F(Placements["water_y"]);
    static float DeckY => F(Placements["deck_y"]);

    static bool Walkable(Vector2 p)
    {
        if (walk == null)
        {
            var t = LoadTex("w01v61_walkable.png");
            var px = t.GetPixels32(); walkW = t.width; walkH = t.height;
            walk = px.Select(c => c.r > 127).ToArray();
            Object.DestroyImmediate(t);
        }
        int x = Mathf.FloorToInt((p.x + MapW / 2f) * MaskPpm), y = Mathf.FloorToInt((p.y + MapH / 2f) * MaskPpm);
        return x >= 0 && y >= 0 && x < walkW && y < walkH && walk[y * walkW + x];
    }

    static Texture2D LoadTex(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        t.LoadImage(File.ReadAllBytes(DataDir + "/" + file));
        return t;
    }

    static bool OnBridge(Vector2 p)
    {
        var span = Lst(Layout["bridge_span"]); Vector2 a = V(span[0]), b = V(span[1]);
        return p.x > a.x - 0.6f && p.x < b.x + 0.6f && Mathf.Abs(p.y - a.y) < 1.55f;
    }

    static float GroundY(Terrain t, Vector2 p) => t.SampleHeight(new Vector3(p.x, 0, p.y)) + t.transform.position.y;
    static float StandY(Terrain t, Vector2 p) => OnBridge(p) ? DeckY : GroundY(t, p);
    static Vector3 W3(Terrain t, Vector2 p, float yOff = 0f) => new Vector3(p.x, StandY(t, p) + yOff, p.y);

    static T Replace<T>(T asset, string path) where T : Object
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // =====================================================================================================  1. nhập kit
    static void ImportKit()
    {
        var lib = Env_Library.Get();
        ImportPack(lib, "W01_NatRock", Env_Category.Rock, "w01,nat,cliff");
        ImportPack(lib, "W01_NatLog", Env_Category.Log, "w01,nat,deadwood");
        ImportPack(lib, "W01_NatTree", Env_Category.Tree, "w01,nat,deadtree");
        ImportPack(lib, "W01_NatPlant", Env_Category.Plant, "w01,nat,fern");
        if (FindPrefab("Env_W01_Shrine") == null) ImportPack(lib, "W01_Prop", Env_Category.Prop, "w01");   // miếu, cổng, rào giữ chỗ

        foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { PacksDir + "/W01_NatRock/Textures" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!(p.Contains("RockFace") || p.Contains("NamaqualandCliff")) || p.Contains("_MS")) continue;
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.maxTextureSize = 2048; ti.SaveAndReimport();       // vách rộng 5–8 m cần nét hơn
        }
        foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { PacksDir + "/W01_NatTerrain" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g), n = Path.GetFileNameWithoutExtension(p);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.maxTextureSize = 1024; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4;
            ti.textureType = n.EndsWith("_N") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!n.EndsWith("_N")) ti.sRGBTexture = !n.EndsWith("_MASK");
            ti.SaveAndReimport();
        }
        prefabCache.Clear();
        Log("Xong bước 1.");
    }

    static void ImportPack(Env_Library lib, string pack, Env_Category cat, string tags)
    {
        var job = new Env_Import_Job { pack = pack, folder = PacksDir + "/" + pack, category = cat, tags = tags, collider = Env_Collider_Mode.None };
        if (!AssetDatabase.IsValidFolder(job.folder)) throw new Exception("Thiếu thư mục " + job.folder);
        EditorUtility.DisplayProgressBar("W_0-1 v6.1", "Nhập " + pack, 0.5f);
        Log(pack + ": " + Env_Asset_Pipeline.Scan(job));
        Env_Asset_Pipeline.ConfigureTextures(job, lib);
        Env_Asset_Pipeline.ConfigureModels(job);
        Log(Env_Asset_Pipeline.CreateMaterials(job, lib));
        Log(Env_Asset_Pipeline.CreatePrefabs(job, lib));
        Env_Asset_Pipeline.Register(job, lib);
    }

    static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    static GameObject FindPrefab(string name)
    {
        if (prefabCache.TryGetValue(name, out var g)) return g;
        g = AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p) == name).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault();
        prefabCache[name] = g;
        return g;
    }

    // =====================================================================================================  2 + 3. tạo scene
    void BuildScene(string variant, bool full)
    {
        if (full && FindPrefab("Env_NatLogBridge") == null) throw new Exception("Chưa nhập model: bấm nút 1 trước.");
        if (AssetDatabase.LoadAssetAtPath<Texture2D>($"{PacksDir}/W01_NatTerrain/Textures/T_NatForest_BC.jpg") == null) throw new Exception("Thiếu texture terrain trong Packs/W01_NatTerrain.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null) throw new Exception("Thiếu " + SourceScene);
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { Log("Đã huỷ."); return; }

        string scenePath = $"{SceneDir}/W_0-1_v61_{variant}.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            if (!EditorUtility.DisplayDialog("Ghi đè scene?", scenePath + " đã có. Tạo lại sẽ mất mọi chỉnh sửa trong scene và terrain của bản này.", "Tạo lại", "Huỷ"))
            { Log("Đã huỷ."); return; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);   // không xoá scene đang mở
            AssetDatabase.DeleteAsset(scenePath);
        }
        if (!AssetDatabase.CopyAsset(SourceScene, scenePath)) throw new Exception("Không copy được scene sang " + scenePath);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        var gameplay = new GameObject(GameplayRoot).transform;
        RescueObjects(gameplay);
        foreach (var go in scene.GetRootGameObjects())
            if (OldRoots.Contains(go.name)) Object.DestroyImmediate(go);

        var terrain = BuildTerrain(variant);
        var root = new GameObject(RootName).transform;
        BuildWalkable(root, terrain, variant);
        BuildRiver(root);
        PlaceGameplay(gameplay, terrain);
        if (full) { PlaceModels(root); BuildFx(root); }

        Env_Look_Builder.ApplyToScene(Env_Look_Builder.GetOrCreateNightRain());
        BakeNavMesh(root, variant);
        if (full) MakeEnvProfile();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Log("Xong: " + scenePath);
    }

    /// <summary>Dời spawn, cổng, đèn, Env_Look ra khỏi các root cũ trước khi xoá decor.</summary>
    static void RescueObjects(Transform gameplay)
    {
        foreach (var x in Object.FindObjectsByType<Enemy_Spawn_Point>(FindObjectsInactive.Include, FindObjectsSortMode.None)) x.transform.SetParent(gameplay, true);
        foreach (var x in Object.FindObjectsByType<Map_Exit_Gate>(FindObjectsInactive.Include, FindObjectsSortMode.None)) x.transform.SetParent(gameplay, true);
        foreach (var x in Object.FindObjectsByType<Scene_Spawn_Point>(FindObjectsInactive.Include, FindObjectsSortMode.None)) x.transform.SetParent(gameplay, true);

        var director = Object.FindFirstObjectByType<Env_Look_Director>(FindObjectsInactive.Include);
        if (director != null) director.transform.SetParent(null, true);
        var suns = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList();
        Light sun = director != null && director.sun != null ? director.sun : suns.FirstOrDefault(l => l.name == "Sun") ?? suns.FirstOrDefault();
        if (sun == null)
        {
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
        }
        sun.transform.SetParent(null, true); sun.gameObject.SetActive(true); sun.enabled = true;
        foreach (var l in suns) if (l != sun) l.enabled = false;      // chỉ một nguồn trăng
        RenderSettings.sun = sun;
        if (director != null) { director.gameObject.SetActive(true); director.sun = sun; }
    }

    // ---- terrain
    static Terrain BuildTerrain(string variant)
    {
        var info = D(Placements["terrain"]);
        float w = F(info["w"]), h = F(info["h"]), height = F(info["height"]), baseY = F(info["base_y"]);
        var bytes = File.ReadAllBytes(DataDir + "/W01v61_Height.raw");
        int n = Mathf.RoundToInt(Mathf.Sqrt(bytes.Length / 2));
        var heights = new float[n, n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                heights[y, x] = BitConverter.ToUInt16(bytes, (y * n + x) * 2) / 65535f;

        var data = Replace(new TerrainData(), $"{DataDir}/W01v61_TerrainData_{variant}.asset");
        data.heightmapResolution = n;
        data.size = new Vector3(w, height, h);
        data.SetHeights(0, 0, heights);

        string layerDir = PacksDir + "/W01_NatTerrain/Layers"; Env_Library.EnsureFolder(layerDir);
        data.terrainLayers = Layers.Select(name =>
        {
            string lp = $"{layerDir}/TL_{name}.terrainlayer", tex = $"{PacksDir}/W01_NatTerrain/Textures/T_{name}";
            var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if (tl != null) return tl;                         // giữ chỉnh sửa của bạn
            tl = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_BC.jpg"),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_N.jpg"),
                maskMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_MASK.png"),
                tileSize = Vector2.one * 3.5f, normalScale = 1f, metallic = 0f, smoothness = 0.35f
            };
            AssetDatabase.CreateAsset(tl, lp);
            return tl;
        }).ToArray();

        var t0 = LoadTex("W01v61_Splat0.png"); var t1 = LoadTex("W01v61_Splat1.png");
        int res = t0.width; data.alphamapResolution = res;
        var p0 = t0.GetPixels(); var p1 = t1.GetPixels();
        var a = new float[res, res, Layers.Length];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                Color c = p0[y * res + x], d = p1[y * res + x];
                float sum = c.r + c.g + c.b + c.a + d.r + d.g;
                if (sum < 1e-4f) { a[y, x, 0] = 1f; continue; }
                a[y, x, 0] = c.r / sum; a[y, x, 1] = c.g / sum; a[y, x, 2] = c.b / sum; a[y, x, 3] = c.a / sum;
                a[y, x, 4] = d.r / sum; a[y, x, 5] = d.g / sum;
            }
        data.SetAlphamaps(0, 0, a);
        Object.DestroyImmediate(t0); Object.DestroyImmediate(t1);
        EditorUtility.SetDirty(data);

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "W01_Terrain";
        go.transform.position = new Vector3(-w / 2f, baseY, -h / 2f);
        var t = go.GetComponent<Terrain>();
        var rp = GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultTerrainMaterial != null) t.materialTemplate = rp.defaultTerrainMaterial;
        t.drawInstanced = true; t.heightmapPixelError = 3; t.basemapDistance = 80f;
        Log($"Terrain {w}x{h} m, heightmap {n}, splat {res}, {Layers.Length} lớp.");
        return t;
    }

    // ---- mesh lối đi (lưới 0.5 m, không render): NavMesh và Env Manager dùng
    static void BuildWalkable(Transform root, Terrain terrain, string variant)
    {
        const float cell = 0.5f;
        int nx = Mathf.RoundToInt(MapW / cell), nz = Mathf.RoundToInt(MapH / cell);
        var verts = new List<Vector3>(); var tris = new List<int>(); var idx = new Dictionary<int, int>();
        int Vert(int i, int j)
        {
            int key = j * (nx + 1) + i;
            if (idx.TryGetValue(key, out int k)) return k;
            verts.Add(W3(terrain, new Vector2(-MapW / 2f + i * cell, -MapH / 2f + j * cell), 0.03f));
            return idx[key] = verts.Count - 1;
        }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                if (!Walkable(new Vector2(-MapW / 2f + (i + 0.5f) * cell, -MapH / 2f + (j + 0.5f) * cell))) continue;
                int a = Vert(i, j), b = Vert(i + 1, j), c = Vert(i + 1, j + 1), d = Vert(i, j + 1);
                tris.AddRange(new[] { a, d, c, a, c, b });
            }
        var mesh = new Mesh { name = "W01v61_Walkable", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Replace(mesh, $"{DataDir}/W01v61_Walkable_{variant}.asset");
        var go = new GameObject("Walkable") { layer = NavLayer };
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        Log($"Lối đi: {tris.Count / 3} tam giác.");
    }

    // ---- suối
    static void BuildRiver(Transform root)
    {
        var pts = Lst(Layout["river"]).Select(V).ToList();
        pts.Insert(0, pts[0] + (pts[0] - pts[1]).normalized * 12f);
        pts.Add(pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized * 12f);
        float half = F(Layout["river_width"]) / 2f + 1.9f, run = 0f;      // phủ quá mép bờ, terrain che phần thừa
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int cols = 8;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized, nrm = new Vector2(-dir.y, dir.x);
            if (i > 0) run += Vector2.Distance(pts[i], pts[i - 1]);
            for (int c = 0; c <= cols; c++)
            {
                float s = Mathf.Lerp(-half, half, c / (float)cols); var p = pts[i] + nrm * s;
                v.Add(new Vector3(p.x, WaterY, p.y)); uv.Add(new Vector2(s / 4f, run / 4f));
            }
            if (i == 0) continue;
            for (int c = 0; c < cols; c++)
            {
                int a = (i - 1) * (cols + 1) + c, b = i * (cols + 1) + c;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        }
        var mesh = new Mesh { name = "W01v61_River" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        if (mesh.normals[0].y < 0f) { t.Reverse(); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); }     // mặt nước phải ngửa lên
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        string path = DataDir + "/W01v61_River.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);        // 2 scene dùng chung mesh suối
        if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
        else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); }

        var go = new GameObject("River"); go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = saved;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = RapidWater(); mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Material RapidWater()
    {
        string path = DataDir + "/M_W01v61_Rapid_Water.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Package/WaterWorks/Materials/SSR_Water.mat");
        if (src == null) { Log("Không thấy WaterWorks/SSR_Water.mat, hãy gán material nước cho River bằng tay."); return null; }
        mat = new Material(src);
        void Set(string n, float x) { if (mat.HasProperty(n)) mat.SetFloat(n, x); }
        Set("_Speed", 0.8f); Set("_Wave_Speed", 5f); Set("_NormalStrength", 0.35f); Set("_Normal_Strength", 0.35f);   // chảy xiết hơn bản gốc
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.05f, 0.10f, 0.14f, 1f));
        if (mat.HasProperty("_Edge_Color")) mat.SetColor("_Edge_Color", new Color(0.20f, 0.30f, 0.36f, 1f));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // ---- gameplay
    static void PlaceGameplay(Transform root, Terrain terrain)
    {
        var pts = D(Layout["points"]);
        string Key(string prefix) => pts.Keys.First(k => k.StartsWith(prefix));
        var spawns = root.GetComponentsInChildren<Enemy_Spawn_Point>(true).OrderBy(x => x.name).ToList();
        var boss = spawns.FirstOrDefault(x => x.name.Contains("Boss"));
        var creeps = spawns.Where(x => x != boss).ToList();
        var keys = pts.Keys.Where(k => k.StartsWith("Creep_")).OrderBy(k => k).ToList();
        for (int i = 0; i < keys.Count && i < creeps.Count; i++)
        {
            creeps[i].name = "W01_" + keys[i];
            creeps[i].transform.position = W3(terrain, V(pts[keys[i]]));
            creeps[i].gameObject.SetActive(true);
        }
        for (int i = keys.Count; i < creeps.Count; i++) { creeps[i].gameObject.SetActive(false); Log("Tắt spawn thừa: " + creeps[i].name); }
        if (creeps.Count < keys.Count) Log($"Cảnh báo: scene chỉ có {creeps.Count}/{keys.Count} bãi Creep.");
        if (boss != null) boss.transform.SetPositionAndRotation(W3(terrain, V(pts[Key("Boss_")])), Quaternion.Euler(0, -90, 0));   // quay về phía người chơi đi tới
        else Log("Cảnh báo: không thấy spawn Boss.");

        var gate = root.GetComponentInChildren<Map_Exit_Gate>(true);
        if (gate != null) gate.transform.SetPositionAndRotation(W3(terrain, V(pts[Key("Gate_")])), Quaternion.Euler(0, -90, 0));
        else Log("Cảnh báo: không thấy Map_Exit_Gate.");

        // điểm xuất hiện mặc định: scene gốc có thể chưa có
        var start = root.GetComponentsInChildren<Scene_Spawn_Point>(true).OrderByDescending(x => x.IsDefault).FirstOrDefault();
        if (start == null)
        {
            start = new GameObject("W01_Player_Start").AddComponent<Scene_Spawn_Point>();
            start.transform.SetParent(root, false);
        }
        var so = new SerializedObject(start); so.FindProperty("isDefault").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
        start.gameObject.SetActive(true);
        start.transform.SetPositionAndRotation(W3(terrain, V(pts["Player_Start"]), 0.05f), Quaternion.Euler(0, 45, 0));

        // mốc trống cho phần bạn tự đặt
        void Marker(string name, Vector2 p)
        {
            var m = new GameObject(name).transform; m.SetParent(root, false); m.position = W3(terrain, p);
        }
        Marker("W01_Marker_NPC_Wounded_Scout", V(pts[Key("NPC_")]));
        Marker("W01_Marker_Caravan", new Vector2(-48f, -24f));
        Log("Đã đặt Creep, Boss, cổng, điểm xuất hiện. NPC và đoàn xe chỉ là mốc trống.");
    }

    // ---- model (bản đầy đủ)
    void PlaceModels(Transform root)
    {
        var missing = new HashSet<string>(); int count = 0;
        foreach (var kv in D(Placements["groups"]))
        {
            if (kv.Key == "Wisps" || kv.Key == "Fireflies") continue;
            var g = new GameObject(kv.Key).transform; g.SetParent(root, false);
            foreach (var o in Lst(kv.Value))
            {
                var r = Lst(o); string name = (string)r[0];
                var prefab = FindPrefab(name);
                if (prefab == null) { missing.Add(name); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
                float yaw = F(r[4]) + (flipCliffs && kv.Key == "Cliffs" ? 180f : 0f);
                go.transform.SetPositionAndRotation(new Vector3(F(r[1]), F(r[2]), F(r[3])), Quaternion.Euler(F(r[5]), yaw, F(r[6])));
                go.transform.localScale = new Vector3(F(r[7]), F(r[8]), F(r[9]));
                foreach (var c in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.OccludeeStatic | (kv.Key == "Cliffs" ? StaticEditorFlags.OccluderStatic : 0));
                if (kv.Key == "Ferns")
                    foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true)) mr.shadowCastingMode = ShadowCastingMode.Off;
                count++;
            }
        }
        // mặt cầu nhận click di chuyển (không có collider thì tia chuột xuyên xuống lòng suối)
        var bridge = root.Find("Bridge");
        if (bridge != null)
        {
            var span = Lst(Layout["bridge_span"]); Vector2 a = V(span[0]), b = V(span[1]);
            var deck = new GameObject("Deck_Collider").transform; deck.SetParent(bridge, false);
            deck.position = new Vector3((a.x + b.x) / 2f, DeckY - 0.15f, a.y);
            deck.gameObject.AddComponent<BoxCollider>().size = new Vector3(b.x - a.x + 1.2f, 0.3f, 3.2f);
        }
        Log($"Đã đặt {count} model.");
        if (missing.Count > 0) Log("Thiếu prefab: " + string.Join(", ", missing) + " (bấm lại nút 1).");
    }

    // ---- mưa, ma trơi, đom đóm
    static Material GlowMaterial(string name, Color color, bool soft)
    {
        string path = $"{DataDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) throw new Exception("Không tìm thấy shader URP Particles/Unlit.");
        mat = new Material(shader);
        if (soft)
        {
            string tp = DataDir + "/T_W01_SoftGlow.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f);          // trong suốt, cộng sáng
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        var main = ps.main; main.loop = true; main.playOnAwake = true; main.prewarm = true;
        return ps;
    }

    static void FadeInOut(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    static void BuildFx(Transform root)
    {
        var fx = new GameObject("FX").transform; fx.SetParent(root, false);
        var groups = D(Placements["groups"]);
        var wispMat = GlowMaterial("M_W01v61_Wisp", new Color(0.7f, 2.0f, 3.6f, 0.6f), true);
        var flyMat = GlowMaterial("M_W01v61_Firefly", new Color(1.6f, 3.0f, 0.8f, 0.9f), true);
        var rainMat = GlowMaterial("M_W01v61_Rain", new Color(0.55f, 0.7f, 0.9f, 0.16f), false);

        foreach (var o in Lst(groups["Wisps"]))
        {
            var r = Lst(o);
            var ps = Particles("Wisp", fx, new Vector3(F(r[1]), F(r[2]), F(r[3])), wispMat);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f); main.startSpeed = 0.12f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.7f); main.maxParticles = 24; main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 9f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.08f;
            FadeInOut(ps);
            var l = ps.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.35f, 0.7f, 1f); l.range = 7f; l.intensity = 5f; l.shadows = LightShadows.None;
            var fl = ps.gameObject.AddComponent<Env_Light_Flicker>(); fl.target = l; fl.amount = 0.2f; fl.speed = 1.2f;
            ps.gameObject.AddComponent<Env_Wisp_Drift>();
        }
        foreach (var o in Lst(groups["Fireflies"]))
        {
            var r = Lst(o); float radius = F(r[7]);
            var ps = Particles("Fireflies", fx, new Vector3(F(r[1]), F(r[2]), F(r[3])), flyMat);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f); main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f); main.maxParticles = 40; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(radius * 2f, 1.8f, radius * 2f);
            var no = ps.noise; no.enabled = true; no.strength = 0.5f; no.frequency = 0.35f; no.scrollSpeed = 0.2f;
            FadeInOut(ps);
        }

        var rain = Particles("Rain", fx, new Vector3(-50f, 10f, -26f), rainMat);
        {
            var main = rain.main; main.startLifetime = 0.85f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.maxParticles = 1400; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = false;
            var em = rain.emission; em.rateOverTime = 1500f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(28f, 0.5f, 24f);
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = -1.5f; vel.y = -17f; vel.z = 0f;
            var pr = rain.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.035f; pr.lengthScale = 1f;
            rain.gameObject.AddComponent<Env_Camera_Follow_FX>();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(DataDir + "/Amb_Rain_Loop_03.ogg");
            if (clip != null)
            {
                var au = rain.gameObject.AddComponent<AudioSource>();
                au.clip = clip; au.loop = true; au.playOnAwake = true; au.spatialBlend = 0f; au.volume = 0.35f;
            }
        }
        Log("Đã thêm mưa, ma trơi, đom đóm.");
    }

    // ---- NavMesh + profile rải cây
    static void BakeNavMesh(Transform root, string variant)
    {
        foreach (var s in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false;
        var surf = root.gameObject.AddComponent<NavMeshSurface>();
        surf.collectObjects = CollectObjects.Children;
        surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surf.layerMask = 1 << NavLayer;
        surf.BuildNavMesh();
        if (surf.navMeshData == null) throw new Exception("Bake NavMesh thất bại.");
        Replace(surf.navMeshData, $"{DataDir}/W01v61_NavMesh_{variant}.asset");
        EditorUtility.SetDirty(surf);

        // tự kiểm tra: đi được từ điểm xuất hiện tới cổng không
        var pts = D(Layout["points"]);
        var t = Object.FindFirstObjectByType<Terrain>();
        var path = new NavMeshPath();
        bool ok = NavMesh.SamplePosition(W3(t, V(pts["Player_Start"])), out var a, 3f, NavMesh.AllAreas)
               && NavMesh.SamplePosition(W3(t, V(pts[pts.Keys.First(k => k.StartsWith("Gate_"))])), out var b, 3f, NavMesh.AllAreas)
               && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        Log(ok ? "NavMesh: đi được từ điểm xuất hiện tới cổng trại." : "CẢNH BÁO: NavMesh bị đứt giữa điểm xuất hiện và cổng trại.");
    }

    static void MakeEnvProfile()
    {
        const string src = SceneDir + "/Env_Profile_W_0-1.asset", dst = SceneDir + "/Env_Profile_W_0-1_v61.asset";
        var prof = AssetDatabase.LoadAssetAtPath<Env_Build_Profile>(dst);
        if (prof != null) return;
        if (!AssetDatabase.CopyAsset(src, dst)) return;
        prof = AssetDatabase.LoadAssetAtPath<Env_Build_Profile>(dst);
        prof.pathObject = RootName + "/Walkable";
        prof.area = new Rect(-68f, -43f, 136f, 86f);
        prof.groundY = 0f;
        prof.exclusions.Clear();
        prof.avoidPaths = new List<string> { "Cliffs", "Bridge", "Trees", "Rocks", "Banks", "Deadwood", "Placeholder_Props" }.Select(x => RootName + "/" + x).ToList();
        prof.avoidPaths.Add(GameplayRoot);
        prof.avoidRadius = 1.4f;
        foreach (var l in prof.layers) l.snapToGround = true;
        EditorUtility.SetDirty(prof);
        Log("Env_Profile_W_0-1_v61: dùng trong Env Manager nếu muốn rải thêm cây.");
    }
}
