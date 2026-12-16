using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Vignette đỏ theo máu của Player (URP Volume dựng bằng code, không cần asset):
///   máu dưới Vignette Start Health -> đỏ đậm dần tới Max Intensity khi gần 0;
///   mỗi lần bị trúng -> nháy thêm một nhịp;
///   chết -> màn hình xám (Saturation -100) và tối dần; hồi sinh -> trở lại bình thường.
/// Combat_Feedback tự thêm component này khi Config bật Health Vignette.
/// </summary>
public class Player_Health_Vignette : MonoBehaviour
{
    private const string PlayerTag = "Player";

    private Combat_Feedback_Config config;
    private Volume volume;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;

    private Character_Stats player;
    private float pulse;
    private float death; // 0..1

    public void Init(Combat_Feedback_Config cfg)
    {
        config = cfg;

        var go = new GameObject("Player_Health_Volume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        vignette = profile.Add<Vignette>(true);
        vignette.color.Override(cfg.vignetteColor);
        vignette.intensity.Override(0f);
        vignette.smoothness.Override(0.6f);
        vignette.rounded.Override(false);

        colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.saturation.Override(0f);
        colorAdjustments.postExposure.Override(0f);
        volume.sharedProfile = profile;
    }

    /// <summary>Nháy vignette (Combat_Feedback gọi khi Player bị trúng).</summary>
    public void Pulse()
    {
        if (config != null) pulse = Mathf.Max(pulse, config.vignetteHurtPulse);
    }

    private void Update()
    {
        if (config == null || vignette == null) return;

        if (player == null) FindPlayer();
        EnsureCameraPostProcessing();

        float dt = Time.unscaledDeltaTime;
        pulse = Mathf.MoveTowards(pulse, 0f, dt * config.vignetteHurtPulse / config.vignettePulseFade);

        float low = 0f;
        bool dead = false;
        if (player != null)
        {
            dead = player.IsDead;
            float max = player.MaxHealth;
            float ratio = max > 0f ? player.CurrentHealth / max : 1f;
            low = Mathf.Clamp01(1f - ratio / config.vignetteStartHealth); // 0 ở ngưỡng, 1 khi 0 máu
        }

        death = Mathf.MoveTowards(death, dead ? 1f : 0f, dt / (dead ? config.deathFadeTime : 0.3f));

        float intensity = low * low * config.vignetteMaxIntensity + pulse;
        intensity = Mathf.Lerp(intensity, Mathf.Max(intensity, config.vignetteMaxIntensity), death);
        vignette.intensity.value = Mathf.Clamp01(intensity);
        vignette.color.value = Color.Lerp(config.vignetteColor, Color.black, death);

        colorAdjustments.saturation.value = Mathf.Lerp(-40f * low * low, -100f, death);
        colorAdjustments.postExposure.value = Mathf.Lerp(0f, config.deathExposure, death);
    }

    private void FindPlayer()
    {
        GameObject go = GameObject.FindGameObjectWithTag(PlayerTag);
        if (go != null) player = go.GetComponent<Character_Stats>();
    }

    // Camera mỗi Scene là camera mới: bật Post Processing để Volume có tác dụng.
    private Camera lastCamera;
    private void EnsureCameraPostProcessing()
    {
        Camera cam = Camera.main;
        if (cam == null || cam == lastCamera) return;
        lastCamera = cam;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null) data.renderPostProcessing = true;
    }
}
