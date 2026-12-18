using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// "Tâm trạng" ánh sáng của một scene: nắng, ambient, sương, hậu kỳ (Volume Profile), khoảng cách bóng.
/// Cố định theo scene (không chuyển cảnh, không ngày-đêm). Áp vào scene bằng Env_Look_Director.
/// Tạo mẫu: Env Manager > tab Look > "Tạo 3 preset mẫu".
/// </summary>
[CreateAssetMenu(menuName = "RAC/Environment/Look Profile", fileName = "Look_New")]
public class Env_Look_Profile : ScriptableObject
{
    [TextArea(2, 4)] public string description;

    [Header("Nắng (Directional Light)")]
    public Color sunColor = new Color(1f, 0.92f, 0.75f);
    [Min(0f)] public float sunIntensity = 2f;
    [Tooltip("x = góc nghiêng (pitch), y = hướng (yaw). Nắng thấp = bóng dài.")]
    public Vector2 sunAngle = new Vector2(48f, -35f);
    [Range(0f, 1f)] public float shadowStrength = 1f;
    [Tooltip("Khoảng cách bóng khi Play (m). Edit Mode không đổi để khỏi làm bẩn URP asset.")]
    public float shadowDistance = 45f;

    [Header("Ambient (Trilight)")]
    public Color ambientSky = new Color(0.42f, 0.52f, 0.62f);
    public Color ambientEquator = new Color(0.30f, 0.36f, 0.28f);
    public Color ambientGround = new Color(0.12f, 0.10f, 0.07f);

    [Header("Sương (Linear)")]
    public bool fog = true;
    public Color fogColor = new Color(0.6f, 0.7f, 0.62f);
    public float fogStart = 40f;
    public float fogEnd = 120f;

    [Header("Hậu kỳ")]
    [Tooltip("Volume Profile global: tonemapping, bloom, color, vignette...")]
    public VolumeProfile volume;
}
