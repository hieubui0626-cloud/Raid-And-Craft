using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Áp một Env_Look_Profile vào scene: nắng, ambient, sương, Volume global. Đặt 1 cái / scene (tạo bằng tab Look của Env Manager).
/// Chạy cả Edit Mode để xem trước. Lưu ý: không dùng chung với preset Wolcen/Immortal của Env_Global_Settings
/// (để trống ô 'Sun' và Volume ở đó trong scene dùng Director để hai bên không ghi đè nhau).
/// Camera cần bật Post Processing thì mới thấy hậu kỳ.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Volume))]
public class Env_Look_Director : MonoBehaviour
{
    public Env_Look_Profile profile;
    [Tooltip("Để trống = tự tìm RenderSettings.sun hoặc Directional Light đầu tiên.")]
    public Light sun;
    public float volumePriority = 10f;

    private float savedShadowDistance = -1f;

    private void OnEnable() => Apply();
    private void OnValidate() { if (isActiveAndEnabled) Apply(); }

    private void OnDisable()
    {
        if (savedShadowDistance > 0f && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            urp.shadowDistance = savedShadowDistance;
        savedShadowDistance = -1f;
    }

    private Light FindSun()
    {
        if (sun != null) return sun;
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) return l;
        return null;
    }

    public void Apply()
    {
        var vol = GetComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = volumePriority;
        vol.weight = 1f;
        if (profile == null) { vol.sharedProfile = null; return; }
        vol.sharedProfile = profile.volume;

        var s = FindSun();
        if (s != null)
        {
            s.color = profile.sunColor;
            s.intensity = profile.sunIntensity;
            s.shadowStrength = profile.shadowStrength;
            s.transform.rotation = Quaternion.Euler(profile.sunAngle.x, profile.sunAngle.y, 0f);
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = profile.ambientSky;
        RenderSettings.ambientEquatorColor = profile.ambientEquator;
        RenderSettings.ambientGroundColor = profile.ambientGround;
        RenderSettings.fog = profile.fog;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = profile.fogColor;
        RenderSettings.fogStartDistance = profile.fogStart;
        RenderSettings.fogEndDistance = profile.fogEnd;

        if (Application.isPlaying && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            if (savedShadowDistance < 0f) savedShadowDistance = urp.shadowDistance;
            urp.shadowDistance = profile.shadowDistance;
        }
    }
}
