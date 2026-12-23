#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// Cong cu doc lai PSD da xuat: chup tung khung UI + tao bang thanh phan dung chung (gom layer giong het nhau).
public static partial class UI_PSD_Exporter
{
    static int R16(byte[] d, ref int p) { int v = (d[p] << 8) | d[p + 1]; p += 2; return v; }
    static long R32(byte[] d, ref int p) { long v = ((long)d[p] << 24) | ((long)d[p + 1] << 16) | ((long)d[p + 2] << 8) | d[p + 3]; p += 4; return v; }

    static void UnPackBits(byte[] src, int p, int len, byte[] dst, int dp, int dlen)
    {
        int end = p + len, o = 0;
        while (p < end && o < dlen)
        {
            int n = (sbyte)src[p++];
            if (n >= 0) { int c = n + 1; for (int i = 0; i < c && o < dlen; i++) dst[dp + o++] = src[p++]; }
            else if (n != -128) { int c = 1 - n; byte v = src[p++]; for (int i = 0; i < c && o < dlen; i++) dst[dp + o++] = v; }
        }
    }

    // Doc PSD 8-bit RGB, ho tro raw + RLE (PackBits), mask/extra channel bi bo qua. Giu nguyen thu tu layer.
    static List<Layer> ReadPsd(string path)
    {
        var d = File.ReadAllBytes(path);
        int p = 26; long n = R32(d, ref p); p += (int)n; n = R32(d, ref p); p += (int)n;
        R32(d, ref p); R32(d, ref p);
        int count = Math.Abs((short)R16(d, ref p));
        var recs = new List<(int top, int left, int bot, int right, int[] ids, int[] lens, string name, int type, bool vis)>();
        for (int i = 0; i < count; i++)
        {
            int top = (int)R32(d, ref p), left = (int)R32(d, ref p), bot = (int)R32(d, ref p), right = (int)R32(d, ref p);
            int ch = R16(d, ref p); var ids = new int[ch]; var lens = new int[ch];
            for (int c = 0; c < ch; c++) { ids[c] = (short)R16(d, ref p); lens[c] = (int)R32(d, ref p); }
            p += 10; // sig, key, opacity, clip
            bool vis = (d[p] & 2) == 0; p += 2; // flags + filler
            long ex = R32(d, ref p); int exEnd = p + (int)ex;
            int mlen = (int)R32(d, ref p); p += mlen;
            int blen = (int)R32(d, ref p); p += blen;
            int nl = d[p]; string name = Encoding.ASCII.GetString(d, p + 1, nl);
            int q = p + ((1 + nl + 3) / 4) * 4; int type = 0;
            while (q + 12 <= exEnd)
            {
                string key = Encoding.ASCII.GetString(d, q + 4, 4); int q2 = q + 8; long len = R32(d, ref q2);
                if (key == "lsct" || key == "lsdk") { int q3 = q2; type = (int)R32(d, ref q3); }
                if (key == "luni") { int q3 = q2; int cc = (int)R32(d, ref q3); name = Encoding.BigEndianUnicode.GetString(d, q3, cc * 2); }
                q = q2 + (((int)len + 1) & ~1); // block len duoc can chan (PS) hoac khong; thu chan chan
            }
            p = exEnd;
            recs.Add((top, left, bot, right, ids, lens, name, type == 1 ? 2 : type, vis));
        }
        var datas = new Layer[recs.Count];
        for (int i = 0; i < recs.Count; i++)
        {
            var r = recs[i];
            int w = r.right - r.left, h = r.bot - r.top;
            var L = (r.type == 0) ? new Layer { name = r.name, left = r.left, top = r.top, w = Math.Max(w, 0), h = Math.Max(h, 0), visible = r.vis } : null;
            if (L != null) { L.r = new byte[L.w * L.h]; L.g = new byte[L.w * L.h]; L.b = new byte[L.w * L.h]; L.a = new byte[L.w * L.h]; for (int k = 0; k < L.a.Length; k++) L.a[k] = 255; }
            for (int c = 0; c < r.ids.Length; c++)
            {
                int start = p, clen = r.lens[c];
                int comp = R16(d, ref p);
                if (L != null && L.w * L.h > 0)
                {
                    byte[] dst = r.ids[c] == 0 ? L.r : r.ids[c] == 1 ? L.g : r.ids[c] == 2 ? L.b : r.ids[c] == -1 ? L.a : null;
                    if (dst != null)
                    {
                        if (comp == 0) Buffer.BlockCopy(d, p, dst, 0, L.w * L.h);
                        else if (comp == 1)
                        {
                            int tp = p; int dp = p + 2 * L.h;
                            for (int row = 0; row < L.h; row++) { int rl = R16(d, ref tp); UnPackBits(d, dp, rl, dst, row * L.w, L.w); dp += rl; }
                        }
                    }
                }
                p = start + clen;
            }
            datas[i] = L;
        }
        var layers = new List<Layer>(); var stack = new List<string>();
        for (int i = recs.Count - 1; i >= 0; i--)
        {
            var r = recs[i];
            if (r.type == 2) stack.Add(r.name);
            else if (r.type == 3) { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); }
            else { datas[i].folders = stack.Count > 0 ? stack.ToArray() : new[] { "Root" }; layers.Insert(0, datas[i]); }
        }
        return layers;
    }

    static void Over(float[][] pr, Layer L, int ox, int oy, int cw)
    {
        for (int y = 0; y < L.h; y++)
            for (int x = 0; x < L.w; x++)
            {
                int o = y * L.w + x; float sa = L.a[o] / 255f; if (sa <= 0) continue;
                int dd = (oy + y) * cw + (ox + x);
                float da = pr[3][dd]; float oa = sa + da * (1 - sa);
                pr[0][dd] = (L.r[o] * sa + pr[0][dd] * da * (1 - sa)) / oa;
                pr[1][dd] = (L.g[o] * sa + pr[1][dd] * da * (1 - sa)) / oa;
                pr[2][dd] = (L.b[o] * sa + pr[2][dd] * da * (1 - sa)) / oa;
                pr[3][dd] = oa;
            }
    }

    // Chup khung hinh UI dung nhu dang hien thi (khong ep bat layer): ve cac canvas bang camera tam, hai nen den/trang de tach alpha.
    public static string CaptureFrame(string pngRel, Func<Canvas, bool> filter = null)
    {
        var canvases = new List<Canvas>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.gameObject.activeInHierarchy && (filter == null || filter(c))) canvases.Add(c);
        var snap = new Dictionary<Canvas, (RenderMode, Camera, float)>();
        foreach (var c in canvases) snap[c] = (c.renderMode, c.worldCamera, c.planeDistance);
        var camGo = new GameObject("__UIPSD_Cap") { hideFlags = HideFlags.HideAndDontSave };
        camGo.transform.position = new Vector3(0, -50000, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.nearClipPlane = 0.01f; cam.farClipPlane = 10; cam.cullingMask = ~0;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        Color32[] black, white;
        try
        {
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1; }
            Canvas.ForceUpdateCanvases();
            black = Render(cam, rt, tex, Color.black); white = Render(cam, rt, tex, Color.white);
        }
        finally
        {
            foreach (var kv in snap) if (kv.Key) { kv.Key.renderMode = kv.Value.Item1; kv.Key.worldCamera = kv.Value.Item2; kv.Key.planeDistance = kv.Value.Item3; }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(rt);
        }
        var px = new Color32[W * H];
        for (int i = 0; i < px.Length; i++)
        {
            int d = ((white[i].r - black[i].r) + (white[i].g - black[i].g) + (white[i].b - black[i].b)) / 3;
            float a = Mathf.Clamp01((255 - d) / 255f);
            // black[i] = mau * a (tren nen den) -> composite len nen xam 60: bk + 60*(1-a)
            px[i] = new Color32((byte)Mathf.Min(255, black[i].r + 60 * (1 - a)), (byte)Mathf.Min(255, black[i].g + 60 * (1 - a)), (byte)Mathf.Min(255, black[i].b + 60 * (1 - a)), 255);
        }
        tex.SetPixels32(px);
        File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", pngRel)), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        return canvases.Count + " canvas";
    }

    // Ve gop PSD (bat moi layer) ra PNG tren nen xam, theo kich thuoc canvas cw x ch.
    public static string PreviewPsd(string psdRel, string pngRel, int cw, int ch)
    {
        var layers = ReadPsd(Path.GetFullPath(Path.Combine(Application.dataPath, "..", psdRel)));
        var pr = new float[4][]; for (int c = 0; c < 4; c++) pr[c] = new float[cw * ch];
        foreach (var L in layers) Over(pr, L, L.left, L.top, cw);
        var px = new Color32[cw * ch];
        for (int y = 0; y < ch; y++)
            for (int x = 0; x < cw; x++)
            {
                int i = y * cw + x, o = (ch - 1 - y) * cw + x; float a = pr[3][i];
                px[o] = new Color32((byte)(pr[0][i] * a + 60 * (1 - a)), (byte)(pr[1][i] * a + 60 * (1 - a)), (byte)(pr[2][i] * a + 60 * (1 - a)), 255);
            }
        var tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false); tex.SetPixels32(px);
        File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", pngRel)), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        return layers.Count + " layer";
    }

    // Chup moi khung UI (moi folder muc 2) thanh PNG, ep hien tat ca layer. Tra ve bao cao.
    public static string ExportScreens(string psdRel, string outDirRel)
    {
        string psd = Path.GetFullPath(Path.Combine(Application.dataPath, "..", psdRel));
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outDirRel));
        Directory.CreateDirectory(outDir);
        var layers = ReadPsd(psd);
        var groups = new SortedDictionary<string, List<Layer>>();
        foreach (var L in layers)
        {
            string k = L.folders.Length >= 2 ? L.folders[0] + "__" + L.folders[1] : L.folders[0];
            if (!groups.ContainsKey(k)) groups[k] = new List<Layer>();
            groups[k].Add(L);
        }
        var sb = new StringBuilder();
        foreach (var kv in groups)
        {
            var pr = new float[4][]; for (int c = 0; c < 4; c++) pr[c] = new float[W * H];
            foreach (var L in kv.Value) Over(pr, L, L.left, L.top, W);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; int o = (H - 1 - y) * W + x; float a = pr[3][i];
                    px[o] = new Color32((byte)(pr[0][i] * a + 60 * (1 - a)), (byte)(pr[1][i] * a + 60 * (1 - a)), (byte)(pr[2][i] * a + 60 * (1 - a)), 255);
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); tex.SetPixels32(px);
            File.WriteAllBytes(Path.Combine(outDir, kv.Key + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            sb.AppendLine($"{kv.Key}.png ({kv.Value.Count} layer)");
        }
        return sb.ToString();
    }

    // Gom layer giong het nhau (cung kich thuoc + pixel) thanh bang thanh phan dung chung.
    public static string BuildComponentSheet(string psdRel, string outPsdRel, string manifestRel)
    {
        string psd = Path.GetFullPath(Path.Combine(Application.dataPath, "..", psdRel));
        var layers = ReadPsd(psd);
        var groups = new Dictionary<string, List<Layer>>();
        var order = new List<string>();
        using (var md5 = MD5.Create())
            foreach (var L in layers)
            {
                var buf = new byte[L.w * L.h * 4 + 8];
                Buffer.BlockCopy(L.r, 0, buf, 8, L.r.Length); // hash tren r,g,b,a noi tiep
                var all = new byte[L.w * L.h * 4];
                Buffer.BlockCopy(L.r, 0, all, 0, L.r.Length); Buffer.BlockCopy(L.g, 0, all, L.r.Length, L.g.Length);
                Buffer.BlockCopy(L.b, 0, all, L.r.Length * 2, L.b.Length); Buffer.BlockCopy(L.a, 0, all, L.r.Length * 3, L.a.Length);
                string key = L.w + "x" + L.h + "_" + BitConverter.ToString(md5.ComputeHash(all)).Replace("-", "");
                if (!groups.ContainsKey(key)) { groups[key] = new List<Layer>(); order.Add(key); }
                groups[key].Add(L);
            }
        var keys = new List<string>(order);
        keys.Sort((a, b) =>
        {
            int c = groups[b].Count.CompareTo(groups[a].Count);
            return c != 0 ? c : (groups[b][0].w * groups[b][0].h).CompareTo(groups[a][0].w * groups[a][0].h);
        });

        int sheetW = 4096, margin = 16, x0 = margin, y0 = margin, rowH = 0;
        var placed = new List<Layer>();
        var man = new StringBuilder("id,size,uses,first_use,other_uses\n");
        int idx = 0, shared = 0;
        foreach (var k in keys)
        {
            var g = groups[k]; var s = g[0];
            if (x0 + s.w + margin > sheetW) { x0 = margin; y0 += rowH + margin; rowH = 0; }
            var P = new Layer { left = x0, top = y0, w = s.w, h = s.h, r = s.r, g = s.g, b = s.b, a = s.a, visible = true };
            string leaf = s.name.Contains("/") ? s.name.Substring(s.name.LastIndexOf('/') + 1) : s.name;
            P.name = $"{idx:000}_x{g.Count}_{s.w}x{s.h}_{leaf}";
            P.folders = new[] { g.Count > 1 ? "Shared_used_2plus" : "Single_use" };
            if (g.Count > 1) shared++;
            placed.Add(P);
            x0 += s.w + margin; rowH = Math.Max(rowH, s.h);
            var uses = new List<string>(); foreach (var u in g) uses.Add(string.Join("/", u.folders) + "/" + u.name);
            man.AppendLine($"{idx:000},{s.w}x{s.h},{g.Count},\"{uses[0]}\",\"{string.Join(" | ", uses.GetRange(1, Math.Min(uses.Count - 1, 6)))}\"");
            idx++;
        }
        int sheetH = Math.Max(1080, y0 + rowH + margin);

        int oldW = W, oldH = H;
        W = sheetW; H = sheetH;
        try
        {
            var root = new Node { name = "root" };
            foreach (var L in placed)
            {
                var n = root;
                foreach (var f in L.folders)
                {
                    if (!n.sub.TryGetValue(f, out var child)) { child = new Node { name = f }; n.sub[f] = child; n.items.Add(child); }
                    n = child;
                }
                n.items.Add(L);
            }
            string outFull = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outPsdRel));
            WritePsd(outFull, root);
        }
        finally { W = oldW; H = oldH; }
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", manifestRel)), man.ToString(), new UTF8Encoding(true));
        return $"layers goc={layers.Count}, thanh phan duy nhat={keys.Count}, dung chung (>=2 lan)={shared}, sheet={sheetW}x{sheetH}";
    }
}
#endif
