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

    private Vector2 cursorAnchor;   // Cursor Anchor: điểm neo (toạ độ màn hình) đặt lúc bắt đầu kênh
    private bool hasCursorAnchor;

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
    /// Skill bật Timing > Follow Cursor While Channeling: đang kênh thì Player tự di chuyển theo chuột (không cần click),
    /// kiểu tuỳ Timing > Follow Mode. Dùng agent.Move (không tìm đường, bám NavMesh) để phản hồi ngay;
    /// tốc độ = agent.speed (đã trừ penalty).
    /// </summary>
    private void FollowCursorWhileChanneling()
    {
        if (stats.IsDead || !caster.IsFollowingCursor)
        {
            hasCursorAnchor = false;
            return;
        }

        Skill_Timing timing = caster.CurrentSkill.timing;
        if (!agent.enabled || !agent.isOnNavMesh) return;

        Input_Manager input = Input_Manager.Instance;
        if (input == null || !TryGetAimPoint(input.MousePosition, out Vector3 aimPoint)) return;

        // Lệnh click di chuyển cũ (nếu có) không được kéo Player đi hướng khác.
        if (agent.hasPath) agent.ResetPath();

        if (timing.followMode == Follow_Cursor_Mode.Cursor_Anchor)
        {
            MoveByCursorAnchor(timing, input.MousePosition, aimPoint);
            return;
        }

        hasCursorAnchor = false;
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
    /// Cursor Anchor: vị trí chuột trên màn hình lúc bắt đầu kênh là ĐIỂM NEO. Player đi theo hướng chuột lệch khỏi điểm neo
    /// (như cần analog ảo), còn mặt luôn nhìn con trỏ, nên kéo chuột lùi = đi lùi mà vẫn nhắm về phía trước.
    /// Đo trên màn hình (không phải thế giới) để camera bám Player không làm hướng bị trôi. Tốc độ = agent.speed.
    /// </summary>
    private void MoveByCursorAnchor(Skill_Timing timing, Vector2 mouse, Vector3 aimPoint)
    {
        FaceTowards(aimPoint);

        if (!hasCursorAnchor)
        {
            cursorAnchor = mouse;
            hasCursorAnchor = true;
            return;
        }

        float pixelScale = Screen.height / 1080f;
        float maxRadius = timing.anchorMaxRadiusPixels * pixelScale;
        float deadZone = timing.anchorDeadZonePixels * pixelScale;

        if (timing.anchorRecenterSpeed > 0f)
            cursorAnchor = Vector2.MoveTowards(cursorAnchor, mouse, timing.anchorRecenterSpeed * pixelScale * Time.deltaTime);

        Vector2 offset = mouse - cursorAnchor;
        float length = offset.magnitude;
        if (length > maxRadius)
        {
            // Kéo điểm neo theo chuột: đổi hướng chỉ cần lệch chuột một đoạn ngắn.
            cursorAnchor = mouse - offset / length * maxRadius;
            offset = mouse - cursorAnchor;
            length = maxRadius;
        }

        if (length <= deadZone || length < 0.0001f) return;
        if (!TryScreenToGround(offset / length, out Vector3 direction)) return;

        agent.Move(direction * (agent.speed * Time.deltaTime));
    }

    // Hướng trên màn hình -> hướng trên mặt đất theo camera.
    private bool TryScreenToGround(Vector2 screenDirection, out Vector3 direction)
    {
        direction = default;
        Transform cam = mainCamera != null ? mainCamera.transform : null;
        if (cam == null) return false;

        Vector3 right = cam.right; right.y = 0f; right.Normalize();
        Vector3 forward = Vector3.ProjectOnPlane(cam.up, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        forward.Normalize();

        direction = (right * screenDirection.x + forward * screenDirection.y).normalized;
        return direction.sqrMagnitude > 0.0001f;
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
