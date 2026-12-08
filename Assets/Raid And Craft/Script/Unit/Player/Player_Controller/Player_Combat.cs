using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;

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
        FollowCursorWhileChanneling();
    }

    /// <summary>
    /// Skill bật Timing > Follow Cursor While Channeling: đang kênh thì Player tự đi về phía con trỏ khi con trỏ ra ngoài
    /// Dead Zone. Dùng agent.Move (không tìm đường) để phản hồi ngay theo chuột; tốc độ = agent.speed (đã trừ penalty).
    /// </summary>
    private void FollowCursorWhileChanneling()
    {
        if (stats.IsDead || caster.State != Skill_State.Channeling || caster.CurrentSkill == null) return;

        Skill_Timing timing = caster.CurrentSkill.timing;
        if (!timing.allowMovement || !timing.followCursorWhileChanneling) return;
        if (!agent.enabled || !agent.isOnNavMesh) return;

        Input_Manager input = Input_Manager.Instance;
        if (input == null || !TryGetAimPoint(input.MousePosition, out Vector3 aimPoint)) return;

        // Lệnh click di chuyển cũ (nếu có) không được kéo Player đi hướng khác.
        if (agent.hasPath) agent.ResetPath();

        Vector3 toCursor = aimPoint - transform.position;
        toCursor.y = 0f;
        float distance = toCursor.magnitude;
        if (distance <= timing.followDeadZone || distance < 0.0001f) return;

        float ramp = timing.followRampDistance > 0f
            ? Mathf.Clamp01((distance - timing.followDeadZone) / timing.followRampDistance)
            : 1f;

        Vector3 step = toCursor / distance * (agent.speed * ramp * Time.deltaTime);
        agent.Move(step);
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
        Vector3 direction = aimPoint - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(direction);
    }
}
