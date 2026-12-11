using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Chiến đấu của Player kiểu ARPG không cần chọn mục tiêu:
/// - Chuột trái và chuột phải đều là DI CHUYỂN (Player_Controller). Chuột phải không còn đánh thường.
/// - Mọi đòn (kể cả đòn đánh thường) đặt vào slot 1-5, Q-T; Player_Skill_Slots gọi CastAtMouse(skill).
/// Gắn lên PlayerPrefab cùng Character_Stats, Skill_Caster, NavMeshAgent.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Skill_Caster))]
[RequireComponent(typeof(NavMeshAgent))]
public class Player_Combat : MonoBehaviour
{
    [SerializeField] private float maxRayDistance = 200f;

    [Header("Thử nghiệm di chuyển khi Channeling")]
    [Tooltip("Ghi đè kiểu Follow Cursor cho MỌI skill (để so sánh nhanh, đổi được lúc Play). Use Skill = theo Skill_Timing.followMode.")]
    [SerializeField] private Follow_Mode_Override followModeOverride = Follow_Mode_Override.Use_Skill;
    [Tooltip("Phím đổi qua lại Old/New lúc Play (None = tắt).")]
    [SerializeField] private Key toggleFollowModeKey = Key.F11;

    private enum Follow_Mode_Override { Use_Skill, Force_Destination_Ramp, Force_Direction_Leash }

    private Vector3 leashDirection; // hướng đang đi của Direction Leash (bẻ dần về phía con trỏ)

    private Skill_Caster caster;
    private Character_Stats stats;
    private NavMeshAgent agent;
    private Camera mainCamera;

    private void Awake()
    {
        caster = GetComponent<Skill_Caster>();
        stats = GetComponent<Character_Stats>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Update()
    {
        if (toggleFollowModeKey != Key.None && Keyboard.current != null && Keyboard.current[toggleFollowModeKey].wasPressedThisFrame)
        {
            followModeOverride = followModeOverride == Follow_Mode_Override.Force_Direction_Leash
                ? Follow_Mode_Override.Force_Destination_Ramp
                : Follow_Mode_Override.Force_Direction_Leash;
            Debug.Log($"[{nameof(Player_Combat)}] Follow Cursor khi Channeling: {followModeOverride}", this);
        }

        FollowCursorWhileChanneling();
    }

    private Follow_Cursor_Mode ResolveFollowMode(Skill_Timing timing) => followModeOverride switch
    {
        Follow_Mode_Override.Force_Destination_Ramp => Follow_Cursor_Mode.Destination_Ramp,
        Follow_Mode_Override.Force_Direction_Leash => Follow_Cursor_Mode.Direction_Leash,
        _ => timing.followMode,
    };

    /// <summary>
    /// Skill bật Timing > Follow Cursor While Channeling: đang kênh thì Player tự đi về phía con trỏ khi con trỏ ra ngoài
    /// Dead Zone. Dùng agent.Move (không tìm đường) để phản hồi ngay theo chuột; tốc độ = agent.speed (đã trừ penalty).
    /// </summary>
    private void FollowCursorWhileChanneling()
    {
        if (stats.IsDead || !caster.IsFollowingCursor)
        {
            leashDirection = Vector3.zero;
            return;
        }

        Skill_Timing timing = caster.CurrentSkill.timing;
        if (!agent.enabled || !agent.isOnNavMesh) return;

        Input_Manager input = Input_Manager.Instance;
        if (input == null || !TryGetAimPoint(input.MousePosition, out Vector3 aimPoint)) return;

        // Lệnh click di chuyển cũ (nếu có) không được kéo Player đi hướng khác.
        if (agent.hasPath) agent.ResetPath();

        Vector3 toCursor = aimPoint - transform.position;
        toCursor.y = 0f;
        float distance = toCursor.magnitude;

        if (ResolveFollowMode(timing) == Follow_Cursor_Mode.Direction_Leash)
        {
            MoveByLeash(timing, toCursor, distance);
            return;
        }

        leashDirection = Vector3.zero;
        if (distance <= timing.followDeadZone || distance < 0.0001f) return;

        float ramp = timing.followRampDistance > 0f
            ? Mathf.Clamp01((distance - timing.followDeadZone) / timing.followRampDistance)
            : 1f;

        Vector3 step = toCursor / distance * (agent.speed * ramp * Time.deltaTime);
        agent.Move(step);
    }

    /// <summary>
    /// Direction Leash: con trỏ là "dây dắt", chỉ cho HƯỚNG. Player luôn đi hết tốc (agent.speed, đã trừ penalty)
    /// theo hướng Player -> con trỏ; khoảng cách không ảnh hưởng tốc độ nên không bao giờ "tới nơi" rồi dừng.
    /// Camera bám Player nên giữ chuột yên trên màn hình = đi thẳng mãi; lệch chuột = bẻ lái.
    /// agent.Move bám NavMesh nên không xuyên tường (trượt dọc mép).
    /// </summary>
    private void MoveByLeash(Skill_Timing timing, Vector3 toCursor, float distance)
    {
        if (distance <= timing.leashDeadZone || distance < 0.0001f)
        {
            leashDirection = Vector3.zero;
            return;
        }

        Vector3 desired = toCursor / distance;
        if (leashDirection == Vector3.zero || timing.leashTurnSpeed <= 0f)
        {
            leashDirection = desired;
        }
        else
        {
            leashDirection = Vector3.RotateTowards(leashDirection, desired,
                timing.leashTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
            leashDirection.y = 0f;
            leashDirection.Normalize();
        }

        agent.Move(leashDirection * (agent.speed * timing.leashSpeedMultiplier * Time.deltaTime));
    }

    /// <summary>
    /// Thi triển skill về phía con trỏ chuột: dừng di chuyển, quay mặt về con trỏ, rồi ra đòn khi đã hết hồi chiêu.
    /// Trả về true nếu đòn đã được tung ra.
    /// </summary>
    public bool CastAtMouse(Skill_Data skill)
    {
        Input_Manager input = Input_Manager.Instance;
        if (input == null || skill == null) return false;

        if (!TryGetAimPoint(input.MousePosition, out Vector3 aimPoint)) return false;

        // Đứng yên để đánh (đang chạy mà giữ chuột phải thì dừng lại).
        // Skill bật Timing > Allow Movement: KHÔNG dừng, Player vừa đi vừa thi triển (tốc độ giảm theo Movement Speed Penalty).
        if (!skill.timing.allowMovement && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();

        FaceTowards(aimPoint);
        return caster.TryCast(skill, aimPoint);
    }

    /// <summary>
    /// Điểm trong thế giới dưới con trỏ, đo trên mặt phẳng ngang ngang tầm chân Player
    /// (không cần Layer mặt đất, đạn bay ngang nên đúng với camera nhìn từ trên xuống).
    /// </summary>
    public bool TryGetAimPoint(Vector2 screenPosition, out Vector3 aimPoint)
    {
        aimPoint = default;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return false;

        Ray ray = mainCamera.ScreenPointToRay(screenPosition);
        var plane = new Plane(Vector3.up, transform.position);

        if (!plane.Raycast(ray, out float distance) || distance > maxRayDistance) return false;

        aimPoint = ray.GetPoint(distance);
        return true;
    }

    // Quay mặt ngay cả khi đang chờ hồi chiêu, để Player luôn nhìn theo con trỏ lúc giữ chuột phải.
    private void FaceTowards(Vector3 aimPoint)
    {
        if (caster != null && caster.IsControlled) return; // Freeze...: không quay
        Vector3 direction = aimPoint - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(direction);
    }
}
