using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem;

/// <summary>
/// Thông số môi trường dùng chung cho shader RAC/Env/* (gió, rêu, ánh xuyên lá) + bóng nắng loang (light cookie)
/// + 2 preset nhìn: Wolcen (nắng, cỏ dày) và Immortal (tối, đuốc, cỏ thưa - nhẹ hơn).
/// Đặt 1 cái trong mỗi scene. Chạy cả trong Edit Mode để xem trước.
/// F10 (Play Mode): đổi preset để so FPS.
/// </summary>
[ExecuteAlways]
public class Env_Global_Settings : MonoBehaviour
{
    public enum Look_Preset { Wolcen, Immortal }

    [Header("Preset")]
    public Look_Preset preset = Look_Preset.Wolcen;
    [Tooltip("Phím đổi preset khi Play")]
    public Key togglePresetKey = Key.F10; // F9 đã dùng cho Combat FX Debug

    [Header("Gió (Foliage_Wind)")]
    public Vector2 windDirection = new Vector2(1f, 0.3f);
    [Range(0f, 0.3f)] public float windStrength = 0.06f;
    [Range(0f, 5f)] public float windSpeed = 1.4f;
    [Range(0f, 20f)] public float leafFlutter = 7f;
    [Tooltip("Độ cao (m, local) bắt đầu lắc - gốc cây dưới mức này đứng yên")]
    public float windStartHeight = 0.05f;

    [Header("Rêu (Lit_Moss)")]
    [Range(0f, 1f)] public float mossAmount = 0.55f;
    [Range(1f, 20f)] public float mossSharpness = 6f;
    [Tooltip("Lần lặp texture rêu trên 1 m")]
    public float mossTiling = 0.5f;
    [Tooltip("Kích thước mảng loang (1/m). Nhỏ = mảng to")]
    public float mossNoiseScale = 0.35f;
    public Color mossColor = new Color(0.32f, 0.42f, 0.16f);
    public Texture2D mossAlbedo;
    public Texture2D mossNormal;

    [Header("Lá")]
    [Range(0f, 2f)] public float translucency = 0.6f;
    [Range(0f, 2f)] public float translucencyTint = 1.2f;

    [Header("Bóng nắng loang (cookie)")]
    public Light sun;
    [Tooltip("Tốc độ trôi bóng tán lá (m/s) - giả tán cây đung đưa")]
    public Vector2 cookieDrift = new Vector2(0.15f, 0.05f);

    [Header("Preset - đối tượng bật/tắt")]
    [Tooltip("Cỏ/lá thêm cho preset Wolcen (tắt ở Immortal)")]
    public GameObject denseFoliageRoot;
    [Tooltip("Đuốc / đèn điểm cho preset Immortal")]
    public GameObject torchesRoot;
    public Volume wolcenVolume;
    public Volume immortalVolume;

    [Header("Preset - đèn")]
    public Color wolcenSunColor = new Color(1f, 0.93f, 0.8f);
    public float wolcenSunIntensity = 2.2f;
    public Color immortalSunColor = new Color(0.55f, 0.65f, 0.9f);
    public float immortalSunIntensity = 0.45f;
    public float wolcenShadowDistance = 45f;
    public float immortalShadowDistance = 30f;

    private static Texture2D s_flatNormal;
    private Vector2 cookieOffset;
    private float savedShadowDistance = -1f;

    private void OnEnable()
    {
        Push();
        ApplyPreset();
    }

    private void OnDisable()
    {
        // Trả shadow distance của URP asset về như cũ (asset là file dùng chung)
        if (savedShadowDistance > 0f && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            urp.shadowDistance = savedShadowDistance;
        savedShadowDistance = -1f;
    }

    private void OnValidate()
    {
        Push();
#if UNITY_EDITOR
        // SetActive không được gọi trong OnValidate -> hoãn 1 nhịp
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) ApplyPreset(); };
#endif
    }

    private void Update()
    {
        Push();

        if (Application.isPlaying && Keyboard.current != null && Keyboard.current[togglePresetKey].wasPressedThisFrame)
        {
            preset = preset == Look_Preset.Wolcen ? Look_Preset.Immortal : Look_Preset.Wolcen;
            ApplyPreset();
        }

        if (sun != null && sun.cookie != null && Application.isPlaying)
        {
            cookieOffset += cookieDrift * Time.deltaTime;
            var data = sun.GetComponent<UniversalAdditionalLightData>();
            if (data != null) data.lightCookieOffset = cookieOffset;
        }
    }

    /// <summary>Đẩy toàn bộ tham số global vào shader.</summary>
    public void Push()
    {
        Vector2 d = windDirection.sqrMagnitude > 0.0001f ? windDirection.normalized : Vector2.right;
        Shader.SetGlobalVector("_RAC_WindDir", new Vector4(d.x, 0f, d.y, 0f));
        Shader.SetGlobalVector("_RAC_WindParams", new Vector4(windStrength, windSpeed, leafFlutter, windStartHeight));

        Shader.SetGlobalVector("_RAC_MossParams", new Vector4(mossAmount, mossSharpness, mossTiling, mossNoiseScale));
        Shader.SetGlobalColor("_RAC_MossColor", mossColor);
        Shader.SetGlobalTexture("_RAC_MossMap", mossAlbedo != null ? mossAlbedo : Texture2D.whiteTexture);
        Shader.SetGlobalTexture("_RAC_MossNormal", mossNormal != null ? mossNormal : FlatNormal());

        Shader.SetGlobalVector("_RAC_FoliageParams", new Vector4(translucency, translucencyTint, 0f, 0f));
    }

    public void ApplyPreset()
    {
        bool wolcen = preset == Look_Preset.Wolcen;
        if (denseFoliageRoot != null) denseFoliageRoot.SetActive(wolcen);
        if (torchesRoot != null) torchesRoot.SetActive(!wolcen);
        if (wolcenVolume != null) wolcenVolume.weight = wolcen ? 1f : 0f;
        if (immortalVolume != null) immortalVolume.weight = wolcen ? 0f : 1f;
        if (sun != null)
        {
            sun.color = wolcen ? wolcenSunColor : immortalSunColor;
            sun.intensity = wolcen ? wolcenSunIntensity : immortalSunIntensity;
        }

        if (Application.isPlaying && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            if (savedShadowDistance < 0f) savedShadowDistance = urp.shadowDistance;
            urp.shadowDistance = wolcen ? wolcenShadowDistance : immortalShadowDistance;
        }
    }

    private static Texture2D FlatNormal()
    {
        if (s_flatNormal == null)
        {
            s_flatNormal = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "RAC_FlatNormal", hideFlags = HideFlags.HideAndDontSave };
            s_flatNormal.SetPixel(0, 0, new Color(0.5f, 0.5f, 1f, 1f));
            s_flatNormal.Apply();
        }
        return s_flatNormal;
    }
}
