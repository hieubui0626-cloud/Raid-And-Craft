#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Xuat moi Graphic (Image/RawImage/Text/TMP) cua cac Canvas trong scene dang chay thanh layer PSD,
// gom thanh folder (layer group) theo tinh nang. Dung trong Play mode de thay ca UI tao bang code.
// Cach dung: CollectScene() cho tung scene -> Save(path).
public static partial class UI_PSD_Exporter
{
    public static int W = 1920, H = 1080;

    class Layer
    {
        public string name;
        public string[] folders;
        public int left, top, w, h;
        public byte[] r, g, b, a;
        public bool visible;
    }

    class Node
    {
        public string name;
        public List<object> items = new List<object>(); // Node hoac Layer, theo thu tu ve (duoi -> tren)
        public Dictionary<string, Node> sub = new Dictionary<string, Node>();
    }

    static readonly List<Layer> collected = new List<Layer>();
    static readonly HashSet<string> seenTops = new HashSet<string>();

    // Canvas/container chung chung: bo qua de lay ten tinh nang that su ben duoi.
    static readonly HashSet<string> SkipNames = new HashSet<string> { "UI", "Scene_Canvas", "Player_Control_UI", "Player_Control_UI_Viewport", "Panel", "Player", "Scene" };
    // Folder con tach rieng ben trong mot tinh nang.
    static readonly HashSet<string> SubSplit = new HashSet<string> { "Player_Effective", "Relic_Pannel", "Player_Atlas", "Gate_Choose", "Player_Combat_Button", "Player_Effective_Buff", "Player_Effective_Debuff" };

    public static void Reset() { collected.Clear(); seenTops.Clear(); }
    public static int Count => collected.Count;

    static bool IsSkip(string n) { return SkipNames.Contains(n) || n.EndsWith("_Canvas") || n.EndsWith("(Clone)"); }

    static readonly Dictionary<string, string> TopMap = new Dictionary<string, string>
    {
        { "Player_Information_UI", "01_HUD/Player_Information" }, { "Player_Combat_UI", "01_HUD/Combat_Bar" }, { "Scene_View", "01_HUD/Scene_View" },
        { "Player_Control_UI_Button", "01_HUD/Control_Buttons" }, { "Player_Control_UI", "01_HUD/Control_Frame" }, { "UI", "01_HUD/Frame_Misc" }, { "Combat_Info", "01_HUD/Enemy_Health_Bar" },
        { "Player_Overview", "02_Player_Panels/Overview_Stats" }, { "Player_Inventory", "02_Player_Panels/Inventory" },
        { "Player_Stash", "02_Player_Panels/Stash" }, { "Player_Magic_Circuit", "02_Player_Panels/Magic_Circuit" },
        { "Craft_UI", "03_Craft_Shop_Npc/Craft" }, { "Shop_UI", "03_Craft_Shop_Npc/Shop" }, { "Npc_Interaction_UI", "03_Craft_Shop_Npc/Npc_Interaction" },
        { "World_Map_UI", "04_World_Map/World_Map" },
        { "Skill_Picker_UI", "05_Popups_Tooltips/Skill_Picker" }, { "Skill_Tooltip_UI", "05_Popups_Tooltips/Skill_Tooltip" },
        { "Item_Tooltip_UI", "05_Popups_Tooltips/Item_Tooltip" }, { "Map_Node_Tooltip_UI", "05_Popups_Tooltips/Map_Node_Tooltip" },
        { "Pause_Menu", "06_Menus/Pause_Menu" }, { "Canvas", "06_Menus/Main_Menu" }, { "Main_Menu", "06_Menus/Main_Menu" },
        { "Character_Slot_Pannel", "07_Character_Select/Slot_Panel" }, { "Create_Character_Panel", "07_Character_Select/Create_Character" },
        { "Delete_Confirm_Panel", "07_Character_Select/Delete_Confirm" }, { "Charcter_Scene_Back", "07_Character_Select/Back_Button" }, { "Charcter_Scene_Starts", "07_Character_Select/Start_Button" },
    };

    static string[] MapFolders(string[] f)
    {
        var res = new List<string>();
        if (TopMap.TryGetValue(f[0], out var m)) res.AddRange(m.Split('/')); else { res.Add("09_Other"); res.Add(f[0]); }
        for (int i = 1; i < f.Length; i++) res.Add(f[i]);
        return res.ToArray();
    }

    static string[] FolderFor(Graphic g, out string relName)
    {
        var chain = new List<Transform>();
        for (var t = g.transform.parent; t != null; t = t.parent) chain.Insert(0, t);
        int start = 0;
        while (start < chain.Count && (IsSkip(chain[start].name))) start++;
        // chain[0] la Canvas goc: neu ten la canvas rieng (vd Craft_Canvas) thi giu lam tinh nang.
        if (start >= chain.Count)
        {
            relName = g.name;
            if (chain.Count == 0) return new[] { "Misc" };
            string ln = chain[chain.Count - 1].name;
            if (ln.EndsWith("_Canvas")) ln = ln.Substring(0, ln.Length - 7);
            return new[] { ln };
        }
        var top = chain[start];
        string topName = top.name.EndsWith("_Canvas") ? top.name.Substring(0, top.name.Length - 7) : top.name;
        var folders = new List<string> { topName };
        int next = start + 1;
        // Neu top la canvas rieng, bo qua "Panel" ngay duoi no
        while (next < chain.Count && IsSkip(chain[next].name)) next++;
        if (next < chain.Count && SubSplit.Contains(chain[next].name))
        {
            folders.Add(chain[next].name);
            next++;
            // Buff/Debuff nam trong Player_Effective
            if (next < chain.Count && SubSplit.Contains(chain[next].name)) { folders.Add(chain[next].name); next++; }
        }
        var rel = new List<string>();
        for (int i = next; i < chain.Count; i++) rel.Add(chain[i].name);
        rel.Add(g.name);
        relName = string.Join("/", rel);
        return folders.ToArray();
    }

    public static int CollectScene(string sceneTag, Func<Canvas, bool> filter = null)
    {
        var canvases = new List<Canvas>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.gameObject.scene.IsValid() && (filter == null || filter(c))) canvases.Add(c);
        canvases.Sort((x, y) => x.sortingOrder != y.sortingOrder ? x.sortingOrder.CompareTo(y.sortingOrder) : string.CompareOrdinal(x.name, y.name));

        var allGraphics = new List<Graphic>();
        foreach (var c in canvases) allGraphics.AddRange(c.GetComponentsInChildren<Graphic>(true));
        var gEnabled = new Dictionary<Graphic, bool>();
        var visible = new Dictionary<Graphic, bool>();
        foreach (var g in allGraphics) { gEnabled[g] = g.enabled; visible[g] = IsVisible(g); }
        var activeSnap = new Dictionary<GameObject, bool>();
        var groupSnap = new Dictionary<CanvasGroup, float>();
        foreach (var c in canvases)
        {
            foreach (var t in c.GetComponentsInChildren<Transform>(true)) activeSnap[t.gameObject] = t.gameObject.activeSelf;
            foreach (var cg in c.GetComponentsInChildren<CanvasGroup>(true)) groupSnap[cg] = cg.alpha;
        }
        var canvasSnap = new Dictionary<Canvas, (RenderMode, Camera, float)>();
        foreach (var c in canvases) canvasSnap[c] = (c.renderMode, c.worldCamera, c.planeDistance);
        var maskSnap = new Dictionary<Mask, bool>();
        foreach (var c in canvases) foreach (var m in c.GetComponentsInChildren<Mask>(true)) maskSnap[m] = m.showMaskGraphic;

        var camGo = new GameObject("__UIPSD_Cam") { hideFlags = HideFlags.HideAndDontSave };
        camGo.transform.position = new Vector3(0, -50000, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.nearClipPlane = 0.01f; cam.farClipPlane = 10;
        cam.cullingMask = ~0; cam.allowHDR = false; cam.allowMSAA = false;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);

        var newLayers = new List<Layer>();
        var newTops = new HashSet<string>();
        try
        {
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1; }
            foreach (var g in allGraphics) g.enabled = false;

            int i = 0;
            foreach (var g in allGraphics)
            {
                i++;
                string rel;
                var folders = FolderFor(g, out rel);
                if (seenTops.Contains(folders[0])) continue; // da xuat o scene truoc
                if (EditorUtility.DisplayCancelableProgressBar("UI -> PSD", sceneTag + ": " + g.name, i / (float)allGraphics.Count)) break;

                var chain = new List<Transform>();
                for (var t = g.transform; t != null; t = t.parent) chain.Add(t);
                foreach (var t in chain) t.gameObject.SetActive(true);
                var enabledHere = new List<Graphic>();
                foreach (var t in chain)
                {
                    var cg = t.GetComponent<CanvasGroup>(); if (cg) cg.alpha = 1;
                    var m = t.GetComponent<Mask>();
                    if (m != null && m.graphic != null && m.graphic != g) { m.showMaskGraphic = false; m.graphic.enabled = true; enabledHere.Add(m.graphic); }
                }
                g.enabled = true;
                Canvas.ForceUpdateCanvases();

                var black = Render(cam, rt, tex, Color.black);
                var white = Render(cam, rt, tex, Color.white);
                var layer = Build(black, white);
                g.enabled = false;
                foreach (var e in enabledHere) e.enabled = false;
                foreach (var t in chain) { if (activeSnap.TryGetValue(t.gameObject, out var s)) t.gameObject.SetActive(s); }
                if (layer != null)
                {
                    layer.name = rel;
                    layer.folders = folders;
                    layer.visible = visible[g];
                    newLayers.Add(layer);
                    newTops.Add(folders[0]);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            foreach (var kv in activeSnap) if (kv.Key) kv.Key.SetActive(kv.Value);
            foreach (var kv in groupSnap) if (kv.Key) kv.Key.alpha = kv.Value;
            foreach (var kv in gEnabled) if (kv.Key) kv.Key.enabled = kv.Value;
            foreach (var kv in maskSnap) if (kv.Key) kv.Key.showMaskGraphic = kv.Value;
            foreach (var kv in canvasSnap) if (kv.Key) { kv.Key.renderMode = kv.Value.Item1; kv.Key.worldCamera = kv.Value.Item2; kv.Key.planeDistance = kv.Value.Item3; }
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
        collected.AddRange(newLayers);
        foreach (var t in newTops) seenTops.Add(t);
        return newLayers.Count;
    }

    public static string Save(string relPath)
    {
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", relPath));
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        var root = new Node { name = "root" };
        foreach (var L in collected)
        {
            L.folders = MapFolders(L.folders);
            var n = root;
            foreach (var f in L.folders)
            {
                if (!n.sub.TryGetValue(f, out var child)) { child = new Node { name = f }; n.sub[f] = child; n.items.Add(child); }
                n = child;
            }
            n.items.Add(L);
        }
        WritePsd(full, root);
        Debug.Log($"[UI_PSD] {collected.Count} layers -> {full}");
        return full;
    }

    public static string Summary()
    {
        var sb = new StringBuilder();
        var counts = new SortedDictionary<string, int[]>();
        foreach (var L in collected)
        {
            string k = string.Join("/", L.folders);
            if (!counts.ContainsKey(k)) counts[k] = new int[2];
            counts[k][0]++; if (L.visible) counts[k][1]++;
        }
        foreach (var kv in counts) sb.AppendLine($"{kv.Key}: {kv.Value[0]} layer ({kv.Value[1]} hien)");
        return sb.ToString();
    }

    static bool IsVisible(Graphic g)
    {
        if (!g.enabled || !g.gameObject.activeInHierarchy) return false;
        for (var t = g.transform; t != null; t = t.parent)
        {
            var cg = t.GetComponent<CanvasGroup>();
            if (cg && cg.alpha <= 0.001f) return false;
        }
        return true;
    }

    static Color32[] Render(Camera cam, RenderTexture rt, Texture2D tex, Color bg)
    {
        cam.backgroundColor = bg;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = prev;
        return tex.GetPixels32();
    }

    // alpha = 1 - (white - black); color = black / alpha.
    static Layer Build(Color32[] bk, Color32[] wh)
    {
        int minX = W, minY = H, maxX = -1, maxY = -1;
        var al = new byte[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                int d = ((wh[i].r - bk[i].r) + (wh[i].g - bk[i].g) + (wh[i].b - bk[i].b)) / 3;
                int a = 255 - d; if (a < 0) a = 0; if (a > 255) a = 255;
                if (a < 2) continue;
                al[i] = (byte)a;
                int ty = H - 1 - y;
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (ty < minY) minY = ty; if (ty > maxY) maxY = ty;
            }
        if (maxX < 0) return null;
        int w = maxX - minX + 1, h = maxY - minY + 1;
        var L = new Layer { left = minX, top = minY, w = w, h = h, r = new byte[w * h], g = new byte[w * h], b = new byte[w * h], a = new byte[w * h] };
        for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
            {
                int ty = minY + row, y = H - 1 - ty, i = y * W + (minX + x), o = row * w + x;
                int a = al[i];
                L.a[o] = (byte)a;
                if (a > 0)
                {
                    L.r[o] = (byte)Mathf.Min(255, bk[i].r * 255 / a);
                    L.g[o] = (byte)Mathf.Min(255, bk[i].g * 255 / a);
                    L.b[o] = (byte)Mathf.Min(255, bk[i].b * 255 / a);
                }
            }
        return L;
    }

    // ---------------- PSD writer (RGB 8-bit, raw, co layer group) ----------------
    class Rec { public Layer L; public string groupName; public int lsct; } // lsct: 0 layer thuong, 2 folder (dong), 3 divider

    static void Flatten(Node n, List<Rec> recs, bool isRoot)
    {
        if (!isRoot) recs.Add(new Rec { groupName = "</Layer group>", lsct = 3 });
        foreach (var it in n.items)
        {
            if (it is Node c) Flatten(c, recs, false);
            else recs.Add(new Rec { L = (Layer)it });
        }
        if (!isRoot) recs.Add(new Rec { groupName = n.name, lsct = 2 });
    }

    static void U16(Stream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    static void U32(Stream s, long v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    static void Str(Stream s, string t) { var b = Encoding.ASCII.GetBytes(t); s.Write(b, 0, b.Length); }

    static void WritePsd(string path, Node root)
    {
        var recs = new List<Rec>();
        Flatten(root, recs, true);
        using (var f = new FileStream(path, FileMode.Create))
        {
            Str(f, "8BPS"); U16(f, 1); f.Write(new byte[6], 0, 6); U16(f, 4); U32(f, H); U32(f, W); U16(f, 8); U16(f, 3);
            U32(f, 0); U32(f, 0);

            var li = new MemoryStream();
            U16(li, -recs.Count & 0xFFFF);
            foreach (var R in recs)
            {
                var L = R.L;
                bool isLayer = L != null;
                int w = isLayer ? L.w : 0, h = isLayer ? L.h : 0;
                if (isLayer) { U32(li, L.top); U32(li, L.left); U32(li, L.top + h); U32(li, L.left + w); }
                else { U32(li, 0); U32(li, 0); U32(li, 0); U32(li, 0); }
                U16(li, 4);
                int cl = 2 + w * h;
                U16(li, 0); U32(li, cl); U16(li, 1); U32(li, cl); U16(li, 2); U32(li, cl); U16(li, 0xFFFF); U32(li, cl);
                Str(li, "8BIM"); Str(li, "norm");
                bool vis = !isLayer || L.visible;
                li.WriteByte(255); li.WriteByte(0); li.WriteByte(vis ? (byte)0 : (byte)2); li.WriteByte(0);
                string full = isLayer ? L.name : R.groupName;
                var ex = new MemoryStream();
                U32(ex, 0); U32(ex, 0);
                string shortName = full.Length > 31 ? full.Substring(full.Length - 31) : full;
                var nb = Encoding.ASCII.GetBytes(Sanitize(shortName));
                int plen = 1 + nb.Length; int pad = (4 - plen % 4) % 4;
                ex.WriteByte((byte)nb.Length); ex.Write(nb, 0, nb.Length); ex.Write(new byte[pad], 0, pad);
                var un = Encoding.BigEndianUnicode.GetBytes(full);
                int ulen = 4 + un.Length;
                Str(ex, "8BIM"); Str(ex, "luni"); U32(ex, ulen + (ulen % 2)); U32(ex, full.Length); ex.Write(un, 0, un.Length);
                if (ulen % 2 == 1) ex.WriteByte(0);
                if (R.lsct != 0) { Str(ex, "8BIM"); Str(ex, "lsct"); U32(ex, 4); U32(ex, R.lsct); }
                U32(li, ex.Length);
                var eb = ex.ToArray(); li.Write(eb, 0, eb.Length);
            }
            foreach (var R in recs)
            {
                if (R.L == null) { for (int c = 0; c < 4; c++) U16(li, 0); continue; }
                foreach (var ch in new[] { R.L.r, R.L.g, R.L.b, R.L.a }) { U16(li, 0); li.Write(ch, 0, ch.Length); }
            }
            if (li.Length % 2 == 1) li.WriteByte(0);
            var lib = li.ToArray();
            U32(f, lib.Length + 8);
            U32(f, lib.Length);
            f.Write(lib, 0, lib.Length);
            U32(f, 0);

            var pr = new float[4][];
            for (int c = 0; c < 4; c++) pr[c] = new float[W * H];
            foreach (var R in recs)
            {
                var L = R.L;
                if (L == null || !L.visible) continue;
                for (int y = 0; y < L.h; y++)
                    for (int x = 0; x < L.w; x++)
                    {
                        int o = y * L.w + x; float sa = L.a[o] / 255f; if (sa <= 0) continue;
                        int d = (L.top + y) * W + (L.left + x);
                        float da = pr[3][d]; float oa = sa + da * (1 - sa);
                        pr[0][d] = (L.r[o] * sa + pr[0][d] * da * (1 - sa)) / oa;
                        pr[1][d] = (L.g[o] * sa + pr[1][d] * da * (1 - sa)) / oa;
                        pr[2][d] = (L.b[o] * sa + pr[2][d] * da * (1 - sa)) / oa;
                        pr[3][d] = oa;
                    }
            }
            U16(f, 0);
            for (int c = 0; c < 4; c++)
            {
                var buf = new byte[W * H];
                for (int i = 0; i < buf.Length; i++) buf[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(c == 3 ? pr[c][i] * 255f : pr[c][i]), 0, 255);
                f.Write(buf, 0, buf.Length);
            }
        }
    }

    static string Sanitize(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s) sb.Append(ch < 128 && ch >= 32 ? ch : '_');
        return sb.ToString();
    }
}
#endif
