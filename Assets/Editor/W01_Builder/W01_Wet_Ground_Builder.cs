using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Đất ướt mưa cho W_0-1: vết bánh xe đứt đoạn, đường mòn sình lầy, vũng nước nhỏ.
/// Luôn tính lại từ bản sao lưu terrain nên chạy nhiều lần không bị cộng dồn.
/// </summary>
public static class W01_Wet_Ground_Builder
{
    const string DataDir = "Assets/Scenes/W_0/W_0_1/W01v61_Data";
    const string ShaderDir = "Assets/Raid And Craft/Visual/Environment/Shaders";
    const string PuddleName = "W01_Puddles";

    // lớp terrain
    const int Forest = 0, Trail = 1, Mud = 2, Gravel = 3;

    internal struct Puddle { public Vector2 c; public float rx, rz, angle, level, depth, seed; }

    [MenuItem("RAC/Environment/Đất ướt, bùn, vũng nước (W_0-1)")]
    static void Menu()
    {
        var t = Object.FindFirstObjectByType<Terrain>();
        if (t == null || EditorApplication.isPlaying) { Debug.LogWarning("Mở scene W_0-1 (không ở Play) rồi chạy lại."); return; }
        var river = GameObject.Find("River");
        Apply(t, river != null ? river.transform.parent : null, false);
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
    }

    [MenuItem("RAC/Environment/Hoàn tác đất ướt (W_0-1)")]
    static void Revert()
    {
        var t = Object.FindFirstObjectByType<Terrain>();
        if (t == null || EditorApplication.isPlaying) return;
        var src = AssetDatabase.LoadAssetAtPath<TerrainData>(BackupPath(t.terrainData));
        if (src == null) { Debug.LogWarning("Không có bản sao lưu terrain."); return; }
        var d = t.terrainData;
        d.SetHeights(0, 0, src.GetHeights(0, 0, src.heightmapResolution, src.heightmapResolution));
        d.terrainLayers = src.terrainLayers;
        d.SetAlphamaps(0, 0, src.GetAlphamaps(0, 0, src.alphamapResolution, src.alphamapResolution));
        var p = GameObject.Find(PuddleName);
        if (p != null) Object.DestroyImmediate(p);
        EditorUtility.SetDirty(d); AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
    }

    static string BackupPath(TerrainData d) => AssetDatabase.GetAssetPath(d).Replace(".asset", "_TruocKhiUot.asset");

    public static void Apply(Terrain terrain, Transform root, bool freshTerrain)
    {
        var data = terrain.terrainData;
        string backup = BackupPath(data);
        if (freshTerrain) AssetDatabase.DeleteAsset(backup);
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(backup) == null)
        {
            AssetDatabase.SaveAssets();
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(data), backup)) { Debug.LogError("Không sao lưu được terrain, dừng."); return; }
        }
        var src = AssetDatabase.LoadAssetAtPath<TerrainData>(backup);

        int hr = src.heightmapResolution, ar = src.alphamapResolution;
        var h = src.GetHeights(0, 0, hr, hr);
        var a = src.GetAlphamaps(0, 0, ar, ar);
        Vector3 size = src.size, origin = terrain.transform.position;

        var path = TrailPath();
        var hf = new TrailField(path, origin, size, hr, 2.6f, true);
        var af = new TrailField(path, origin, size, ar, 2.6f, false);

        // ---- 1. lấp hai rãnh cũ (đều tăm tắp) rồi tạo rãnh mới
        var closed = Close(h, hr, Mathf.CeilToInt(0.6f / (size.x / (hr - 1))), Mathf.CeilToInt(0.6f / (size.z / (hr - 1))), hf);
        for (int y = 0; y < hr; y++)
            for (int x = 0; x < hr; x++)
            {
                float dist = hf.dist[y, x];
                if (dist > 2.4f) continue;
                Vector2 w = new Vector2(origin.x + x * size.x / (hr - 1), origin.z + y * size.z / (hr - 1));
                float m = closed[y, x] * size.y;
                float road = 1f - Smooth(1.4f, 2.3f, dist);
                Rut(hf.s[y, x], hf.side[y, x], w, out float rut, out float berm);
                // mặt bùn lổn nhổn: gờ lớn, vết lún chân nhỏ
                float lumps = (Noise(w, 1.3f, 3.1f) - 0.5f) * 0.07f + (Noise(w, 3.6f, 9.7f) - 0.5f) * 0.035f;
                m += lumps * road - rut * 0.085f + berm * 0.022f;
                h[y, x] = m / size.y;
            }

        for (int y = 0; y < ar; y++)
            for (int x = 0; x < ar; x++)
            {
                float dist = af.dist[y, x];
                if (dist > 2.6f || a[y, x, Gravel] > 0.5f) continue;
                Vector2 w = new Vector2(origin.x + (x + 0.5f) * size.x / ar, origin.z + (y + 0.5f) * size.z / ar);
                a[y, x, Trail] += a[y, x, Mud]; a[y, x, Mud] = 0f;      // xoá vệt bùn cũ
                float edge = dist + (Noise(w, 0.9f, 21f) - 0.5f) * 1.6f;
                float road = 1f - Smooth(1.1f, 2.1f, edge);
                Rut(af.s[y, x], af.side[y, x], w, out float rut, out _);
                float slush = Smooth(0.42f, 0.68f, Noise(w, 0.55f, 40f) * 0.65f + Noise(w, 1.9f, 57f) * 0.35f);
                float mud = Mathf.Clamp01(Mathf.Max(road * (0.25f + 0.75f * slush), rut));
                for (int l = 0; l < a.GetLength(2); l++) a[y, x, l] *= 1f - mud;
                a[y, x, Mud] += mud;
            }

        // ---- 2. vũng nước: khoét trũng nông, gờ quanh cao hơn mặt nước
        var puddles = PlacePuddles(path, h, a, origin, size, hr, ar);
        foreach (var p in puddles) Carve(h, a, p, origin, size, hr, ar);

        data.SetHeights(0, 0, h);
        data.terrainLayers = WetLayers(src.terrainLayers);
        data.SetAlphamaps(0, 0, a);
        EditorUtility.SetDirty(data);
        BuildPuddleMesh(root, terrain, puddles);
        AssetDatabase.SaveAssets();
        Debug.Log($"Đất ướt: {puddles.Count} vũng nước. Bản gốc: {backup}");
    }

    // ------------------------------------------------------------------ vết bánh
    /// <summary>side = -1 / 1. Mỗi bánh lệch, rộng, sâu và đứt đoạn riêng theo chiều dài đường.</summary>
    internal static void Rut(float s, float signedSide, Vector2 w, out float rut, out float berm)
    {
        rut = 0f; berm = 0f;
        float side = signedSide < 0 ? -1f : 1f;
        float seed = side < 0 ? 5.3f : 71.9f;
        float centre = 0.78f + (Mathf.PerlinNoise(s * 0.16f, seed) - 0.5f) * 0.55f + (Mathf.PerlinNoise(s * 0.8f, seed + 3f) - 0.5f) * 0.14f;
        float half = 0.14f + Mathf.PerlinNoise(s * 0.33f, seed + 11f) * 0.2f;
        // ~1/4 chiều dài mất hẳn, ~1/3 mờ
        float strength = Smooth(0.34f, 0.62f, Mathf.PerlinNoise(s * 0.19f, seed + 23f));
        strength *= 0.65f + 0.35f * Mathf.PerlinNoise(s * 1.1f, seed + 31f);
        float d = Mathf.Abs(Mathf.Abs(signedSide) - centre) + (Noise(w, 4.2f, 13f) - 0.5f) * 0.14f;
        rut = strength * (1f - Smooth(half * 0.45f, half * 1.35f, d));
        berm = strength * Mathf.Clamp01(1f - Mathf.Abs(d - half * 1.7f) / (half * 0.8f));
    }

    // ------------------------------------------------------------------ đường mòn
    static List<Vector2> TrailPath()
    {
        var layout = (Dictionary<string, object>)W01_Mini_Json.Parse(File.ReadAllText(DataDir + "/layout.json"));
        var raw = (List<object>)((Dictionary<string, object>)layout["trail"])["points"];
        var p = new List<Vector2>();
        foreach (List<object> v in raw) p.Add(new Vector2(System.Convert.ToSingle(v[0]), System.Convert.ToSingle(v[1])));
        var path = new List<Vector2>();
        for (int i = 0; i < p.Count - 1; i++)
        {
            Vector2 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Count - 1)];
            for (int k = 0; k < 40; k++)
            {
                float t = k / 40f, t2 = t * t, t3 = t2 * t;
                path.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }
        path.Add(p[p.Count - 1]);
        return path;
    }

    /// <summary>Với mỗi ô lưới gần đường: khoảng cách tới tim đường, quãng đường dọc tim, khoảng cách có dấu (trái / phải).</summary>
    internal class TrailField
    {
        public readonly float[,] dist, s, side;
        public TrailField(List<Vector2> path, Vector3 origin, Vector3 size, int res, float reach, bool vertexGrid)
        {
            dist = new float[res, res]; s = new float[res, res]; side = new float[res, res];
            for (int y = 0; y < res; y++) for (int x = 0; x < res; x++) dist[y, x] = float.MaxValue;
            float dx = size.x / (vertexGrid ? res - 1 : res), dz = size.z / (vertexGrid ? res - 1 : res), off = vertexGrid ? 0f : 0.5f;
            float run = 0f;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path[i], b = path[i + 1], ab = b - a;
                float len = ab.magnitude;
                if (len < 1e-4f) continue;
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - reach - origin.x) / dx)), x1 = Mathf.Min(res - 1, (int)((Mathf.Max(a.x, b.x) + reach - origin.x) / dx) + 1);
                int y0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - reach - origin.z) / dz)), y1 = Mathf.Min(res - 1, (int)((Mathf.Max(a.y, b.y) + reach - origin.z) / dz) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(origin.x + (x + off) * dx, origin.z + (y + off) * dz);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / (len * len));
                        Vector2 q = p - (a + ab * t);
                        float d = q.magnitude;
                        if (d >= dist[y, x]) continue;
                        dist[y, x] = d; s[y, x] = run + len * t; side[y, x] = ab.x * q.y - ab.y * q.x >= 0 ? d : -d;
                    }
                run += len;
            }
        }
    }

    /// <summary>Lọc "đóng" (max rồi min) trong dải đường: lấp rãnh hẹp mà vẫn giữ độ dốc.</summary>
    static float[,] Close(float[,] h, int res, int rx, int ry, TrailField f)
    {
        float[,] Pass(float[,] s, bool max)
        {
            var tmp = (float[,])s.Clone(); var o = (float[,])s.Clone();
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    if (f.dist[y, x] > 2.6f) continue;
                    float v = s[y, x];
                    for (int k = -rx; k <= rx; k++) { float n = s[y, Mathf.Clamp(x + k, 0, res - 1)]; v = max ? Mathf.Max(v, n) : Mathf.Min(v, n); }
                    tmp[y, x] = v;
                }
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    if (f.dist[y, x] > 2.6f) continue;
                    float v = tmp[y, x];
                    for (int k = -ry; k <= ry; k++) { float n = tmp[Mathf.Clamp(y + k, 0, res - 1), x]; v = max ? Mathf.Max(v, n) : Mathf.Min(v, n); }
                    o[y, x] = v;
                }
            return o;
        }
        return Pass(Pass(h, true), false);
    }

    // ------------------------------------------------------------------ vũng nước
    static List<Puddle> PlacePuddles(List<Vector2> path, float[,] h, float[,,] a, Vector3 origin, Vector3 size, int hr, int ar)
    {
        var rnd = new System.Random(611);
        float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
        float HeightAt(Vector2 p) => h[Mathf.Clamp(Mathf.RoundToInt((p.y - origin.z) / size.z * (hr - 1)), 0, hr - 1),
                                      Mathf.Clamp(Mathf.RoundToInt((p.x - origin.x) / size.x * (hr - 1)), 0, hr - 1)] * size.y;
        var list = new List<Puddle>();

        void Try(Vector2 c, float radius, Vector2 along)
        {
            int ax = (int)((c.x - origin.x) / size.x * ar), ay = (int)((c.y - origin.z) / size.z * ar);
            if (ax < 0 || ay < 0 || ax >= ar || ay >= ar || a[ay, ax, Gravel] > 0.1f) return;     // lòng suối
            var p = new Puddle
            {
                c = c, rx = radius * R(1.0f, 1.5f), rz = radius * R(0.6f, 0.9f),
                angle = Mathf.Atan2(along.y, along.x) + R(-0.35f, 0.35f), depth = R(0.035f, 0.055f), seed = R(0f, 100f)
            };
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                float t = i / 16f * Mathf.PI * 2f, cos = Mathf.Cos(p.angle), sin = Mathf.Sin(p.angle);
                float lx = Mathf.Cos(t) * p.rx, lz = Mathf.Sin(t) * p.rz;
                float v = HeightAt(c + new Vector2(lx * cos - lz * sin, lx * sin + lz * cos));
                min = Mathf.Min(min, v); max = Mathf.Max(max, v);
            }
            if (max - min > 0.16f) return;                                                    // dốc quá, nước không đọng
            foreach (var o in list) if (Vector2.Distance(o.c, c) < o.rx + p.rx + 0.5f) return;
            p.level = Mathf.Lerp(min, HeightAt(c), 0.5f);
            list.Add(p);
        }

        // trên đường mòn, nhiều nhất ở làn bánh xe
        float run = 0f, next = 2f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 d = path[i] - path[i - 1];
            run += d.magnitude;
            if (run < next) continue;
            next = run + R(2.2f, 5.5f);
            Vector2 n = new Vector2(-d.y, d.x).normalized;
            Try(path[i] + n * (R(0.5f, 1f) * (rnd.Next(2) == 0 ? -1f : 1f) + R(-0.25f, 0.25f)), R(0.35f, 0.85f), d);
        }
        // rải rác ven đường
        for (int i = 0; i < path.Count; i += 90)
        {
            Vector2 d = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
            Vector2 n = new Vector2(-d.y, d.x).normalized;
            Try(path[i] + n * R(2.6f, 7f) * (rnd.Next(2) == 0 ? -1f : 1f), R(0.45f, 1f), new Vector2(R(-1f, 1f), R(-1f, 1f)));
        }
        return list;
    }

    internal static void Carve(float[,] h, float[,,] a, Puddle p, Vector3 origin, Vector3 size, int hr, int ar)
    {
        float reach = Mathf.Max(p.rx, p.rz) * 1.8f, cos = Mathf.Cos(p.angle), sin = Mathf.Sin(p.angle);
        float Shape(Vector2 w)    // 0 ở tâm, 1 ở mép nước (mép méo mó)
        {
            Vector2 q = w - p.c;
            float lx = (q.x * cos + q.y * sin) / p.rx, lz = (-q.x * sin + q.y * cos) / p.rz;
            return Mathf.Sqrt(lx * lx + lz * lz) + (Noise(w, 1.7f, p.seed) - 0.5f) * 0.9f + (Noise(w, 4.5f, p.seed + 7f) - 0.5f) * 0.3f;
        }
        float sx = size.x / (hr - 1), sz = size.z / (hr - 1);
        for (int y = Mathf.Max(0, (int)((p.c.y - reach - origin.z) / sz)); y <= Mathf.Min(hr - 1, (int)((p.c.y + reach - origin.z) / sz) + 1); y++)
            for (int x = Mathf.Max(0, (int)((p.c.x - reach - origin.x) / sx)); x <= Mathf.Min(hr - 1, (int)((p.c.x + reach - origin.x) / sx) + 1); x++)
            {
                float e = Shape(new Vector2(origin.x + x * sx, origin.z + y * sz));
                if (e > 1.6f) continue;
                float m = h[y, x] * size.y;
                if (e < 1f) m = p.level - p.depth * Smooth(0f, 0.55f, 1f - e) - 0.002f;
                else m = Mathf.Lerp(Mathf.Max(m, p.level + 0.008f), m, Smooth(1.15f, 1.6f, e));
                h[y, x] = m / size.y;
            }
        float ux = size.x / ar, uz = size.z / ar;
        for (int y = Mathf.Max(0, (int)((p.c.y - reach - origin.z) / uz)); y <= Mathf.Min(ar - 1, (int)((p.c.y + reach - origin.z) / uz) + 1); y++)
            for (int x = Mathf.Max(0, (int)((p.c.x - reach - origin.x) / ux)); x <= Mathf.Min(ar - 1, (int)((p.c.x + reach - origin.x) / ux) + 1); x++)
            {
                float e = Shape(new Vector2(origin.x + (x + 0.5f) * ux, origin.z + (y + 0.5f) * uz));
                float mud = 1f - Smooth(1.05f, 1.55f, e);
                if (mud <= 0f) continue;
                for (int l = 0; l < a.GetLength(2); l++) a[y, x, l] *= 1f - mud;
                a[y, x, Mud] += mud;
            }
    }

    internal static void BuildPuddleMesh(Transform root, Terrain terrain, List<Puddle> puddles, string path = DataDir + "/W01v61_Puddles.asset")
    {
        var old = root != null ? root.Find(PuddleName)?.gameObject : GameObject.Find(PuddleName);
        if (old != null) Object.DestroyImmediate(old);

        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var mask = new List<Vector2>(); var tris = new List<int>();
        foreach (var p in puddles)
        {
            // một tấm phẳng phủ rộng hơn vũng; hình dạng thật do đất trũng cắt ra (depth), UV1 cắt phần tràn ra ngoài elip
            float cos = Mathf.Cos(p.angle), sin = Mathf.Sin(p.angle), y = p.level + terrain.transform.position.y;
            int i = verts.Count;
            foreach (var c in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
            {
                float lx = c.x * p.rx * 1.6f, lz = c.y * p.rz * 1.6f;
                Vector2 w = p.c + new Vector2(lx * cos - lz * sin, lx * sin + lz * cos);
                mask.Add(c);
                verts.Add(new Vector3(w.x, y, w.y)); uvs.Add(w / 4f);
            }
            tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "W01v61_Puddles" };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetUVs(1, mask); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject(PuddleName);
        if (root != null) go.transform.SetParent(root, true);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = PuddleMaterial();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Dùng lại shader suối: đứng yên, không bọt, chỉ còn phản chiếu và vòng mưa.</summary>
    static Material PuddleMaterial()
    {
        string path = ShaderDir + "/M_Puddle.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(W01_River_Builder.GetOrCreateMaterial());
        m.SetFloat("_FlowSpeed", 0.04f); m.SetFloat("_WaveStrength", 0.07f); m.SetFloat("_Refraction", 0.012f);
        m.SetFloat("_FoamAmount", 0f); m.SetFloat("_ShoreWidth", 0.001f); m.SetFloat("_Glint", 1.6f);
        m.SetFloat("_EdgeMask", 1f); m.SetFloat("_Reflect", 0.55f); m.SetFloat("_RainRipples", 1.2f); m.SetFloat("_DepthRange", 0.12f); m.SetFloat("_Clarity", 0.7f);
        m.SetColor("_ShallowColor", new Color(0.05f, 0.07f, 0.08f, 1f));
        m.SetColor("_DeepColor", new Color(0.022f, 0.045f, 0.075f, 1f));
        m.SetColor("_SkyColor", new Color(0.15f, 0.27f, 0.45f, 1f));
        var foam = m.GetColor("_FoamColor"); foam.a = 0f; m.SetColor("_FoamColor", foam);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ------------------------------------------------------------------ lớp đất ướt
    /// <summary>Bản sao "ướt" của từng layer (sẫm hơn, bóng hơn) để không đụng layer gốc trong pack.</summary>
    static TerrainLayer[] WetLayers(TerrainLayer[] dry)
    {
        var wet = new TerrainLayer[dry.Length];
        for (int i = 0; i < dry.Length; i++)
        {
            string path = $"{DataDir}/{dry[i].name}_Wet.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null)
            {
                l = Object.Instantiate(dry[i]);
                float tint = i == Mud ? 0.8f : i == Trail ? 0.95f : 1.05f;
                float lo = i == Mud ? 0.5f : i == Trail ? 0.3f : 0.2f;
                float hi = i == Mud ? 0.95f : i == Trail ? 0.85f : 0.7f;
                l.diffuseRemapMin = Vector4.zero;
                l.diffuseRemapMax = new Vector4(tint, tint, tint * 1.04f, 1f);
                l.maskMapRemapMin = new Vector4(0f, 0f, 0f, lo);
                l.maskMapRemapMax = new Vector4(1f, 1f, 1f, hi);
                AssetDatabase.CreateAsset(l, path);
            }
            wet[i] = l;
        }
        return wet;
    }

    // ------------------------------------------------------------------ tiện ích
    static float Noise(Vector2 p, float freq, float seed) => Mathf.PerlinNoise(p.x * freq + seed + 200f, p.y * freq + seed * 1.7f + 200f);
    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
}
