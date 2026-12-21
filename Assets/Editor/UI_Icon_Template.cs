#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Tao PSD mau icon: moi loai icon la mot folder gom khung tham chieu, vung ve (trong), guide vung an toan / bien / luoi o.
// Menu: Tools/UI/Build Icon Template PSD
public static partial class UI_PSD_Exporter
{
    class IconSample
    {
        public string group, name; public int w, h; public RectInt icon; public int safe, grid; public string frame;
    }

    static List<IconSample> IconSamples()
    {
        var L = new List<IconSample>();
        Action<string, string, int, int, RectInt, int, int, string> add = (g, n, w, h, ic, safe, grid, fr) => L.Add(new IconSample { group = g, name = n, w = w, h = h, icon = ic, safe = safe, grid = grid, frame = fr });
        add("01_Item", "Item_1x1_48x48", 48, 48, new RectInt(0, 0, 48, 48), 3, 48, "item");
        add("01_Item", "Item_1x2_48x96", 48, 96, new RectInt(0, 0, 48, 96), 3, 48, "item");
        add("01_Item", "Item_2x2_96x96", 96, 96, new RectInt(0, 0, 96, 96), 4, 48, "item");
        add("01_Item", "Item_2x3_96x144", 96, 144, new RectInt(0, 0, 96, 144), 4, 48, "item");
        add("01_Item", "Item_2x4_96x192", 96, 192, new RectInt(0, 0, 96, 192), 4, 48, "item");
        add("02_Skill", "Skill_icon64_in_slot72", 72, 72, new RectInt(4, 4, 64, 64), 3, 0, "slot");
        add("03_Buff_Debuff", "Buff_icon40_in_slot45", 45, 45, new RectInt(2, 2, 40, 40), 2, 0, "buff");
        add("03_Buff_Debuff", "Debuff_icon40_in_slot45", 45, 45, new RectInt(2, 2, 40, 40), 2, 0, "debuff");
        add("04_Menu_Button", "Menu_icon48_in_button64", 64, 64, new RectInt(8, 8, 48, 48), 4, 0, "menu");
        add("05_Rune", "Rune_96x96", 96, 96, new RectInt(0, 0, 96, 96), 4, 0, "rune");
        add("05_Rune", "Rune_Socketed_96x96", 96, 96, new RectInt(0, 0, 96, 96), 4, 0, "rune");
        add("06_Inline", "Inline_24x24", 24, 24, new RectInt(0, 0, 24, 24), 1, 0, "");
        add("06_Inline", "Inline_16x16", 16, 16, new RectInt(0, 0, 16, 16), 1, 0, "");
        return L;
    }

    static Color32[] Blank(int w, int h) { return new Color32[w * h]; }

    static void RectOutline(Color32[] px, int w, int h, RectInt r, int inset, Color32 c)
    {
        int x0 = r.x + inset, y0 = r.y + inset, x1 = r.x + r.width - 1 - inset, y1 = r.y + r.height - 1 - inset;
        if (x1 <= x0 || y1 <= y0) return;
        for (int x = x0; x <= x1; x++) { px[y0 * w + x] = c; px[y1 * w + x] = c; }
        for (int y = y0; y <= y1; y++) { px[y * w + x0] = c; px[y * w + x1] = c; }
    }

    static Color32[] FrameRef(IconSample s)
    {
        int w = s.w, h = s.h;
        switch (s.frame)
        {
            case "item": return Draw(new Spec { w = w, h = h, r = 3, ow = 1, style = "", top = C(36, 46, 70, 235), bot = C(30, 38, 60, 235), outline = C(92, 112, 156) });
            case "slot": return Draw(new Spec { w = w, h = h, r = 9, ow = 2, style = "", top = C(26, 29, 37), bot = C(20, 23, 30), outline = C(88, 96, 118) });
            case "buff": return Draw(new Spec { w = w, h = h, r = 6, ow = 2, style = "", top = C(24, 36, 28), bot = C(20, 30, 24), outline = C(90, 200, 110) });
            case "debuff": return Draw(new Spec { w = w, h = h, r = 6, ow = 2, style = "", top = C(40, 24, 24), bot = C(32, 20, 20), outline = C(220, 90, 90) });
            case "menu": return Draw(new Spec { w = w, h = h, r = 10, ow = 2, style = "hi", top = C(78, 87, 110), bot = C(56, 63, 82), outline = C(140, 152, 178) });
            case "rune": return Draw(new Spec { w = w, h = h, r = 12, ow = 2, style = "", top = C(24, 27, 34), bot = C(20, 23, 30), outline = C(62, 68, 86) });
        }
        return Blank(w, h);
    }

    [MenuItem("Tools/UI/Build Icon Template PSD")]
    public static void BuildIconTemplateMenu() { Debug.Log(BuildIconTemplate()); }

    public static string BuildIconTemplate()
    {
        var samples = IconSamples();
        int sheetW = 1100, margin = 40, x0 = margin, y0 = margin, rowH = 0; string lastGroup = null;
        var placed = new List<(IconSample s, int x, int y)>();
        foreach (var s in samples)
        {
            if (lastGroup != null && s.group != lastGroup) { x0 = margin; y0 += rowH + margin; rowH = 0; }
            lastGroup = s.group;
            if (x0 + s.w + margin > sheetW) { x0 = margin; y0 += rowH + margin; rowH = 0; }
            placed.Add((s, x0, y0));
            x0 += s.w + margin; rowH = Math.Max(rowH, s.h);
        }
        int sheetH = Math.Max(600, y0 + rowH + margin);

        var root = new Node { name = "root" };
        foreach (var (s, px0, py0) in placed)
        {
            if (!root.sub.TryGetValue(s.group, out var gNode)) { gNode = new Node { name = s.group }; root.sub[s.group] = gNode; root.items.Add(gNode); }
            var sNode = new Node { name = s.name }; gNode.items.Add(sNode); gNode.sub[s.name] = sNode;
            Layer Mk(Color32[] pix, string nm) { var L = ToLayer(pix, s.w, s.h, nm, s.group, px0, py0); L.folders = new[] { s.group, s.name }; return L; }

            if (s.frame != "") sNode.items.Add(Mk(FrameRef(s), "Frame_reference_(khoa)"));
            sNode.items.Add(Mk(Blank(s.w, s.h), $"ICON_VE_O_DAY_{s.icon.width}x{s.icon.height}"));
            var safe = Blank(s.w, s.h); RectOutline(safe, s.w, s.h, s.icon, s.safe, C(70, 220, 255, 200));
            sNode.items.Add(Mk(safe, $"Guide_vung_an_toan_{s.safe}px"));
            if (s.grid > 0)
            {
                var grid = Blank(s.w, s.h);
                for (int gx = 0; gx < s.w; gx += s.grid) for (int y = 0; y < s.h; y++) if (gx > 0) grid[y * s.w + gx] = C(255, 255, 255, 90);
                for (int gy = 0; gy < s.h; gy += s.grid) for (int x = 0; x < s.w; x++) if (gy > 0) grid[gy * s.w + x] = C(255, 255, 255, 90);
                sNode.items.Add(Mk(grid, $"Guide_luoi_o_{s.grid}px"));
            }
            var edge = Blank(s.w, s.h); RectOutline(edge, s.w, s.h, s.icon, 0, C(255, 70, 200, 220));
            sNode.items.Add(Mk(edge, $"Guide_bien_icon_{s.icon.width}x{s.icon.height}"));
        }

        int oldW = W, oldH = H; W = sheetW; H = sheetH;
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UI_Export/UI_Icon_Template.psd"));
        try { Directory.CreateDirectory(Path.GetDirectoryName(full)); WritePsd(full, root); }
        finally { W = oldW; H = oldH; }

        var md = new StringBuilder("# Chuan icon UI\n\nTemplate: UI_Export/UI_Icon_Template.psd (1 px = 1 px o 1080p; 1 o luoi = 48 px). Moi folder: Frame_reference (khoa), ICON_VE_O_DAY (ve vao day), cac Guide (an truoc khi xuat).\n\n| Loai | Khung | Vung icon | Vung an toan |\n|---|---|---|---|\n");
        foreach (var s in samples) md.AppendLine($"| {s.name} | {s.w}x{s.h} | {s.icon.width}x{s.icon.height} tai ({s.icon.x},{s.icon.y}) | {s.safe}px |");
        md.AppendLine("\nXuat: PNG nen trong suot, chi xuat layer ICON_VE_O_DAY (cat dung vung icon), Sprite Single, tat mipmap.\nItem chiem WxH o -> icon (W*48)x(H*48). Khung hiem/buff/debuff la sprite rieng, khong ve vao icon.\nDat ten: Icon_Item_<ten>, Icon_Skill_<ten>, Icon_Buff_<ten>, Icon_Menu_<ten>, Icon_Rune_<ten>.\nVe gap doi (x2) neu muon net hon roi thu nho khi xuat.\n");
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UI_Export/Icon_Spec.md")), md.ToString(), new UTF8Encoding(true));
        return $"{samples.Count} mau, canvas {sheetW}x{sheetH}, {full}";
    }
}
#endif
