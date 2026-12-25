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

    [Tooltip("Thời gian (giây) chuyển chân giữa đòn đánh (đứng yên) và chạy (đang di chuyển), layer Action_Legs.")]
    [Min(0.01f)] [SerializeField] private float actionLegsBlendTime = 0.12f;

    [Header("Thế thủ (tham số Combat)")]
    [Tooltip("Giữ thế thủ (giây) sau hành động cuối cùng rồi mới về Idle. Có Animation Set thì lấy theo Set.")]
    [Min(0f)] [SerializeField] private float combatHoldTime = 3f;
    [Tooltip("Thời gian (giây) chuyển từ thế thủ về Idle. Có Animation Set thì lấy theo Set.")]
    [Min(0.01f)] [SerializeField] private float combatRelaxTime = 0.4f;
    [Tooltip("Thời gian (giây) vào thế thủ khi bắt đầu hành động.")]
    [Min(0.01f)] [SerializeField] private float combatEnterTime = 0.1f;

    private const string ActionLegsLayerName = "Action_Legs";
    private static readonly int CombatHash = Animator.StringToHash("Combat");
    private static readonly int EmptyHash = Animator.StringToHash("Empty");
    private static readonly int StunHash = Animator.StringToHash("Stun");

    private bool hasX, hasZ, hasSpeed, hasAnimSpeed, hasCombat;
    private int actionLegsLayer = -1, actionLayer = -1, hitLayer = -1;
    private float actionLegsWeight = 1f;
    private float combatValue, combatTimer;
    private Vector3 lastPosition;
    private Vector3 smoothedVelocity;
    private float lastYaw, smoothedTurn;

    /// <summary>Vận tốc thế giới đã làm mượt (m/s). Dùng cho lớp procedural sau này (nghiêng người, Foot IK).</summary>
    public Vector3 Velocity => smoothedVelocity;

    // Thú bốn chân xoay tại chỗ: hai chân trước quét ngang quanh thân ở bán kính này (m), chân bước theo clip đi ngang.
    private const float TurnStepRadius = 1.3f, TurnStepMin = 20f;

    /// <summary>Tốc độ xoay đã làm mượt (độ/giây, + = sang phải).</summary>
    public float TurnSpeed => smoothedTurn;

    /// <summary>Bộ animation đang dùng (Skill_Animation_Driver đọc để biết Alternate / hướng quét).</summary>
    public Unit_Animation_Set AnimationSet => animationSet;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (root == null)
        {
            var agent = GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
            root = agent != null ? agent.transform : transform.root;
        }
        ApplySetValues();
        CacheParameters();
    }

    private void ApplySetValues()
    {
        if (animationSet == null) return;
        referenceRunSpeed = animationSet.referenceRunSpeed;
        blendDirections = animationSet.blendDirections;
        combatHoldTime = animationSet.combatHoldTime;
        combatRelaxTime = animationSet.combatRelaxTime;
    }

    /// <summary>Đổi bộ animation lúc chạy (Weapon_Animation_Switcher gọi SAU khi đã đổi Animator Controller).</summary>
    public void SetAnimationSet(Unit_Animation_Set set)
    {
        animationSet = set;
        ApplySetValues();
        CacheParameters();
    }

    private void OnEnable()
    {
        if (root != null) { lastPosition = root.position; lastYaw = root.eulerAngles.y; }
        smoothedVelocity = Vector3.zero;
        smoothedTurn = 0f;
    }

    private void CacheParameters()
    {
        hasX = hasZ = hasSpeed = hasAnimSpeed = hasCombat = false;
        actionLegsLayer = actionLayer = hitLayer = -1;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        actionLegsLayer = animator.GetLayerIndex(ActionLegsLayerName);
        actionLayer = animator.GetLayerIndex("Action");
        hitLayer = animator.GetLayerIndex("Hit");

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type != AnimatorControllerParameterType.Float) continue;
            if (p.nameHash == MoveXHash) hasX = true;
            else if (p.nameHash == MoveZHash) hasZ = true;
            else if (p.nameHash == MoveSpeedHash) hasSpeed = true;
            else if (p.nameHash == MoveAnimSpeedHash) hasAnimSpeed = true;
            else if (p.nameHash == CombatHash) hasCombat = true;
        }
    }

    // Đang ra đòn / trúng đòn / bị khống chế (đọc trạng thái layer, không phụ thuộc script nào gửi sự kiện).
    private bool IsActing()
    {
        if (LayerBusy(actionLayer) || LayerBusy(hitLayer)) return true;
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == StunHash;
    }

    private bool LayerBusy(int layer)
    {
        if (layer < 0) return false;
        if (animator.IsInTransition(layer)) return true;
        return animator.GetCurrentAnimatorStateInfo(layer).shortNameHash != EmptyHash;
    }

    // Combat 1 = đứng thế thủ (chân giống clip đòn đánh, đánh liên tục không trượt chân),
    // 0 = Idle thả lỏng. Vào thế nhanh, hết Combat Hold Time mới từ từ thả lỏng.
    private void UpdateCombat(float dt)
    {
        if (!hasCombat) return;
        if (IsActing()) combatTimer = combatHoldTime;
        else combatTimer -= dt;

        bool combat = combatTimer > 0f;
        combatValue = Mathf.MoveTowards(combatValue, combat ? 1f : 0f, dt / (combat ? combatEnterTime : combatRelaxTime));
        animator.SetFloat(CombatHash, combatValue);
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

        float yaw = root.eulerAngles.y;
        smoothedTurn = Mathf.Lerp(smoothedTurn, Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -400f, 400f), k);
        lastYaw = yaw;
        if (speed < idleThreshold && Mathf.Abs(smoothedTurn) > TurnStepMin && animationSet != null && !animationSet.splitLegsWhileMoving)
            local = new Vector3(smoothedTurn * Mathf.Deg2Rad * TurnStepRadius, 0f, 0f);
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

        // Đòn đánh tách thân: đứng yên thì chân theo clip đánh, đang di chuyển thì chân chạy theo Locomotion
        // (không thì chân giữ tư thế đánh và bị kéo lê trên sàn).
        if (actionLegsLayer >= 0)
        {
            float target = speed < idleThreshold ? 1f : 0f;
            actionLegsWeight = Mathf.MoveTowards(actionLegsWeight, target, dt / actionLegsBlendTime);
            animator.SetLayerWeight(actionLegsLayer, actionLegsWeight);
        }

        UpdateCombat(dt);
    }

    /// <summary>Gọi khi đổi Animator Controller lúc chạy (tool Setup gọi sẵn).</summary>
    public void Refresh() => CacheParameters();
}
