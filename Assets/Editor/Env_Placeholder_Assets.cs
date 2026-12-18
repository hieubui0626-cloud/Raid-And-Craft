using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sinh asset placeholder cho scene thử môi trường (texture procedural, mesh, material, prefab, cookie, volume profile).
/// Chỉ để đo hiệu năng / thử shader khi chưa có asset thật. Ghi đè mỗi lần Build (đường dẫn giữ nguyên).
/// </summary>
public static class Env_Placeholder_Assets
{
    public class Result
    {
        public List<GameObject> rocks = new List<GameObject>();
        public List<GameObject> plants = new List<GameObject>();
        public List<GameObject> grass = new List<GameObject>();
        public List<GameObject> trees = new List<GameObject>();
        public Material groundMat, torchMat;
        public Texture2D mossTex;
    }

    public static Result EnsureAll(string dir)
    {
        var r = new Result();
        Shader moss = Shader.Find("RAC/Env/Lit_Moss");
        Shader fol = Shader.Find("RAC/Env/Foliage_Wind");
        if (moss == null || fol == null) Debug.LogError("[Env Test] Shader RAC/Env/* chưa compile được - xem Console.");

        // ---- Textures ----
        var rockAlb = SaveTex(dir, "T_Env_Test_Rock_Albedo", 512, 512, (u, v) =>
        {
            float h = Fbm(u * 6f, v * 6f, 5);
            float c = Mathf.Lerp(0.32f, 0.58f, h);
            return new Color(c * 1.02f, c, c * 0.93f, 1f);
        }, srgb: true);
        var rockN = SaveNormal(dir, "T_Env_Test_Rock_Normal", 512, (u, v) => Fbm(u * 6f, v * 6f, 5), 3f);
        var rockMask = SaveTex(dir, "T_Env_Test_Rock_Mask", 256, 256, (u, v) =>
        {
            float h = Fbm(u * 6f, v * 6f, 4);
            return new Color(0f, Mathf.Lerp(0.6f, 1f, h), 0f, Mathf.Lerp(0.15f, 0.35f, h));
        }, srgb: false);

        var groundAlb = SaveTex(dir, "T_Env_Test_Ground_Albedo", 1024, 1024, (u, v) =>
        {
            float h = Fbm(u * 8f, v * 8f, 5);
            float g = Fbm(u * 3f + 7f, v * 3f + 3f, 4);
            Color dirt = Color.Lerp(new Color(0.28f, 0.2f, 0.13f), new Color(0.42f, 0.32f, 0.2f), h);
            Color grassC = Color.Lerp(new Color(0.16f, 0.24f, 0.08f), new Color(0.27f, 0.34f, 0.12f), h);
            Color c = Color.Lerp(dirt, grassC, Mathf.SmoothStep(0.45f, 0.65f, g));
            // lá rụng lốm đốm
            float leaf = Fbm(u * 40f, v * 40f, 2);
            if (leaf > 0.72f) c = Color.Lerp(c, new Color(0.45f, 0.28f, 0.1f), 0.6f);
            c.a = 1f;
            return c;
        }, srgb: true);
        var groundN = SaveNormal(dir, "T_Env_Test_Ground_Normal", 512, (u, v) => Fbm(u * 8f, v * 8f, 5), 2f);

        r.mossTex = SaveTex(dir, "T_Env_Test_Moss_Albedo", 256, 256, (u, v) =>
        {
            float h = Fbm(u * 10f, v * 10f, 4);
            return new Color(Mathf.Lerp(0.6f, 1f, h), Mathf.Lerp(0.7f, 1f, h), Mathf.Lerp(0.5f, 0.9f, h), 1f);
        }, srgb: true);

        var barkAlb = SaveTex(dir, "T_Env_Test_Bark_Albedo", 256, 512, (u, v) =>
        {
            float s = Fbm(u * 12f, v * 2f, 4);
            float ring = Mathf.Abs(Mathf.Sin(v * 60f)) * 0.15f;
            float c = Mathf.Lerp(0.22f, 0.42f, s) - ring * 0.5f;
            return new Color(c * 1.1f, c * 0.95f, c * 0.75f, 1f);
        }, srgb: true);

        var fernTex = SaveTex(dir, "T_Env_Test_Fern", 256, 512, FernPixel, srgb: true, alpha: true);
        var grassTex = SaveTex(dir, "T_Env_Test_Grass", 256, 256, GrassPixel, srgb: true, alpha: true);
        var palmTex = SaveTex(dir, "T_Env_Test_PalmFrond", 256, 512, PalmPixel, srgb: true, alpha: true);

        // ---- Materials ----
        var rockMat = Mat(dir, "Mat_Env_Test_Rock", moss, rockAlb, rockN, rockMask, false, mossOn: true);
        r.groundMat = Mat(dir, "Mat_Env_Test_Ground", moss, groundAlb, groundN, null, false, mossOn: false, tiling: 3f);
        var barkMat = Mat(dir, "Mat_Env_Test_Bark", moss, barkAlb, null, null, false, mossOn: true);
        var fernMat = Mat(dir, "Mat_Env_Test_Fern", fol, fernTex, null, null, true);
        var grassMat = Mat(dir, "Mat_Env_Test_Grass", fol, grassTex, null, null, true);
        var palmMat = Mat(dir, "Mat_Env_Test_Palm", fol, palmTex, null, null, true);

        r.torchMat = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/Mat_Env_Test_TorchFlame.mat");
        if (r.torchMat == null)
        {
            r.torchMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(r.torchMat, $"{dir}/Mat_Env_Test_TorchFlame.mat");
        }
        r.torchMat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f));
        r.torchMat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.12f) * 6f);
        r.torchMat.EnableKeyword("_EMISSION");
        r.torchMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        r.torchMat.enableInstancing = true;
        EditorUtility.SetDirty(r.torchMat);

        // ---- Meshes + prefabs ----
        for (int i = 0; i < 3; i++)
        {
            var mesh = SaveMesh(dir, $"M_Env_Test_Rock_{(char)('A' + i)}", RockMesh(i * 17 + 3, i == 2 ? 1.6f : 1f));
            r.rocks.Add(Prefab(dir, $"Env_Test_Rock_{(char)('A' + i)}", mesh, rockMat));
        }
        for (int i = 0; i < 2; i++)
        {
            var mesh = SaveMesh(dir, $"M_Env_Test_Fern_{(char)('A' + i)}", FernMesh(6 + i * 3, 0.8f + i * 0.35f, i));
            r.plants.Add(Prefab(dir, $"Env_Test_Fern_{(char)('A' + i)}", mesh, fernMat, castShadow: true));
        }
        {
            var mesh = SaveMesh(dir, "M_Env_Test_Grass_A", GrassMesh());
            r.grass.Add(Prefab(dir, "Env_Test_Grass_A", mesh, grassMat, castShadow: false));
        }
        for (int i = 0; i < 2; i++)
        {
            float h = i == 0 ? 4.5f : 6f;
            var trunk = SaveMesh(dir, $"M_Env_Test_PalmTrunk_{(char)('A' + i)}", TrunkMesh(h, 0.16f, 0.6f + i * 0.4f));
            var crown = SaveMesh(dir, $"M_Env_Test_PalmCrown_{(char)('A' + i)}", PalmCrownMesh(9 + i * 2, 2.4f + i * 0.4f, i));
            r.trees.Add(PalmPrefab(dir, $"Env_Test_Palm_{(char)('A' + i)}", trunk, crown, barkMat, palmMat, h, 0.6f + i * 0.4f));
        }
        AssetDatabase.SaveAssets();
        return r;
    }

    // ==================================================================
    // Cookie bóng tán lá: trắng = nắng lọt qua, tối = bóng lá.
    public static Texture2D CanopyCookie(string dir)
    {
        return SaveTex(dir, "T_Env_Canopy_Cookie", 512, 512, (u, v) =>
        {
            float big = FbmTile(u, v, 4f, 4);
            float small = FbmTile(u + 0.37f, v + 0.11f, 16f, 3);
            float n = big * 0.7f + small * 0.3f;
            float light = Mathf.SmoothStep(0.42f, 0.56f, n);
            float c = Mathf.Lerp(0.22f, 1f, light);
            return new Color(c, c, c, c);
        }, srgb: false, repeat: true);
    }

    public static GameObject Torch(Material flameMat)
    {
        var root = new GameObject("Torch");
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(pole.GetComponent<Collider>());
        pole.transform.SetParent(root.transform);
        pole.transform.localPosition = new Vector3(0, 0.7f, 0);
        pole.transform.localScale = new Vector3(0.08f, 0.7f, 0.08f);
        var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(flame.GetComponent<Collider>());
        flame.transform.SetParent(root.transform);
        flame.transform.localPosition = new Vector3(0, 1.5f, 0);
        flame.transform.localScale = new Vector3(0.18f, 0.28f, 0.18f);
        flame.GetComponent<Renderer>().sharedMaterial = flameMat;
        flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var lg = new GameObject("Light");
        lg.transform.SetParent(root.transform);
        lg.transform.localPosition = new Vector3(0, 1.6f, 0);
        var l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.55f, 0.25f);
        l.range = 7f;
        l.intensity = 3.5f;
        l.shadows = LightShadows.None; // Immortal: đèn điểm không bóng
        return root;
    }

    public static VolumeProfile WolcenProfile(string dir)
    {
        var p = NewProfile($"{dir}/VP_Env_Test_Wolcen.asset");
        var tm = Add<Tonemapping>(p); tm.mode.Override(TonemappingMode.ACES);
        var bl = Add<Bloom>(p); bl.intensity.Override(0.5f); bl.threshold.Override(1.1f); bl.scatter.Override(0.6f);
        var ca = Add<ColorAdjustments>(p); ca.postExposure.Override(0.25f); ca.contrast.Override(18f); ca.saturation.Override(8f);
        var wb = Add<WhiteBalance>(p); wb.temperature.Override(12f); wb.tint.Override(-4f);
        var lgg = Add<LiftGammaGain>(p); lgg.lift.Override(new Vector4(1f, 1f, 1.02f, -0.03f));
        var vg = Add<Vignette>(p); vg.intensity.Override(0.32f); vg.smoothness.Override(0.45f);
        AssetDatabase.SaveAssets();
        return p;
    }

    public static VolumeProfile ImmortalProfile(string dir)
    {
        var p = NewProfile($"{dir}/VP_Env_Test_Immortal.asset");
        var tm = Add<Tonemapping>(p); tm.mode.Override(TonemappingMode.ACES);
        var bl = Add<Bloom>(p); bl.intensity.Override(0.9f); bl.threshold.Override(0.9f); bl.scatter.Override(0.7f);
        var ca = Add<ColorAdjustments>(p); ca.postExposure.Override(-0.2f); ca.contrast.Override(28f); ca.saturation.Override(-12f);
        ca.colorFilter.Override(new Color(0.85f, 0.95f, 1f));
        var wb = Add<WhiteBalance>(p); wb.temperature.Override(-10f);
        var vg = Add<Vignette>(p); vg.intensity.Override(0.45f); vg.smoothness.Override(0.5f);
        AssetDatabase.SaveAssets();
        return p;
    }

    private static VolumeProfile NewProfile(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        return p;
    }

    private static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    // ==================================================================
    // Pixel functions (u, v trong 0..1)
    private static Color FernPixel(float u, float v)
    {
        // lá dương xỉ: gân giữa dọc v, lá chét xiên 2 bên, thu nhỏ về ngọn
        float x = u - 0.5f;
        float widthAt = Mathf.Lerp(0.42f, 0.04f, v) * Mathf.SmoothStep(0f, 0.12f, v);
        float stem = Mathf.Abs(x) < 0.018f ? 1f : 0f;
        float period = 0.045f;
        float local = Mathf.Repeat(v - Mathf.Abs(x) * 0.55f, period) / period; // lá chét xiên
        float leaflet = (Mathf.Abs(x) < widthAt && local > 0.12f && local < 0.88f) ? 1f : 0f;
        float a = Mathf.Max(stem, leaflet);
        float shade = Mathf.Lerp(0.75f, 1.05f, local) * Mathf.Lerp(0.9f, 1.1f, v);
        var c = new Color(0.2f * shade, 0.36f * shade, 0.1f * shade, a);
        return c;
    }

    private static Color GrassPixel(float u, float v)
    {
        float a = 0f, shade = 1f;
        for (int i = 0; i < 9; i++)
        {
            float bx = 0.08f + i * 0.105f + Mathf.Sin(i * 3.7f) * 0.03f;
            float hgt = 0.55f + 0.4f * Mathf.Abs(Mathf.Sin(i * 1.9f));
            float bend = Mathf.Sin(i * 2.3f) * 0.08f * v * v;
            float w = 0.035f * (1f - v / hgt);
            if (v < hgt && Mathf.Abs(u - bx - bend) < w) { a = 1f; shade = Mathf.Lerp(0.6f, 1.15f, v / hgt); }
        }
        return new Color(0.22f * shade, 0.34f * shade, 0.1f * shade, a);
    }

    private static Color PalmPixel(float u, float v)
    {
        // lá cọ: sống lá giữa, nhiều lá chét dài mảnh rủ về 2 bên
        float x = u - 0.5f;
        float stem = Mathf.Abs(x) < 0.02f ? 1f : 0f;
        float widthAt = Mathf.Lerp(0.48f, 0.05f, v) * Mathf.SmoothStep(0f, 0.08f, v);
        float period = 0.028f;
        float local = Mathf.Repeat(v - Mathf.Abs(x) * 0.9f, period) / period;
        float leaflet = (Mathf.Abs(x) < widthAt && local > 0.25f && local < 0.75f) ? 1f : 0f;
        float a = Mathf.Max(stem, leaflet);
        float shade = Mathf.Lerp(0.8f, 1.1f, Mathf.Abs(x) * 2f);
        return new Color(0.24f * shade, 0.38f * shade, 0.12f * shade, a);
    }

    // ==================================================================
    // Noise
    private static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

    private static float Value(float x, float y, int period = 0)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int x1 = xi + 1, y1 = yi + 1;
        if (period > 0) { xi = Mod(xi, period); yi = Mod(yi, period); x1 = Mod(x1, period); y1 = Mod(y1, period); }
        float a = Hash(xi, yi), b = Hash(x1, yi), c = Hash(xi, y1), d = Hash(x1, y1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;

    private static float Fbm(float x, float y, int oct)
    {
        float s = 0, amp = 0.5f, norm = 0;
        for (int i = 0; i < oct; i++) { s += Value(x, y) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
        return s / norm;
    }

    /// <summary>Fbm lặp liền mạch (tileable) - dùng cho cookie Repeat.</summary>
    private static float FbmTile(float u, float v, float freq, int oct)
    {
        float s = 0, amp = 0.5f, norm = 0; int f = Mathf.RoundToInt(freq);
        for (int i = 0; i < oct; i++) { s += Value(u * f, v * f, f) * amp; norm += amp; f *= 2; amp *= 0.5f; }
        return s / norm;
    }

    // ==================================================================
    // Texture IO
    private static Texture2D SaveTex(string dir, string name, int w, int h, System.Func<float, float, Color> fn, bool srgb, bool alpha = false, bool repeat = true)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = fn((x + 0.5f) / w, (y + 0.5f) / h);
        t.SetPixels(px); t.Apply();
        string path = $"{dir}/{name}.png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.sRGBTexture = srgb;
        ti.alphaSource = alpha || !srgb ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = repeat && !alpha ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        if (alpha) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.4f; }
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D SaveNormal(string dir, string name, int size, System.Func<float, float, float> height, float strength)
    {
        var hs = new float[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) hs[y * size + x] = height((x + 0.5f) / size, (y + 0.5f) / size);
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = hs[y * size + Mod(x - 1, size)], r = hs[y * size + Mod(x + 1, size)];
                float d = hs[Mod(y - 1, size) * size + x], u = hs[Mod(y + 1, size) * size + x];
                var n = new Vector3((l - r) * strength * size / 64f, (d - u) * strength * size / 64f, 1f).normalized;
                px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        t.SetPixels(px); t.Apply();
        string path = $"{dir}/{name}.png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.NormalMap;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Mat(string dir, string name, Shader shader, Texture2D alb, Texture2D nrm, Texture2D mask, bool foliage, bool mossOn = false, float tiling = 1f)
    {
        string path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_BaseMap", alb);
        m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        m.SetTexture("_BumpMap", nrm);
        m.SetTexture("_MetallicGlossMap", mask);
        m.SetTexture("_OcclusionMap", mask);
        m.SetFloat("_Smoothness", mask != null ? 1f : (foliage ? 0.3f : 0.2f));
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_AlphaClip", foliage ? 1f : 0f);
        m.SetFloat("_Cutoff", 0.4f);
        if (m.HasProperty("_RacMoss"))
        {
            m.SetFloat("_RacMoss", mossOn ? 1f : 0f);
            if (mossOn) m.EnableKeyword("_RAC_MOSS"); else m.DisableKeyword("_RAC_MOSS");
        }
        Env_Lit_Shader_GUI.SyncKeywords(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Mesh SaveMesh(string dir, string name, Mesh mesh)
    {
        string path = $"{dir}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject Prefab(string dir, string name, Mesh mesh, Material mat, bool castShadow = true)
    {
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        var p = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return p;
    }

    private static GameObject PalmPrefab(string dir, string name, Mesh trunk, Mesh crown, Material bark, Material leaf, float height, float lean)
    {
        var go = new GameObject(name);
        var t = new GameObject("Trunk");
        t.transform.SetParent(go.transform, false);
        t.AddComponent<MeshFilter>().sharedMesh = trunk;
        t.AddComponent<MeshRenderer>().sharedMaterial = bark;
        var c = new GameObject("Crown");
        c.transform.SetParent(go.transform, false);
        c.transform.localPosition = new Vector3(lean, height, 0f);
        c.AddComponent<MeshFilter>().sharedMesh = crown;
        c.AddComponent<MeshRenderer>().sharedMaterial = leaf;
        var p = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return p;
    }

    // ==================================================================
    // Meshes
    private static Mesh RockMesh(int seed, float elong)
    {
        const int lon = 18, lat = 10;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float u = (float)x / lon, v = (float)y / lat;
                float th = u * Mathf.PI * 2f, ph = v * Mathf.PI;
                var d = new Vector3(Mathf.Sin(ph) * Mathf.Cos(th), -Mathf.Cos(ph), Mathf.Sin(ph) * Mathf.Sin(th));
                int xs = x == lon ? 0 : x; // khép đường nối
                float n = Fbm(xs * 0.35f + seed, y * 0.45f + seed * 0.7f, 3);
                float facet = Value(xs * 0.9f + seed * 3f, y * 0.9f) * 0.12f;
                float r = 0.5f * (0.75f + n * 0.5f + facet);
                var p = new Vector3(d.x * r * elong, d.y * r * 0.7f, d.z * r);
                if (p.y < -0.12f) p.y = -0.12f;
                verts.Add(p);
                uvs.Add(new Vector2(u * 2f, v));
            }
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = y * (lon + 1) + x;
                tris.Add(i); tris.Add(i + lon + 1); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + lon + 1); tris.Add(i + lon + 2);
            }
        return Build(verts, uvs, tris);
    }

    private static Mesh FernMesh(int fronds, float length, int seed)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int f = 0; f < fronds; f++)
        {
            float ang = (f + Hash(f, seed) * 0.5f) / fronds * Mathf.PI * 2f;
            float len = length * (0.75f + Hash(f, seed + 9) * 0.4f);
            float rise = 0.55f + Hash(f, seed + 3) * 0.35f;
            Strip(verts, uvs, tris, Vector3.zero, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), len, len * 0.32f, rise, 4);
        }
        return Build(verts, uvs, tris);
    }

    private static Mesh PalmCrownMesh(int fronds, float length, int seed)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int f = 0; f < fronds; f++)
        {
            float ang = (f + Hash(f, seed) * 0.4f) / fronds * Mathf.PI * 2f;
            float rise = 0.35f + Hash(f, seed + 5) * 0.25f;
            Strip(verts, uvs, tris, Vector3.zero, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), length, length * 0.38f, rise, 5, droop: 1.1f);
        }
        return Build(verts, uvs, tris);
    }

    /// <summary>Dải lá cong: đi theo dir, nhô lên theo rise rồi rủ xuống (droop).</summary>
    private static void Strip(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 origin, Vector3 dir, float len, float width, float rise, int segs, float droop = 0.8f)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        int start = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float t = (float)s / segs;
            float y = rise * len * t - droop * len * 0.6f * t * t;
            Vector3 c = origin + dir * (len * t) + Vector3.up * y;
            // lá hơi gập chữ V để nhìn từ trên không bị dẹt
            Vector3 fold = Vector3.up * width * 0.12f;
            verts.Add(c - side * width * 0.5f + fold); uvs.Add(new Vector2(0f, t));
            verts.Add(c + side * width * 0.5f + fold); uvs.Add(new Vector2(1f, t));
        }
        for (int s = 0; s < segs; s++)
        {
            int i = start + s * 2;
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
        }
    }

    private static Mesh GrassMesh()
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            float ang = i * Mathf.PI / 3f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 0.3f;
            int s = verts.Count;
            verts.Add(-d); verts.Add(d); verts.Add(d + Vector3.up * 0.45f); verts.Add(-d + Vector3.up * 0.45f);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
        }
        var m = Build(verts, uvs, tris);
        // normal hướng lên để bụi cỏ sáng đều như mặt đất
        var n = new Vector3[verts.Count];
        for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
        m.normals = n;
        return m;
    }

    private static Mesh TrunkMesh(float height, float radius, float lean)
    {
        const int sides = 8, rings = 8;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float rad = radius * Mathf.Lerp(1.5f, 0.8f, t);
            Vector3 c = new Vector3(lean * t * t, height * t, 0f);
            for (int s = 0; s <= sides; s++)
            {
                float a = (float)s / sides * Mathf.PI * 2f;
                verts.Add(c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
                uvs.Add(new Vector2((float)s / sides, t * 4f));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * (sides + 1) + s;
                tris.Add(i); tris.Add(i + sides + 1); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + sides + 1); tris.Add(i + sides + 2);
            }
        return Build(verts, uvs, tris);
    }

    private static Mesh Build(List<Vector3> v, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }
}
