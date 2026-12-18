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
/// Dựng scene W_0-1 "Forest Outskirts → Encampment" từ layout đã chốt (v5).
/// Dữ liệu: Assets/Scenes/W_0/W_0_1/W01_Data (layout.json, W01_Height.raw, W01_Splat0/1.png, w01v5_walkable.png, w01v5_water.png).
/// Bộ kit (vách, cầu, rào, tháp, trại, miếu, bia mộ, cây chết): Environment/Packs/W01_Rock|W01_Prop|W01_Log, nhập bằng pipeline của Env Manager.
/// Mọi thứ tool sinh nằm dưới root "W01_Built" (Build lại = xoá root đó). Object gameplay (Creep, Boss, Gate, điểm xuất hiện) chỉ bị DỜI chỗ.
/// Menu: RAC/Environment/W_0-1 Builder.
/// </summary>
public class W01_Scene_Builder : EditorWindow
{
    public const string DataDir = "Assets/Scenes/W_0/W_0_1/W01_Data";
    public const string PacksDir = "Assets/Raid And Craft/Visual/Environment/Packs";
    const string RootName = "W01_Built";
    const string GameplayRoot = "W01_Gameplay";
    const float TerrainW = 140f, TerrainH = 90f, TerrainHeight = 12f, TerrainBaseY = -3f;
    const float MapW = 120f, MapH = 70f;
    const int MaskPpm = 10;
    const int NavLayer = 2;     // Ignore Raycast: click-to-move và Env scatter không bắn trúng mesh lối đi

    static readonly string[] OldRoots = { "Layout", "Blockout_Old", "W_0-1_Ground", "Ground", "Ground_Walkable", "Decor_Outside",
                                          "Decor_Tropical", "Props", "Props_Tropical", "Boundary", "Backdrop_Plane", "Env_Generated" };

    Vector2 scroll;
    readonly List<string> log = new List<string>();

    [MenuItem("RAC/Environment/W_0-1 Builder")]
    static void Open() => GetWindow<W01_Scene_Builder>("W_0-1 Builder");

    void OnGUI()
    {
        var s = W01_Builder_Settings.Get();
        EditorGUILayout.HelpBox("Mở scene W_0-1 rồi bấm lần lượt 1 → 5 (hoặc 'Dựng tất cả'). Bước 1 chỉ cần chạy lại khi kit đổi. " +
                                "Mọi thứ sinh ra nằm dưới '" + RootName + "'. Object cũ (Layout, Blockout...) chỉ bị tắt, không xoá.", MessageType.Info);
        EditorGUILayout.Space();
        var so = new SerializedObject(s);
        EditorGUILayout.PropertyField(so.FindProperty("bigTrees"), true);
        EditorGUILayout.PropertyField(so.FindProperty("bamboo"), true);
        EditorGUILayout.PropertyField(so.FindProperty("flipCliffs"));
        EditorGUILayout.PropertyField(so.FindProperty("flipFront"));
        EditorGUILayout.PropertyField(so.FindProperty("seed"));
        so.ApplyModifiedProperties();
        EditorGUILayout.Space();
        if (GUILayout.Button("1. Nhập kit W01 (texture, material, prefab, thư viện)")) Run(ImportKit);
        if (GUILayout.Button("2. Dựng Terrain (độ cao + texture nền)")) Run(BuildTerrain);
        if (GUILayout.Button("3. Dựng layout (lối đi, suối, vách, cầu, trại, miếu, đảo, gỗ)")) Run(BuildLayout);
        if (GUILayout.Button("4. Dời Creep / Boss / Gate / điểm xuất hiện + tắt object cũ")) Run(MoveGameplay);
        if (GUILayout.Button("5. Bake NavMesh + cập nhật Env Profile + Look Tropical_Day")) Run(BakeAndProfile);
        EditorGUILayout.Space();
        if (GUILayout.Button("Dựng tất cả (2 → 5)", GUILayout.Height(30)))
            Run(() => { BuildTerrain(); BuildLayout(); MoveGameplay(); BakeAndProfile(); });
        EditorGUILayout.Space();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var l in log) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedLabel);
        EditorGUILayout.EndScrollView();
    }

    void Run(Action a)
    {
        log.Clear(); Log = log.Add;
        try { a(); }
        catch (Exception e) { log.Add("LỖI: " + e.Message); Debug.LogException(e); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Repaint();
    }

    static Action<string> Log = Debug.Log;

    // =====================================================================================================  data
    static Dictionary<string, object> layout;
    static Dictionary<string, object> Layout
    {
        get
        {
            if (layout == null)
            {
                string p = DataDir + "/layout.json";
                if (!File.Exists(p)) throw new Exception("Thiếu " + p);
                layout = (Dictionary<string, object>)W01_Mini_Json.Parse(File.ReadAllText(p));
            }
            return layout;
        }
    }
    static Dictionary<string, object> D(object o) => (Dictionary<string, object>)o;
    static List<object> Lst(object o) => (List<object>)o;
    static float F(object o) => Convert.ToSingle(o);
    static Vector2 V(object o) { var l = Lst(o); return new Vector2(F(l[0]), F(l[1])); }
    static List<Vector2> Pts(object o) => Lst(o).Select(V).ToList();

    class Mask
    {
        public int w, h; public bool[] v;
        public static Mask Load(string file)
        {
            var bytes = File.ReadAllBytes(DataDir + "/" + file);
            var t = new Texture2D(2, 2); t.LoadImage(bytes);
            var px = t.GetPixels32(); var m = new Mask { w = t.width, h = t.height, v = new bool[px.Length] };
            for (int i = 0; i < px.Length; i++) m.v[i] = px[i].r > 127;
            Object.DestroyImmediate(t);
            return m;
        }
        // world metres (map centre = 0) -> mask; texture row 0 = bottom = south
        public bool At(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x + MapW / 2f) * MaskPpm), y = Mathf.FloorToInt((p.y + MapH / 2f) * MaskPpm);
            if (x < 0 || y < 0 || x >= w || y >= h) return false;
            return v[y * w + x];
        }
    }
    static Mask walkMask, waterMask;
    static Mask Walk => walkMask ?? (walkMask = Mask.Load("w01v5_walkable.png"));
    static Mask Water => waterMask ?? (waterMask = Mask.Load("w01v5_water.png"));

    static System.Random rng;
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static Terrain terrain;
    static float GroundY(Vector2 p)
    {
        if (terrain == null) terrain = Object.FindFirstObjectByType<Terrain>();
        return terrain != null ? terrain.SampleHeight(new Vector3(p.x, 0, p.y)) + terrain.transform.position.y : 0f;
    }
    static Vector3 W3(Vector2 p, float yOff = 0f) => new Vector3(p.x, GroundY(p) + yOff, p.y);

    static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    static GameObject Prefab(string name)
    {
        if (prefabCache.TryGetValue(name, out var g) && g != null) return g;
        g = AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p) == name).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault();
        if (g == null) Log("Thiếu prefab " + name + " (đã chạy bước 1 chưa?)");
        prefabCache[name] = g;
        return g;
    }

    static Transform Group(Transform root, string name)
    {
        var t = root.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(root, false); }
        return t;
    }

    static GameObject Place(string prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var p = Prefab(prefab); if (p == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = scale;
        return go;
    }
    static GameObject Place(string prefab, Transform parent, Vector3 pos, Quaternion rot, float scale = 1f)
        => Place(prefab, parent, pos, rot, Vector3.one * scale);

    /// <summary>Hướng "mặt trước" của prefab kit (Blender -Y) quay về dir. flipFront đảo 180° nếu trong Unity thấy quay lưng.</summary>
    static Quaternion Face(Vector2 dir)
    {
        var q = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y).normalized, Vector3.up);
        return W01_Builder_Settings.Get().flipFront ? q * Quaternion.Euler(0, 180, 0) : q;
    }
    /// <summary>Trục X local (chiều dài cầu/rào/lều) dọc theo dir.</summary>
    static Quaternion AlongX(Vector2 dir) => Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y).normalized, Vector3.up) * Quaternion.Euler(0, -90, 0);

    static Vector2 NearestOnRoutes(Vector2 p, out Vector2 tangent)
    {
        float best = float.MaxValue; Vector2 bp = p; tangent = Vector2.right;
        foreach (var kv in D(Layout["paths"]))
        {
            var pts = Pts(D(kv.Value)["points"]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                var q = a + ab * t; float d = (p - q).sqrMagnitude;
                if (d < best) { best = d; bp = q; tangent = ab.normalized; }
            }
        }
        return bp;
    }

    // =====================================================================================================  1. kit
    static void ImportKit()
    {
        var lib = Env_Library.Get();
        var packs = new[] { ("W01_Rock", Env_Category.Rock, "w01,cliff"), ("W01_Prop", Env_Category.Prop, "w01"), ("W01_Log", Env_Category.Log, "w01,deadwood") };
        foreach (var (pack, cat, tags) in packs)
        {
            var job = new Env_Import_Job { pack = pack, folder = PacksDir + "/" + pack, category = cat, tags = tags, collider = Env_Collider_Mode.None };
            if (!AssetDatabase.IsValidFolder(job.folder)) { Log("Thiếu thư mục " + job.folder); continue; }
            Log(pack + ": " + Env_Asset_Pipeline.Scan(job));
            Log(Env_Asset_Pipeline.ConfigureTextures(job, lib));
            Log(Env_Asset_Pipeline.ConfigureModels(job));
            Log(Env_Asset_Pipeline.CreateMaterials(job, lib));
            Log(Env_Asset_Pipeline.CreatePrefabs(job, lib));
            Log(Env_Asset_Pipeline.Register(job, lib));
        }
        // Lớp texture terrain: normal = NormalMap, mask = linear
        foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { PacksDir + "/W01_Terrain" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            string n = Path.GetFileNameWithoutExtension(p);
            ti.maxTextureSize = 1024; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4;
            if (n.EndsWith("_N")) ti.textureType = TextureImporterType.NormalMap;
            else if (n.EndsWith("_MASK")) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; }
            else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
            ti.SaveAndReimport();
        }
        prefabCache.Clear();
        Log("Xong bước 1.");
    }

    // =====================================================================================================  2. terrain
    static readonly string[] Layers = { "W01Grass", "W01Dirt", "W01Mud", "W01Gravel", "W01Forest" };
    static readonly float[] LayerTile = { 3f, 3.5f, 3f, 2.5f, 3f };

    static void BuildTerrain()
    {
        string rawPath = DataDir + "/W01_Height.raw";
        if (!File.Exists(rawPath)) throw new Exception("Thiếu " + rawPath);
        var bytes = File.ReadAllBytes(rawPath);
        int n = Mathf.RoundToInt(Mathf.Sqrt(bytes.Length / 2));
        var heights = new float[n, n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                heights[y, x] = BitConverter.ToUInt16(bytes, (y * n + x) * 2) / 65535f;

        string dataPath = DataDir + "/W01_TerrainData.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
        if (data == null) { data = new TerrainData(); AssetDatabase.CreateAsset(data, dataPath); }
        data.heightmapResolution = n;
        data.size = new Vector3(TerrainW, TerrainHeight, TerrainH);
        data.SetHeights(0, 0, heights);

        // terrain layers
        string layerDir = PacksDir + "/W01_Terrain/Layers"; Env_Library.EnsureFolder(layerDir);
        var tls = new List<TerrainLayer>();
        for (int i = 0; i < Layers.Length; i++)
        {
            string lp = $"{layerDir}/TL_{Layers[i]}.terrainlayer";
            var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if (tl == null) { tl = new TerrainLayer(); AssetDatabase.CreateAsset(tl, lp); }
            string td = PacksDir + "/W01_Terrain/Textures/T_" + Layers[i];
            tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(td + "_BC.png");
            tl.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(td + "_N.png");
            tl.maskMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(td + "_MASK.png");
            tl.tileSize = Vector2.one * LayerTile[i];
            tl.normalScale = 1f; tl.smoothness = 0.2f; tl.metallic = 0f;
            if (tl.diffuseTexture == null) Log("Thiếu texture " + td + "_BC.png (chạy bước 1 / kiểm tra Packs/W01_Terrain)");
            EditorUtility.SetDirty(tl);
            tls.Add(tl);
        }
        data.terrainLayers = tls.ToArray();

        // splat: 2 ảnh control RGBA (lớp 0-3, 4-7); texture row 0 = south = alphamap y 0
        var c0 = LoadTex("W01_Splat0.png"); var c1 = LoadTex("W01_Splat1.png");
        int res = c0.width;
        data.alphamapResolution = res;
        var a = new float[res, res, Layers.Length];
        var p0 = c0.GetPixels(); var p1 = c1.GetPixels();
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                var q = p0[y * res + x]; var r2 = p1[y * res + x];
                float[] w = { q.r, q.g, q.b, q.a, r2.r };
                float sum = w.Sum(); if (sum < 1e-4f) { w[0] = 1; sum = 1; }
                for (int l = 0; l < Layers.Length; l++) a[y, x, l] = w[l] / sum;
            }
        data.SetAlphamaps(0, 0, a);
        Object.DestroyImmediate(c0); Object.DestroyImmediate(c1);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        var old = GameObject.Find("W01_Terrain");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "W01_Terrain";
        go.transform.position = new Vector3(-TerrainW / 2f, TerrainBaseY, -TerrainH / 2f);
        Undo.RegisterCreatedObjectUndo(go, "W01 terrain");
        var t = go.GetComponent<Terrain>();
        var rp = GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultTerrainMaterial != null) t.materialTemplate = rp.defaultTerrainMaterial;
        t.drawInstanced = true; t.heightmapPixelError = 4; t.basemapDistance = 80f;
        t.shadowCastingMode = ShadowCastingMode.On;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        terrain = t;
        Log($"Terrain {TerrainW}x{TerrainH} m, heightmap {n}, splat {res}, {Layers.Length} lớp.");
    }

    static Texture2D LoadTex(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        t.LoadImage(File.ReadAllBytes(DataDir + "/" + file));
        return t;
    }

    // =====================================================================================================  3. layout
    static void BuildLayout()
    {
        var s = W01_Builder_Settings.Get();
        rng = new System.Random(s.seed);
        terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null) Log("Cảnh báo: chưa có Terrain (bước 2), mọi thứ đặt ở y = 0.");
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "W01 build");

        BuildWalkable(root);
        BuildRiver(root);
        BuildCliffs(Group(root, "Cliffs"));
        BuildBridgesAndFord(Group(root, "Props"));
        BuildTowers(Group(root, "Props"));
        BuildCamp(Group(root, "Camp"));
        BuildShrine(Group(root, "Props"));
        BuildIslands(Group(root, "Islands"));
        BuildDeadwood(Group(root, "Deadwood"));
        foreach (Transform c in root)
            if (c.name != "Walkable")
                foreach (var g in c.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        Log("Xong bước 3.");
    }

    // ---- walkable mesh (0.5 m grid) – dùng cho Env scatter (khoảng cách tới lối đi) và NavMesh (MeshCollider, layer Ignore Raycast)
    static void BuildWalkable(Transform root)
    {
        const float cell = 0.5f;
        int nx = Mathf.RoundToInt(MapW / cell), nz = Mathf.RoundToInt(MapH / cell);
        var bridges = D(Layout["bridges"]).Values.Select(V).ToList();
        var verts = new List<Vector3>(); var tris = new List<int>();
        var idx = new Dictionary<int, int>();
        int Vert(int i, int j)
        {
            int key = j * (nx + 1) + i;
            if (idx.TryGetValue(key, out int k)) return k;
            var p = new Vector2(-MapW / 2f + i * cell, -MapH / 2f + j * cell);
            float y = GroundY(p);
            foreach (var b in bridges)   // mặt cầu cong: cao hơn mặt đất ở giữa
            {
                NearestOnRoutes(b, out var tan);
                Vector2 d = p - b; float u = Vector2.Dot(d, tan), v = Vector2.Dot(d, new Vector2(-tan.y, tan.x));
                if (Mathf.Abs(u) < 4.1f && Mathf.Abs(v) < 1.3f)
                    y = Mathf.Max(y, BridgeEndY(b, tan) + 0.45f * Mathf.Cos(Mathf.PI * u / 8f));
            }
            verts.Add(new Vector3(p.x, y + 0.03f, p.y)); idx[key] = verts.Count - 1; return verts.Count - 1;
        }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                var c = new Vector2(-MapW / 2f + (i + 0.5f) * cell, -MapH / 2f + (j + 0.5f) * cell);
                if (!Walk.At(c)) continue;
                int a = Vert(i, j), b = Vert(i + 1, j), cc = Vert(i + 1, j + 1), d = Vert(i, j + 1);
                tris.AddRange(new[] { a, d, cc, a, cc, b });
            }
        var mesh = new Mesh { name = "W01_Walkable", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string mp = DataDir + "/W01_Walkable_Mesh.asset";
        AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        var go = new GameObject("Walkable"); go.transform.SetParent(root, false);
        go.layer = NavLayer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        Log($"Walkable mesh: {tris.Count / 3} tam giác (không render; NavMesh + Env scatter dùng).");
    }

    static float BridgeEndY(Vector2 b, Vector2 tan)
        => Mathf.Max(GroundY(b + tan * 4f), GroundY(b - tan * 4f), -0.1f);

    // ---- suối: dải mesh theo đường giữa, mặt nước ở y = -0.35
    static void BuildRiver(Transform root)
    {
        var pts = Pts(Layout["river"]);
        // kéo dài 2 đầu ra ngoài map
        pts.Insert(0, pts[0] + (pts[0] - pts[1]).normalized * 12f);
        pts.Add(pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized * 12f);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); float run = 0f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            float k = i / (float)(pts.Count - 1), half = (2.2f + 1.8f * k) * 0.5f + 1.2f;   // phủ quá mép bờ, terrain che phần thừa
            if (i > 0) run += Vector2.Distance(pts[i], pts[i - 1]);
            foreach (float sgn in new[] { -1f, 1f })
            {
                var p = pts[i] + nrm * half * sgn;
                v.Add(new Vector3(p.x, -0.35f, p.y)); uv.Add(new Vector2(sgn * half / 4f, run / 4f));
            }
            if (i > 0) { int b = (i - 1) * 2; t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
        }
        var mesh = new Mesh { name = "W01_River" }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
        string mp = DataDir + "/W01_River_Mesh.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        var go = new GameObject("River"); go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Package/WaterWorks/Materials/SSR_Water.mat");
        mr.shadowCastingMode = ShadowCastingMode.Off;
        if (mr.sharedMaterial == null) Log("Không thấy WaterWorks/SSR_Water.mat – gán material nước cho River bằng tay.");
    }

    // ---- vách: module nối nhau dọc polyline, mặt quay vào dải chơi
    static void BuildCliffs(Transform g)
    {
        var s = W01_Builder_Settings.Get();
        int placed = 0;
        foreach (var kv in D(Layout["cliffs"]))
        {
            var c = D(kv.Value); var pts = Pts(c["points"]); float ht = F(c["height"]);
            var grp = Group(g, kv.Key);
            // phía trong = phía có nhiều ô đi được hơn
            int mid = Mathf.Max(0, pts.Count / 2 - 1);
            Vector2 tan0 = (pts[mid + 1] - pts[mid]).normalized, left = new Vector2(-tan0.y, tan0.x), m = (pts[mid] + pts[mid + 1]) / 2f;
            int lw = 0, rw = 0; foreach (float k in new[] { 3f, 5f, 7f }) { if (Walk.At(m + left * k)) lw++; if (Walk.At(m - left * k)) rw++; }
            float inSign = lw >= rw ? 1f : -1f;
            if (s.flipCliffs) inSign = -inSign;
            float total = 0f; for (int i = 0; i < pts.Count - 1; i++) total += Vector2.Distance(pts[i], pts[i + 1]);
            float sPos = 0f; int n = 0;
            float scaleY = Mathf.Clamp(ht / 4f, 0.7f, 1.4f);
            while (sPos < total - 0.5f)
            {
                float rem = total - sPos;
                (string name, float len) mod = rem > 5.5f ? ("Env_W01_Cliff_A", 6.3f) : rem > 3.8f ? ("Env_W01_Cliff_B", 4.3f) : ("Env_W01_Cliff_C", 3.2f);
                if (n % 4 == 3 && rem > 4f) mod = ("Env_W01_Cliff_C", 3.2f);   // xen cột cao cho bớt đều
                var (p, tan) = AlongPolyline(pts, sPos + mod.len / 2f);
                var inward = new Vector2(-tan.y, tan.x) * inSign;
                var pos = p - inward * 0.6f;
                var rot = Face(inward) * Quaternion.Euler(0, R(-7f, 7f), 0);
                Place(mod.name, grp, new Vector3(pos.x, GroundY(p + inward * 1.5f) - 0.35f, pos.y), rot,
                      new Vector3(R(0.95f, 1.1f), scaleY * R(0.92f, 1.08f), R(0.95f, 1.1f)));
                sPos += mod.len * 0.86f; n++; placed++;
            }
            foreach (int end in new[] { 0, 1 })   // đầu mút
            {
                var (p, tan) = AlongPolyline(pts, end == 0 ? 0f : total);
                var inward = new Vector2(-tan.y, tan.x) * inSign;
                var pos = p + tan * (end == 0 ? -1.2f : 1.2f) - inward * 0.3f;
                Place("Env_W01_Cliff_End", grp, new Vector3(pos.x, GroundY(pos) - 0.3f, pos.y), Face(inward),
                      new Vector3(end == 0 ? -1f : 1f, scaleY * 0.9f, 1f));
                placed++;
            }
        }
        Log($"Vách: {placed} module.");
    }

    static (Vector2, Vector2) AlongPolyline(List<Vector2> pts, float d)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float l = Vector2.Distance(pts[i], pts[i + 1]);
            if (d <= l || i == pts.Count - 2) { var t = (pts[i + 1] - pts[i]).normalized; return (pts[i] + t * Mathf.Min(d, l), t); }
            d -= l;
        }
        return (pts[pts.Count - 1], Vector2.right);
    }

    // ---- cầu + chỗ lội
    static void BuildBridgesAndFord(Transform g)
    {
        foreach (var kv in D(Layout["bridges"]))
        {
            var b = V(kv.Value); NearestOnRoutes(b, out var tan);
            // gốc prefab ở chân cọc (thấp hơn mặt cầu 1 m – thiết kế kit)
            var go = Place("Env_W01_Bridge", g, new Vector3(b.x, BridgeEndY(b, tan) - 1.0f, b.y), AlongX(tan));
            if (go != null) go.name = kv.Key;
        }
        var f = V(Layout["ford"]);
        // hướng dòng chảy ở chỗ lội = hướng đoạn suối gần nhất; đá xếp vuông góc
        var river = Pts(Layout["river"]); Vector2 flow = Vector2.up; float best = 1e9f;
        for (int i = 0; i < river.Count - 1; i++) { float d = (river[i] - f).sqrMagnitude; if (d < best) { best = d; flow = (river[i + 1] - river[i]).normalized; } }
        var across = new Vector2(-flow.y, flow.x);
        for (int i = -2; i <= 2; i++)
        {
            var p = f + across * (i * 1.1f) + flow * R(-0.3f, 0.3f);
            Place(i % 2 == 0 ? "Env_W01_Stone_River" : "Env_SM_MossyForestRockA", g, new Vector3(p.x, GroundY(p) - 0.1f, p.y),
                  Quaternion.Euler(0, R(0, 360), 0), i % 2 == 0 ? R(0.6f, 0.8f) : R(1.6f, 2.2f));
        }
    }

    // ---- 2 tháp canh + rào ngắn ở đường B, tháp trong trại
    static void BuildTowers(Transform g)
    {
        foreach (var kv in D(Layout["towers"]))
        {
            if (kv.Key == "Tower_Camp") continue;
            var p = V(kv.Value); var q = NearestOnRoutes(p, out _);
            var go = Place("Env_W01_Watchtower", g, W3(p, -0.1f), Face(q - p) * Quaternion.Euler(0, R(-10, 10), 0));
            if (go != null) go.name = kv.Key;
        }
        foreach (var kv in D(Layout["palisade"]))
        {
            var pts = Pts(kv.Value);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1]; float len = Vector2.Distance(a, b);
                var c = (a + b) / 2f;
                Place("Env_W01_Palisade", g, W3(c, -0.05f), AlongX(b - a), new Vector3(Mathf.Max(0.5f, len / 3f), R(0.95f, 1.05f), 1f));
            }
        }
    }

    // ---- trại
    static void BuildCamp(Transform g)
    {
        var camp = D(Layout["camp"]); var c = V(camp["center"]); float r = F(camp["radius"]); var gate = V(camp["gate"]);
        float gateAng = Mathf.Atan2(gate.y - c.y, gate.x - c.x);
        float halfGap = 2.4f / r;
        int segs = Mathf.CeilToInt(2f * Mathf.PI * r / 2.85f);
        for (int k = 0; k < segs; k++)
        {
            float a = 2f * Mathf.PI * (k + 0.5f) / segs;
            if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, gateAng * Mathf.Rad2Deg)) * Mathf.Deg2Rad < halfGap + 1.3f / r) continue;
            var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            var tangent = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            Place("Env_W01_Palisade", g, W3(p, -0.05f), AlongX(tangent) * Quaternion.Euler(0, 0, R(-1.5f, 1.5f)), new Vector3(1f, R(0.92f, 1.08f), 1f));
        }
        var outward = (gate - c).normalized; var tg = new Vector2(-outward.y, outward.x);
        var gp = c + outward * r;
        Place("Env_W01_Camp_Gate", g, W3(gp, -0.05f), AlongX(tg));
        foreach (float sgn in new[] { -1f, 1f })
        {
            var tp = gp + tg * 3.0f * sgn + outward * 0.9f;
            Place("Env_Torch", g, W3(tp), Quaternion.identity);
            var bp = gp + tg * 3.6f * sgn + outward * 1.6f;
            Place("Env_W01_Banner", g, W3(bp), Face(outward));
        }
        if (D(Layout["towers"]).TryGetValue("Tower_Camp", out var tc))
        {
            var tp = V(tc); if ((tp - c).magnitude > r - 2.5f) tp = c + (tp - c).normalized * (r - 2.5f);
            Place("Env_W01_Watchtower", g, W3(tp, -0.1f), Face(c - tp));
        }
        // lều quanh đống lửa, cửa quay vào giữa
        float[] tentAng = { 95f, 145f, 200f, 255f };
        for (int i = 0; i < tentAng.Length; i++)
        {
            float a = gateAng + tentAng[i] * Mathf.Deg2Rad; var dirOut = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var p = c + dirOut * r * 0.62f;
            Place(i % 2 == 0 ? "Env_W01_Tent_A" : "Env_W01_Tent_B", g, W3(p, -0.05f),
                  AlongX(dirOut) * Quaternion.Euler(0, R(-8, 8), 0));   // đầu -X (cửa mở) quay vào tâm
            // đồ lặt vặt cạnh lều
            var side = new Vector2(-dirOut.y, dirOut.x);
            var cp = c + dirOut * r * 0.42f + side * 2.2f;
            Place(i % 2 == 0 ? "Env_W01_Crate" : "Env_W01_Barrel", g, W3(cp), Quaternion.Euler(0, R(0, 360), 0));
            if (i % 2 == 0) Place("Env_W01_Barrel", g, W3(cp + side * 0.9f), Quaternion.Euler(0, R(0, 360), 0));
        }
        var fire = Place("Env_W01_Campfire", g, W3(c), Quaternion.Euler(0, R(0, 360), 0));
        if (fire != null)
        {
            var lgo = new GameObject("Fire_Light"); lgo.transform.SetParent(fire.transform, false); lgo.transform.localPosition = new Vector3(0, 0.8f, 0);
            var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.range = 9f; l.intensity = 4f; l.color = new Color(1f, 0.58f, 0.28f); l.shadows = LightShadows.None;
            lgo.AddComponent<Env_Light_Flicker>().target = l;
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere); glow.name = "Fire_Glow";
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(fire.transform, false); glow.transform.localPosition = new Vector3(0, 0.3f, 0); glow.transform.localScale = new Vector3(0.5f, 0.4f, 0.5f);
            var gm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Raid And Craft/Visual/Environment/Look/M_Env_Torch_Glow.mat");
            if (gm != null) glow.GetComponent<MeshRenderer>().sharedMaterial = gm;
            glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        for (int i = 0; i < 3; i++)
        {
            float a = gateAng + (60f + i * 120f) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Place("Env_W01_Log_Bench", g, W3(c + d * 1.9f), AlongX(new Vector2(-d.y, d.x)));
        }
        Place("Env_W01_Banner", g, W3(c - outward * (r * 0.5f)), Face(outward));
    }

    // ---- miếu + bia mộ
    static void BuildShrine(Transform g)
    {
        var sp = V(Layout["shrine"]); var q = NearestOnRoutes(sp, out _);
        Place("Env_W01_Shrine", g, W3(sp, -0.05f), Face(q - sp));
        int i = 0;
        foreach (var gp in Pts(Layout["graves"]))
        {
            var qq = NearestOnRoutes(gp, out _);
            string v = new[] { "Env_W01_Grave_A", "Env_W01_Grave_B", "Env_W01_Grave_C" }[i++ % 3];
            Place(v, g, W3(gp, -0.05f), Face(qq - gp) * Quaternion.Euler(R(-4, 4), R(-20, 20), R(-5, 5)), R(0.9f, 1.15f));
        }
    }

    // ---- đảo chặn ở giữa
    static void BuildIslands(Transform g)
    {
        var s = W01_Builder_Settings.Get();
        foreach (var kv in D(Layout["islands"]))
        {
            var d = D(kv.Value); var c = V(d["center"]); float rx = F(d["rx"]), ry = F(d["ry"]); string kind = (string)d["kind"];
            var grp = Group(g, kv.Key);
            Vector2 E(float a, float k) => c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry) * k;
            if (kind == "rocks")
            {
                string[] rocks = { "Env_SM_MossyForestBoulderB", "Env_SM_MossyRockFormation", "Env_SM_BeachBoulder", "Env_SM_MossyForestBoulderB", "Env_SM_JapaneseMossyBoulder" };
                for (int i = 0; i < rocks.Length; i++)
                {
                    var p = i == 0 ? c : E(i * 1.3f + R(0, 0.5f), R(0.35f, 0.7f));
                    Place(rocks[i], grp, W3(p, -0.25f), Quaternion.Euler(0, R(0, 360), 0), i == 0 ? R(2.0f, 2.4f) : R(1.3f, 1.9f));
                }
            }
            else if (kind == "cliff")
            {
                Place("Env_W01_Cliff_C", grp, W3(c, -0.4f), Quaternion.Euler(0, R(0, 360), 0), 0.85f);
                Place("Env_W01_Cliff_B", grp, W3(E(0.8f, 0.45f), -0.4f), Quaternion.Euler(0, R(0, 360), 0), new Vector3(0.9f, 0.8f, 0.9f));
                Place("Env_W01_Cliff_End", grp, W3(E(3.6f, 0.55f), -0.3f), Quaternion.Euler(0, R(0, 360), 0), 0.9f);
            }
            else // trees
            {
                var big = s.bigTrees.Where(x => x != null).ToList();
                if (big.Count > 0)
                {
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(big[rng.Next(big.Count)], grp);
                    t.transform.SetPositionAndRotation(W3(c), Quaternion.Euler(0, R(0, 360), 0));
                }
                else Place("Env_SM_FicusTrunkA", grp, W3(c), Quaternion.Euler(0, R(0, 360), 0), 2.2f);   // tạm: gốc đa to, chờ cây lớn của bạn
                Place("Env_SM_FicusTrunkB", grp, W3(E(2.2f, 0.55f)), Quaternion.Euler(0, R(0, 360), 0), 1.6f);
                string[] palms = { "Env_SM_TropicalPalm_VarA", "Env_SM_TropicalPalm_VarB", "Env_SM_CatPalm_VarA", "Env_SM_BroadleafLadyPalm_VarA", "Env_SM_TropicalPalm_VarC" };
                for (int i = 0; i < palms.Length; i++)
                    Place(palms[i], grp, W3(E(i * 1.25f + 0.4f, R(0.45f, 0.75f))), Quaternion.Euler(0, R(0, 360), 0), R(1.1f, 1.5f));
                var bam = s.bamboo.Where(x => x != null).ToList();
                for (int i = 0; i < bam.Count && i < 3; i++)
                {
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(bam[i % bam.Count], grp);
                    t.transform.SetPositionAndRotation(W3(E(i * 2.1f + 1f, 0.7f)), Quaternion.Euler(0, R(0, 360), 0));
                }
                Place("Env_SM_MossyForestBoulderB", grp, W3(E(4.4f, 0.8f), -0.2f), Quaternion.Euler(0, R(0, 360), 0), 1.2f);
            }
        }
    }

    // ---- gỗ chết rải ngoài mép dải chơi (1.5 – 7 m)
    static void BuildDeadwood(Transform g)
    {
        var camp = D(Layout["camp"]); var cc = V(camp["center"]); float cr = F(camp["radius"]) + 3f;
        var placed = new List<Vector2>();
        string[] kinds = { "Env_W01_FallenLog_A", "Env_W01_FallenLog_A", "Env_W01_DeadTree_A", "Env_W01_DeadTree_B", "Env_W01_Branches", "Env_W01_Branches" };
        int tries = 0;
        while (placed.Count < 42 && tries++ < 6000)
        {
            var p = new Vector2(R(-MapW / 2f, MapW / 2f), R(-MapH / 2f, MapH / 2f));
            if (Walk.At(p) || Water.At(p) || (p - cc).magnitude < cr) continue;
            float d = 99f;
            for (int k = 0; k < 16 && d > 7f; k++)
            {
                float a = k * Mathf.PI / 8f;
                for (float rr = 1.5f; rr <= 7f; rr += 1.1f) if (Walk.At(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr)) { d = Mathf.Min(d, rr); break; }
            }
            if (d < 1.5f || d > 7f) continue;
            if (placed.Any(q => (q - p).sqrMagnitude < 16f)) continue;
            placed.Add(p);
            string kname = kinds[rng.Next(kinds.Length)];
            Place(kname, g, W3(p, kname.Contains("Fallen") ? -0.15f : -0.05f), Quaternion.Euler(0, R(0, 360), 0), R(0.85f, 1.25f));
        }
        Log($"Gỗ chết: {placed.Count}.");
    }

    // =====================================================================================================  4. gameplay
    static void MoveGameplay()
    {
        terrain = Object.FindFirstObjectByType<Terrain>();
        var pts = D(Layout["points"]);
        var gp = GameObject.Find(GameplayRoot);
        if (gp == null) { gp = new GameObject(GameplayRoot); Undo.RegisterCreatedObjectUndo(gp, "W01 gameplay"); }

        // Creep + Boss (Enemy_Spawn_Point)
        var spawns = Object.FindObjectsByType<Enemy_Spawn_Point>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(x => x.name).ToList();
        var boss = spawns.FirstOrDefault(x => x.name.Contains("Boss"));
        var creeps = spawns.Where(x => x != boss).ToList();
        var creepKeys = pts.Keys.Where(k => k.StartsWith("Creep_")).OrderBy(k => k).ToList();
        if (creeps.Count == 0 && creepKeys.Count > 0) Log("Không thấy Enemy_Spawn_Point nào cho Creep trong scene – bỏ qua.");
        for (int i = 0; i < creepKeys.Count && creeps.Count > 0; i++)
        {
            Enemy_Spawn_Point sp;
            if (i < creeps.Count) sp = creeps[i];
            else
            {
                var src = creeps[creeps.Count - 1].gameObject;
                var dup = (GameObject)Object.Instantiate(src, src.transform.parent);
                Undo.RegisterCreatedObjectUndo(dup, "W01 creep");
                sp = dup.GetComponent<Enemy_Spawn_Point>();
            }
            Undo.SetTransformParent(sp.transform, gp.transform, "W01 move");
            Undo.RecordObject(sp.transform, "W01 move"); Undo.RecordObject(sp.gameObject, "W01 move");
            sp.name = "W01_" + creepKeys[i];
            sp.transform.position = W3(V(pts[creepKeys[i]]));
            sp.gameObject.SetActive(true);
        }
        for (int i = creepKeys.Count; i < creeps.Count; i++) { Undo.RecordObject(creeps[i].gameObject, "W01 off"); creeps[i].gameObject.SetActive(false); Log("Tắt spawn thừa: " + creeps[i].name); }
        if (boss != null)
        {
            Undo.SetTransformParent(boss.transform, gp.transform, "W01 move"); Undo.RecordObject(boss.transform, "W01 move");
            boss.transform.position = W3(V(pts["Boss"]));
            var camp = V(D(Layout["camp"])["center"]); var bp = V(pts["Boss"]);
            boss.transform.rotation = Quaternion.LookRotation(new Vector3(bp.x - camp.x, 0, bp.y - camp.y));   // quay mặt ra khỏi trại, về phía người chơi
        }
        else Log("Không thấy spawn Boss (tên chứa 'Boss').");

        // Gate sang Base_1 ở cổng trại
        var gate = Object.FindObjectsByType<Map_Exit_Gate>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (gate != null)
        {
            Undo.SetTransformParent(gate.transform, gp.transform, "W01 move"); Undo.RecordObject(gate.transform, "W01 move");
            var c = V(D(Layout["camp"])["center"]); var gpos = V(pts["Gate_Base_1"]);
            var inside = gpos + (c - gpos).normalized * 1.5f;
            gate.transform.position = W3(inside);
            gate.transform.rotation = Quaternion.LookRotation(new Vector3(c.x - gpos.x, 0, c.y - gpos.y));
            Log("Gate đặt ở cổng trại. Kiểm tra lại đích đến của Map_Exit_Gate là Base_1.");
        }
        else Log("Không thấy Map_Exit_Gate trong scene.");

        // điểm xuất hiện mặc định
        var start = Object.FindObjectsByType<Scene_Spawn_Point>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderByDescending(x => x.IsDefault).FirstOrDefault();
        if (start != null)
        {
            Undo.RecordObject(start.transform, "W01 move");
            var sp = V(pts["Player_Start"]);
            var trail = Pts(D(D(Layout["paths"])["Start_Trail"])["points"]);
            var j1 = trail.Count > 1 ? trail[1] : sp + Vector2.one;
            start.transform.position = W3(sp, 0.05f);
            start.transform.rotation = Quaternion.LookRotation(new Vector3(j1.x - sp.x, 0, j1.y - sp.y));
            Log("Điểm xuất hiện: " + start.name + (start.IsDefault ? " (mặc định)" : ""));
        }
        else Log("Không thấy Scene_Spawn_Point.");

        // tắt các root cũ (không xoá)
        foreach (var rootGo in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (OldRoots.Contains(rootGo.name) && rootGo.activeSelf)
            { Undo.RecordObject(rootGo, "W01 off"); rootGo.SetActive(false); Log("Tắt object cũ: " + rootGo.name); }
        Log("Xong bước 4.");
    }

    // =====================================================================================================  5. navmesh + env profile + look
    static void BakeAndProfile()
    {
        var root = GameObject.Find(RootName);
        if (root == null) throw new Exception("Chưa có " + RootName + " (bước 3).");
        foreach (var s in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s.gameObject != root) { Undo.RecordObject(s, "W01 nav"); s.enabled = false; }
        var surf = root.GetComponent<NavMeshSurface>();
        if (surf == null) surf = Undo.AddComponent<NavMeshSurface>(root);
        surf.collectObjects = CollectObjects.Children;
        surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surf.layerMask = 1 << NavLayer;
        surf.BuildNavMesh();
        if (surf.navMeshData != null)
        {
            string np = DataDir + "/W01_NavMesh.asset";
            AssetDatabase.DeleteAsset(np);
            AssetDatabase.CreateAsset(surf.navMeshData, np);
            EditorUtility.SetDirty(surf);
            Log("NavMesh đã bake: " + np);
        }

        var prof = AssetDatabase.LoadAssetAtPath<Env_Build_Profile>("Assets/Scenes/W_0/W_0_1/Env_Profile_W_0-1.asset");
        if (prof != null)
        {
            Undo.RecordObject(prof, "W01 profile");
            prof.pathObject = RootName + "/Walkable";
            prof.area = new Rect(-TerrainW / 2f + 2f, -TerrainH / 2f + 2f, TerrainW - 4f, TerrainH - 4f);
            prof.groundY = 0f;
            prof.exclusions.Clear();
            prof.avoidPaths = new List<string> { RootName + "/Cliffs", RootName + "/Props", RootName + "/Islands", RootName + "/Camp", RootName + "/Deadwood", GameplayRoot };
            prof.avoidRadius = 1.6f;
            foreach (var l in prof.layers) l.snapToGround = true;
            EditorUtility.SetDirty(prof);
            Log("Env_Profile_W_0-1: lối đi = " + prof.pathObject + ", rải bám mặt terrain. Mở Env Manager → Dựng scene → Build để rải cây.");
        }
        else Log("Không thấy Env_Profile_W_0-1.asset.");

        var look = AssetDatabase.LoadAssetAtPath<Env_Look_Profile>("Assets/Raid And Craft/Visual/Environment/Look/Look_Tropical_Day.asset");
        if (look != null) { Env_Look_Builder.ApplyToScene(look); Log("Look: Tropical_Day."); }
        AssetDatabase.SaveAssets();
        Log("Xong bước 5.");
    }
}
