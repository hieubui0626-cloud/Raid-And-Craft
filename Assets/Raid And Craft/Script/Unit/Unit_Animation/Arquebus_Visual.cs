using UnityEngine;

/// <summary>
/// Súng hoả mai trên tay: phát khói ổ thuốc + lửa đầu nòng đúng khung hình nổ súng, hiện viên đạn trên tay lúc nạp.
/// Đặt CÙNG GameObject với Animator. Đọc các curve có sẵn trong clip Arquebus (tool Build Controller tự thêm tham số):
///   Gun_Fire  nhảy lên 1 ở khung nổ súng
///   Gun_Ball  1 = tay phải đang cầm viên đạn
///   Gun_Aim   1 = đang ngắm: xoay thân trên cho nòng thẳng hướng nhìn (layer chân / thân trộn nhau làm lệch khoảng 10 độ)
///   Gun_Pitch góc ngẩng của nòng trong clip (độ), giữ nguyên độ giật
/// Nghe curve chứ không nghe skill: hiệu ứng luôn khớp clip dù Action Speed nhanh / chậm.
/// Weapon_Animation_Switcher bật / tắt model súng (gunModel); tắt thì script này không làm gì.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(Animator))]
public class Arquebus_Visual : MonoBehaviour
{
    public const string FireParameter = "Gun_Fire";
    public const string BallParameter = "Gun_Ball";
    public const string AimParameter = "Gun_Aim";
    public const string PitchParameter = "Gun_Pitch";

    [SerializeField] private GameObject gunModel;
    [Tooltip("Viên đạn trong tay phải lúc nạp.")]
    [SerializeField] private GameObject ball;

    [Header("Ngắm")]
    [Tooltip("Đầu nòng, trục Z hướng ra trước.")]
    [SerializeField] private Transform muzzle;
    [Tooltip("Xương xoay để chỉnh hướng ngắm (cả hai tay, đầu và súng đi theo).")]
    [SerializeField] private Transform aimBone;
    [Tooltip("Góc chỉnh tối đa (độ).")]
    [Range(0f, 45f)] [SerializeField] private float maxAimCorrection = 25f;

    [Header("Hiệu ứng nổ súng")]
    [Tooltip("Mọi Particle System phát cùng lúc: lửa đầu nòng, khói đầu nòng, tia lửa, khói ổ thuốc.")]
    [SerializeField] private ParticleSystem[] fireEffects = new ParticleSystem[0];
    [Tooltip("Ánh chớp ở đầu nòng.")]
    [SerializeField] private Light flash;
    [Min(0f)] [SerializeField] private float flashIntensity = 6f;
    [Min(0.01f)] [SerializeField] private float flashTime = 0.09f;

    private static readonly int FireHash = Animator.StringToHash(FireParameter);
    private static readonly int BallHash = Animator.StringToHash(BallParameter);
    private static readonly int AimHash = Animator.StringToHash(AimParameter);
    private static readonly int PitchHash = Animator.StringToHash(PitchParameter);

    private Animator animator;
    private RuntimeAnimatorController cachedController;
    private bool hasParameters, wasFiring;
    private float flashLeft;

    /// <summary>Số lần đã nổ súng (debug / kiểm tra tự động).</summary>
    public int ShotCount { get; private set; }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (flash != null) flash.enabled = false;
    }

    private void OnDisable()
    {
        wasFiring = false;
        flashLeft = 0f;
        if (flash != null) flash.enabled = false;
    }

    private void LateUpdate()
    {
        bool active = gunModel != null && gunModel.activeInHierarchy && HasParameters();

        if (active) CorrectAim(); // trước Fire: lửa phải ra đúng hướng nòng đã chỉnh

        bool showBall = active && animator.GetFloat(BallHash) > 0.5f;
        if (ball != null && ball.activeSelf != showBall) ball.SetActive(showBall);

        bool firing = active && animator.GetFloat(FireHash) > 0.5f;
        if (firing && !wasFiring) Fire();
        wasFiring = firing;

        UpdateFlash();
    }

    private void CorrectAim()
    {
        if (muzzle == null || aimBone == null) return;
        float weight = Mathf.Clamp01(animator.GetFloat(AimHash));
        if (weight <= 0.001f) return;

        Vector3 target = transform.rotation * Quaternion.Euler(-animator.GetFloat(PitchHash), 0f, 0f) * Vector3.forward;
        Quaternion full = Quaternion.FromToRotation(muzzle.forward, target);
        Quaternion step = Quaternion.RotateTowards(Quaternion.identity, full, maxAimCorrection);
        aimBone.rotation = Quaternion.Slerp(Quaternion.identity, step, weight) * aimBone.rotation;
    }

    private void Fire()
    {
        ShotCount++;
        foreach (ParticleSystem effect in fireEffects)
        {
            if (effect == null) continue;
            // Sinh hạt NGAY bây giờ, khi nòng đã được chỉnh. Để tới lượt Particle System tự cập nhật (trước LateUpdate
            // khung sau) thì nòng đang ở tư thế chưa chỉnh, lửa / khói lệch khỏi đầu nòng.
            effect.Play(false);
            effect.Simulate(0.001f, false, false, false);
            effect.Play(false);
        }
        flashLeft = flashTime;
    }

    private void UpdateFlash()
    {
        if (flash == null) return;
        flashLeft = Mathf.Max(0f, flashLeft - Time.deltaTime);
        bool on = flashLeft > 0f;
        if (flash.enabled != on) flash.enabled = on;
        if (on) flash.intensity = flashIntensity * (flashLeft / flashTime);
    }

    private bool HasParameters()
    {
        if (animator.runtimeAnimatorController == cachedController) return hasParameters;
        cachedController = animator.runtimeAnimatorController;
        hasParameters = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.nameHash == FireHash) hasParameters = true;
        return hasParameters;
    }
}
