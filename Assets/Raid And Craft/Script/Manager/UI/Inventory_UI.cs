using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Giao diện lưới Inventory. Gắn lên object PANEL Inventory (cái được bật/tắt bằng phím B qua Panel_Hotkey_Toggle).
/// Tự dựng lưới bằng code, mỗi ô = Cell Size (đặt 60 đơn vị Canvas trên màn hình tham chiếu 1920x1080);
/// vật phẩm Grid Size 2x3 vẽ sprite đúng 120x180 (w x Cell Size, h x Cell Size, không có khe hở).
/// Nền ô / nền vật phẩm / hover / vùng thả có thể gán Sprite; bỏ trống thì dùng màu phẳng.
/// Cách chơi (click-nhấc / click-thả):
///   - Chuột trái vào vật phẩm: nhấc lên con trỏ. Chuột trái vào lưới khi đang cầm: thả xuống
///     (ô trống = đặt, đè đúng một chồng cùng loại = gộp tới Max Stack và phần dư ở lại con trỏ, đè đúng một chồng khác = đổi chỗ).
///   - Ctrl + chuột trái khi panel Stash đang mở: chuyển nhanh món giữa Inventory và Stash.
///   - Ctrl + chuột trái vào Rune/Skill Rune khi Magic Circuit đang mở: lắp vào ô trống đầu tiên.
///   - Ctrl + chuột trái vào trang bị (không cầm gì): mặc luôn. Đang mở bảng Craft/Forge và món phù hợp thì đưa vào bàn.
///   - Rê chuột vào vật phẩm: tooltip. Đang cầm vật phẩm: vùng thả hiện xanh (được) hoặc đỏ (không được).
///   - Đóng panel thì vật phẩm đang cầm tự về lại Inventory.
/// Ô trang bị là Equipment_Slot_UI riêng.
/// </summary>
[DisallowMultipleComponent]
public class Inventory_UI : MonoBehaviour
{
    [Header("Nguồn dữ liệu")]
    [Tooltip("Kho hiển thị (Inventory, Relic_Grid...). Bỏ trống thì tự tìm Inventory (hoặc Relic_Grid nếu bật Use Relic Grid) trong Scene (Player).")]
    [SerializeField] private Grid_Item_Container inventory;

    [Tooltip("Bật cho panel Relic Grid: tự tìm Relic_Grid của Player thay vì Inventory.")]
    [SerializeField] private bool useRelicGrid;

    [Tooltip("Bật cho panel Stash: tự tìm Stash (kho chung tài khoản) của Player thay vì Inventory.")]
    [SerializeField] private bool useStash;

    [Tooltip("Bỏ trống thì lấy Character_Equipment cùng object với Inventory (dùng cho Ctrl + chuột trái để mặc).")]
    [SerializeField] private Character_Equipment equipment;

    [Header("Bố cục")]
    [Tooltip("Vùng chứa lưới. Bỏ trống = chính object này. Lưới được neo ở góc trên-trái vùng này.")]
    [SerializeField] private RectTransform gridContainer;

    [Tooltip("Cạnh một ô (đơn vị Canvas). Ô cơ sở của dự án = 48 trên màn hình tham chiếu 1920x1080.")]
    [SerializeField, Min(8f)] private float cellSize = Item_UI_Metrics.DefaultCellSize;

    [Tooltip("Khoảng cách từ góc trên-trái vùng chứa tới góc trên-trái lưới (X sang phải, Y xuống dưới).")]
    [SerializeField] private Vector2 gridOffset = new Vector2(8f, 8f);

    [Tooltip("Khe hở giữa các ô (đơn vị Canvas). Dùng sprite vẽ đúng w x Cell Size thì để 0.")]
    [SerializeField, Min(0f)] private float cellGap = 0f;

    [Tooltip("Đặt kích thước Grid Container = lưới + Grid Offset hai bên. Bật khi Grid Container là Content của ScrollRect (cuộn ngang/dọc).")]
    [SerializeField] private bool fitContainerToGrid;

    [Tooltip("Tự chọn cỡ ô để lưới lấp đầy Grid Container (giữ ô vuông, căn giữa; Grid Offset = lề tối thiểu). Ghi đè Cell Size.")]
    [SerializeField] private bool fitCellsToContainer;

    [Header("Sprite (tùy chọn)")]
    [Tooltip("Sprite nền mỗi ô. Bỏ trống = dùng màu Cell Color. Có sprite thì ô hiện đúng màu gốc của sprite (không nhuộm).")]
    [SerializeField] private Sprite cellSprite;

    [Tooltip("Sprite nền vật phẩm (nằm dưới icon), kích thước nên = GridSize x Cell Size. Bỏ trống = dùng Item Back Color.")]
    [SerializeField] private Sprite itemBackSprite;

    [Tooltip("Sprite viền/sáng khi rê chuột vào vật phẩm. Bỏ trống = dùng Hover Color.")]
    [SerializeField] private Sprite hoverSprite;

    [Tooltip("Sprite vùng thả khi ĐƯỢC đặt. Bỏ trống = dùng Drop Ok Color.")]
    [SerializeField] private Sprite dropOkSprite;

    [Tooltip("Sprite vùng thả khi KHÔNG được đặt. Bỏ trống = dùng Drop Bad Color.")]
    [SerializeField] private Sprite dropBadSprite;

    [Header("Màu (dùng khi chưa gán sprite)")]
    [SerializeField] private Color cellColor = new Color(1f, 1f, 1f, 0.07f);
    [SerializeField] private Color itemBackColor = new Color(0.12f, 0.15f, 0.22f, 0.9f);
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 1f, 0.18f);
    [SerializeField] private Color dropOkColor = new Color(0.2f, 0.9f, 0.3f, 0.35f);
    [SerializeField] private Color dropBadColor = new Color(0.95f, 0.2f, 0.2f, 0.35f);

    private RectTransform gridRect;
    private RectTransform cellsRoot;
    private RectTransform itemsRoot;
    private Image hoverImage;
    private Image dropImage;
    private UI_Pointer_Relay relay;

    private Canvas rootCanvas;
    private bool built;
    private bool pointerInside;
    private int builtWidth = -1;
    private int builtHeight = -1;

    private bool hoverShown;
    private Vector2Int hoverOrigin;

    private float CellStep => cellSize;

    // ------------------------------------------------------------------
    // VÒNG ĐỜI
    // ------------------------------------------------------------------

    private void OnEnable()
    {
        if (useRelicGrid && !relicViews.Contains(this)) relicViews.Add(this);
        pointerInside = false;
        Item_UI_Metrics.CellSize = cellSize;

        rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
        Item_UI_Metrics.ReferenceCanvas = rootCanvas;

        EnsureBuilt();
        if (TryResolve()) Subscribe();
    }

    private void OnDisable()
    {
        relicViews.Remove(this);
        Unsubscribe();
        pointerInside = false;
        HideHover();
        HideDropPreview();
        Item_Tooltip_UI.HideIfExists();

        // Đóng panel khi đang cầm đồ: trả về kho để không mất, không kẹt chuột.
        Item_Drag_Controller.ReturnHeldIfAny();
    }

    private bool subscribed;

    [Header("Điều kiện mặc")]
    [Tooltip("Màu nhân vào ô vật phẩm không đủ điều kiện mặc.")]
    [SerializeField] private Color lockedTint = new Color(1f, 0.35f, 0.35f, 1f);

    private readonly System.Collections.Generic.List<(Image back, Color baseColor, Item_Instance instance)> instanceViews =
        new System.Collections.Generic.List<(Image, Color, Item_Instance)>();
    private float tintTimer;

    private bool TryResolve()
    {
        if (inventory == null)
            inventory = useStash ? (Grid_Item_Container)Stash.Active
                : useRelicGrid ? (Grid_Item_Container)Relic_Grid.Active
                : FindFirstObjectByType<Inventory>();
        if (inventory == null) return false;

        if (equipment == null) equipment = inventory.GetComponent<Character_Equipment>();

        RebuildCellsIfResized();
        RebuildItems();
        return true;
    }

    private void Subscribe()
    {
        if (subscribed || inventory == null) return;

        inventory.OnContainerChanged += HandleContainerChanged;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;

        if (inventory != null) inventory.OnContainerChanged -= HandleContainerChanged;
        subscribed = false;
    }

    private void HandleContainerChanged()
    {
        RebuildCellsIfResized();
        RebuildItems();
        hoverShown = false; // buộc Update tính lại hover/tooltip với nội dung mới
    }

    private void Update()
    {
        // Player có thể được tạo sau khi panel bật: thử lại cho tới khi tìm được kho.
        if (inventory == null || !subscribed)
        {
            if (TryResolve()) Subscribe();
            return;
        }

        tintTimer -= Time.unscaledDeltaTime;
        if (tintTimer <= 0f)
        {
            tintTimer = 0.25f;
            RefreshLockedTint();
        }

        if (!pointerInside)
        {
            if (hoverShown) HideHover();
            HideDropPreview();
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !TryGetGridPixel(mouse.position.ReadValue(), out Vector2 gridPixel)) return;

        Grid_Placement held = Item_Drag_Controller.IsHoldingItem ? Item_Drag_Controller.Instance.Held : default;

        if (!held.IsEmpty)
        {
            HideHover();
            Item_Tooltip_UI.HideIfExists();
            ShowDropPreview(held, GetDropOrigin(held, gridPixel));
            return;
        }

        HideDropPreview();
        UpdateHover(CellAt(gridPixel));
    }

    // ------------------------------------------------------------------
    // HOVER / TOOLTIP
    // ------------------------------------------------------------------

    private void UpdateHover(Vector2Int cell)
    {
        if (inventory.TryGetPlacementAt(cell, out Grid_Placement placement))
        {
            if (hoverShown && hoverOrigin == placement.Origin) return;

            hoverShown = true;
            hoverOrigin = placement.Origin;

            PlaceRect(hoverImage.rectTransform, placement.Origin, placement.Size);
            hoverImage.gameObject.SetActive(true);
            Item_Tooltip_UI.Instance.Show(placement);
        }
        else if (hoverShown)
        {
            HideHover();
        }
    }

    private void HideHover()
    {
        hoverShown = false;
        if (hoverImage != null) hoverImage.gameObject.SetActive(false);
        Item_Tooltip_UI.HideIfExists();
    }

    private void ShowDropPreview(Grid_Placement held, Vector2Int origin)
    {
        PlaceRect(dropImage.rectTransform, origin, held.Size);
        bool canDrop = inventory.CanDrop(held, origin);
        ApplyVisual(dropImage, canDrop ? dropOkSprite : dropBadSprite, canDrop ? dropOkColor : dropBadColor);
        dropImage.gameObject.SetActive(true);
    }

    private void HideDropPreview()
    {
        if (dropImage != null && dropImage.gameObject.activeSelf) dropImage.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    // CLICK
    // ------------------------------------------------------------------

    private void HandleClick(PointerEventData eventData)
    {
        if (inventory == null || !TryGetGridPixel(eventData.position, out Vector2 gridPixel)) return;

        Item_Drag_Controller drag = Item_Drag_Controller.Instance;

        if (!drag.Held.IsEmpty)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            DropHeld(drag, gridPixel);
            return;
        }

        Vector2Int cell = CellAt(gridPixel);
        if (!inventory.TryGetPlacementAt(cell, out Grid_Placement placement)) return;

        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (Craft_UI.CtrlHeld)
        {
            // Ctrl + chuột trái: bảng Craft/Forge đang mở và món hợp tab -> lên bàn (từ Inventory hoặc Stash). Ưu tiên cao nhất.
            if (Craft_UI.IsShowing && (inventory is Inventory || inventory is Stash) && Craft_UI.Instance.TryQuickAddFrom(inventory, placement))
            {
                Item_Tooltip_UI.HideIfExists();
                return;
            }

            // Ctrl + chuột trái: chuyển nhanh giữa Inventory và Stash (panel Stash đang mở).
            if (TryQuickMoveStash(cell, placement))
            {
                Item_Tooltip_UI.HideIfExists();
                return;
            }

            // Ctrl + chuột trái: chuyển nhanh relic giữa Inventory và Relic Grid (panel Relic đang mở).
            if (TryQuickMoveRelic(cell, placement))
            {
                Item_Tooltip_UI.HideIfExists();
                return;
            }

            // Ctrl + chuột trái: Magic Circuit đang mở và món là Rune/Skill Rune -> lắp vào ô trống đầu tiên.
            if (Magic_Circuit_UI.IsShowing && inventory is Inventory && placement.Instance == null && Magic_Circuit.IsSocketable(placement.Item))
            {
                Magic_Circuit circuit = inventory.GetComponent<Magic_Circuit>();
                if (circuit != null && circuit.TryQuickSocket(placement.Item))
                {
                    Item_Tooltip_UI.HideIfExists();
                    return;
                }
            }

            // Ctrl + chuột trái: nếu bảng Craft/Forge đang mở và món phù hợp thì đưa vào bàn, không thì mặc trang bị.
            if (Craft_UI.IsShowing && Craft_UI.Instance.TryQuickAdd(placement))
            {
                Item_Tooltip_UI.HideIfExists();
                return;
            }

            if (placement.Instance != null &&
                equipment != null &&
                equipment.CanEquip(placement.Instance.Base))
            {
                Item_Tooltip_UI.HideIfExists();
                equipment.TryEquip(placement.Instance);
            }
            return;
        }

        if (inventory.TryRemoveAt(cell, out Grid_Placement removed))
        {
            Item_Tooltip_UI.HideIfExists();
            drag.SetHeld(removed);
        }
    }

    // Đang ở Relic Grid -> về Inventory; đang ở Inventory và panel Relic Grid đang mở -> vào lưới.
    private bool TryQuickMoveRelic(Vector2Int cell, Grid_Placement placement)
    {
        if (!(placement.Item is Relic_Item_Data)) return false;

        Grid_Item_Container target;
        if (inventory is Relic_Grid) target = inventory.GetComponent<Inventory>();
        else
        {
            Relic_Grid grid = Relic_Grid.Active;
            target = grid != null && Relic_Grid_Panel_Open ? grid : null;
        }
        return MoveTo(target, cell, placement);
    }

    // Đang ở Stash -> về Inventory; đang ở Inventory và panel Stash đang mở -> vào ô cố định (Stash đặc biệt) hoặc Stash thường.
    private bool TryQuickMoveStash(Vector2Int cell, Grid_Placement placement)
    {
        Grid_Item_Container target = null;
        bool stashOpen = Stash_Panel.IsShowing || (Special_Stash_UI.Instance != null && Special_Stash_UI.Instance.isActiveAndEnabled);
        if (inventory is Stash) target = inventory.GetComponent<Inventory>();
        else if (inventory is Inventory && stashOpen)
        {
            // Món có chỗ cố định trong Stash đặc biệt (Q6b) thì nhảy vào đúng ô đó.
            if (Special_Stash_UI.TryDepositFromInventory(inventory, cell, placement)) return true;
            target = Stash.Active;
        }
        if (target == null) return false;

        MoveTo(target, cell, placement); // đích hết chỗ: vẫn coi là đã xử lý, không rơi xuống mặc trang bị
        return true;
    }

    // Chuyển nguyên chồng/món ở ô cell sang kho target (phần không vừa thì trả về chỗ cũ).
    private bool MoveTo(Grid_Item_Container target, Vector2Int cell, Grid_Placement placement)
    {
        if (target == null || !target.Accepts(placement.Item) || !target.CanAdd(placement.Item, placement.Count)) return false;
        if (!inventory.TryRemoveAt(cell, out Grid_Placement removed)) return false;

        int left = removed.Instance != null ? (target.AddInstance(removed.Instance) ? 0 : 1) : target.Add(removed.Item, removed.Count);
        if (left > 0) inventory.TryPlace(new Grid_Placement(removed.Item, removed.Instance, left, removed.Origin), removed.Origin);
        return true;
    }

    // Có panel Inventory_UI nào của Relic Grid đang bật không.
    private static readonly System.Collections.Generic.List<Inventory_UI> relicViews = new System.Collections.Generic.List<Inventory_UI>();
    private static bool Relic_Grid_Panel_Open
    {
        get
        {
            foreach (Inventory_UI v in relicViews) if (v != null && v.isActiveAndEnabled) return true;
            return false;
        }
    }

    private void DropHeld(Item_Drag_Controller drag, Vector2 gridPixel)
    {
        Grid_Placement held = drag.Held;
        Vector2Int origin = GetDropOrigin(held, gridPixel);

        if (inventory.TryDrop(held, origin, out Grid_Placement leftover))
        {
            drag.SetHeld(leftover); // rỗng = tay trống; phần dư khi gộp quá Max Stack ở lại con trỏ
        }
    }

    // ------------------------------------------------------------------
    // TOẠ ĐỘ
    // ------------------------------------------------------------------

    // Toạ độ pixel (đơn vị Canvas) trong lưới: (0,0) = góc trên-trái, x sang phải, y xuống dưới.
    private bool TryGetGridPixel(Vector2 screenPosition, out Vector2 gridPixel)
    {
        gridPixel = default;
        if (gridRect == null) return false;

        Camera cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gridRect, screenPosition, cam, out Vector2 local)) return false;

        gridPixel = new Vector2(local.x, -local.y); // pivot trên-trái nên local.y <= 0
        return true;
    }

    private Vector2Int CellAt(Vector2 gridPixel)
    {
        return new Vector2Int(Mathf.FloorToInt(gridPixel.x / CellStep), Mathf.FloorToInt(gridPixel.y / CellStep));
    }

    // Vật phẩm được căn giữa theo con trỏ; kẹp vào trong lưới để thả sát mép vẫn dễ.
    private Vector2Int GetDropOrigin(Grid_Placement held, Vector2 gridPixel)
    {
        Vector2 size = (Vector2)held.Size * CellStep;
        Vector2 topLeft = gridPixel - size * 0.5f;

        var origin = new Vector2Int(Mathf.RoundToInt(topLeft.x / CellStep), Mathf.RoundToInt(topLeft.y / CellStep));
        origin.x = Mathf.Clamp(origin.x, 0, Mathf.Max(0, inventory.Width - held.Size.x));
        origin.y = Mathf.Clamp(origin.y, 0, Mathf.Max(0, inventory.Height - held.Size.y));
        return origin;
    }

    private void PlaceRect(RectTransform rect, Vector2Int origin, Vector2Int size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(origin.x * CellStep + cellGap * 0.5f, -(origin.y * CellStep + cellGap * 0.5f));
        rect.sizeDelta = new Vector2(size.x * CellStep - cellGap, size.y * CellStep - cellGap);
    }

    // ------------------------------------------------------------------
    // DỰNG GIAO DIỆN
    // ------------------------------------------------------------------

    private void EnsureBuilt()
    {
        if (built) return;
        built = true;

        if (gridContainer == null) gridContainer = (RectTransform)transform;

        var gridObject = new GameObject("Inventory_Grid", typeof(RectTransform), typeof(LayoutElement));
        gridObject.transform.SetParent(gridContainer, false);
        gridObject.GetComponent<LayoutElement>().ignoreLayout = true; // panel có Layout Group cũng không xếp lưới
        gridRect = (RectTransform)gridObject.transform;
        gridRect.anchorMin = gridRect.anchorMax = new Vector2(0f, 1f);
        gridRect.pivot = new Vector2(0f, 1f);
        gridRect.anchoredPosition = new Vector2(gridOffset.x, -gridOffset.y);

        cellsRoot = CreateChild("Cells", gridRect);
        itemsRoot = CreateChild("Items", gridRect);

        hoverImage = CreateOverlay("Hover_Highlight", hoverSprite, hoverColor);
        dropImage = CreateOverlay("Drop_Preview", dropOkSprite, dropOkColor);

        // Vùng bắt chuột phủ cả lưới, nằm trên cùng. Gần như trong suốt nhưng vẫn nhận raycast.
        RectTransform hit = CreateChild("Hit_Area", gridRect);
        var hitImage = hit.gameObject.AddComponent<Image>();
        hitImage.color = new Color(1f, 1f, 1f, 0.004f);
        hitImage.raycastTarget = true;

        relay = hit.gameObject.AddComponent<UI_Pointer_Relay>();
        relay.OnClick += HandleClick;
        relay.OnEnter += HandlePointerEnter;
        relay.OnExit += HandlePointerExit;
    }

    private void HandlePointerEnter()
    {
        pointerInside = true;
        Item_UI_Metrics.CellSize = cellSize; // vật phẩm đang cầm vẽ theo cỡ ô của lưới dưới chuột
    }

    private void HandlePointerExit()
    {
        pointerInside = false;
        HideHover();
        HideDropPreview();
    }

    // Có sprite: hiện đúng màu sprite (không nhuộm). Không có sprite: tô màu phẳng như cũ.
    private static void ApplyVisual(Image image, Sprite sprite, Color fallbackColor)
    {
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced; // sprite có Border thì co giãn 9-slice, không có thì vẽ bình thường
            image.color = Color.white;
        }
        else
        {
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = fallbackColor;
        }
    }

    private Image CreateOverlay(string objectName, Sprite sprite, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(gridRect, false);

        var image = go.GetComponent<Image>();
        ApplyVisual(image, sprite, color);
        image.raycastTarget = false;
        go.SetActive(false);
        return image;
    }

    private static RectTransform CreateChild(string objectName, RectTransform parent)
    {
        return UI_Builder.CreateStretchedChild(objectName, parent);
    }

    // Fit Cells To Container: cỡ ô = lớn nhất mà cả lưới vẫn nằm trong Grid Container (chừa Grid Offset làm lề tối thiểu),
    // rồi đặt lưới vào giữa để lề hai bên bằng nhau.
    private void FitCellsToContainer()
    {
        if (!fitCellsToContainer || gridContainer == null || builtWidth <= 0 || builtHeight <= 0) return;

        Rect area = gridContainer.rect;
        float size = Mathf.Floor(Mathf.Min(
            (area.width - gridOffset.x * 2f) / builtWidth,
            (area.height - gridOffset.y * 2f) / builtHeight));
        if (size < 8f) return;

        cellSize = size;
        Item_UI_Metrics.CellSize = size;
        Vector2 grid = new Vector2(builtWidth, builtHeight) * size;
        gridRect.anchoredPosition = new Vector2(
            Mathf.Round((area.width - grid.x) * 0.5f),
            -Mathf.Round((area.height - grid.y) * 0.5f));
    }

    // Vẽ lại các ô nền khi kho đổi kích thước (mở rộng) và cập nhật cỡ lưới.
    private void RebuildCellsIfResized()
    {
        if (inventory == null || gridRect == null) return;
        if (inventory.Width == builtWidth && inventory.Height == builtHeight) return;

        builtWidth = inventory.Width;
        builtHeight = inventory.Height;

        FitCellsToContainer();
        gridRect.sizeDelta = new Vector2(builtWidth * CellStep, builtHeight * CellStep);
        if (fitContainerToGrid && gridContainer != null && gridContainer != transform)
        {
            Vector2 size = gridRect.sizeDelta + gridOffset * 2f;
            gridContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            gridContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
        }

        foreach (Transform child in cellsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        for (int y = 0; y < builtHeight; y++)
        {
            for (int x = 0; x < builtWidth; x++)
            {
                var go = new GameObject("Cell", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(cellsRoot, false);

                var image = go.GetComponent<Image>();
                ApplyVisual(image, cellSprite, cellColor);
                image.raycastTarget = false;

                PlaceRect(image.rectTransform, new Vector2Int(x, y), Vector2Int.one);
            }
        }
    }

    // Vẽ lại toàn bộ vật phẩm (kho nhỏ nên đủ nhanh và đơn giản).
    private void RebuildItems()
    {
        if (inventory == null || itemsRoot == null) return;

        instanceViews.Clear();

        foreach (Transform child in itemsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        for (int i = 0; i < inventory.PlacementCount; i++)
        {
            CreateItemView(inventory.GetPlacement(i));
        }

        RefreshLockedTint();
    }

    // Món không đủ điều kiện mặc thì nhuộm đỏ (cập nhật định kỳ vì chỉ số/cấp có thể đổi).
    private void RefreshLockedTint()
    {
        foreach (var v in instanceViews)
        {
            if (v.back == null) continue;

            bool locked = equipment != null && !equipment.MeetsRequirements(v.instance);
            v.back.color = locked ? v.baseColor * lockedTint : v.baseColor;
        }
    }

    private void CreateItemView(Grid_Placement placement)
    {
        if (placement.IsEmpty) return;

        var go = new GameObject(placement.Item.name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(itemsRoot, false);

        var back = go.GetComponent<Image>();
        ApplyVisual(back, itemBackSprite, itemBackColor);
        back.raycastTarget = false;
        if (placement.Instance != null) instanceViews.Add((back, back.color, placement.Instance));
        PlaceRect(back.rectTransform, placement.Origin, placement.Size);

        Sprite sprite = placement.Item.Icon;
        if (sprite != null)
        {
            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(go.transform, false);

            var icon = iconObject.GetComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = false; // sprite vẽ đúng theo khối GridSize x ô cơ sở
            icon.raycastTarget = false;
            UI_Builder.Stretch((RectTransform)iconObject.transform, 0f);
        }
        else
        {
            TextMeshProUGUI label = UI_Builder.CreateText("Name", go.transform, 13f, TextAlignmentOptions.Center);
            label.text = placement.Item.DisplayName;
            UI_Builder.Stretch((RectTransform)label.transform, 2f);
        }

        if (placement.Count > 1)
        {
            TextMeshProUGUI count = UI_Builder.CreateText("Count", go.transform, 16f, TextAlignmentOptions.BottomRight);
            count.text = placement.Count.ToString();
            count.fontStyle = FontStyles.Bold;
            UI_Builder.Stretch((RectTransform)count.transform, 3f);
        }
    }

    private void OnValidate()
    {
        cellSize = Mathf.Max(8f, cellSize);
    }
}
