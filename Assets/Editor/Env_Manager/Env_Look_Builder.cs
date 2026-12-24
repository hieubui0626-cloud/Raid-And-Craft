using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Tạo 3 preset ánh sáng mẫu lấy cảm hứng từ Wolcen (tham chiếu không khí, không dùng asset của họ).</summary>
public static class Env_Look_Builder
{
    public const string Folder = "Assets/Raid And Craft/Visual/Environment/Look";

    static T Add<T>(VolumeProfile vp) where T : VolumeComponent
    {
        var c = vp.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, vp);
        return c;
    }

    static VolumeProfile MakeVolume(string name, Action<VolumeProfile> fill)
    {
        string path = $"{Folder}/{name}_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var vp = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(vp, path);
        fill(vp);
        EditorUtility.SetDirty(vp);
        return vp;
    }

    static Env_Look_Profile MakeProfile(string name, VolumeProfile vol, Action<Env_Look_Profile> set)
    {
        string path = $"{Folder}/{name}.asset";
        var p = AssetDatabase.LoadAssetAtPath<Env_Look_Profile>(path);
        if (p == null) { p = ScriptableObject.CreateInstance<Env_Look_Profile>(); AssetDatabase.CreateAsset(p, path); }
        set(p); p.volume = vol;
        EditorUtility.SetDirty(p);
        return p;
    }

    static void Post(VolumeProfile vp, float bloomInt, float bloomThr, float bloomScatter, float exposure, float contrast, float saturation,
                     Color filter, float temp, float tint, Vector4 shadows, Vector4 highlights, float vignette, float vignetteSmooth)
    {
        Add<Tonemapping>(vp).mode.Override(TonemappingMode.ACES);
        var bl = Add<Bloom>(vp); bl.intensity.Override(bloomInt); bl.threshold.Override(bloomThr); bl.scatter.Override(bloomScatter);
        var ca = Add<ColorAdjustments>(vp);
        ca.postExposure.Override(exposure); ca.contrast.Override(contrast); ca.saturation.Override(saturation); ca.colorFilter.Override(filter);
        var wb = Add<WhiteBalance>(vp); wb.temperature.Override(temp); wb.tint.Override(tint);
        var smh = Add<ShadowsMidtonesHighlights>(vp); smh.shadows.Override(shadows); smh.highlights.Override(highlights);
        var vg = Add<Vignette>(vp); vg.intensity.Override(vignette); vg.smoothness.Override(vignetteSmooth);
    }

    [MenuItem("RAC/Environment/Look/Tạo 3 preset mẫu")]
    public static void CreateDefaults()
    {
        Env_Library.EnsureFolder(Folder);

        // 1) Rừng nhiệt đới ban ngày: nắng ấm, bóng xanh lạnh, xanh bão hòa, sương mỏng (ảnh rừng ban ngày)
        var dayVol = MakeVolume("Look_Tropical_Day", vp => Post(vp, 0.35f, 1.1f, 0.6f, 0.3f, 10f, 4f, Color.white, 10f, -3f,
            new Vector4(0.92f, 1.0f, 1.08f, 0f), new Vector4(1.06f, 1.0f, 0.9f, 0f), 0.30f, 0.45f));
        MakeProfile("Look_Tropical_Day", dayVol, p =>
        {
            p.description = "Nắng ấm vàng, bóng xanh lạnh, cây xanh bão hòa, sương mỏng xanh nhạt. Gần ảnh rừng ban ngày.";
            p.sunColor = new Color(1f, 0.9f, 0.72f); p.sunIntensity = 2.0f; p.sunAngle = new Vector2(48f, -35f); p.shadowStrength = 1f; p.shadowDistance = 45f;
            p.ambientSky = new Color(0.42f, 0.52f, 0.62f); p.ambientEquator = new Color(0.30f, 0.36f, 0.28f); p.ambientGround = new Color(0.12f, 0.10f, 0.07f);
            p.fog = true; p.fogColor = new Color(0.62f, 0.72f, 0.64f); p.fogStart = 40f; p.fogEnd = 130f;
        });

        // 2) Ẩm ướt, âm u: nền tối xám, lá cam/xanh nổi (ảnh rừng thu)
        var wetVol = MakeVolume("Look_Overcast_Wet", vp => Post(vp, 0.30f, 1.0f, 0.6f, 0.3f, 10f, -22f, new Color(0.92f, 0.96f, 1f), -8f, 0f,
            new Vector4(0.90f, 1.0f, 1.10f, 0f), new Vector4(1.10f, 1.0f, 0.85f, 0f), 0.36f, 0.5f));
        MakeProfile("Look_Overcast_Wet", wetVol, p =>
        {
            p.description = "Trời âm u, nền tối xám, bóng mềm, điểm nhấn ấm trên lá cam. Gần ảnh rừng thu ẩm ướt.";
            p.sunColor = new Color(0.78f, 0.84f, 0.95f); p.sunIntensity = 1.8f; p.sunAngle = new Vector2(60f, 20f); p.shadowStrength = 0.6f; p.shadowDistance = 40f;
            p.ambientSky = new Color(0.55f, 0.60f, 0.68f); p.ambientEquator = new Color(0.38f, 0.40f, 0.42f); p.ambientGround = new Color(0.16f, 0.15f, 0.14f);
            p.fog = true; p.fogColor = new Color(0.30f, 0.33f, 0.36f); p.fogStart = 30f; p.fogEnd = 90f;
        });

        // 3) Tối, đuốc: bloom mạnh quanh nguồn sáng (ảnh đấu trường tối)
        var torchVol = MakeVolume("Look_Ruins_Torch", vp => Post(vp, 0.9f, 0.85f, 0.7f, 0.5f, 12f, -8f, Color.white, -6f, 0f,
            new Vector4(0.85f, 0.95f, 1.10f, 0f), new Vector4(1.15f, 1.0f, 0.8f, 0f), 0.4f, 0.5f));
        MakeProfile("Look_Ruins_Torch", torchVol, p =>
        {
            p.description = "Tối, ánh trăng xanh yếu, đuốc và phép là nguồn sáng chính (thêm Point Light ấm). Gần ảnh đấu trường.";
            p.sunColor = new Color(0.55f, 0.65f, 0.9f); p.sunIntensity = 1.3f; p.sunAngle = new Vector2(55f, -40f); p.shadowStrength = 0.8f; p.shadowDistance = 30f;
            p.ambientSky = new Color(0.30f, 0.38f, 0.55f); p.ambientEquator = new Color(0.22f, 0.25f, 0.34f); p.ambientGround = new Color(0.10f, 0.09f, 0.09f);
            p.fog = true; p.fogColor = new Color(0.10f, 0.12f, 0.16f); p.fogStart = 20f; p.fogEnd = 70f;
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Env] Đã tạo 3 preset Look trong " + Folder);
    }

    /// <summary>Preset đêm mưa lạnh cho W_0-1: tối, ngả xanh lam, sương gần, chỗ sáng là ma trơi / phép. Đã có thì giữ nguyên bản bạn chỉnh.</summary>
    public static Env_Look_Profile GetOrCreateNightRain()
    {
        const string name = "Look_Night_Rain_Cold";
        var existing = AssetDatabase.LoadAssetAtPath<Env_Look_Profile>($"{Folder}/{name}.asset");
        if (existing != null) return existing;
        Env_Library.EnsureFolder(Folder);
        var vol = MakeVolume(name, vp => Post(vp, 0.8f, 0.9f, 0.7f, 0.35f, 14f, -18f, new Color(0.86f, 0.94f, 1f), -18f, 0f,
            new Vector4(0.82f, 0.95f, 1.14f, 0f), new Vector4(0.92f, 1.0f, 1.10f, 0f), 0.4f, 0.5f));
        var p = MakeProfile(name, vol, x =>
        {
            x.description = "Đêm mưa trong rừng: ánh trăng xanh yếu, nền tối lạnh, sương gần. Nguồn sáng chính là ma trơi, đom đóm và phép.";
            x.sunColor = new Color(0.52f, 0.68f, 1f); x.sunIntensity = 1.1f; x.sunAngle = new Vector2(52f, -40f); x.shadowStrength = 0.8f; x.shadowDistance = 35f;
            x.ambientSky = new Color(0.22f, 0.32f, 0.48f); x.ambientEquator = new Color(0.15f, 0.21f, 0.30f); x.ambientGround = new Color(0.06f, 0.08f, 0.11f);
            x.fog = true; x.fogColor = new Color(0.05f, 0.08f, 0.13f); x.fogStart = 16f; x.fogEnd = 58f;
        });
        AssetDatabase.SaveAssets();
        return p;
    }

    /// <summary>Gắn profile vào scene đang mở (tạo Env_Look nếu chưa có). Trả về director.</summary>
    public static Env_Look_Director ApplyToScene(Env_Look_Profile profile)
    {
        var d = UnityEngine.Object.FindFirstObjectByType<Env_Look_Director>(FindObjectsInactive.Include);
        if (d == null)
        {
            var go = new GameObject("Env_Look");
            Undo.RegisterCreatedObjectUndo(go, "Env look");
            d = go.AddComponent<Env_Look_Director>();
        }
        Undo.RecordObject(d, "Env look");
        d.profile = profile;
        d.Apply();
        EditorUtility.SetDirty(d);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(d.gameObject.scene);
        return d;
    }
}
