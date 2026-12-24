using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Nâng cấp mưa: vệt mưa có texture mờ dần, lớp mưa bụi, gợn nước và giọt bắn trên đất.
/// W01_V61_Builder gọi khi tạo scene; Scene đã có sẵn thì chạy menu RAC/Environment/Nâng cấp mưa (Scene đang mở).
/// Chạy lại được: lớp con và material được cập nhật, không nhân đôi.
/// </summary>
public static class W01_Rain_Builder
{
    const string Dir = "Assets/Raid And Craft/Visual/Environment/FX";

    [MenuItem("RAC/Environment/Nâng cấp mưa (Scene đang mở)")]
    static void ApplyToOpenScene()
    {
        var follow = Object.FindFirstObjectByType<Env_Camera_Follow_FX>();
        if (follow == null) { Debug.LogError("[W01_Rain_Builder] Scene không có object mưa (Env_Camera_Follow_FX)."); return; }
        Apply(follow.GetComponent<ParticleSystem>());
        EditorSceneManager.MarkSceneDirty(follow.gameObject.scene);
    }

    public static void Apply(ParticleSystem rain)
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Raid And Craft/Visual/Environment", "FX");

        Material baseMat = rain.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        // Stretch billboard: trục U của texture chạy dọc theo hướng rơi.
        Texture2D streakTex = Texture("T_Rain_Streak", 128, 8, (u, v) => Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f) * Soft(v));
        Texture2D ringTex = Texture("T_Rain_Ripple", 64, 64, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.14f);
        });
        Texture2D dotTex = Texture("T_Rain_Drop", 32, 32, (u, v) => Soft(u) * Soft(v));

        Material streak = Mat("M_Rain_Streak", baseMat, streakTex, new Color(0.6f, 0.74f, 0.95f, 0.34f));
        Material ripple = Mat("M_Rain_Ripple", baseMat, ringTex, new Color(0.75f, 0.87f, 1f, 0.75f));
        Material drop = Mat("M_Rain_Drop", baseMat, dotTex, new Color(0.8f, 0.9f, 1f, 1f));

        // Lớp chính: hạt to nhỏ, sáng tối và tốc độ khác nhau để không thành các vạch đều.
        Fall(rain, streak, 1500f, 1400, new Vector2(0.012f, 0.028f), new Vector2(-19f, -15f), 0.035f);
        // Lớp mưa bụi mảnh, mờ, chậm hơn: tạo chiều sâu.
        ParticleSystem mist = Child(rain, "Rain_Mist");
        mist.transform.localPosition = Vector3.zero;
        Fall(mist, streak, 900f, 800, new Vector2(0.006f, 0.011f), new Vector2(-14f, -11f), 0.022f);
        var mistMain = mist.main;
        mistMain.startColor = new Color(1f, 1f, 1f, 0.45f);

        ParticleSystem ripples = Child(rain, "Rain_Ripples");
        Burst(ripples, ripple, 300);
        var m = ripples.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.5f);
        var grow = ripples.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1f));
        Fade(ripples);
        ripples.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

        ParticleSystem droplets = Child(rain, "Rain_Droplets");
        Burst(droplets, drop, 350);
        var dm = droplets.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
        dm.gravityModifier = 1f;
        Fade(droplets);

        var splash = rain.GetComponent<Env_Rain_Splash>();
        if (splash == null) splash = rain.gameObject.AddComponent<Env_Rain_Splash>();
        var so = new SerializedObject(splash);
        so.FindProperty("ripples").objectReferenceValue = ripples;
        so.FindProperty("droplets").objectReferenceValue = droplets;
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    static void Fall(ParticleSystem ps, Material mat, float rate, int max, Vector2 size, Vector2 speedY, float velocityScale)
    {
        var main = ps.main;
        main.startLifetime = 0.85f; main.startSpeed = 0f; main.maxParticles = max;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.35f), Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.loop = true; main.playOnAwake = true;
        var em = ps.emission; em.enabled = true; em.rateOverTime = rate;
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(28f, 0.5f, 24f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        // Ba trục phải cùng kiểu (Two Constants).
        vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f);
        vel.y = new ParticleSystem.MinMaxCurve(speedY.x, speedY.y);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        Renderer(ps, mat);
        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = velocityScale; pr.lengthScale = 1f;
    }

    // Hệ hạt chỉ nhận Emit từ Env_Rain_Splash.
    static void Burst(ParticleSystem ps, Material mat, int max)
    {
        var main = ps.main;
        main.startSpeed = 0f; main.maxParticles = max; main.loop = true; main.playOnAwake = true;
        main.startColor = Color.white; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        Renderer(ps, mat);
    }

    static void Renderer(ParticleSystem ps, Material mat)
    {
        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    static void Fade(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static ParticleSystem Child(ParticleSystem parent, string name)
    {
        Transform t = parent.transform.Find(name);
        if (t != null) return t.GetComponent<ParticleSystem>();
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    static float Soft(float t) => Mathf.Clamp01(Mathf.Sin(Mathf.PI * t));

    static Texture2D Texture(string name, int w, int h, Func<float, float, float> alpha)
    {
        string path = $"{Dir}/{name}.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha((x + 0.5f) / w, (y + 0.5f) / h)));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, Material source, Texture2D tex, Color color)
    {
        string path = $"{Dir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(source);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
