using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;

public class Player_Controller : MonoBehaviour
{
    // ------------------------------------------------------------------
    // CÀI ĐẶT GAME (cho menu Settings sau này, lưu PlayerPrefs)
    //   Player_Controller.CursorAnchorMove = toggle.isOn;
    // Chưa từng đặt thì dùng ô Move Style trên component.
    // ------------------------------------------------------------------

    private const string CursorAnchorMoveKey = "Setting_Move_CursorAnchor";

    /// <summary>Người chơi chọn kiểu di chuyển: true = Cursor Anchor, false = Click To Move. Đổi được lúc đang chơi.</summary>
    public static bool CursorAnchorMove
    {
        get => PlayerPrefs.GetInt(CursorAnchorMoveKey, -1) == 1;
        set => PlayerPrefs.SetInt(CursorAnchorMoveKey, value ? 1 : 0);
    }

    /// <summary>true nếu người chơi đã từng chọn (khi đó bỏ qua ô Move Style trên component).</summary>
    public static bool HasMoveStyleSetting => PlayerPrefs.HasKey(CursorAnchorMoveKey);

    private const string AnchorOnSkillHoldKey = "Setting_Move_AnchorOnSkillHold";

    /// <summary>
    /// Người chơi chọn: giữ phím ô skill (skill có Allow Movement) quá Skill Hold Delay thì tạm đi kiểu Cursor Anchor, thả phím thì về như cũ.
    /// Menu Settings: Player_Controller.AnchorOnSkillHold = toggle.isOn;
    /// </summary>
    public static bool AnchorOnSkillHold
    {
        get => PlayerPrefs.GetInt(AnchorOnSkillHoldKey, -1) == 1;
        set => PlayerPrefs.SetInt(AnchorOnSkillHoldKey, value ? 1 : 0);
    }

    /// <summary>true nếu người chơi đã từng chọn (khi đó bỏ qua ô Anchor On Skill Hold trên component).</summary>
    public static bool HasAnchorOnSkillHoldSetting => PlayerPrefs.HasKey(AnchorOnSkillHoldKey);

    [Header("Player")]
    [FormerlySerializedAs("Player")] // Giữ tham chiếu đã gán trong Scene/Prefab
    [SerializeField] private GameObject player;

    [Header("Di chuyển")]
    [Tooltip("Chỉ các Layer này mới nhận click di chuyển (mặc định: tất cả). Nên chọn Layer mặt đất.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float maxRayDistance = 200f;

    [Tooltip("Click To Move: click/giữ chuột = đi tới điểm (tìm đường).\n" +
             "Cursor Anchor: nhấn chuột đặt ĐIỂM NEO trên màn hình; giữ chuột thì Player đi theo hướng chuột lệch khỏi điểm neo, " +
             "mặt nhìn con trỏ (kéo lùi = đi lùi). Nhấn rồi thả mà không kéo = click đi tới điểm như cũ (tìm đường).\n" +
             "Đây là giá trị MẶC ĐỊNH; người chơi chọn trong Settings (Player_Controller.CursorAnchorMove) thì theo lựa chọn đó.")]
    [SerializeField] private Move_Style moveStyle = Move_Style.Click_To_Move;

    private bool UseCursorAnchor => HasMoveStyleSetting ? CursorAnchorMove : moveStyle == Move_Style.Cursor_Anchor;

    [Tooltip("Cursor Anchor: chuột lệch khỏi điểm neo dưới mức này (pixel, màn hình 1080p) thì đứng yên.")]
    [Min(0f)] [SerializeField] private float anchorDeadZonePixels = 15f;

    [Tooltip("Cursor Anchor: lệch xa hơn mức này (pixel 1080p) thì điểm neo bị kéo theo chuột.")]
    [Min(1f)] [SerializeField] private float anchorMaxRadiusPixels = 120f;

    [Tooltip("Cursor Anchor: Player luôn quay mặt về con trỏ khi đi (tắt = quay theo hướng đi).")]
    [SerializeField] private bool anchorFaceCursor = true;

    [Header("Tự Cursor Anchor khi giữ phím skill")]
    [Tooltip("Bật: giữ phím một ô skill có Allow Movement lâu hơn Skill Hold Delay thì di chuyển tự chuyển sang Cursor Anchor " +
             "(neo = vị trí chuột lúc vừa qua ngưỡng, không cần giữ chuột; kéo chuột lệch khỏi neo = đi, mặt nhìn con trỏ). " +
             "Thả phím thì quay lại kiểu di chuyển trước đó. Nhấn nhanh = cast bình thường. Skill không có Allow Movement thì bỏ qua.\n" +
             "Đây là giá trị MẶC ĐỊNH; người chơi chọn trong Settings (Player_Controller.AnchorOnSkillHold) thì theo lựa chọn đó.")]
    [SerializeField] private bool anchorOnSkillHold = false;

    [Tooltip("Giữ phím skill lâu hơn mức này (giây) mới chuyển sang Cursor Anchor.")]
    [Range(0.05f, 0.5f)] [SerializeField] private float skillHoldDelay = 0.18f;

    private bool UseAnchorOnSkillHold => HasAnchorOnSkillHoldSetting ? AnchorOnSkillHold : anchorOnSkillHold;

    private float skillHoldTime;       // đã giữ phím skill (có Allow Movement) bao lâu
    private bool skillAnchorActive;    // đang đi kiểu Cursor Anchor do giữ phím skill
    private Vector2 skillAnchor;

    private enum Move_Style { Click_To_Move, Cursor_Anchor }

    private bool anchorActive;     // đang giữ chuột ở chế độ Cursor Anchor
    private bool anchorMoved;      // đã kéo ra ngoài Dead Zone (thả ra thì không tính là click)
    private Vector2 cursorAnchor;

    [Header("Cấu hình Camera")]
    [Tooltip("Khoảng cách lệch của Camera so với Player (X, Y, Z)")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 15f, -10f);

    [Tooltip("Độ mượt khi Camera đuổi theo Player (càng nhỏ càng mượt, càng lớn càng nhanh)")]
    [SerializeField] private float cameraSmoothSpeed = 5f;

    // Khung hình riêng của một trận (boss khổng lồ...), chuyển dần từ Camera Offset thường.
    private const float CameraOffsetBlend = 1.8f;
    private Vector3? cameraOverride;
    private Vector3 currentCameraOffset;

    /// <summary>Tạm thay Camera Offset (sàn đấu boss gọi). Nhớ ClearCameraOverride khi trận kết thúc.</summary>
    public void SetCameraOverride(Vector3 offset) => cameraOverride = offset;

    public void ClearCameraOverride() => cameraOverride = null;

    [Header("Chỉ số (tuỳ chọn)")]
    [Tooltip("Bỏ trống thì tự lấy Character_Stats trên Player. Có thì tốc độ di chuyển lấy từ chỉ số MovementSpeed và Player đứng yên khi chết.")]
    [SerializeField] private Character_Stats stats;

    private NavMeshAgent agent;
    private Skill_Caster caster;
    private Player_Skill_Slots skillSlots;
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
        currentCameraOffset = cameraOverride ?? cameraOffset;
        mainCamera.transform.position = CameraTargetPosition();

        // Skill cho phép vừa đi vừa thi triển thì giảm tốc độ: áp lại tốc độ mỗi khi skill đổi giai đoạn.
        caster = player.GetComponent<Skill_Caster>();
        skillSlots = player.GetComponent<Player_Skill_Slots>();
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
        Input_Manager input = Input_Manager.Instance;
        UpdateSkillHoldTimer(input);

        if (stats != null && stats.IsDead) { skillAnchorActive = false; return; }
        if (caster != null && caster.IsControlled) { skillAnchorActive = false; return; } // Freeze...: bỏ qua click di chuyển
        if (input == null) return;

        // Đang kênh skill tự đi theo chuột (Player_Combat lo di chuyển): bỏ qua click để không có hai lệnh đi cùng lúc.
        if (caster != null && caster.IsFollowingCursor) { skillAnchorActive = false; return; }

        // Giữ phím skill có Allow Movement quá ngưỡng: tạm đi kiểu Cursor Anchor (không cần chuột), thả phím thì về như cũ.
        if (skillHoldTime >= skillHoldDelay)
        {
            if (!skillAnchorActive)
            {
                skillAnchorActive = true;
                skillAnchor = input.MousePosition;
                anchorActive = false; // bỏ neo của chuột (nếu đang giữ chuột ở chế độ Cursor Anchor)
                return;
            }
            if (MoveByAnchor(input.MousePosition, ref skillAnchor) && picker != null) picker.CancelTarget();
            return;
        }
        skillAnchorActive = false;

        if (UseCursorAnchor && !IsChannelingWithMovement())
        {
            UpdateCursorAnchor(input);
            return;
        }
        anchorActive = false;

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

    /// <summary>
    /// Cursor Anchor: nhấn chuột = đặt điểm neo; giữ = đi theo hướng chuột lệch khỏi neo (tốc độ = agent.speed, bám NavMesh),
    /// mặt nhìn con trỏ; thả mà chưa kéo = click đi tới điểm như Click To Move (nhặt đồ / NPC / thả đồ vẫn như cũ).
    /// </summary>
    private void UpdateCursorAnchor(Input_Manager input)
    {
        bool pressed = input.LeftClickPressed || input.RightClickPressed;
        bool held = input.LeftClickHeld || input.RightClickHeld;
        Vector2 mouse = input.MousePosition;

        if (pressed && !anchorActive)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Ray ray = mainCamera.ScreenPointToRay(mouse);
            if (Item_Drag_Controller.IsHoldingItem)
            {
                if (picker != null) picker.DropHeld(ray);
                return;
            }
            if (picker != null && picker.TryGetInteractable(ray, out IWorld_Interactable interactable))
            {
                picker.SetTarget(interactable);
                return;
            }

            anchorActive = true;
            anchorMoved = false;
            cursorAnchor = mouse;
            return;
        }

        if (!anchorActive) return;

        if (!held)
        {
            // Thả ra mà chưa kéo: coi như click đi tới điểm (tìm đường, tránh kẹt góc tường).
            anchorActive = false;
            if (!anchorMoved) HandleMovementClick(mouse, true);
            return;
        }

        if (MoveByAnchor(mouse, ref cursorAnchor) && !anchorMoved)
        {
            anchorMoved = true;
            if (picker != null) picker.CancelTarget();
        }
    }

    /// <summary>
    /// Đếm thời gian giữ phím skill. Chỉ tính khi bật Anchor On Skill Hold và ô đang giữ có skill Allow Movement;
    /// thả phím (hoặc skill không cho di chuyển) thì về 0.
    /// </summary>
    private void UpdateSkillHoldTimer(Input_Manager input)
    {
        bool holding = input != null && skillSlots != null && UseAnchorOnSkillHold && skillSlots.IsHoldingMovableSkill(input);
        skillHoldTime = holding ? skillHoldTime + Time.deltaTime : 0f;
    }

    /// <summary>
    /// Một bước đi kiểu Cursor Anchor: hướng = chuột lệch khỏi neo (neo bị kéo theo nếu lệch quá Max Radius), tốc độ = agent.speed,
    /// mặt nhìn con trỏ. Trả về true nếu đã ra khỏi Dead Zone (có ý định đi).
    /// </summary>
    private bool MoveByAnchor(Vector2 mouse, ref Vector2 anchor)
    {
        float pixelScale = Screen.height / 1080f;
        float maxRadius = anchorMaxRadiusPixels * pixelScale;
        Vector2 offset = mouse - anchor;
        float length = offset.magnitude;
        if (length > maxRadius)
        {
            anchor = mouse - offset / length * maxRadius;
            offset = mouse - anchor;
            length = maxRadius;
        }

        if (length <= anchorDeadZonePixels * pixelScale || length < 0.0001f) return false;

        if (!agent.enabled || !agent.isOnNavMesh) return true;
        if (agent.hasPath) agent.ResetPath();
        if (caster != null && caster.IsMovementLocked) return true;

        Transform cam = mainCamera.transform;
        Vector3 right = cam.right; right.y = 0f; right.Normalize();
        Vector3 forward = Vector3.ProjectOnPlane(cam.up, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        forward.Normalize();
        Vector3 direction = (right * offset.x + forward * offset.y).normalized;
        if (direction.sqrMagnitude < 0.0001f) return true;

        agent.Move(direction * (agent.speed * Time.deltaTime));

        if (caster != null && caster.IsRotationLocked) return true;
        Vector3 look = direction;
        if (anchorFaceCursor)
        {
            Ray ray = mainCamera.ScreenPointToRay(mouse);
            var plane = new Plane(Vector3.up, player.transform.position);
            if (plane.Raycast(ray, out float d))
            {
                look = ray.GetPoint(d) - player.transform.position;
                look.y = 0f;
            }
        }
        if (look.sqrMagnitude > 0.0001f) player.transform.rotation = Quaternion.LookRotation(look);
        return true;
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

    // cameraOffset tính theo hướng nhìn ngang của camera: camera của Scene xoay (W_0-1 xoay 45 độ) thì Player vẫn nằm giữa màn hình.
    private Vector3 CameraTargetPosition()
    {
        return player.transform.position + Quaternion.Euler(0f, mainCamera.transform.eulerAngles.y, 0f) * currentCameraOffset;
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

        currentCameraOffset = Vector3.Lerp(currentCameraOffset, cameraOverride ?? cameraOffset, 1f - Mathf.Exp(-CameraOffsetBlend * Time.deltaTime));
        Vector3 targetPosition = CameraTargetPosition();

        // Làm mượt không phụ thuộc framerate (Lerp với speed * deltaTime thì phụ thuộc).
        float t = 1f - Mathf.Exp(-cameraSmoothSpeed * Time.deltaTime);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPosition, t);
    }
}
