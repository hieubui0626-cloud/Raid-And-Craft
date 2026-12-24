using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Cho phép kéo một panel UI bằng cách GIỮ chuột trái và rê. Gắn lên CHÍNH panel (object có RectTransform, bật lúc mở bằng hotkey).
/// - Chỉ kéo khi bấm vào phần "trống" của panel; bấm vào nút, ô lưới, thanh cuộn... thì không kéo (các thành phần đó tự xử lý click).
/// - Header Height &gt; 0: chỉ kéo được ở dải đó (tính từ mép trên panel, đơn vị pixel canvas). 0 = kéo ở bất kỳ chỗ trống nào.
/// - Panel luôn bị giữ trong màn hình. Bấm vào bất kỳ chỗ nào của panel (kể cả nút, ô lưới) hoặc vừa mở thì panel nổi lên trên các panel khác,
///   kể cả panel nằm ở Canvas khác (mỗi panel cấp cao có Canvas con Override Sorting, thứ tự 30..59, dưới Pause 60, tooltip 110+).
/// - Close On Escape: bấm Esc thì đóng panel (qua UI_Escape: một lần Esc đóng mọi panel đang mở). Panel có Esc riêng (Craft, Shop, Stash...) để tắt.
/// - Không kéo khi đang cầm vật phẩm trên con trỏ.
/// Dùng polling chuột thay vì IDragHandler để không cướp click của các nút/ô con.
/// </summary>
[DisallowMultipleComponent]
public class UI_Draggable_Panel : MonoBehaviour
{
    [Tooltip("Panel được kéo. Bỏ trống = chính object này.")]
    [SerializeField] private RectTransform target;

    [Tooltip("Chiều cao dải kéo ở mép trên (pixel canvas). 0 = kéo ở bất kỳ phần trống nào của panel.")]
    [SerializeField, Min(0f)] private float headerHeight = 0f;

    [SerializeField] private bool clampToScreen = true;
    [SerializeField] private bool bringToFront = true;

    [Tooltip("Nổi lên trên cả panel ở Canvas khác bằng Canvas con Override Sorting. Tắt cho panel nằm trong panel khác (lưới Relic...) hoặc popup của bản đồ.")]
    [SerializeField] private bool floatAboveCanvases = true;

    [Tooltip("Bấm Esc thì đóng (SetActive false) panel này. Chỉ bật cho panel không có Esc riêng (Inventory, Character Overview...).")]
    [SerializeField] private bool closeOnEscape = false;

    private const int BaseSortingOrder = 30;
    private const int MaxSlots = 29;
    private static readonly List<UI_Draggable_Panel> OpenStack = new List<UI_Draggable_Panel>();
    private Canvas panelCanvas;

    private static readonly List<RaycastResult> Results = new List<RaycastResult>();

    private Canvas canvas;
    private bool dragging;
    private Vector2 lastMouse;

    private void Awake()
    {
        if (target == null) target = transform as RectTransform;
    }

    private void OnEnable()
    {
        if (target == null) target = transform as RectTransform;
        if (bringToFront && target != null) BringToFront(); // panel vừa mở nổi lên trên cùng
    }

    private void OnDisable()
    {
        dragging = false;
        OpenStack.Remove(this);
        Renumber();
    }

    private void OnDestroy()
    {
        OpenStack.Remove(this);
    }

    // Panel cấp cao (không nằm trong một UI_Draggable_Panel khác) mới có Canvas con riêng.
    private bool IsTopLevel => transform.parent == null || transform.parent.GetComponentInParent<UI_Draggable_Panel>() == null;

    private void BringToFront()
    {
        target.SetAsLastSibling();
        if (!floatAboveCanvases || !IsTopLevel) return;

        if (panelCanvas == null)
        {
            panelCanvas = target.GetComponent<Canvas>();
            if (panelCanvas == null) panelCanvas = target.gameObject.AddComponent<Canvas>();
            panelCanvas.overrideSorting = true;
            if (target.GetComponent<GraphicRaycaster>() == null) target.gameObject.AddComponent<GraphicRaycaster>();
        }

        OpenStack.Remove(this);
        OpenStack.Add(this);
        Renumber();
    }

    // Panel mở sau/bấm sau nằm trên: thứ tự 30..58 trong OpenStack (dưới Pause 60, tooltip 110+, vật phẩm đang cầm 120).
    private static void Renumber()
    {
        for (int i = 0; i < OpenStack.Count; i++)
        {
            UI_Draggable_Panel p = OpenStack[i];
            if (p == null || p.panelCanvas == null) continue;
            p.panelCanvas.sortingOrder = BaseSortingOrder + Mathf.Min(i, MaxSlots - 1);
        }
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (target == null) return;

        if (closeOnEscape && target.gameObject.activeInHierarchy && UI_Escape.ClosePressed())
        {
            target.gameObject.SetActive(false);
            return;
        }

        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame) TryBegin(mouse.position.ReadValue());

        if (!dragging) return;

        if (!mouse.leftButton.isPressed)
        {
            dragging = false;
            return;
        }

        Vector2 now = mouse.position.ReadValue();
        Vector2 delta = now - lastMouse;
        lastMouse = now;
        if (delta == Vector2.zero) return;

        if (canvas == null) { canvas = GetComponentInParent<Canvas>(); if (canvas != null) canvas = canvas.rootCanvas; }
        float scale = canvas != null ? Mathf.Max(0.0001f, canvas.scaleFactor) : 1f;

        target.anchoredPosition += delta / scale;
        if (clampToScreen) Clamp(scale);
    }

    private void TryBegin(Vector2 screen)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        Results.Clear();
        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = screen }, Results);
        if (Results.Count == 0) return;

        // Phần tử trên cùng dưới con trỏ phải thuộc panel này.
        GameObject top = Results[0].gameObject;
        if (!top.transform.IsChildOf(target)) return;

        // Bấm vào bất cứ đâu trên panel (kể cả nút, ô lưới) đều đưa panel lên trên.
        if (bringToFront) BringToFront();

        // Chỉ kéo khi bấm vào phần trống (không tự xử lý click/kéo) và không đang cầm vật phẩm.
        if (Item_Drag_Controller.IsHoldingItem) return;
        if (IsInteractive(top, target)) return;

        if (headerHeight > 0f)
        {
            if (canvas == null) { canvas = GetComponentInParent<Canvas>(); if (canvas != null) canvas = canvas.rootCanvas; }
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners); // 1 = trên-trái
            if (screen.y < corners[1].y - headerHeight * scale) return;
        }

        dragging = true;
        lastMouse = screen;
    }

    private static bool IsInteractive(GameObject go, Transform root)
    {
        for (Transform t = go.transform; t != null; t = t.parent)
        {
            var behaviours = t.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null || b is UI_Draggable_Panel) continue;
                if (b is IPointerClickHandler || b is IPointerDownHandler || b is IDragHandler || b is IScrollHandler) return true;
            }
            if (t == root) break;
        }
        return false;
    }

    // Giữ panel trong màn hình (so sánh bằng toạ độ màn hình, đúng với mọi anchor/pivot).
    private void Clamp(float scale)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);

        float dx = 0f, dy = 0f;
        if (corners[0].x < 0f) dx = -corners[0].x;
        else if (corners[2].x > Screen.width) dx = Screen.width - corners[2].x;

        if (corners[0].y < 0f) dy = -corners[0].y;
        else if (corners[2].y > Screen.height) dy = Screen.height - corners[2].y;

        if (dx != 0f || dy != 0f) target.anchoredPosition += new Vector2(dx, dy) / scale;
    }
}
