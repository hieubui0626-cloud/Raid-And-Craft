using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;

public class Player_Controller : MonoBehaviour
{
    [Header("Player")]
    [FormerlySerializedAs("Player")] // Giữ tham chiếu đã gán trong Scene/Prefab
    [SerializeField] private GameObject player;

    [Header("Di chuyển")]
    [Tooltip("Chỉ các Layer này mới nhận click di chuyển (mặc định: tất cả). Nên chọn Layer mặt đất.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float maxRayDistance = 200f;

    [Header("Cấu hình Camera")]
    [Tooltip("Khoảng cách lệch của Camera so với Player (X, Y, Z)")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 15f, -10f);

    [Tooltip("Độ mượt khi Camera đuổi theo Player (càng nhỏ càng mượt, càng lớn càng nhanh)")]
    [SerializeField] private float cameraSmoothSpeed = 5f;

    [Header("Chỉ số (tuỳ chọn)")]
    [Tooltip("Bỏ trống thì tự lấy Character_Stats trên Player. Có thì tốc độ di chuyển lấy từ chỉ số MovementSpeed và Player đứng yên khi chết.")]
    [SerializeField] private Character_Stats stats;

    private NavMeshAgent agent;
    private Skill_Caster caster;
    private Camera mainCamera;
    private World_Item_Picker picker;

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError($"[{nameof(Player_Controller)}] Chưa gán Player.", this);
            enabled = false;
            return;
        }

        agent = player.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            Debug.LogError($"[{nameof(Player_Controller)}] Player thiếu component NavMeshAgent.", this);
            enabled = false;
            return;
        }

        // Nhặt/thả vật phẩm trên đất: tự thêm vào Player nếu chưa có.
        picker = player.GetComponent<World_Item_Picker>();
        if (picker == null) picker = player.AddComponent<World_Item_Picker>();

        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError($"[{nameof(Player_Controller)}] Không tìm thấy Main Camera (cần tag MainCamera).", this);
            enabled = false;
            return;
        }

        // Đặt camera vào đúng vị trí ngay từ đầu để không bị trượt từ xa vào.
        mainCamera.transform.position = player.transform.position + cameraOffset;

        // Skill cho phép vừa đi vừa thi triển thì giảm tốc độ: áp lại tốc độ mỗi khi skill đổi giai đoạn.
        caster = player.GetComponent<Skill_Caster>();
        if (caster != null) caster.OnStateChanged += HandleSkillStateChanged;

        if (stats == null) stats = player.GetComponent<Character_Stats>();
        if (stats != null)
        {
            ApplyMovementSpeed();
            stats.OnStatChanged += HandleStatChanged;
            stats.OnDeath += HandleDeath;
        }
    }

    private void OnDestroy()
    {
        if (caster != null) caster.OnStateChanged -= HandleSkillStateChanged;
        if (stats == null) return;

        stats.OnStatChanged -= HandleStatChanged;
        stats.OnDeath -= HandleDeath;
    }

    private void HandleStatChanged(Player_Stat stat)
    {
        if (stat.Type == Player_Stat_Type.MovementSpeed) ApplyMovementSpeed();
    }

    private void HandleSkillStateChanged(Skill_State state, Skill_Data skill)
    {
        if (stats != null && agent != null) ApplyMovementSpeed();
    }

    private void ApplyMovementSpeed()
    {
        float multiplier = caster != null ? caster.MovementSpeedMultiplier : 1f;
        agent.speed = stats.GetValue(Player_Stat_Type.MovementSpeed) * multiplier;
    }

    // Chết thì dừng ngay, không đi tiếp tới điểm đã click.
    private void HandleDeath()
    {
        if (agent != null && agent.isOnNavMesh) agent.ResetPath();
    }

    private void Update()
    {
        if (player == null) return; // Player đã bị huỷ (đổi Scene): không làm gì nữa
        if (stats != null && stats.IsDead) return;
        if (caster != null && caster.IsControlled) return; // Freeze...: bỏ qua click di chuyển

        Input_Manager input = Input_Manager.Instance;
        if (input == null) return;

        // Đang kênh skill tự đi theo chuột (Player_Combat lo di chuyển): bỏ qua click để không có hai lệnh đi cùng lúc.
        if (caster != null && caster.IsFollowingCursor) return;

        // Chuột trái và chuột phải đều là di chuyển (chuột phải không còn đánh thường).
        bool pressed = input.LeftClickPressed || input.RightClickPressed;
        bool held = input.LeftClickHeld || input.RightClickHeld;

        // Đang Channeling skill cho phép di chuyển: chỉ CLICK mới đặt điểm đến cố định, GIỮ chuột không kéo điểm theo con trỏ.
        // Nhờ vậy chuột rảnh để ngắm: Player đi tới điểm đã click (lùi, đi ngang, kite) trong khi thân vẫn quay theo con trỏ.
        if (IsChannelingWithMovement()) held = false;

        if (pressed || held)
        {
            HandleMovementClick(input.MousePosition, pressed);
        }
    }

    private bool IsChannelingWithMovement()
    {
        return caster != null && caster.State == Skill_State.Channeling && caster.CanMoveWhileActing;
    }

    // Camera chạy sau khi Player đã di chuyển trong frame để tránh giật.
    private void LateUpdate()
    {
        FollowPlayerWithCamera();
    }

    private void HandleMovementClick(Vector2 screenPosition, bool pressed)
    {
        // Đang trỏ vào UI thì không coi là click di chuyển.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        // Đang cầm vật phẩm trên con trỏ: click ra thế giới = thả xuống đất (gần Player), không di chuyển.
        if (Item_Drag_Controller.IsHoldingItem)
        {
            if (pressed && picker != null) picker.DropHeld(ray);
            return;
        }

        // Click trúng vật phẩm trên đất / NPC: đi tới và nhặt / mở cửa hàng. Giữ chuột trên đó không làm Player chạy đi chỗ khác.
        if (picker != null && picker.TryGetInteractable(ray, out IWorld_Interactable interactable))
        {
            if (pressed) picker.SetTarget(interactable);
            return;
        }

        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (picker != null) picker.CancelTarget();
            agent.SetDestination(hit.point);
        }
    }

    private void FollowPlayerWithCamera()
    {
        // Đổi Scene: camera cũ bị huỷ (Scene mới có Main Camera riêng). Player hoặc camera đã huỷ thì dừng/tìm lại, không báo lỗi mỗi frame.
        if (player == null) return;
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        Vector3 targetPosition = player.transform.position + cameraOffset;

        // Làm mượt không phụ thuộc framerate (Lerp với speed * deltaTime thì phụ thuộc).
        float t = 1f - Mathf.Exp(-cameraSmoothSpeed * Time.deltaTime);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPosition, t);
    }
}
