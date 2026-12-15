using UnityEngine;

/// <summary>
/// Gửi vận tốc di chuyển sang Animator cho Blend Tree 2D (A1 Locomotion).
/// Đặt CÙNG GameObject với Animator (cạnh Skill_Animation_Driver).
///
/// Vận tốc đo bằng độ dời vị trí của gốc unit mỗi frame, nên đúng với MỌI cách di chuyển:
/// SetDestination (click), agent.Move (Cursor Anchor, Follow Cursor khi Channeling), knockback...
/// (NavMeshAgent.velocity KHÔNG tính agent.Move nên không dùng.)
///
/// Tham số Animator (thiếu cái nào thì bỏ qua cái đó):
///   Float MoveX           -1..1  sang phải (+) / trái (-) so với hướng nhìn
///   Float MoveZ           -1..1  tiến (+) / lùi (-) so với hướng nhìn
///   Float Move_Speed      0..1   độ lớn (0 = đứng yên)
///   Float Move_Anim_Speed >= 1   tua clip chạy khi unit chạy nhanh hơn Reference Run Speed
/// </summary>
[DisallowMultipleComponent]
public class Unit_Locomotion_Animator : MonoBehaviour
{
    [Tooltip("Gốc di chuyển (có NavMeshAgent). Trống = tự tìm NavMeshAgent ở cha, không có thì dùng root.")]
    [SerializeField] private Transform root;
    [SerializeField] private Animator animator;

    [Tooltip("Lấy Reference Run Speed từ đây. Trống = dùng ô bên dưới.")]
    [SerializeField] private Unit_Animation_Set animationSet;
    [Min(0.1f)] [SerializeField] private float referenceRunSpeed = 4f;

    [Tooltip("Tắt: chỉ phát một clip của hướng gần nhất (không trộn). Có Animation Set thì lấy theo Set.")]
    [SerializeField] private bool blendDirections = true;

    /// <summary>Bật/tắt trộn hướng lúc chạy (ví dụ từ menu Settings / debug).</summary>
    public bool BlendDirections { get => blendDirections; set => blendDirections = value; }

    [Tooltip("Thời gian làm mượt (giây) cho MoveX/MoveZ. Lớn hơn = đổi hướng mềm hơn.")]
    [Min(0f)] [SerializeField] private float dampTime = 0.1f;

    [Tooltip("Dưới tốc độ này (m/s) coi như đứng yên (tránh rung chân khi NavMesh đẩy nhẹ).")]
    [Min(0f)] [SerializeField] private float idleThreshold = 0.15f;

    [Tooltip("Giới hạn tua nhanh clip chạy.")]
    [Min(1f)] [SerializeField] private float maxAnimSpeed = 2f;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int MoveSpeedHash = Animator.StringToHash("Move_Speed");
    private static readonly int MoveAnimSpeedHash = Animator.StringToHash("Move_Anim_Speed");

    private bool hasX, hasZ, hasSpeed, hasAnimSpeed;
    private Vector3 lastPosition;
    private Vector3 smoothedVelocity;

    /// <summary>Vận tốc thế giới đã làm mượt (m/s). Dùng cho lớp procedural sau này (nghiêng người, Foot IK).</summary>
    public Vector3 Velocity => smoothedVelocity;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (root == null)
        {
            var agent = GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
            root = agent != null ? agent.transform : transform.root;
        }
        if (animationSet != null)
        {
            referenceRunSpeed = animationSet.referenceRunSpeed;
            blendDirections = animationSet.blendDirections;
        }
        CacheParameters();
    }

    private void OnEnable()
    {
        if (root != null) lastPosition = root.position;
        smoothedVelocity = Vector3.zero;
    }

    private void CacheParameters()
    {
        hasX = hasZ = hasSpeed = hasAnimSpeed = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type != AnimatorControllerParameterType.Float) continue;
            if (p.nameHash == MoveXHash) hasX = true;
            else if (p.nameHash == MoveZHash) hasZ = true;
            else if (p.nameHash == MoveSpeedHash) hasSpeed = true;
            else if (p.nameHash == MoveAnimSpeedHash) hasAnimSpeed = true;
        }
    }

    private void LateUpdate()
    {
        if (animator == null || root == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 position = root.position;
        Vector3 delta = position - lastPosition;
        lastPosition = position;
        delta.y = 0f;

        // Dịch chuyển tức thời (teleport, đổi Scene, hồi sinh): bỏ qua frame đó.
        Vector3 velocity = delta / dt;
        if (velocity.sqrMagnitude > 900f) velocity = Vector3.zero;

        float k = dampTime <= 0f ? 1f : 1f - Mathf.Exp(-dt / dampTime);
        smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, k);

        float speed = smoothedVelocity.magnitude;
        Vector3 local = speed < idleThreshold ? Vector3.zero : root.InverseTransformDirection(smoothedVelocity);
        Vector3 normalized = Vector3.ClampMagnitude(local / referenceRunSpeed, 1f);

        // Không trộn: dồn hướng về trục gần nhất (tiến / lùi / trái / phải) để chỉ một clip chạy.
        if (!blendDirections && normalized.sqrMagnitude > 0.0001f)
        {
            float m = normalized.magnitude;
            normalized = Mathf.Abs(normalized.x) > Mathf.Abs(normalized.z)
                ? new Vector3(Mathf.Sign(normalized.x) * m, 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(normalized.z) * m);
        }

        if (hasX) animator.SetFloat(MoveXHash, normalized.x);
        if (hasZ) animator.SetFloat(MoveZHash, normalized.z);
        if (hasSpeed) animator.SetFloat(MoveSpeedHash, normalized.magnitude);
        if (hasAnimSpeed)
            animator.SetFloat(MoveAnimSpeedHash, Mathf.Clamp(speed / referenceRunSpeed, 1f, maxAnimSpeed));
    }

    /// <summary>Gọi khi đổi Animator Controller lúc chạy (tool Setup gọi sẵn).</summary>
    public void Refresh() => CacheParameters();
}
