using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Sương bụi (bake mask từ lối đi) và đèn đuốc cho Env Manager.</summary>
public static class Env_Look_Extras
{
    public const string DustObjectName = "Env_Dust";

    // ------------------------------------------------------------------ sương bụi
    /// <summary>Bake mask R (1 = trong lối đi, giảm dần về 0 ở 'softness' m ngoài mép) rồi tạo/cập nhật quad Env_Dust phủ Area của profile.</summary>
    public static string BuildDust(Env_Build_Profile profile, float softness, float density, int resolution = 256)
    {
        var field = Env_Scatter.BuildField(profile.pathObject);
        if (field.Empty) return $"Không tìm thấy mesh lối đi '{profile.pathObject}' trong scene đang mở.";
        var shader = Shader.Find("RAC/Env/Dust_Haze");
        if (shader == null) return "Không tìm thấy shader RAC/Env/Dust_Haze.";

        var a = profile.area;
        var tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
        var px = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                var w = new Vector2(a.xMin + a.width * (x + 0.5f) / resolution, a.yMin + a.height * (y + 0.5f) / resolution);
                float d = field.Signed(w);
                float m = d <= 0f ? 1f : Mathf.Clamp01(1f - d / Mathf.Max(softness, 0.01f));
                m = m * m * (3f - 2f * m);                                   // smoothstep cho mép mềm
                byte b = (byte)Mathf.RoundToInt(m * 255f);
                px[y * resolution + x] = new Color32(b, b, b, 255);
            }
        tex.SetPixels32(px); tex.Apply();

        string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(profile)).Replace('\\', '/');
        string scene = EditorSceneManager.GetActiveScene().name;
        string texPath = $"{dir}/Dust_Mask_{scene}.png";
        File.WriteAllBytes(texPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(texPath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.None;
        ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.maxTextureSize = 512;
        ti.SaveAndReimport();
        var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string matPath = $"{dir}/M_Dust_{scene}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
        mat.shader = shader; mat.SetTexture("_MaskTex", mask); mat.SetFloat("_Density", density);
        EditorUtility.SetDirty(mat);

        var go = Env_Scatter.FindPath(DustObjectName);
        if (go == null)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = DustObjectName;
            Object.DestroyImmediate(go.GetComponent<MeshCollider>());
            Undo.RegisterCreatedObjectUndo(go, "Env dust");
        }
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.position = new Vector3(a.center.x, profile.groundY + 0.25f, a.center.y);
        go.transform.localScale = new Vector3(a.width, a.height, 1f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return $"Đã bake sương bụi {resolution}px, mép mềm {softness} m, mật độ {density}. Object '{DustObjectName}' ở root scene.";
    }

    public static bool RemoveDust()
    {
        var go = Env_Scatter.FindPath(DustObjectName);
        if (go == null) return false;
        Undo.DestroyObjectImmediate(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return true;
    }

    // ------------------------------------------------------------------ đèn đuốc
    public static string CreateTorchPrefab(Env_Library lib)
    {
        Env_Library.EnsureFolder(Env_Look_Builder.Folder);
        string dir = lib.prefabFolder + "/Prop"; Env_Library.EnsureFolder(dir);
        var unlit = Shader.Find("Universal Render Pipeline/Unlit"); var lit = Shader.Find("Universal Render Pipeline/Lit");

        var glowMat = Mk(Env_Look_Builder.Folder + "/M_Env_Torch_Glow.mat", unlit, m => m.SetColor("_BaseColor", new Color(3.5f, 1.4f, 0.4f, 1f)));   // HDR: bloom bắt được
        var poleMat = Mk(Env_Look_Builder.Folder + "/M_Env_Torch_Pole.mat", lit, m => { m.SetColor("_BaseColor", new Color(0.22f, 0.15f, 0.09f)); m.SetFloat("_Smoothness", 0.15f); });

        var root = new GameObject("Env_Torch");
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.name = "Pole";
        Object.DestroyImmediate(pole.GetComponent<CapsuleCollider>());
        pole.transform.SetParent(root.transform, false); pole.transform.localPosition = new Vector3(0, 1.1f, 0); pole.transform.localScale = new Vector3(0.12f, 1.1f, 0.12f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
        var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere); glow.name = "Glow";
        Object.DestroyImmediate(glow.GetComponent<SphereCollider>());
        glow.transform.SetParent(root.transform, false); glow.transform.localPosition = new Vector3(0, 2.3f, 0); glow.transform.localScale = Vector3.one * 0.32f;
        var gr = glow.GetComponent<MeshRenderer>(); gr.sharedMaterial = glowMat; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lg = new GameObject("Light"); lg.transform.SetParent(root.transform, false); lg.transform.localPosition = new Vector3(0, 2.5f, 0);
        var l = lg.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.22f); l.intensity = 10f; l.range = 12f; l.shadows = LightShadows.None;
        var fl = root.AddComponent<Env_Light_Flicker>(); fl.target = l;

        string path = dir + "/Env_Torch.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        var e = Env_Asset_Pipeline.Measure(lib, path, Env_Category.Prop, "torch,light", Vector2.one, "Look");
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return e != null ? "Đã tạo prefab đuốc (Point Light ấm 11 m, không đổ bóng, nhấp nháy) và đăng ký vào Thư viện: category Prop, tag torch." : "Tạo prefab đuốc thất bại.";
    }

    static Material Mk(string path, Shader s, System.Action<Material> set)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
        m.shader = s; set(m); EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Thêm layer rải đuốc dọc mép lối đi vào profile (nếu chưa có).</summary>
    public static void AddTorchLayer(Env_Build_Profile p)
    {
        if (p.layers.Exists(l => l.name == "Duoc")) return;
        p.layers.Add(new Env_Layer
        {
            name = "Duoc", category = Env_Category.Prop, tags = "torch", count = 10, scale = new Vector2(1f, 1f),
            distanceFromPath = new Vector2(0.4f, 1.6f), farDensity = 1f, spacing = 12f, seed = 31, randomYaw = false
        });
        EditorUtility.SetDirty(p);
    }
}
