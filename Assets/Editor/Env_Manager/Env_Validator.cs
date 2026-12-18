using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Kiểm tra ngân sách hiệu năng: từng asset trong thư viện và thống kê scene đang mở.</summary>
public static class Env_Validator
{
    public class Issue { public bool error; public string text; }

    public static List<Issue> CheckEntry(Env_Library lib, Env_Entry e)
    {
        var res = new List<Issue>();
        Action_Add add = (err, t) => res.Add(new Issue { error = err, text = t });
        if (e.prefab == null) { add(true, "Prefab bị mất"); return res; }

        float max = Mathf.Max(e.size.x, e.size.y, e.size.z);
        if (max > 15f) add(true, $"Kích thước {max:F0} m bất thường - nghi sai đơn vị (cm → m), xem lại export Blender");
        else if (max > 0f && max < 0.05f) add(false, $"Kích thước {max * 100f:F1} cm rất nhỏ - kiểm tra đơn vị");
        if (e.lod0Tris > lib.MaxTris(e.category)) add(false, $"LOD0 {e.lod0Tris} tris vượt ngân sách {lib.MaxTris(e.category)} ({e.category})");
        if (e.lodCount <= 1 && e.lod0Tris > 1000) add(false, "Không có LOD nhưng > 1000 tris");

        var rends = e.prefab.GetComponentsInChildren<Renderer>(true);
        foreach (var r in rends)
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) { add(true, $"{r.name}: thiếu material"); continue; }
                if (!m.shader.name.StartsWith("RAC/Env/")) add(false, $"{r.name}: dùng shader {m.shader.name} (không phải RAC/Env/*)");
                foreach (var pn in m.GetTexturePropertyNames())
                {
                    var t = m.GetTexture(pn) as Texture2D; if (t == null) continue;
                    var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                    if (ti != null && ti.maxTextureSize > lib.maxTextureSize) add(false, $"Texture {t.name} {ti.maxTextureSize}px > {lib.maxTextureSize}px");
                }
            }
        if ((e.category == Env_Category.Rock || e.category == Env_Category.Log || e.category == Env_Category.Tree) && e.prefab.GetComponentInChildren<Collider>(true) == null)
            add(false, "Không có collider (nhân vật sẽ đi xuyên)");
        return res.GroupBy(i => i.text).Select(g => g.First()).ToList();
    }

    delegate void Action_Add(bool err, string text);

    public class Scene_Stats
    {
        public readonly Dictionary<Env_Category, int> count = new Dictionary<Env_Category, int>();
        public readonly Dictionary<string, int> perEntry = new Dictionary<string, int>();
        public long lod0Tris;
        public int instances, unregistered, rendererCount;
        public int pointLights, shadowLights;     // đèn point/spot đang bật, trong đó bao nhiêu đèn đổ bóng
    }

    public static Scene_Stats SceneStats(Env_Library lib)
    {
        var s = new Scene_Stats();
        var map = lib.entries.Where(e => e.prefab != null).GroupBy(e => e.prefab).ToDictionary(g => g.Key, g => g.First());
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!root.activeInHierarchy) continue;
            s.rendererCount += root.GetComponentsInChildren<Renderer>(false).Length;
            foreach (var l in root.GetComponentsInChildren<Light>(false))
            {
                if (l.type == LightType.Directional || !l.enabled) continue;
                s.pointLights++; if (l.shadows != LightShadows.None) s.shadowLights++;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(false))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src != null && map.TryGetValue(src, out var e))
                {
                    s.instances++; s.lod0Tris += e.lod0Tris;
                    s.count[e.category] = (s.count.TryGetValue(e.category, out int n) ? n : 0) + 1;
                    s.perEntry[e.id] = (s.perEntry.TryGetValue(e.id, out int m) ? m : 0) + 1;
                }
            }
        }
        return s;
    }
}
