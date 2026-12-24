using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Wet = W01_Wet_Ground_Builder;

/// <summary>
/// Dựng trại Base_1-1 theo phong cách W_0-1: trại sau hàng rào trong rừng đêm mưa, lửa trại ở giữa.
/// Chạy lại được: xoá root "Base_Camp" cũ rồi dựng mới. Đồ bạn đặt ngoài root này được giữ nguyên.
/// </summary>
public static class Base_1_1_Camp_Builder
{
    const string ScenePath = "Assets/Scenes/Base_Scene/Base_1-1.unity";
    const string DataDir = "Assets/Scenes/Base_Scene/Base_1-1_Data";
    const string W01Data = "Assets/Scenes/W_0/W_0_1/W01v61_Data";
    const string RootName = "Base_Camp";
    const int NavLayer = 2;                       // Ignore Raycast, giống W_0-1
    const float Width = 90f, Depth = 90f, Height = 16f, BaseY = -12f, OriginX = -54.5f, OriginZ = -41f;

    static Transform root;
    static Terrain terrain;
    static readonly List<Func<Vector2, bool>> blocked = new List<Func<Vector2, bool>>();
    static System.Random rnd;

    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    static float Ground(Vector2 p) => terrain.SampleHeight(new Vector3(p.x, 0, p.y)) + BaseY;
    static Vector3 At(Vector2 p, float y = 0f) => new Vector3(p.x, Ground(p) + y, p.y);

    // đường mòn: từ W_0-1 (tây, bằng phẳng) qua sân lửa, ra cổng đông rồi xuống dốc sang W_1-1; rẽ nhánh tới từng NPC
    static readonly Vector2[][] Paths =
    {
        new[] { new Vector2(-54, 1), new Vector2(-42, -1), new Vector2(-31, 0.8f), new Vector2(-22, 0), new Vector2(-17, -0.5f), new Vector2(-13.5f, -3.5f), new Vector2(-9, -3.8f), new Vector2(-5, -2), new Vector2(-1, 0), new Vector2(3, 0), new Vector2(7, 0), new Vector2(14, -1.7f), new Vector2(21, 0.5f), new Vector2(27, 3), new Vector2(35, 4) },
        new[] { new Vector2(-17, -0.5f), new Vector2(-14, 3), new Vector2(-10.9f, 4.5f) },
        new[] { new Vector2(-1, 0), new Vector2(-3, 1.5f), new Vector2(-4.6f, 2.3f) },
        new[] { new Vector2(-13.5f, -3.5f), new Vector2(-12.6f, -5.8f) },
        new[] { new Vector2(-1, 0), new Vector2(0.8f, 4), new Vector2(0, 8), new Vector2(-2.5f, 11.5f) },
    };

    [MenuItem("RAC/Environment/Dựng trại Base_1-1")]
    static void Build()
    {
        if (EditorApplication.isPlaying) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        rnd = new System.Random(11);
        blocked.Clear();
        if (!AssetDatabase.IsValidFolder(DataDir)) AssetDatabase.CreateFolder("Assets/Scenes/Base_Scene", "Base_1-1_Data");

        var old = GameObject.Find(RootName);
        var gate = Object.FindFirstObjectByType<Map_Gate>(FindObjectsInactive.Include);
        var sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (gate != null) gate.transform.SetParent(null, true);
        if (sun != null) { sun.transform.SetParent(null, true); sun.transform.position = Vector3.zero; }
        if (old != null) Object.DestroyImmediate(old);
        var layout = GameObject.Find("Layout");              // mặt phẳng thử nghiệm cũ
        if (layout != null) Object.DestroyImmediate(layout);

        root = new GameObject(RootName).transform;
        var puddles = BuildTerrain();
        BuildStructures();
        BuildNpcs();
        BuildNature();
        BuildFire();
        BuildFx();
        Wet.BuildPuddleMesh(root, terrain, puddles, DataDir + "/Base_Puddles.asset");
        PlaceGameplay(gate);
        Lighting(sun);
        BakeNavMesh();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Base_1-1] Xong: {puddles.Count} vũng nước.");
    }

    // ------------------------------------------------------------------ hình dạng đồi
    const float Cliff = -9f;                                      // nền rừng dưới đồi (đỉnh đồi = 0)

    /// <summary>Đường hàng rào (đa giác không đều), đi ngược chiều kim đồng hồ từ góc tây nam. Hai cạnh để trống: cổng đông và cổng tây.</summary>
    static readonly Vector2[] Outline =
    {
        new Vector2(-22, -9), new Vector2(-19.5f, -13.5f), new Vector2(-14, -15), new Vector2(-8, -12.5f), new Vector2(-2, -13.5f), new Vector2(1.8f, -10),
        new Vector2(3.3f, -6), new Vector2(3, -3), new Vector2(3, 3), new Vector2(4, 8), new Vector2(2.5f, 15), new Vector2(-3, 17.2f),
        new Vector2(-10, 18), new Vector2(-17, 15.8f), new Vector2(-20.8f, 13.5f), new Vector2(-22.6f, 6), new Vector2(-22, 3), new Vector2(-22, -3), new Vector2(-21.6f, -6),
    };
    static readonly int[] GateEdges = { 7, 16 };                  // cạnh Outline[i] -> [i+1] để trống làm cổng
    static readonly Vector2 EastGate = new Vector2(3f, 0f);       // ra W_1-1, xuống dốc
    static readonly Vector2 WestGate = new Vector2(-22f, 0f);     // vào từ W_0-1, ngang mặt đất
    static readonly Vector2 Fire = new Vector2(-10f, 0f);

    /// <summary>Dốc xuống từ cổng đông.</summary>
    static readonly Vector2[] Ramp = { new Vector2(3, 0), new Vector2(7, 0), new Vector2(14, -1.7f), new Vector2(21, 0.5f), new Vector2(27, 3), new Vector2(36, 4) };

    /// <summary>Khoảng cách tới tim dải đất bằng nối từ cổng tây ra mép bản đồ.</summary>
    static float BridgeDist(Vector2 p) => p.x < -20f ? Mathf.Abs(p.y) : 999f;

    static float SegDist(Vector2 p, Vector2 a, Vector2 b) => Vector2.Distance(p, a + (b - a) * Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude));

    /// <summary>Âm = trong rào, dương = ngoài rào (mét tới đường rào).</summary>
    static float Outside(Vector2 p)
    {
        float d = float.MaxValue; bool inside = false;
        for (int i = 0, j = Outline.Length - 1; i < Outline.Length; j = i++)
        {
            Vector2 a = Outline[i], b = Outline[j];
            d = Mathf.Min(d, SegDist(p, a, b));
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside ? -d : d;
    }

    /// <summary>Khoảng cách tới tim dốc và quãng đường đã đi từ cổng.</summary>
    static float RampDist(Vector2 p, out float along)
    {
        float best = float.MaxValue, run = 0f; along = 0f;
        for (int i = 0; i < Ramp.Length - 1; i++)
        {
            Vector2 a = Ramp[i], ab = Ramp[i + 1] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude), d = Vector2.Distance(p, a + ab * t);
            if (d < best) { best = d; along = run + ab.magnitude * t; }
            run += ab.magnitude;
        }
        return best;
    }

    static float Height01(Vector2 w)
    {
        float n1 = Mathf.PerlinNoise(w.x * 0.11f + 40f, w.y * 0.11f + 40f), n2 = Mathf.PerlinNoise(w.x * 0.45f + 13f, w.y * 0.45f + 13f);
        float o = Outside(w);
        float edge = o + (n2 - 0.5f) * 2.2f;                                   // mép vực lởm chởm
        float top = (n1 - 0.5f) * 0.14f;
        float low = Cliff + (n1 - 0.5f) * 2.4f + (n2 - 0.5f) * 0.6f;
        float m = Mathf.Lerp(top, low, Smooth(3f, 6.5f, edge));
        m += (n2 - 0.5f) * 1.6f * Mathf.Clamp01(1f - Mathf.Abs(edge - 4.8f) / 1.8f);   // gờ đá trên vách
        float d = RampDist(w, out float along);
        if (w.x > 3f && d < 5.5f)
        {
            float ramp = Mathf.Lerp(0f, Cliff, Mathf.Clamp01((along - 2.5f) / 24f));
            m = Mathf.Lerp(ramp, m, Smooth(2.8f, 5.5f, d));
        }
        m = Mathf.Lerp(top, m, Smooth(4f, 7f, BridgeDist(w) + (n2 - 0.5f) * 2f));   // dải đất bằng phía tây
        return m;
    }

    // ------------------------------------------------------------------ đất
    static List<Wet.Puddle> BuildTerrain()
    {
        const int hr = 513, ar = 512;
        var data = new TerrainData { heightmapResolution = hr };
        data.size = new Vector3(Width, Height, Depth);
        var origin = new Vector3(OriginX, BaseY, OriginZ);
        var h = new float[hr, hr];
        var a = new float[ar, ar, 6];                    // Forest, Trail, Mud, Gravel, Leaves, Rock

        var fields = Paths.Select((p, i) => (main: i == 0,
            hf: new Wet.TrailField(Spline(p), origin, data.size, hr, 3.2f, true),
            af: new Wet.TrailField(Spline(p), origin, data.size, ar, 3.2f, false))).ToList();

        for (int y = 0; y < hr; y++)
            for (int x = 0; x < hr; x++)
            {
                var w = new Vector2(origin.x + x * Width / (hr - 1), origin.z + y * Depth / (hr - 1));
                float m = Height01(w), road = 0f, rut = 0f, berm = 0f;
                foreach (var f in fields)
                {
                    float d = f.hf.dist[y, x];
                    if (d > 3f) continue;
                    road = Mathf.Max(road, 1f - Smooth(0.9f, 1.9f, d));
                    if (f.main) Wet.Rut(f.hf.s[y, x], f.hf.side[y, x], w, out rut, out berm);
                }
                m += (Mathf.PerlinNoise(w.x * 1.6f + 3f, w.y * 1.6f + 3f) - 0.5f) * 0.06f * road - rut * 0.08f + berm * 0.022f;
                h[y, x] = (m - BaseY) / Height;
            }

        for (int y = 0; y < ar; y++)
            for (int x = 0; x < ar; x++)
            {
                var w = new Vector2(origin.x + (x + 0.5f) * Width / ar, origin.z + (y + 0.5f) * Depth / ar);
                float road = 0f, rut = 0f;
                foreach (var f in fields)
                {
                    float d = f.af.dist[y, x];
                    if (d > 3.2f) continue;
                    road = Mathf.Max(road, 1f - Smooth(1.1f, 2.3f, d + (Mathf.PerlinNoise(w.x * 0.9f, w.y * 0.9f) - 0.5f) * 1.6f));
                    if (f.main) Wet.Rut(f.af.s[y, x], f.af.side[y, x], w, out rut, out _);
                }
                // vách đá theo độ dốc
                const float e = 0.4f;
                float slope = new Vector2(Height01(w + new Vector2(e, 0)) - Height01(w - new Vector2(e, 0)), Height01(w + new Vector2(0, e)) - Height01(w - new Vector2(0, e))).magnitude / (2f * e);
                float rock = Smooth(0.7f, 1.2f, slope) * (1f - road);
                // giống đường mòn W_0-1: nền đất mòn rõ, bùn loang lổ, hai rãnh bùn đứt đoạn
                float yard = 1f - Smooth(2.5f, 8f, Vector2.Distance(w, Fire) + (Mathf.PerlinNoise(w.x * 0.3f, w.y * 0.3f) - 0.5f) * 5f);
                float trail = Mathf.Clamp01(Mathf.Max(road, yard * 0.8f));
                float slush = Smooth(0.5f, 0.72f, Mathf.PerlinNoise(w.x * 0.55f + 11f, w.y * 0.55f + 11f) * 0.7f + Mathf.PerlinNoise(w.x * 1.9f, w.y * 1.9f) * 0.3f);
                float mud = Mathf.Clamp01(Mathf.Max(rut, trail * slush * 0.75f)) * (1f - rock);
                float leaves = Smooth(0.52f, 0.72f, Mathf.PerlinNoise(w.x * 0.2f + 90f, w.y * 0.2f + 90f));
                float rest = (1f - rock) * (1f - mud);
                a[y, x, 5] = rock;
                a[y, x, 2] = mud;
                a[y, x, 1] = rest * trail;
                a[y, x, 4] = rest * (1f - trail) * leaves;
                a[y, x, 0] = rest * (1f - trail) * (1f - leaves);
            }

        // vũng nước dọc đường trên đỉnh đồi (dốc thì nước không đọng)
        var puddles = new List<Wet.Puddle>();
        foreach (var path in Paths.Select(Spline))
        {
            float run = 0f, next = 1.5f;
            for (int i = 1; i < path.Count; i++)
            {
                var d = path[i] - path[i - 1];
                run += d.magnitude;
                if (run < next) continue;
                next = run + R(2.2f, 5f);
                var c = path[i] + new Vector2(-d.y, d.x).normalized * R(-1.1f, 1.1f);
                float radius = R(0.35f, 0.75f);
                if (Outside(c) > -0.5f || Vector2.Distance(c, Fire) < 3.6f || NpcSpots.Any(n => Vector2.Distance(n, c) < 1.6f)) continue;
                if (puddles.Any(o => Vector2.Distance(o.c, c) < o.rx + radius * 1.5f + 0.4f)) continue;
                float ground = h[Mathf.RoundToInt((c.y - origin.z) / Depth * (hr - 1)), Mathf.RoundToInt((c.x - origin.x) / Width * (hr - 1))] * Height + BaseY;
                puddles.Add(new Wet.Puddle { c = c, rx = radius * R(1f, 1.5f), rz = radius * R(0.6f, 0.9f), angle = Mathf.Atan2(d.y, d.x) + R(-0.4f, 0.4f), depth = R(0.035f, 0.05f), seed = R(0f, 100f), level = ground - BaseY - 0.015f });
            }
        }
        foreach (var p in puddles) Wet.Carve(h, a, p, origin, data.size, hr, ar);

        AssetDatabase.DeleteAsset(DataDir + "/Base_TerrainData.asset");
        AssetDatabase.CreateAsset(data, DataDir + "/Base_TerrainData.asset");
        data.SetHeights(0, 0, h);
        data.terrainLayers = new[] { "NatForest", "NatTrail", "NatMud", "NatGravel", "NatLeaves", "NatRock" }
            .Select(n => Load<TerrainLayer>($"{W01Data}/TL_{n}_Wet.terrainlayer")).ToArray();
        data.alphamapResolution = ar;
        data.SetAlphamaps(0, 0, a);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Base_Terrain";
        go.transform.SetParent(root, false);
        go.transform.position = origin;
        terrain = go.GetComponent<Terrain>();
        var rp = GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultTerrainMaterial != null) terrain.materialTemplate = rp.defaultTerrainMaterial;
        terrain.drawInstanced = true; terrain.heightmapPixelError = 3; terrain.basemapDistance = 90f;
        return puddles;
    }

    static List<Vector2> Spline(Vector2[] p)
    {
        var path = new List<Vector2>();
        for (int i = 0; i < p.Length - 1; i++)
        {
            Vector2 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
            for (int k = 0; k < 30; k++)
            {
                float t = k / 30f, t2 = t * t, t3 = t2 * t;
                path.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }
        path.Add(p[p.Length - 1]);
        return path;
    }

    // ------------------------------------------------------------------ công trình
    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new Exception("Thiếu " + path);
        return asset;
    }

    static GameObject Prefab(string name) => Load<GameObject>(AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
        .First(p => System.IO.Path.GetFileNameWithoutExtension(p) == name));

    static Transform Group(string name)
    {
        var g = root.Find(name);
        if (g == null) { g = new GameObject(name).transform; g.SetParent(root, false); }
        return g;
    }

    static GameObject Put(string group, string name, Vector2 p, float yaw, float scale = 1f, float yOff = -0.03f)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(name), Group(group));
        go.transform.SetPositionAndRotation(At(p, yOff), Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void BlockCircle(Vector2 c, float r) => blocked.Add(p => Vector2.Distance(p, c) < r);
    static void BlockBox(Vector2 c, float yaw, float halfX, float halfZ)
    {
        var inv = Quaternion.Euler(0, -yaw, 0);
        blocked.Add(p => { var l = inv * new Vector3(p.x - c.x, 0, p.y - c.y); return Mathf.Abs(l.x) < halfX && Mathf.Abs(l.z) < halfZ; });
    }

    static void BuildStructures()
    {
        BuildFence();

        // cổng tây (từ W_0-1) và cổng đông (sang W_1-1)
        foreach (var gate in new[] { WestGate, EastGate }) Put("Gates", "Env_W01_Camp_Gate", gate, 90f, 1.15f, -0.1f);
        foreach (float z in new[] { -3.3f, 3.3f }) { Torch(new Vector2(-21f, z)); Torch(new Vector2(2f, z)); }
        foreach (var p in new[] { new Vector2(10, 2), new Vector2(17, -3.6f), new Vector2(24, 4.4f) }) Torch(p);   // đuốc dẫn xuống dốc
        foreach (var p in new[] { new Vector2(-28, 2.8f), new Vector2(-37, -3.2f) }) Torch(p);                     // đuốc trên đường vào
        foreach (float z in new[] { -4.6f, 4.6f }) { Put("Props", "Env_W01_Banner", new Vector2(-20.6f, z), 90f); Put("Props", "Env_W01_Banner", new Vector2(1f, z), 90f); }

        // theo bố cục bạn đã sắp
        Put("Props", "Env_W01_Watchtower", new Vector2(-18.2f, 7.1f), 45f); BlockCircle(new Vector2(-18.2f, 7.1f), 2.4f);
        void Tent(string name, float x, float z, float yaw) { var p = new Vector2(x, z); Put("Tents", name, p, yaw); BlockBox(p, yaw, 2.8f, 1.6f); }
        Tent("Env_W01_Tent_A", -10.8f, 7.6f, 0f);       // hậu cần
        Tent("Env_W01_Tent_B", -2.5f, 4.4f, 60f);       // thợ rèn
        Tent("Env_W01_Tent_A", -11.3f, -8f, 348f);      // trinh sát
        Tent("Env_W01_Tent_B", -18.7f, -7f, 35f);
        Tent("Env_W01_Tent_B", -14.5f, 9.5f, 320f);

        void Small(string name, float x, float z, float yaw = 0f) { Put("Props", name, new Vector2(x, z), yaw); BlockCircle(new Vector2(x, z), 0.55f); }
        Small("Env_W01_Crate", -14.9f, 6f, 12f); Small("Env_W01_Crate", -15.6f, 5.1f, 40f); Small("Env_W01_Crate", -14.5f, 7f, 70f);
        Small("Env_W01_Barrel", -7.6f, 6.2f); Small("Env_W01_Barrel", -6.8f, 6.6f); Small("Env_W01_Crate", -5.6f, 6f, 25f);
        Small("Env_W01_Crate", -8.1f, -6.7f, 5f); Small("Env_W01_Barrel", -17.4f, -9.1f);

        foreach (var (x, z, yaw) in new[] { (-12.5f, 1.3f, 300f), (-10.4f, -2.8f, 185f), (-7.9f, 1.5f, 55f) })
        {
            Put("Props", "Env_W01_Log_Bench", new Vector2(x, z), yaw); BlockBox(new Vector2(x, z), yaw, 1f, 0.3f);
        }
        foreach (var (x, z, yaw, g) in new[] { (-7.6f, 15.3f, 214f, "A"), (-6.1f, 16.2f, 225f, "B"), (-1.1f, 10.3f, 241f, "C"), (-0.5f, 12f, 227f, "A") })
        {
            Put("Graves", "Env_W01_Grave_" + g, new Vector2(x, z), yaw); BlockCircle(new Vector2(x, z), 0.5f);
        }
        Torch(new Vector2(-5.7f, 5.1f)); Torch(new Vector2(-8.7f, 5.8f)); Torch(new Vector2(-15.1f, -6.8f));
    }

    /// <summary>Cọc rào đi theo đường không đều: lệch trong ngoài, nghiêng, cao thấp khác nhau, thỉnh thoảng chêm thêm tấm.</summary>
    static void BuildFence()
    {
        for (int i = 0; i < Outline.Length; i++)
        {
            if (GateEdges.Contains(i)) continue;
            Vector2 a = Outline[i], b = Outline[(i + 1) % Outline.Length], dir = (b - a).normalized, n = new Vector2(dir.y, -dir.x);
            float len = Vector2.Distance(a, b), yaw = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;
            for (float s = 1.1f; s < len + 0.2f;)
            {
                float scale = R(0.78f, 1.12f);
                var p = a + dir * Mathf.Min(s, len - 0.6f) + n * R(-0.45f, 0.45f);
                var go = Put("Palisade", "Env_W01_Palisade", p, yaw + R(-11f, 11f), scale, R(-0.55f, -0.05f));
                go.transform.rotation *= Quaternion.Euler(R(-7f, 7f), 0f, R(-4f, 4f));
                if (rnd.NextDouble() < 0.18)                                             // tấm chống thêm phía ngoài
                    Put("Palisade", "Env_W01_Palisade", p + n * R(0.45f, 0.8f) + dir * R(-0.8f, 0.8f), yaw + R(-30f, 30f), R(0.55f, 0.75f), -0.3f);
                s += 2.7f * scale * R(0.82f, 1f);
            }
        }
    }

    static void Torch(Vector2 p)
    {
        var t = Put("Torches", "Env_Torch", p, 0f);
        BlockCircle(p, 0.3f);
        var l = t.GetComponentInChildren<Light>();
        if (l != null) { l.intensity = 6f; l.range = 7f; l.color = new Color(1f, 0.55f, 0.22f); l.shadows = LightShadows.None; }
    }

    // ------------------------------------------------------------------ NPC
    static readonly Vector2[] NpcSpots = { new Vector2(-10.9f, 5.7f), new Vector2(-4.4f, 2.8f), new Vector2(-12.7f, -5.1f) };

    static void BuildNpcs()
    {
        var shop = Npc("NPC_Quartermaster", "Hậu cần Mộc", "Cần gì cứ lấy, trả đủ tiền là được.", NpcSpots[0], 180f);
        var shopData = shop.AddComponent<Npc_Shop>();
        var so = new SerializedObject(shopData);
        var list = so.FindProperty("entries");
        const string items = "Assets/Raid And Craft/in-game Activities/Item/";
        var stock = new (string path, int count, int price)[]
        {
            ("Useable/Consume/Recover Potion", 10, 20), ("Useable/Consume/Buff_Movement_Speed_Potion", 5, 40),
            ("Equipment/Weapon/Equip_Weapon_Sword_1H", 1, 150), ("Equipment/Weapon/Equip_Weapon_Axe_1H", 1, 150),
            ("Equipment/Weapon/Equip_Weapon_Wand_1H", 1, 150), ("Equipment/Weapon/Equip_Weapon_Dagger_1H", 1, 120),
        };
        foreach (var (path, count, price) in stock)
        {
            var item = AssetDatabase.LoadAssetAtPath<Item_Data>(items + path + ".asset");
            if (item == null) { Debug.LogWarning("[Base_1-1] Không thấy item " + path); continue; }
            list.arraySize++;
            var e = list.GetArrayElementAtIndex(list.arraySize - 1);
            e.FindPropertyRelative("item").objectReferenceValue = item;
            e.FindPropertyRelative("count").intValue = count;
            e.FindPropertyRelative("price").intValue = price;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        shop.AddComponent<Npc_Stash>();

        var smith = Npc("NPC_Smith", "Thợ rèn Bá", "Đưa vật liệu đây, ta rèn cho.", NpcSpots[1], 225f);
        var craft = new SerializedObject(smith.AddComponent<Npc_Craft>());
        craft.FindProperty("recipes").objectReferenceValue = Load<Object>(items + "Item_Database/Recipe_Database.asset");
        craft.FindProperty("affixDatabase").objectReferenceValue = Load<Object>(items + "Item_Database/Affix_Database.asset");
        craft.ApplyModifiedPropertiesWithoutUndo();

        var scout = Npc("NPC_Scout", "Trinh sát Lan", "Về được tới đây là may rồi.", NpcSpots[2], 10f);
        var talk = new SerializedObject(scout.AddComponent<Npc_Talk>());
        var lines = talk.FindProperty("lines");
        var text = new[]
        {
            "Con đường qua suối giờ không còn an toàn. Đoàn xe trước ngươi không ai về đủ.",
            "Đêm mưa, ma trơi dẫn lối. Đừng tin ánh sáng nào đứng một mình.",
            "Cần đi tiếp thì ra cổng phía đông, mở bản đồ mà chọn đường.",
        };
        lines.arraySize = text.Length;
        for (int i = 0; i < text.Length; i++) lines.GetArrayElementAtIndex(i).stringValue = text[i];
        talk.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject Npc(string name, string label, string greeting, Vector2 p, float yaw)
    {
        var go = new GameObject(name);
        go.transform.SetParent(Group("NPCs"), false);
        go.transform.SetPositionAndRotation(At(p), Quaternion.Euler(0, yaw, 0));
        var so = new SerializedObject(go.AddComponent<Npc_Manager>());
        so.FindProperty("npcName").stringValue = label;
        so.FindProperty("greeting").stringValue = greeting;
        so.FindProperty("labelSize").floatValue = 3.5f;
        so.ApplyModifiedPropertiesWithoutUndo();
        AddBody(go.transform);
        BlockCircle(p, 0.5f);
        return go;
    }

    /// <summary>Hình tạm: mượn model + Animator (đứng yên) của Player, không mang theo script nào.</summary>
    static void AddBody(Transform npc)
    {
        var spawner = Object.FindFirstObjectByType<Player_Spawner>();
        var player = spawner == null ? null : new SerializedObject(spawner).FindProperty("playerPrefab").objectReferenceValue as GameObject;
        var source = player == null ? null : player.GetComponentsInChildren<Animator>(true).FirstOrDefault(x => x.avatar != null);
        if (source == null) return;                                        // Npc_Manager tự tạo khối tạm
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(source.avatar));
        if (model == null) return;
        var body = (GameObject)PrefabUtility.InstantiatePrefab(model, npc);
        body.name = "Body";
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = source.transform.lossyScale;
        var anim = body.GetComponent<Animator>();
        if (anim == null) anim = body.AddComponent<Animator>();
        anim.avatar = source.avatar;
        anim.runtimeAnimatorController = source.runtimeAnimatorController;
        anim.applyRootMotion = false;
        foreach (var w in body.GetComponentsInChildren<MeshRenderer>(true)) w.enabled = false;      // dân trại không cầm vũ khí
        var materials = source.GetComponentsInChildren<SkinnedMeshRenderer>(true).GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().sharedMaterials);
        foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (materials.TryGetValue(r.name, out var m)) r.sharedMaterials = m;
    }

    // ------------------------------------------------------------------ vách đá và rừng dưới đồi
    /// <summary>Đá ốp vách quay mặt theo hướng n, đỉnh thấp hơn mặt đồi một chút.</summary>
    static void CliffRock(Vector2 p, Vector2 n)
    {
        string name = rnd.Next(3) == 0 ? "Env_NatNamaqualandCliff01" : "Env_NatRockFace0" + (1 + rnd.Next(2));
        var rock = Put("Cliffs", name, p, Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg + R(-25f, 25f), 1f, 0f);
        var rs = rock.GetComponentsInChildren<Renderer>();
        var bounds = rs[0].bounds; foreach (var r in rs) bounds.Encapsulate(r.bounds);
        // co giãn theo bề cao thật của model để đỉnh đá thấp hơn mặt đồi một chút
        float scale = Mathf.Clamp(R(8.2f, 9.2f) / bounds.size.y, 0.6f, 2.2f);
        rock.transform.localScale = Vector3.one * scale;
        bounds = rs[0].bounds; foreach (var r in rs) bounds.Encapsulate(r.bounds);
        rock.transform.position += Vector3.up * (R(-1.6f, -0.5f) - bounds.max.y);
    }

    static void BuildNature()
    {
        // đá ốp quanh vách, chừa lối dốc
        for (int i = 0; i < Outline.Length; i++)
        {
            Vector2 a = Outline[i], b = Outline[(i + 1) % Outline.Length], dir = (b - a).normalized, n = new Vector2(dir.y, -dir.x);
            float len = Vector2.Distance(a, b);
            for (float s = R(0f, 2f); s < len; s += R(3.4f, 4.6f))
            {
                var p = a + dir * s + n * R(5.2f, 6.2f);
                if ((p.x > 3f && RampDist(p, out _) < 8f) || BridgeDist(p) < 8f) continue;
                CliffRock(p, n);
            }
        }
        // hai bên dốc
        foreach (var (x, z) in new[] { (10f, -6.5f), (12f, 6f), (18f, -8f), (20f, 7.5f), (26f, -4f), (29f, 10f) })
            Put("Cliffs", "Env_NatRockFace0" + (1 + rnd.Next(2)), new Vector2(x, z), R(0f, 360f), R(0.8f, 1.15f), -1.2f);
        // vách hai bên đường vào phía tây
        for (float x = -29f; x > -53f; x -= 4.2f)
            foreach (float side in new[] { -1f, 1f })
                CliffRock(new Vector2(x + R(-1f, 1f), side * R(7.6f, 8.6f)), new Vector2(0f, side));

        // rừng dưới chân đồi
        var trees = new List<Vector2>();
        for (int i = 0; i < 2600 && trees.Count < 150; i++)
        {
            var p = new Vector2(R(OriginX + 2f, OriginX + Width - 2f), R(OriginZ + 2f, OriginZ + Depth - 2f));
            if (Outside(p) < 8.5f || (p.x > 3f && RampDist(p, out _) < 8f) || BridgeDist(p) < 9f || trees.Any(o => Vector2.Distance(o, p) < 3.6f)) continue;
            trees.Add(p);
            bool cameraSide = p.y < -12f || p.x < -22f;                  // phía camera: thấp hơn để không che mặt đồi
            Put("Trees", "Env_NatBigTree_Var" + "ABC"[rnd.Next(3)], p, R(0f, 360f), cameraSide ? R(0.55f, 0.75f) : R(0.95f, 1.35f), -0.3f);
        }
        // dương xỉ: chân rào, mép vực, nền rừng
        int ferns = 0;
        for (int i = 0; i < 4000 && ferns < 420; i++)
        {
            var p = new Vector2(R(-52f, 30f), R(-32f, 32f));
            float o = Outside(p);
            if ((o < -2.2f) || (o > -0.7f && o < 0.9f) || (o > 3.2f && o < 6.8f) || o > 20f) continue;
            if (blocked.Any(bl => bl(p)) || Paths.Any(path => path.Zip(path.Skip(1), (u, v) => SegDist(p, u, v)).Min() < 2.2f)) continue;
            var fern = Put("Ferns", "Env_NatFern02_Var" + "ABCD"[rnd.Next(4)], p, R(0f, 360f), R(0.8f, 1.7f));
            foreach (var mr in fern.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
            ferns++;
        }
        foreach (var p in new[] { new Vector2(4.6f, -6f), new Vector2(-24f, 9f), new Vector2(-5f, -15.5f), new Vector2(4.8f, 12f), new Vector2(-23.5f, -6f) })
            Put("Rocks", "Env_NatBoulder01", p, R(0f, 360f), R(0.9f, 1.6f), -0.2f);
    }

    // ------------------------------------------------------------------ lửa trại, mưa, ma trơi
    static ParticleSystem Particles(string name, Vector3 pos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(Group("FX"), false);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        var main = ps.main; main.loop = true; main.playOnAwake = true; main.prewarm = true;
        return ps;
    }

    static void Fade(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    static Material FireMaterial()
    {
        string path = DataDir + "/M_Base_Fire.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Load<Material>(W01Data + "/M_W01v61_Wisp.mat"));
        m.SetColor("_BaseColor", new Color(3.2f, 1.15f, 0.25f, 0.55f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void BuildFire()
    {
        Put("Campfire", "Env_W01_Campfire", Fire, 20f);
        BlockCircle(Fire, 1.2f);
        var mat = FireMaterial();

        var flame = Particles("Flame", At(Fire, 0.3f), mat);
        {
            var main = flame.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.75f); main.maxParticles = 60; main.gravityModifier = -0.12f;
            var em = flame.emission; em.rateOverTime = 34f;
            var sh = flame.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.28f;
            var size = flame.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            Fade(flame);
        }
        var sparks = Particles("Sparks", At(Fire, 0.5f), mat);
        {
            var main = sparks.main; main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2.2f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); main.maxParticles = 40; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = sparks.emission; em.rateOverTime = 8f;
            var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var no = sparks.noise; no.enabled = true; no.strength = 0.5f; no.frequency = 0.8f;
            Fade(sparks);
        }

        var lightGo = new GameObject("Fire_Light");
        lightGo.transform.SetParent(Group("FX"), false);
        lightGo.transform.position = At(Fire, 1.3f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.2f); l.range = 16f; l.intensity = 22f; l.shadows = LightShadows.Soft;
        var fl = lightGo.AddComponent<Env_Light_Flicker>(); fl.target = l; fl.amount = 0.18f; fl.speed = 2.4f;
    }

    static void BuildFx()
    {
        var wisp = Load<Material>(W01Data + "/M_W01v61_Wisp.mat");
        foreach (var p in new[] { new Vector2(-2.5f, 13f), new Vector2(13f, -10f), new Vector2(-32f, 12f) })
        {
            var ps = Particles("Wisp", At(p, 1.4f), wisp);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f); main.startSpeed = 0.12f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.55f); main.maxParticles = 24; main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 9f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.08f;
            Fade(ps);
            var l = ps.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.35f, 0.7f, 1f); l.range = 7f; l.intensity = 4f; l.shadows = LightShadows.None;
            ps.gameObject.AddComponent<Env_Wisp_Drift>();
        }
        var fly = Load<Material>(W01Data + "/M_W01v61_Firefly.mat");
        foreach (var p in new[] { new Vector2(-28f, -20f), new Vector2(12f, 4f), new Vector2(-22f, 26f) })
        {
            var ps = Particles("Fireflies", At(p, 1.1f), fly);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f); main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f); main.maxParticles = 30; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(9f, 1.8f, 9f);
            var no = ps.noise; no.enabled = true; no.strength = 0.5f; no.frequency = 0.35f;
            Fade(ps);
        }

        // mưa nhẹ hơn W_0-1
        var rain = Particles("Rain", new Vector3(-10f, 10f, 0f), Load<Material>(W01Data + "/M_W01v61_Rain.mat"));
        {
            var main = rain.main; main.startLifetime = 0.85f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.maxParticles = 800; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = false;
            var em = rain.emission; em.rateOverTime = 800f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(28f, 0.5f, 24f);
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = -1.5f; vel.y = -17f; vel.z = 0f;
            var pr = rain.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.035f; pr.lengthScale = 1f;
            rain.gameObject.AddComponent<Env_Camera_Follow_FX>();
            W01_Rain_Builder.Apply(rain);
            var splash = rain.GetComponentInChildren<Env_Rain_Splash>();
            if (splash != null)
            {
                var so = new SerializedObject(splash);
                var rate = so.FindProperty("splashesPerSecond");
                if (rate != null) { rate.floatValue = 220f; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(W01Data + "/Amb_Rain_Loop_03.ogg");
            if (clip != null)
            {
                var au = rain.gameObject.AddComponent<AudioSource>();
                au.clip = clip; au.loop = true; au.playOnAwake = true; au.spatialBlend = 0f; au.volume = 0.2f;
            }
        }
    }

    // ------------------------------------------------------------------ gameplay, ánh sáng, NavMesh
    static readonly Vector2 EastGateSpot = new Vector2(1.6f, 0f), WestGateSpot = new Vector2(-19.4f, 0f);

    /// <summary>Hai cổng đều là Map_Gate, nằm ngay trong rào. Dùng lại cổng đã có nếu có.</summary>
    static void SetupGates(Map_Gate existing)
    {
        var gates = Object.FindObjectsByType<Map_Gate>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
        if (existing != null && !gates.Contains(existing)) gates.Add(existing);
        var east = gates.FirstOrDefault(g => g.name != "Gate_West");
        var west = gates.FirstOrDefault(g => g != east);
        SetupGate(east, "Gate_East", EastGateSpot);
        SetupGate(west, "Gate_West", WestGateSpot);
    }

    static void SetupGate(Map_Gate gate, string name, Vector2 p)
    {
        if (gate == null) gate = new GameObject(name).AddComponent<Map_Gate>();
        gate.name = name;
        gate.transform.SetParent(Group("Gameplay"), true);
        gate.transform.SetPositionAndRotation(At(p, 0.5f), Quaternion.Euler(0, 90, 0));
        gate.transform.localScale = Vector3.one;
        var box = gate.GetComponent<BoxCollider>();
        if (box == null) box = gate.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(3.5f, 3f, 1.5f);
        var mesh = gate.GetComponent<MeshRenderer>();
        if (mesh != null) mesh.enabled = false;                       // đã có cổng gỗ, chỉ giữ vùng bấm
        var so = new SerializedObject(gate);
        var label = so.FindProperty("displayName");
        if (label != null) label.stringValue = "Bản đồ thế giới";
        so.FindProperty("labelHeight").floatValue = 4.9f;   // trên xà cổng gỗ
        so.FindProperty("labelSize").floatValue = 3.5f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Cập nhật tại chỗ scene đang mở (không dựng lại, giữ chỉnh sửa tay): cắt vùng đi ngoài hai cổng, bake lại, đặt hai Map_Gate.</summary>
    [MenuItem("RAC/Environment/Base_1-1: khoá vùng đi trong trại + 2 Map_Gate")]
    static void LockInsideCamp()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath) return;
        root = GameObject.Find(RootName).transform;
        terrain = root.Find("Base_Terrain").GetComponent<Terrain>();

        var mesh = root.Find("Walkable").GetComponent<MeshFilter>().sharedMesh;
        var v = mesh.vertices; var t = mesh.triangles; var keep = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
            if (Mathf.Abs(c.z) < 2.6f && (c.x < -20.8f || c.x > 1.8f)) continue;     // hành lang ngoài cổng
            keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
        }
        mesh.triangles = keep.ToArray();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var col = root.Find("Walkable").GetComponent<MeshCollider>();
        col.sharedMesh = null; col.sharedMesh = mesh;

        SetupGates(null);

        var surf = root.GetComponent<NavMeshSurface>();
        surf.RemoveData();
        surf.BuildNavMesh();
        AssetDatabase.DeleteAsset(DataDir + "/Base_NavMesh.asset");
        AssetDatabase.CreateAsset(surf.navMeshData, DataDir + "/Base_NavMesh.asset");
        EditorUtility.SetDirty(surf);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void PlaceGameplay(Map_Gate gate)
    {
        SetupGates(gate);

        foreach (var sp in Object.FindObjectsByType<Scene_Spawn_Point>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var o = new SerializedObject(sp); o.FindProperty("isDefault").boolValue = false; o.ApplyModifiedPropertiesWithoutUndo();
        }
        var start = new GameObject("Player_Start").AddComponent<Scene_Spawn_Point>();
        start.transform.SetParent(Group("Gameplay"), false);
        start.transform.SetPositionAndRotation(At(new Vector2(-18f, 0f), 0.05f), Quaternion.Euler(0, 90, 0));
        var s = new SerializedObject(start); s.FindProperty("isDefault").boolValue = true; s.ApplyModifiedPropertiesWithoutUndo();

        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.SetPositionAndRotation(start.transform.position + new Vector3(-7f, 10f, -7f), Quaternion.Euler(45f, 45f, 0f));
            cam.clearFlags = CameraClearFlags.SolidColor;              // ngoài mép đồi là màn đêm, không lộ skybox xám
            cam.backgroundColor = new Color(0.14f, 0.17f, 0.23f);
            cam.fieldOfView = 35f;
            var extra = cam.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.requiresDepthOption = CameraOverrideOption.UsePipelineSettings;
        }
    }

    static void Lighting(Light sun)
    {
        if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
        sun.name = "Sun"; sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.enabled = true;
        sun.gameObject.SetActive(true);
        RenderSettings.sun = sun;
        var director = Env_Look_Builder.ApplyToScene(Env_Look_Builder.GetOrCreateNightRain());
        director.sun = sun;
        director.Apply();
        EditorUtility.SetDirty(director);
    }

    static void BakeNavMesh()
    {
        const float cell = 0.5f;
        var verts = new List<Vector3>(); var tris = new List<int>(); var index = new Dictionary<Vector2Int, int>();
        int Vert(int i, int j)
        {
            var key = new Vector2Int(i, j);
            if (index.TryGetValue(key, out int k)) return k;
            verts.Add(At(new Vector2(i * cell, j * cell), 0.04f));
            return index[key] = verts.Count - 1;
        }
        // chỉ trong rào (chừa rộng hơn ở phía camera: tây, nam), không ra ngoài hai cổng
        for (int j = Mathf.RoundToInt(-18f / cell); j < Mathf.RoundToInt(19f / cell); j++)
            for (int i = Mathf.RoundToInt(-23f / cell); i < Mathf.RoundToInt(4f / cell); i++)
            {
                var c = new Vector2((i + 0.5f) * cell, (j + 0.5f) * cell);
                bool inCamp = Outside(c) < -1.2f && Outside(c + new Vector2(-1.3f, -1.3f)) < -0.8f;
                if (!inCamp || blocked.Any(b => b(c))) continue;
                int a = Vert(i, j), b2 = Vert(i + 1, j), d = Vert(i + 1, j + 1), e = Vert(i, j + 1);
                tris.AddRange(new[] { a, e, d, a, d, b2 });
            }
        var mesh = new Mesh { name = "Base_Walkable", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.DeleteAsset(DataDir + "/Base_Walkable.asset");
        AssetDatabase.CreateAsset(mesh, DataDir + "/Base_Walkable.asset");
        var go = new GameObject("Walkable") { layer = NavLayer };
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;

        var surf = root.gameObject.AddComponent<NavMeshSurface>();
        surf.collectObjects = CollectObjects.Children;
        surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surf.layerMask = 1 << NavLayer;
        surf.BuildNavMesh();
        if (surf.navMeshData == null) throw new Exception("Bake NavMesh thất bại.");
        AssetDatabase.DeleteAsset(DataDir + "/Base_NavMesh.asset");
        AssetDatabase.CreateAsset(surf.navMeshData, DataDir + "/Base_NavMesh.asset");
        EditorUtility.SetDirty(surf);

        var path = new NavMeshPath();
        foreach (var target in NpcSpots.Append(EastGateSpot).Append(WestGateSpot))
        {
            bool ok = NavMesh.SamplePosition(At(new Vector2(-18f, 0f)), out var from, 2f, NavMesh.AllAreas)
                   && NavMesh.SamplePosition(At(target), out var to, 2f, NavMesh.AllAreas)
                   && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            Debug.Log($"[Base_1-1] Đường tới {target}: {(ok ? "thông" : "ĐỨT")}");
        }
    }
}
