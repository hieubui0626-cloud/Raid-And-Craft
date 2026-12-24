#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Tao bo UI chuan: sprite (co vien slice), UI_Skin, prefab dung chung, PSD kit goc + tai lieu kich thuoc.
// Menu: Tools/UI/Build UI Kit
public static partial class UI_PSD_Exporter
{
    const string KitRoot = "Assets/Raid And Craft/in-game Activities/UI/Kit";

    class Spec
    {
        public string field, category; public int w, h, border, r, ow; public string style;
        public Color32 top, bot, outline;
    }

    static Color32 C(int r, int g, int b, int a = 255) { return new Color32((byte)r, (byte)g, (byte)b, (byte)a); }

    static List<Spec> Specs()
    {
        var L = new List<Spec>();
        Action<string, string, int, int, int, int, int, string, Color32, Color32, Color32> add = (cat, f, w, h, b, r, ow, st, t, bt, o) =>
            L.Add(new Spec { category = cat, field = f, w = w, h = h, border = b, r = r, ow = ow, style = st, top = t, bot = bt, outline = o });
        var oL = C(110, 122, 148);
        add("01_Panels", "panelFrame", 128, 128, 24, 14, 2, "hi", C(52, 58, 72), C(38, 43, 55), oL);
        add("01_Panels", "panelInset", 64, 64, 12, 8, 2, "", C(24, 27, 34), C(20, 23, 29), C(62, 68, 86));
        add("01_Panels", "panelHeader", 256, 64, 20, 12, 2, "hi", C(66, 74, 94), C(46, 52, 68), oL);
        add("01_Panels", "tooltipBg", 128, 128, 18, 10, 2, "", C(16, 18, 24, 238), C(16, 18, 24, 238), C(120, 130, 156));
        add("01_Panels", "divider", 64, 2, 0, 0, 0, "line", C(110, 122, 148, 200), C(110, 122, 148, 200), oL);

        add("02_Buttons", "buttonNormal", 96, 40, 14, 10, 2, "hi", C(78, 87, 110), C(56, 63, 82), C(140, 152, 178));
        add("02_Buttons", "buttonHover", 96, 40, 14, 10, 2, "hi", C(96, 106, 132), C(70, 78, 100), C(200, 176, 110));
        add("02_Buttons", "buttonPressed", 96, 40, 14, 10, 2, "", C(40, 45, 58), C(50, 56, 72), C(96, 106, 130));
        add("02_Buttons", "buttonDisabled", 96, 40, 14, 10, 2, "", C(52, 54, 60, 200), C(46, 48, 54, 200), C(84, 86, 94, 200));
        add("02_Buttons", "closeNormal", 48, 48, 14, 10, 2, "closeX", C(168, 58, 58), C(118, 38, 38), C(224, 132, 132));
        add("02_Buttons", "closeHover", 48, 48, 14, 10, 2, "closeX", C(204, 76, 76), C(148, 50, 50), C(255, 176, 150));
        add("02_Buttons", "closePressed", 48, 48, 14, 10, 2, "closeX", C(102, 34, 34), C(124, 40, 40), C(170, 96, 96));
        add("03_Tabs", "tabOn", 128, 40, 14, 10, 2, "hi", C(86, 96, 122), C(62, 70, 92), C(214, 188, 112));
        add("03_Tabs", "tabOff", 128, 40, 14, 10, 2, "", C(34, 38, 48), C(28, 32, 42), C(72, 78, 96));

        add("04_Slots", "slotNormal", 64, 64, 12, 8, 2, "", C(26, 29, 37), C(20, 23, 30), C(88, 96, 118));
        add("04_Slots", "slotHover", 64, 64, 12, 8, 2, "", C(34, 38, 48), C(26, 30, 38), C(214, 188, 112));
        add("04_Slots", "slotSelected", 64, 64, 12, 8, 3, "", C(52, 48, 32), C(36, 33, 24), C(236, 204, 118));
        add("04_Slots", "slotLocked", 64, 64, 12, 8, 2, "", C(46, 26, 26), C(34, 20, 20), C(130, 64, 64));

        add("05_Grid", "cell", 48, 48, 6, 3, 1, "", C(62, 68, 84), C(54, 60, 74), C(30, 34, 44));
        add("05_Grid", "cellHover", 48, 48, 6, 3, 1, "", C(255, 255, 255, 56), C(255, 255, 255, 56), C(255, 255, 255, 110));
        add("05_Grid", "cellDropOk", 48, 48, 6, 3, 2, "", C(60, 220, 90, 96), C(60, 220, 90, 96), C(90, 240, 120, 200));
        add("05_Grid", "cellDropBad", 48, 48, 6, 3, 2, "", C(230, 60, 60, 96), C(230, 60, 60, 96), C(250, 100, 100, 200));
        add("05_Grid", "itemBack", 48, 48, 6, 3, 1, "", C(36, 46, 70, 235), C(30, 38, 60, 235), C(92, 112, 156));

        add("06_Bars_Scroll", "scrollTrack", 16, 64, 7, 7, 1, "", C(20, 22, 28), C(20, 22, 28), C(52, 58, 72));
        add("06_Bars_Scroll", "scrollHandle", 16, 40, 7, 7, 1, "hi", C(124, 134, 160), C(96, 106, 130), C(170, 180, 200));
        add("06_Bars_Scroll", "barBg", 128, 24, 11, 12, 2, "", C(14, 16, 20), C(18, 20, 26), C(74, 80, 98));
        add("06_Bars_Scroll", "barFill", 128, 24, 10, 10, 0, "fill", C(255, 255, 255), C(205, 205, 205), C(255, 255, 255));

        add("07_Inputs", "inputField", 160, 40, 14, 10, 2, "", C(18, 20, 26), C(22, 24, 31), C(88, 96, 118));
        add("07_Inputs", "checkboxOff", 32, 32, 0, 6, 2, "", C(24, 27, 34), C(20, 23, 30), oL);
        add("07_Inputs", "checkboxOn", 32, 32, 0, 6, 2, "check", C(24, 27, 34), C(20, 23, 30), C(214, 188, 112));
        return L;
    }

    // ---------- ve pixel (row 0 = tren cung) ----------
    static void Blend(Color32[] px, int i, Color32 c, float cov)
    {
        float sa = c.a / 255f * cov; if (sa <= 0f) return;
        var d = px[i]; float da = d.a / 255f; float oa = sa + da * (1 - sa);
        px[i] = new Color32((byte)((c.r * sa + d.r * da * (1 - sa)) / oa), (byte)((c.g * sa + d.g * da * (1 - sa)) / oa), (byte)((c.b * sa + d.b * da * (1 - sa)) / oa), (byte)(oa * 255f));
    }

    static void Line(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, float th, Color32 col)
    {
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px_ = x + 0.5f, py = y + 0.5f, vx = x1 - x0, vy = y1 - y0;
                float t = Mathf.Clamp01(((px_ - x0) * vx + (py - y0) * vy) / (vx * vx + vy * vy));
                float dx = px_ - (x0 + vx * t), dy = py - (y0 + vy * t);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float cov = Mathf.Clamp01(th * 0.5f + 0.5f - dist);
                if (cov > 0) Blend(px, y * w + x, col, cov);
            }
    }

    static Color32[] Draw(Spec s)
    {
        int w = s.w, h = s.h; var px = new Color32[w * h];
        if (s.style == "line")
        {
            for (int i = 0; i < px.Length; i++) px[i] = s.top;
            return px;
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = x + 0.5f - w * 0.5f, cy = y + 0.5f - h * 0.5f;
                float qx = Mathf.Abs(cx) - (w * 0.5f - s.r), qy = Mathf.Abs(cy) - (h * 0.5f - s.r);
                float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - s.r;
                float cov = Mathf.Clamp01(0.5f - d); if (cov <= 0) continue;
                float din = -d; float t = h > 1 ? y / (float)(h - 1) : 0;
                float fr = Mathf.Lerp(s.top.r, s.bot.r, t), fg = Mathf.Lerp(s.top.g, s.bot.g, t), fb = Mathf.Lerp(s.top.b, s.bot.b, t), fa = Mathf.Lerp(s.top.a, s.bot.a, t);
                float ob = s.ow > 0 ? Mathf.Clamp01(s.ow + 0.5f - din) : 0;
                float r = Mathf.Lerp(fr, s.outline.r, ob), g = Mathf.Lerp(fg, s.outline.g, ob), b = Mathf.Lerp(fb, s.outline.b, ob), a = Mathf.Lerp(fa, s.outline.a, ob);
                if (s.style == "hi" && din >= s.ow && din < s.ow + 1.5f) { r = Mathf.Min(255, r + 22); g = Mathf.Min(255, g + 22); b = Mathf.Min(255, b + 22); }
                px[y * w + x] = new Color32((byte)r, (byte)g, (byte)b, (byte)(a * cov));
            }
        if (s.style == "closeX")
        {
            float m = w * 0.32f; var white = C(250, 250, 250);
            Line(px, w, h, m, m, w - m, h - m, 3.5f, white); Line(px, w, h, w - m, m, m, h - m, 3.5f, white);
        }
        else if (s.style == "check")
        {
            var col = C(236, 204, 118);
            Line(px, w, h, w * 0.24f, h * 0.52f, w * 0.43f, h * 0.72f, 3.2f, col); Line(px, w, h, w * 0.43f, h * 0.72f, w * 0.77f, h * 0.28f, 3.2f, col);
        }
        return px;
    }

    static Layer ToLayer(Color32[] px, int w, int h, string name, string folder, int left, int top)
    {
        var L = new Layer { name = name, folders = new[] { folder }, left = left, top = top, w = w, h = h, visible = true, r = new byte[w * h], g = new byte[w * h], b = new byte[w * h], a = new byte[w * h] };
        for (int i = 0; i < px.Length; i++) { L.r[i] = px[i].r; L.g[i] = px[i].g; L.b[i] = px[i].b; L.a[i] = px[i].a; }
        return L;
    }

    [MenuItem("Tools/UI/Build UI Kit")]
    public static void BuildKitMenu() { Debug.Log(BuildKit()); }

    public static string BuildKit()
    {
        string spriteDir = KitRoot + "/Sprites", prefabDir = KitRoot + "/Prefabs";
        Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", spriteDir)));
        Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prefabDir)));
        var specs = Specs();
        var pixels = new Dictionary<string, Color32[]>();
        foreach (var s in specs)
        {
            var px = Draw(s); pixels[s.field] = px;
            var tex = new Texture2D(s.w, s.h, TextureFormat.RGBA32, false);
            var flip = new Color32[px.Length];
            for (int y = 0; y < s.h; y++) for (int x = 0; x < s.w; x++) flip[(s.h - 1 - y) * s.w + x] = px[y * s.w + x];
            tex.SetPixels32(flip);
            string assetPath = $"{spriteDir}/UI_{Pascal(s.field)}.png";
            File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (var s in specs)
        {
            string assetPath = $"{spriteDir}/UI_{Pascal(s.field)}.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false; imp.alphaIsTransparency = true; imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.spritePixelsPerUnit = 100;
            imp.spriteBorder = new Vector4(s.border, s.border, s.border, s.border);
            imp.SaveAndReimport();
        }

        // UI_Skin
        string skinPath = KitRoot + "/Resources/UI_Skin.asset";
        var skin = AssetDatabase.LoadAssetAtPath<UI_Skin>(skinPath);
        if (skin == null) { skin = ScriptableObject.CreateInstance<UI_Skin>(); AssetDatabase.CreateAsset(skin, skinPath); }
        var sp = new Dictionary<string, Sprite>();
        foreach (var s in specs)
        {
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{spriteDir}/UI_{Pascal(s.field)}.png");
            sp[s.field] = spr;
            var f = typeof(UI_Skin).GetField(s.field); if (f != null) f.SetValue(skin, spr);
        }
        EditorUtility.SetDirty(skin);

        BuildPrefabs(skin, prefabDir);
        string psd = BuildKitPsd(specs, pixels);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UI_Export/UI_Kit_Spec.md")), BuildSpecDoc(specs), new UTF8Encoding(true));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        return $"Kit: {specs.Count} sprite, skin={skinPath}, psd={psd}";
    }

    static string Pascal(string f) { return char.ToUpper(f[0]) + f.Substring(1); }

    static string BuildSpecDoc(List<Spec> specs)
    {
        var sb = new StringBuilder("# UI Kit - kich thuoc & vien slice\n\nSprite o `Assets/Raid And Craft/in-game Activities/UI/Kit/Sprites`. Thay file cung ten (giu nguyen kich thuoc & vien) la ca game doi theo.\nDung Image Type = Sliced; vien (border) px: trai=phai=tren=duoi.\n\n| Sprite | Kich thuoc | Vien slice | Nhom |\n|---|---|---|---|\n");
        foreach (var s in specs) sb.AppendLine($"| UI_{Pascal(s.field)} | {s.w}x{s.h} | {(s.border > 0 ? s.border.ToString() : "khong slice")} | {s.category} |");
        sb.AppendLine("\nGhi chu: barFill la sprite trang, tint bang mau health/mana/experience trong UI_Skin. cell/cellHover/cellDrop* cung kich thuoc 48x48 de khop luoi inventory.");
        return sb.ToString();
    }

    static string BuildKitPsd(List<Spec> specs, Dictionary<string, Color32[]> pixels)
    {
        int sheetW = 1280, margin = 28, x0 = margin, y0 = margin, rowH = 0; string lastCat = null;
        var layers = new List<Layer>();
        foreach (var s in specs)
        {
            if (s.category != lastCat && lastCat != null) { x0 = margin; y0 += rowH + margin * 2; rowH = 0; }
            lastCat = s.category;
            if (x0 + s.w + margin > sheetW) { x0 = margin; y0 += rowH + margin; rowH = 0; }
            string nm = $"{Pascal(s.field)}_{s.w}x{s.h}" + (s.border > 0 ? $"_slice{s.border}" : "");
            layers.Add(ToLayer(pixels[s.field], s.w, s.h, nm, s.category, x0, y0));
            x0 += s.w + margin; rowH = Math.Max(rowH, s.h);
        }
        int sheetH = Math.Max(720, y0 + rowH + margin);
        int oldW = W, oldH = H; W = sheetW; H = sheetH;
        try
        {
            var root = new Node { name = "root" };
            foreach (var L in layers)
            {
                if (!root.sub.TryGetValue(L.folders[0], out var child)) { child = new Node { name = L.folders[0] }; root.sub[L.folders[0]] = child; root.items.Add(child); }
                child.items.Add(L);
            }
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UI_Export/UI_Kit_Base.psd"));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            WritePsd(full, root);
            return full + $" ({sheetW}x{sheetH})";
        }
        finally { W = oldW; H = oldH; }
    }

    // ---------- prefab ----------
    static RectTransform NewUI(string name, Transform parent, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(w, h); return rt;
    }
    static Image AddImage(GameObject go, Sprite s, bool sliced = true, bool raycast = true)
    {
        var im = go.AddComponent<Image>(); im.sprite = s; im.type = sliced && s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple; im.raycastTarget = raycast; return im;
    }
    static void Stretch(RectTransform rt, float inset = 0) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset); }
    static TextMeshProUGUI AddLabel(Transform parent, string text, float size, Color col)
    {
        var rt = NewUI("Label", parent, 0, 0); Stretch(rt);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>(); t.text = text; t.fontSize = size; t.color = col; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; return t;
    }
    static void SwapStates(Selectable sel, Sprite hover, Sprite pressed, Sprite disabled, Sprite selected = null)
    {
        sel.transition = Selectable.Transition.SpriteSwap;
        sel.spriteState = new SpriteState { highlightedSprite = hover, pressedSprite = pressed, disabledSprite = disabled, selectedSprite = selected };
    }
    static GameObject SavePrefab(GameObject go, string dir)
    {
        string path = $"{dir}/{go.name}.prefab";
        var p = PrefabUtility.SaveAsPrefabAsset(go, path); UnityEngine.Object.DestroyImmediate(go); return p;
    }

    static void BuildPrefabs(UI_Skin k, string dir)
    {
        var holder = new GameObject("__kit_tmp", typeof(RectTransform)).transform;
        // Button
        var btn = NewUI("UI_Button", holder, 160, 44); AddImage(btn.gameObject, k.buttonNormal);
        SwapStates(btn.gameObject.AddComponent<Button>(), k.buttonHover, k.buttonPressed, k.buttonDisabled); AddLabel(btn, "Button", 22, k.textPrimary);
        SavePrefab(btn.gameObject, dir);
        // Close
        var close = NewUI("UI_Close_Button", holder, 48, 48); AddImage(close.gameObject, k.closeNormal);
        SwapStates(close.gameObject.AddComponent<Button>(), k.closeHover, k.closePressed, k.closeNormal);
        var closePrefab = SavePrefab(close.gameObject, dir);
        // Tab
        var tab = NewUI("UI_Tab_Button", holder, 128, 40); AddImage(tab.gameObject, k.tabOff);
        SwapStates(tab.gameObject.AddComponent<Button>(), k.tabOn, k.tabOn, k.tabOff, k.tabOn); AddLabel(tab, "Tab", 20, k.textPrimary);
        SavePrefab(tab.gameObject, dir);
        // Slot
        var slot = NewUI("UI_Slot", holder, 64, 64); AddImage(slot.gameObject, k.slotNormal);
        SwapStates(slot.gameObject.AddComponent<Button>(), k.slotHover, k.slotSelected, k.slotLocked, k.slotSelected);
        var icon = NewUI("Icon", slot, 0, 0); Stretch(icon, 8); var ii = icon.gameObject.AddComponent<Image>(); ii.raycastTarget = false; ii.preserveAspect = true; ii.enabled = false;
        SavePrefab(slot.gameObject, dir);
        // Grid cell
        var cell = NewUI("UI_Grid_Cell", holder, 48, 48); AddImage(cell.gameObject, k.cell);
        SavePrefab(cell.gameObject, dir);
        // Panel (frame + header + close)
        var panel = NewUI("UI_Panel", holder, 640, 420); AddImage(panel.gameObject, k.panelFrame);
        var header = NewUI("Header", panel, 0, 56); header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1); header.pivot = new Vector2(0.5f, 1); header.anchoredPosition = new Vector2(0, -8); header.offsetMin = new Vector2(8, header.offsetMin.y); header.offsetMax = new Vector2(-8, header.offsetMax.y);
        AddImage(header.gameObject, k.panelHeader); var title = AddLabel(header, "Title", 26, k.accent);
        var inset = NewUI("Content", panel, 0, 0); Stretch(inset, 16); inset.offsetMax = new Vector2(-16, -72); AddImage(inset.gameObject, k.panelInset);
        var closeInst = (GameObject)PrefabUtility.InstantiatePrefab(closePrefab, header); var crt = (RectTransform)closeInst.transform;
        crt.anchorMin = crt.anchorMax = new Vector2(1, 0.5f); crt.pivot = new Vector2(1, 0.5f); crt.anchoredPosition = new Vector2(-6, 0); crt.sizeDelta = new Vector2(40, 40);
        SavePrefab(panel.gameObject, dir);
        // Bar (Slider)
        var bar = NewUI("UI_Bar", holder, 320, 24); AddImage(bar.gameObject, k.barBg, true, false);
        var fillArea = NewUI("Fill Area", bar, 0, 0); Stretch(fillArea, 3);
        var fill = NewUI("Fill", fillArea, 0, 0); Stretch(fill); var fi = AddImage(fill.gameObject, k.barFill, true, false); fi.color = k.health;
        var slider = bar.gameObject.AddComponent<Slider>(); slider.fillRect = fill; slider.targetGraphic = fi; slider.direction = Slider.Direction.LeftToRight; slider.interactable = false; slider.transition = Selectable.Transition.None; slider.value = 0.7f;
        SavePrefab(bar.gameObject, dir);
        // Scrollbar
        var sb = NewUI("UI_Scrollbar", holder, 16, 300); var track = AddImage(sb.gameObject, k.scrollTrack);
        var area = NewUI("Sliding Area", sb, 0, 0); Stretch(area, 2);
        var handle = NewUI("Handle", area, 0, 0); Stretch(handle); var hi = AddImage(handle.gameObject, k.scrollHandle);
        var scroll = sb.gameObject.AddComponent<Scrollbar>(); scroll.handleRect = handle; scroll.targetGraphic = hi; scroll.direction = Scrollbar.Direction.BottomToTop; scroll.size = 0.3f;
        SavePrefab(sb.gameObject, dir);
        // Tooltip
        var tip = NewUI("UI_Tooltip", holder, 300, 120); AddImage(tip.gameObject, k.tooltipBg, true, false);
        var tt = AddLabel(tip, "Tooltip text", 20, k.textPrimary); Stretch((RectTransform)tt.transform, 14); tt.alignment = TextAlignmentOptions.TopLeft;
        SavePrefab(tip.gameObject, dir);
        // Checkbox
        var cb = NewUI("UI_Checkbox", holder, 32, 32); var cbBg = AddImage(cb.gameObject, k.checkboxOff);
        var mark = NewUI("Checkmark", cb, 0, 0); Stretch(mark); var mi = AddImage(mark.gameObject, k.checkboxOn, false, false);
        var tg = cb.gameObject.AddComponent<Toggle>(); tg.targetGraphic = cbBg; tg.graphic = mi; tg.isOn = false;
        SavePrefab(cb.gameObject, dir);
        UnityEngine.Object.DestroyImmediate(holder.gameObject);
    }
}
#endif
