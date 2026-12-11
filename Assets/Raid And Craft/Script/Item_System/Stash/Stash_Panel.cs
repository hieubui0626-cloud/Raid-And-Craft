using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bật/tắt panel Stash. Gắn lên object LUÔN BẬT (ví dụ Canvas), không gắn lên chính panel.
/// - Stash Panel: object panel chứa Inventory_UI có bật Use Stash.
/// - Inventory Panel (tuỳ chọn): panel Inventory, mở cùng lúc để kéo/Ctrl + click qua lại.
/// Mở từ Stash_Object (rương) hoặc NPC có Npc_Stash. Đóng khi bấm Esc, đi xa rương, hoặc nút X gọi Close() (OnClick).
/// </summary>
[DisallowMultipleComponent]
public class Stash_Panel : MonoBehaviour
{
    private const float CloseExtraDistance = 1.5f;

    [SerializeField] private GameObject stashPanel;

    [Tooltip("Panel Inventory mở kèm khi mở Stash. Bỏ trống = không tự mở.")]
    [SerializeField] private GameObject inventoryPanel;

    [Tooltip("Đóng Stash thì đóng luôn Inventory nếu chính Stash đã mở nó.")]
    [SerializeField] private bool closeInventoryWithStash = true;

    private static Stash_Panel instance;
    public static Stash_Panel Instance => instance != null ? instance : (instance = FindFirstObjectByType<Stash_Panel>());

    /// <summary>Panel Stash đang mở (Inventory_UI dùng cho Ctrl + chuột trái).</summary>
    public static bool IsShowing => Instance != null && instance.IsOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public bool IsOpen => stashPanel != null && stashPanel.activeSelf;

    private IWorld_Interactable source; // Stash_Object hoặc Npc_Manager (Npc_Stash)
    private Transform player;
    private bool openedInventory;
    private bool openedHere;

    private void Awake()
    {
        if (instance == null) instance = this;
        if (stashPanel != null) stashPanel.SetActive(false);
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    public void Open(IWorld_Interactable stashObject, Transform playerTransform)
    {
        if (stashPanel == null)
        {
            Debug.LogWarning($"[{nameof(Stash_Panel)}] Chưa gán Stash Panel.", this);
            return;
        }

        openedHere = false;
        source = stashObject;
        player = playerTransform;
        stashPanel.SetActive(true);

        openedInventory = inventoryPanel != null && !inventoryPanel.activeSelf;
        if (openedInventory) inventoryPanel.SetActive(true);
    }

    /// <summary>
    /// Mở Stash ngay tại chỗ (không cần rương/NPC), chỉ khi đang ở vùng an toàn (Safe_Area: Town hoặc Safe_Zone).
    /// Player_Craft dùng khi mở Craft bằng phím N. Rời vùng an toàn thì tự đóng.
    /// </summary>
    public void OpenHere(Transform playerTransform)
    {
        if (!Safe_Area.IsSafe) return;
        Open(null, playerTransform);
        openedHere = IsOpen;
    }

    public void Close()
    {
        openedHere = false;
        if (stashPanel != null) stashPanel.SetActive(false);
        if (closeInventoryWithStash && openedInventory && inventoryPanel != null) inventoryPanel.SetActive(false);
        openedInventory = false;
        source = null;
        player = null;
    }

    private void Update()
    {
        if (!IsOpen) return;

        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool gone = false;
        bool sourceAlive = source != null && !(source is Object o && o == null);
        if (!sourceAlive && source != null) gone = true;
        else if (source != null && player != null)
        {
            Vector3 delta = source.Position - player.position;
            delta.y = 0f;
            float limit = source.InteractRange + CloseExtraDistance;
            gone = delta.sqrMagnitude > limit * limit;
        }

        if (openedHere && !Safe_Area.IsSafe) gone = true;

        if (escape || gone) Close();
    }
}
