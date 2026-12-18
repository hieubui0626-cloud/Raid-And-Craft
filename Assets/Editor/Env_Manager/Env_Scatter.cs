using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Rải asset theo Env_Build_Profile. Chỉ đụng vào object nằm dưới root do tool tạo, không động tới object đặt tay.</summary>
public static class Env_Scatter
{
    public struct Placed { public Vector2 pos; public float r; }

    /// <summary>Lối đi trong mặt phẳng XZ: tam giác mặt hướng lên + các cạnh biên.</summary>
    public class Path_Field
    {
        public readonly List<Vector2[]> tris = new List<Vector2[]>();
        public readonly List<Vector2[]> segs = new List<Vector2[]>();
        public bool Empty => tris.Count == 0;

        public bool Inside(Vector2 p)
        {
            foreach (var t in tris)
            {
                Vector2 a = t[0], b = t[1], c = t[2];
                float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
                float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
                float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) return true;
            }
            return false;
        }

        public float EdgeDist(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var s in segs)
            {
                Vector2 ab = s[1] - s[0];
                float t = Mathf.Clamp01(Vector2.Dot(p - s[0], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, (p - (s[0] + ab * t)).magnitude);
            }
            return best;
        }

        /// <summary>Âm = bên trong lối đi (độ sâu), dương = bên ngoài (khoảng cách tới biên).</summary>
        public float Signed(Vector2 p) => Inside(p) ? -EdgeDist(p) : EdgeDist(p);
    }

    public static Path_Field BuildField(string path)
    {
        var f = new Path_Field();
        var go = FindPath(path);
        if (go == null) return f;
        var counts = new Dictionary<(Vector2Int, Vector2Int), int>();
        var world = new Dictionary<(Vector2Int, Vector2Int), Vector2[]>();
        Func<Vector3, Vector2Int> q = v => new Vector2Int(Mathf.RoundToInt(v.x * 100f), Mathf.RoundToInt(v.z * 100f));
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh; if (mesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            var v = mesh.vertices.Select(x => m.MultiplyPoint3x4(x)).ToArray();
            var idx = mesh.triangles;
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = v[idx[i]], b = v[idx[i + 1]], c = v[idx[i + 2]];
                if (Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) < 0.5f) continue;   // bỏ mặt đứng
                f.tris.Add(new[] { new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z) });
                Vector3[] p = { a, b, c };
                for (int e = 0; e < 3; e++)
                {
                    Vector2Int k1 = q(p[e]), k2 = q(p[(e + 1) % 3]);
                    var key = (k1.x < k2.x || (k1.x == k2.x && k1.y <= k2.y)) ? (k1, k2) : (k2, k1);
                    counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                    world[key] = new[] { new Vector2(p[e].x, p[e].z), new Vector2(p[(e + 1) % 3].x, p[(e + 1) % 3].z) };
                }
            }
        }
        foreach (var kv in counts) if (kv.Value == 1) f.segs.Add(world[kv.Key]);
        return f;
    }

    /// <summary>Tìm object theo đường dẫn hierarchy (Root/Con/Cháu) trong scene đang mở, kể cả object đang tắt.</summary>
    public static GameObject FindPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        int i = path.IndexOf('/');
        string first = i < 0 ? path : path.Substring(0, i);
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (r.name != first) continue;
            if (i < 0) return r;
            var t = r.transform.Find(path.Substring(i + 1));
            if (t != null) return t.gameObject;
        }
        return null;
    }

    // ------------------------------------------------------------------ root / group
    public static Transform GetRoot(Env_Build_Profile p, bool create)
    {
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects()) if (go.name == p.rootName) return go.transform;
        if (!create) return null;
        var r = new GameObject(p.rootName);
        Undo.RegisterCreatedObjectUndo(r, "Env root");
        return r.transform;
    }

    static Transform GetGroup(Transform root, string name, bool create)
    {
        var t = root.Find(name);
        if (t != null || !create) return t;
        var g = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(g, "Env group");
        g.transform.SetParent(root, false);
        return g.transform;
    }

    public static void ClearLayer(Env_Build_Profile p, string layerName)
    {
        var root = GetRoot(p, false); if (root == null) return;
        var g = GetGroup(root, layerName, false);
        if (g != null) Undo.DestroyObjectImmediate(g.gameObject);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static void ClearAll(Env_Build_Profile p)
    {
        var root = GetRoot(p, false);
        if (root != null) Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ------------------------------------------------------------------ build
    static List<Placed> CollectOthers(Env_Build_Profile p, string exceptLayer)
    {
        var list = new List<Placed>();
        foreach (var path in p.avoidPaths)
        {
            var go = FindPath(path); if (go == null) continue;
            foreach (Transform c in go.transform) list.Add(new Placed { pos = new Vector2(c.position.x, c.position.z), r = p.avoidRadius });
        }
        var root = GetRoot(p, false);
        if (root != null)
            foreach (var l in p.layers)
            {
                if (l.name == exceptLayer) continue;
                var g = GetGroup(root, l.name, false); if (g == null) continue;
                foreach (Transform c in g) list.Add(new Placed { pos = new Vector2(c.position.x, c.position.z), r = l.spacing });
            }
        return list;
    }

    /// <summary>Rải 1 layer (xoá bản cũ của layer đó trước). Trả về số instance đã đặt.</summary>
    public static int BuildLayer(Env_Library lib, Env_Build_Profile p, Env_Layer layer, Path_Field field, out string message)
    {
        message = "";
        var pool = lib.Pool(layer.category, layer.tags).ToList();
        if (pool.Count == 0) { message = $"Layer '{layer.name}': không có asset nào ({layer.category}, tag '{layer.tags}')."; return 0; }
        ClearLayer(p, layer.name);
        var root = GetRoot(p, true);
        var group = GetGroup(root, layer.name, true);
        var others = CollectOthers(p, layer.name);
        var mine = new List<Placed>();
        var rng = new System.Random(layer.seed);
        Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);
        int placed = 0, tries = 0, maxTries = Mathf.Max(200, layer.count * 40);
        while (placed < layer.count && tries++ < maxTries)
        {
            var area = layer.customArea ? layer.areaOverride : p.area;
            var pos = new Vector2(R(area.xMin, area.xMax), R(area.yMin, area.yMax));
            if (layer.customArea && layer.hole.width > 0f && layer.hole.height > 0f && layer.hole.Contains(pos)) continue;
            if (!field.Empty)
            {
                float d = field.Signed(pos);
                if (d < layer.distanceFromPath.x || d > layer.distanceFromPath.y) continue;
                float t = Mathf.InverseLerp(layer.distanceFromPath.x, layer.distanceFromPath.y, d);
                if (R(0f, 1f) > Mathf.Lerp(1f, layer.farDensity, t)) continue;
            }
            if (p.exclusions.Any(r => r.Contains(pos))) continue;
            bool blocked = false;
            foreach (var o in others) if ((o.pos - pos).magnitude < Mathf.Max(layer.spacing, o.r)) { blocked = true; break; }
            if (!blocked) foreach (var o in mine) if ((o.pos - pos).magnitude < layer.spacing) { blocked = true; break; }
            if (blocked) continue;

            var entry = pool[rng.Next(pool.Count)];
            float y = layer.snapToGround ? GroundY(pos, root, p.groundY) : p.groundY;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, group);
            Undo.RegisterCreatedObjectUndo(go, "Env build");
            go.transform.position = new Vector3(pos.x, y + layer.yOffset, pos.y);
            go.transform.rotation = Quaternion.Euler(0f, layer.randomYaw ? R(0f, 360f) : 0f, 0f);
            go.transform.localScale = Vector3.one * R(layer.scale.x, layer.scale.y) * R(entry.scaleRange.x, entry.scaleRange.y);
            mine.Add(new Placed { pos = pos, r = layer.spacing });
            placed++;
        }
        message = $"Layer '{layer.name}': {placed}/{layer.count}" + (placed < layer.count ? " (hết chỗ - nới khoảng cách/spacing)" : "");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return placed;
    }

    public static float GroundY(Vector2 pos, Transform root, float fallback)
    {
        var hits = Physics.RaycastAll(new Vector3(pos.x, 200f, pos.y), Vector3.down, 400f).OrderBy(h => h.distance);
        foreach (var h in hits) if (root == null || !h.transform.IsChildOf(root)) return h.point.y;
        return fallback;
    }

    public static List<string> BuildAll(Env_Library lib, Env_Build_Profile p)
    {
        var log = new List<string>();
        var field = BuildField(p.pathObject);
        if (field.Empty) log.Add($"Cảnh báo: không tìm thấy mesh lối đi '{p.pathObject}' - bỏ qua lọc khoảng cách.");
        Undo.IncrementCurrentGroup();
        foreach (var l in p.layers)
        {
            if (!l.enabled) continue;
            BuildLayer(lib, p, l, field, out string msg);
            log.Add(msg);
        }
        Undo.SetCurrentGroupName("Env build all");
        return log;
    }
}
