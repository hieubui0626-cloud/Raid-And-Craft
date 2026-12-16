using UnityEngine;

/// <summary>
/// Cấu hình "cảm giác đánh" (A5): hit-stop, rung camera, nháy màu khi trúng đòn, âm thanh.
/// Đặt asset tên Combat_Feedback_Config trong một thư mục Resources: Combat_Feedback tự chạy khi vào game,
/// không cần kéo gì vào Scene. Xoá / bỏ tích Enabled = tắt toàn bộ.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Config/Combat Feedback", fileName = "Combat_Feedback_Config")]
public class Combat_Feedback_Config : ScriptableObject
{
    public const string ResourcePath = "Combat_Feedback_Config";

    [Tooltip("Tắt = không có hiệu ứng nào.")]
    public bool enabled = true;

    [Tooltip("Chỉ tạo hiệu ứng cho đòn có Player tham gia (Player đánh hoặc bị đánh). Tắt = cả quái đánh nhau.")]
    public bool onlyWhenPlayerInvolved = true;

    [Header("Hit-stop (khựng Animator của hai bên, KHÔNG đụng Time.timeScale)")]
    public bool hitStop = true;
    [Min(0f)] public float hitStopNormal = 0.04f;
    [Min(0f)] public float hitStopCritical = 0.08f;
    [Min(0f)] public float hitStopKill = 0.10f;
    [Tooltip("Tốc độ Animator trong lúc khựng (0 = đứng hẳn).")]
    [Range(0f, 1f)] public float hitStopSpeed = 0.05f;
    [Tooltip("Đòn mất ít hơn % máu tối đa của mục tiêu này thì không khựng (tránh khựng liên tục vì đòn nhỏ).")]
    [Range(0f, 20f)] public float hitStopMinDamagePercent = 1f;

    [Header("Rung camera")]
    public bool cameraShake = true;
    public Shake_Settings shakeOnHit = new Shake_Settings(0.06f, 0.10f);
    public Shake_Settings shakeOnCritical = new Shake_Settings(0.15f, 0.15f);
    public Shake_Settings shakeOnKill = new Shake_Settings(0.12f, 0.15f);
    public Shake_Settings shakeOnPlayerHurt = new Shake_Settings(0.20f, 0.20f);
    [Min(1f)] public float shakeFrequency = 30f;

    [Header("Nháy màu mục tiêu")]
    public bool hitFlash = true;
    public Color flashColor = new Color(1f, 0.55f, 0.55f, 1f);
    [Min(0f)] public float flashDuration = 0.08f;
    [Tooltip("Tên thuộc tính màu của shader (URP Lit = _BaseColor).")]
    public string colorProperty = "_BaseColor";

    [Header("VFX tại điểm trúng đòn")]
    [Tooltip("Tia chớp nhỏ dựng sẵn bằng Particle System (không cần asset). Có Hit Vfx Prefab thì dùng prefab thay.")]
    public bool builtInHitSpark = true;
    public Color sparkColor = new Color(1f, 0.9f, 0.6f, 1f);
    [Min(1)] public int sparkCount = 10;
    [Min(0.01f)] public float sparkSize = 0.12f;
    [Tooltip("Material cho tia chớp dựng sẵn (trống = shader URP Particles/Unlit). Gán nếu bản Build không hiện tia.")]
    public Material sparkMaterial;
    [Tooltip("Prefab VFX (VFX Graph / Particle System) cho đòn thường. Trống = tia chớp dựng sẵn.")]
    public GameObject hitVfxPrefab;
    [Tooltip("Prefab VFX cho chí mạng (ví dụ shockwave VFX Graph). Trống = như đòn thường.")]
    public GameObject criticalVfxPrefab;
    [Tooltip("Prefab VFX cho đòn kết liễu. Trống = như đòn thường.")]
    public GameObject killVfxPrefab;
    [Min(0.1f)] public float vfxLifetime = 2f;

    [Header("Vignette máu thấp / chết (URP Post Processing)")]
    public bool healthVignette = true;
    public Color vignetteColor = new Color(0.55f, 0f, 0f, 1f);
    [Tooltip("Máu dưới tỉ lệ này mới bắt đầu đỏ (0.6 = 60%).")]
    [Range(0.1f, 1f)] public float vignetteStartHealth = 0.6f;
    [Tooltip("Độ đậm vignette khi máu gần 0.")]
    [Range(0f, 1f)] public float vignetteMaxIntensity = 0.55f;
    [Tooltip("Nháy thêm mỗi lần Player bị trúng đòn (tắt dần).")]
    [Range(0f, 0.5f)] public float vignetteHurtPulse = 0.15f;
    [Min(0.01f)] public float vignettePulseFade = 0.4f;
    [Tooltip("Khi chết: màn hình xám (Saturation -100) và tối dần trong thời gian này (giây).")]
    [Min(0.01f)] public float deathFadeTime = 1.2f;
    [Range(-5f, 0f)] public float deathExposure = -1.5f;

    [Header("Âm thanh (mỗi loại nhiều clip, chọn ngẫu nhiên)")]
    public AudioClip[] hitClips;
    public AudioClip[] criticalClips;
    public AudioClip[] blockClips;
    public AudioClip[] missClips;
    public AudioClip[] killClips;
    public AudioClip[] playerHurtClips;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Range(0f, 0.3f)] public float pitchVariation = 0.08f;
    [Tooltip("0 = âm 2D (nghe như nhau mọi nơi), 1 = 3D theo vị trí.")]
    [Range(0f, 1f)] public float spatialBlend = 0.3f;
}

[System.Serializable]
public struct Shake_Settings
{
    [Min(0f)] public float amplitude;
    [Min(0f)] public float duration;
    public Shake_Settings(float amplitude, float duration) { this.amplitude = amplitude; this.duration = duration; }
}
