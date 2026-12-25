using UnityEngine;

/// <summary>
/// Nỏ cổ tay: xoay thân trên cho nỏ thẳng hướng nhìn lúc ngắm và bắn. Đặt CÙNG GameObject với Animator.
/// Khi chạy, chân và hông theo clip chạy nên thân trên (và tay bắn) bị lệch khỏi hướng trong clip bắn.
/// Đọc hai curve dùng chung với súng hoả mai (Arquebus_Visual), có sẵn trong clip One_Hand_Attack_Wrist_Bow_Shoot
/// (Player_Animation_Import thêm vào):
///   Gun_Aim   1 = đang ngắm
///   Gun_Pitch góc ngẩng của nỏ trong clip (độ), giữ nguyên độ giật
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)] // sau các script chỉnh tư thế khác trong LateUpdate
[RequireComponent(typeof(Animator))]
public class Wrist_Bow_Visual : MonoBehaviour
{
    [Tooltip("Model nỏ trên cổ tay. Đang tắt thì script này không làm gì.")]
    [SerializeField] private GameObject bowModel;
    [Tooltip("Điểm trên nỏ, trục Z hướng ra trước.")]
    [SerializeField] private Transform pointer;
    [Tooltip("Xương xoay để chỉnh hướng ngắm (hai tay và đầu đi theo).")]
    [SerializeField] private Transform aimBone;
    [Tooltip("Góc chỉnh tối đa (độ).")]
    [Range(0f, 60f)] [SerializeField] private float maxAimCorrection = 40f;

    private static readonly int AimHash = Animator.StringToHash(Arquebus_Visual.AimParameter);
    private static readonly int PitchHash = Animator.StringToHash(Arquebus_Visual.PitchParameter);

    private Animator animator;
    private RuntimeAnimatorController cachedController;
    private bool hasParameters;

    private void Awake() => animator = GetComponent<Animator>();

    private void LateUpdate()
    {
        if (bowModel == null || pointer == null || aimBone == null) return;
        if (!bowModel.activeInHierarchy || !HasParameters()) return;

        float weight = Mathf.Clamp01(animator.GetFloat(AimHash));
        if (weight <= 0.001f) return;

        Vector3 target = transform.rotation * Quaternion.Euler(-animator.GetFloat(PitchHash), 0f, 0f) * Vector3.forward;
        Quaternion full = Quaternion.FromToRotation(pointer.forward, target);
        Quaternion step = Quaternion.RotateTowards(Quaternion.identity, full, maxAimCorrection);
        aimBone.rotation = Quaternion.Slerp(Quaternion.identity, step, weight) * aimBone.rotation;
    }

    private bool HasParameters()
    {
        if (animator.runtimeAnimatorController == cachedController) return hasParameters;
        cachedController = animator.runtimeAnimatorController;
        hasParameters = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.nameHash == AimHash) hasParameters = true;
        return hasParameters;
    }
}
