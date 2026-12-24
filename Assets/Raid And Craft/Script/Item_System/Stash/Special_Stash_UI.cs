using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Giao diện Stash đặc biệt (Q6b). Gắn lên một vùng (RectTransform) trong panel Stash: tự dựng hàng tab lớn, hàng tab con và lưới ô
/// theo Stash_Layout (bỏ trống Layout = tìm Resources/Stash_Layout).
/// - Ô cố định (Section): luôn hiện, số lượng 0 thì icon mờ. Lưới stack lớn: món khớp Filter mà không nằm trong Section.
/// - Chuột trái vào ô: nhấc tối đa Max Stack lên con trỏ (thả vào Inventory). Đang cầm đồ thì click bất kỳ ô nào: gửi vào đúng chỗ.
/// - Ctrl + chuột trái vào ô: chuyển tối đa Max Stack về Inventory.
/// - Ctrl + chuột trái ở Inventory khi panel Stash đang mở: món có chỗ trong Layout nhảy vào đúng ô (tự chuyển tab), không thì vào Stash thường.
/// - General Panel (tuỳ chọn): panel lưới Stash thường (Inventory_UI + Use Stash), thêm thành tab đầu "Stash".
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class Special_Stash_UI : MonoBehaviour
{
    [SerializeField] private Stash_Layout layout;

    [Tooltip("Panel Stash thường (lưới Q6a). Gán vào thì có thêm tab 'Stash' đầu tiên để bật/tắt nó.")]
    [SerializeField] private GameObject generalPanel;
    [SerializeField] private string generalTabName = "Stash";

    [Header("Deposit All")]
    [Tooltip("Nút gửi hết (tuỳ chọn). Hoặc tự gắn OnClick -> DepositAll().")]
    [SerializeField] private Button depositAllButton;
    [Tooltip("Nhóm món mà Deposit All gửi đi (mặc định không gồm Consumable để giữ thuốc trên người).")]
    [SerializeField] private List<Stash_Filter> depositAllFilters = new List<Stash_Filter>
    {
        Stash_Filter.MaterialBase, Stash_Filter.MaterialInflu, Stash_Filter.StatRune,
        Stash_Filter.SkillRune, Stash_Filter.Blueprint, Stash_Filter.Relic,
    };

    [Header("Bố cục")]
    [SerializeField, Min(16f)] private float cellSize = 56f;
    [SerializeField, Min(0f)] private float cellSpacing = 4f;
    [SerializeField, Min(16f)] private float tabHeight = 28f;
    [SerializeField, Min(0f)] private float padding = 6f;
    [Tooltip("Hiện tên mỗi Section (tên họ nguyên liệu, nhóm Rune).")]
    [SerializeField] private bool showSectionLabels = true;
    [Tooltip("Số hàng ô trống tối thiểu của tab con kiểu lưới (như Influ).")]
    [SerializeField, Min(0)] private int gridMinRows = 7;

    [Tooltip("Chiều rộng tối thiểu của một tab lớn. Tab không vừa khung thì trượt ngang (con lăn / thanh trượt).")]
    [SerializeField, Min(40f)] private float tabMinWidth = 110f;
    [Tooltip("Cỡ chữ của tab.")]
    [SerializeField, Min(8f)] private float tabFontSize = 18f;
    [Tooltip("Tự co giãn ô cho vừa chiều rộng (số cột = Layout.columns). Tắt = dùng Cell Size.")]
    [SerializeField] private bool fitCellsToWidth = true;

    [Header("Thanh trượt")]
    [Tooltip("Độ dày thanh trượt dọc của lưới (cũng là cỡ núm).")]
    [SerializeField, Min(6f)] private float sliderThickness = 16f;
    [Tooltip("Độ dày thanh trượt ngang dưới hàng tab lớn.")]
    [SerializeField, Min(4f)] private float tabSliderThickness = 10f;
    [Tooltip("Sprite núm (để trống = vuông).")]
    [SerializeField] private Sprite sliderKnobSprite;
    [SerializeField] private Color sliderTrackColor = new Color(0.05f, 0.05f, 0.05f, 1f);
    [SerializeField] private Color sliderKnobColor = new Color(0.02f, 0.02f, 0.02f, 1f);

    [Header("Màu / Sprite (trống = màu phẳng)")]
    [SerializeField] private Sprite cellSprite;
    [Tooltip("Sprite nút tab lớn/nhỏ (trống = màu phẳng).")]
    [SerializeField] private Sprite tabSprite;
    [SerializeField] private Color cellColor = new Color(0.16f, 0.16f, 0.16f, 1f);
    [SerializeField] private Color tabOnColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    [SerializeField] private Color tabOffColor = new Color(0.08f, 0.08f, 0.08f, 1f);
    [Tooltip("Tab con đang chọn (kiểu bìa hồ sơ: trùng màu nền lưới).")]
    [SerializeField] private Color subTabOnColor = new Color(0.36f, 0.36f, 0.36f, 1f);
    [SerializeField] private Color subTabOffColor = new Color(0.2f, 0.2f, 0.2f, 1f);
    [Tooltip("Nền vùng lưới ô.")]
    [SerializeField] private Color contentBackColor = new Color(0.36f, 0.36f, 0.36f, 1f);
    [SerializeField, Range(0f, 1f)] private float emptyIconAlpha = 0.25f;

    private static Special_Stash_UI instance;
    public static Special_Stash_UI Instance => instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private RectTransform tabBar, subBar, scrollRoot, content;
    private ScrollRect tabScroll, gridScroll;
    private readonly List<Image> tabImages = new List<Image>();
    private readonly List<Image> subImages = new List<Image>();
    private int currentTab; // -1 = tab Stash thường
    private int currentSub;
    private bool built;
    private Special_Stash special;

    private int TabOffset => generalPanel != null ? 1 : 0;
    public Stash_Layout Layout => layout;

    /// <summary>Khoảng từ mép trên tới hàng tab con (= chỗ General Panel nên bắt đầu).</summary>
    public float BodyTop => tabHeight + 2f + tabSliderThickness + 4f;

    private const float SliderInset = 6f;
    /// <summary>Bề rộng cột thanh trượt dọc bên phải vùng lưới (khoảng hở + thanh + lề).</summary>
    public float SliderColumn => sliderThickness + SliderInset * 2f;

    private void Awake()
    {
        if (layout == null) layout = Resources.Load<Stash_Layout>("Stash_Layout");
        if (depositAllButton != null) depositAllButton.onClick.AddListener(() => DepositAll());
    }

    private void OnEnable()
    {
        instance = this;
        if (layout == null)
        {
            Debug.LogWarning($"[{nameof(Special_Stash_UI)}] Chưa có Stash_Layout (gán vào hoặc đặt Resources/Stash_Layout).", this);
            return;
        }

        if (!built) Build();
        special = Special_Stash.Active;
        if (special != null) special.OnChanged += Rebuild;
        Select(currentTab, currentSub);
    }

    private void OnDisable()
    {
        if (special != null) special.OnChanged -= Rebuild;
        if (instance == this) instance = null;
        Item_Tooltip_UI.HideIfExists();
    }

    // ------------------------------------------------------------------
    // DỰNG
    // ------------------------------------------------------------------

    private void Build()
    {
        built = true;
        var root = (RectTransform)transform;

        // Hàng tab lớn: trượt ngang (con lăn chuột / thanh trượt bên dưới) khi không đủ chỗ
        tabBar = TabStrip(root, out tabScroll);
        Scroll_Slider_Link tabSlider = Scroll_Slider_Link.Create("Tabs_Slider", root, tabScroll,
            Scroll_Slider_Link.Axis.Horizontal, tabSliderThickness, sliderKnobSprite, sliderTrackColor, sliderKnobColor, false);
        var tsRect = (RectTransform)tabSlider.transform;
        tsRect.anchorMin = new Vector2(0f, 1f);
        tsRect.anchorMax = new Vector2(1f, 1f);
        tsRect.pivot = new Vector2(0.5f, 1f);
        tsRect.offsetMin = new Vector2(padding, -(tabHeight + 2f + tabSliderThickness));
        tsRect.offsetMax = new Vector2(-padding, -(tabHeight + 2f));

        subBar = Bar("Sub_Tabs", root, BodyTop);
        subBar.GetComponent<HorizontalLayoutGroup>().spacing = 2f;

        // Vùng lưới (nền + cuộn dọc + thanh trượt dọc bên phải). scrollRoot bật/tắt cả cụm.
        scrollRoot = UI_Builder.CreateStretchedChild("Scroll_Area", root);
        scrollRoot.offsetMin = new Vector2(padding, 0f);
        scrollRoot.offsetMax = new Vector2(-padding, -(BodyTop + tabHeight));
        var back = scrollRoot.gameObject.AddComponent<Image>();
        back.color = contentBackColor;

        RectTransform scrollRect = UI_Builder.CreateStretchedChild("Scroll", scrollRoot);
        scrollRect.offsetMax = new Vector2(-SliderColumn, 0f);
        var scroll = scrollRect.gameObject.AddComponent<Wheel_Scroll_Rect>();
        gridScroll = scroll;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 30f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        Scroll_Slider_Link gridSlider = Scroll_Slider_Link.Create("Grid_Slider", scrollRoot, scroll,
            Scroll_Slider_Link.Axis.Vertical, sliderThickness, sliderKnobSprite, sliderTrackColor, sliderKnobColor, false);
        var gsRect = (RectTransform)gridSlider.transform;
        gsRect.anchorMin = new Vector2(1f, 0f);
        gsRect.anchorMax = new Vector2(1f, 1f);
        gsRect.pivot = new Vector2(1f, 0.5f);
        gsRect.sizeDelta = new Vector2(sliderThickness, -SliderInset * 2f);
        gsRect.anchoredPosition = new Vector2(-SliderInset, 0f);

        RectTransform viewport = UI_Builder.CreateStretchedChild("Viewport", scrollRect);
        var vpImage = viewport.gameObject.AddComponent<Image>();
        vpImage.color = new Color(0f, 0f, 0f, 0.01f); // nhận cuộn chuột
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewport, false);
        content = (RectTransform)contentGo.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var v = contentGo.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
        v.spacing = cellSpacing;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;

        // Tab lớn
        if (generalPanel != null) tabImages.Add(TabButton(tabBar, generalTabName, () => Select(-1, 0), tabMinWidth));
        for (int t = 0; t < layout.tabs.Count; t++)
        {
            int index = t;
            tabImages.Add(TabButton(tabBar, layout.tabs[t].name, () => Select(index, 0), tabMinWidth));
        }

        if (generalPanel != null) currentTab = -1;
    }

    private RectTransform Bar(string barName, RectTransform parent, float top)
    {
        var go = new GameObject(barName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(padding, -top - tabHeight);
        rect.offsetMax = new Vector2(-padding, -top);
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        return rect;
    }

    // Hàng tab lớn nằm trong ScrollRect ngang (khung cắt bằng RectMask2D, nội dung tự giãn theo số tab).
    private RectTransform TabStrip(RectTransform parent, out ScrollRect scroll)
    {
        var viewGo = new GameObject("Tabs_View", typeof(RectTransform));
        viewGo.transform.SetParent(parent, false);
        var view = (RectTransform)viewGo.transform;
        view.anchorMin = new Vector2(0f, 1f);
        view.anchorMax = new Vector2(1f, 1f);
        view.pivot = new Vector2(0.5f, 1f);
        view.offsetMin = new Vector2(padding, -tabHeight);
        view.offsetMax = new Vector2(-padding, 0f);
        viewGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f); // nhận con lăn chuột
        viewGo.AddComponent<RectMask2D>();

        var stripGo = new GameObject("Tabs", typeof(RectTransform));
        stripGo.transform.SetParent(view, false);
        var strip = (RectTransform)stripGo.transform;
        strip.anchorMin = new Vector2(0f, 0f);
        strip.anchorMax = new Vector2(0f, 1f);
        strip.pivot = new Vector2(0f, 0.5f);
        strip.offsetMin = strip.offsetMax = Vector2.zero;
        var h = stripGo.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        stripGo.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = viewGo.AddComponent<Wheel_Scroll_Rect>();
        scroll.vertical = false;
        scroll.horizontal = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.viewport = view;
        scroll.content = strip;
        return strip;
    }

    private Image TabButton(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick, float minWidth = 70f)
    {
        var go = new GameObject("Tab_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        if (tabSprite != null)
        {
            img.sprite = tabSprite;
            img.type = tabSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
        img.color = tabOffColor;
        go.AddComponent<Button>().onClick.AddListener(onClick);
        var le = go.AddComponent<LayoutElement>();
        le.minWidth = minWidth;
        le.flexibleWidth = 0f;

        TextMeshProUGUI text = UI_Builder.CreateText("Label", go.transform, tabFontSize, TextAlignmentOptions.Center);
        UI_Builder.Stretch(text.rectTransform, 2f);
        text.text = label;
        text.raycastTarget = false;
        le.preferredWidth = Mathf.Max(minWidth, text.GetPreferredValues(label).x + 24f);
        return img;
    }

    // Cuộn hàng tab lớn để tab đang chọn lọt vào khung.
    private void RevealTab(int index)
    {
        if (tabScroll == null || index < 0 || index >= tabImages.Count) return;
        Canvas.ForceUpdateCanvases();
        RectTransform view = tabScroll.viewport;
        RectTransform tab = tabImages[index].rectTransform;
        float overflow = tabBar.rect.width - view.rect.width;
        if (overflow <= 0f) return;

        float left = tab.anchoredPosition.x - tab.rect.width * tab.pivot.x;   // trong toạ độ dải tab
        float right = left + tab.rect.width;
        float scrollX = -tabBar.anchoredPosition.x;
        if (left < scrollX) scrollX = left;
        else if (right > scrollX + view.rect.width) scrollX = right - view.rect.width;
        tabScroll.horizontalNormalizedPosition = Mathf.Clamp01(scrollX / overflow);
    }

    // ------------------------------------------------------------------
    // CHỌN TAB
    // ------------------------------------------------------------------

    /// <summary>Chuyển tới tab / tab con (tab = -1: Stash thường).</summary>
    public void Select(int tab, int sub)
    {
        if (layout == null || !built) return;
        if (tab < 0 && generalPanel == null) tab = 0;
        if (tab >= layout.tabs.Count) tab = layout.tabs.Count - 1;

        bool tabChanged = tab != currentTab || subImages.Count == 0;
        int previousSub = currentSub;
        currentTab = tab;
        currentSub = tab >= 0 ? Mathf.Clamp(sub, 0, Mathf.Max(0, layout.tabs[tab].subTabs.Count - 1)) : 0;

        for (int i = 0; i < tabImages.Count; i++) tabImages[i].color = i == currentTab + TabOffset ? tabOnColor : tabOffColor;

        bool general = currentTab < 0;
        if (generalPanel != null) generalPanel.SetActive(general);
        scrollRoot.gameObject.SetActive(!general);
        subBar.gameObject.SetActive(!general);

        if (tabChanged) RebuildSubTabs();
        for (int i = 0; i < subImages.Count; i++) subImages[i].color = i == currentSub ? subTabOnColor : subTabOffColor;
        if (tabChanged) RevealTab(currentTab + TabOffset);

        bool subChanged = tabChanged || currentSub != previousSub;
        Rebuild();
        if (subChanged && gridScroll != null && content != null)
        {
            // Đổi tab / tab con: lưới về đầu
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            gridScroll.StopMovement();
            gridScroll.verticalNormalizedPosition = 1f;
        }
    }

    private void RebuildSubTabs()
    {
        foreach (Transform c in subBar) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        subImages.Clear();
        if (currentTab < 0) return;

        List<Stash_Sub_Tab> subs = layout.tabs[currentTab].subTabs;
        for (int s = 0; s < subs.Count; s++)
        {
            int index = s;
            subImages.Add(TabButton(subBar, subs[s].name, () => Select(currentTab, index), 90f));
        }
    }

    // ------------------------------------------------------------------
    // Ô
    // ------------------------------------------------------------------

    private void Rebuild()
    {
        if (!built || content == null || !isActiveAndEnabled) return;
        Item_Tooltip_UI.HideIfExists();

        foreach (Transform c in content) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        if (currentTab < 0 || layout.tabs.Count == 0 || layout.tabs[currentTab].subTabs.Count == 0) return;

        Stash_Sub_Tab subTab = layout.tabs[currentTab].subTabs[currentSub];

        foreach (Stash_Section sec in subTab.sections)
        {
            if (sec == null || sec.items.Count == 0) continue;
            if (showSectionLabels && !string.IsNullOrEmpty(sec.label)) Label(sec.label);
            RectTransform grid = Grid();
            foreach (Item_Data item in sec.items) Cell(grid, item);
        }

        // Lưới stack lớn: món của tab con này (theo Layout.TryFind) mà không nằm trong Section.
        var extras = new List<Item_Data>();
        if (special != null)
        {
            foreach (Special_Stash.Entry e in special.Entries)
            {
                if (Stash_Layout.InSections(subTab, e.item)) continue;
                if (layout.TryFind(e.item, out int t, out int s) && t == currentTab && s == currentSub) extras.Add(e.item);
            }
        }

        int cols = Mathf.Max(1, layout.columns);
        int minRows = subTab.sections.Count == 0 ? gridMinRows : (extras.Count > 0 ? 1 : 0);
        int total = Mathf.Max(extras.Count, minRows * cols);
        total = Mathf.CeilToInt(total / (float)cols) * cols;
        if (total > 0)
        {
            if (subTab.sections.Count > 0 && showSectionLabels && extras.Count > 0) Label("Other");
            RectTransform grid = Grid();
            for (int i = 0; i < total; i++) Cell(grid, i < extras.Count ? extras[i] : null);
        }
    }

    private void Label(string text)
    {
        TextMeshProUGUI t = UI_Builder.CreateText("Label_" + text, content, 14f, TextAlignmentOptions.MidlineLeft);
        t.text = text;
        t.color = new Color(0.8f, 0.8f, 0.8f, 1f);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;
    }

    // Cỡ ô hiện tại: Fit Cells To Width thì chia đều chiều rộng vùng lưới cho Layout.columns cột.
    private float CellSizeNow
    {
        get
        {
            if (!fitCellsToWidth || content == null) return cellSize;
            int cols = Mathf.Max(1, layout.columns);
            float width = content.rect.width - padding * 2f - cellSpacing * (cols - 1);
            return width > 16f * cols ? Mathf.Floor(width / cols) : cellSize;
        }
    }

    private RectTransform Grid()
    {
        var go = new GameObject("Grid", typeof(RectTransform));
        go.transform.SetParent(content, false);
        var g = go.AddComponent<GridLayoutGroup>();
        float size = CellSizeNow;
        g.cellSize = new Vector2(size, size);
        g.spacing = new Vector2(cellSpacing, cellSpacing);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = Mathf.Max(1, layout.columns);
        return (RectTransform)go.transform;
    }

    private void Cell(RectTransform grid, Item_Data item)
    {
        var go = new GameObject(item != null ? "Cell_" + item.name : "Cell_Empty", typeof(RectTransform));
        go.transform.SetParent(grid, false);
        var back = go.AddComponent<Image>();
        back.sprite = cellSprite;
        back.color = cellColor;

        var cell = go.AddComponent<Special_Stash_Cell>();
        cell.owner = this;
        cell.item = item;
        if (item == null) return;

        int count = special != null ? special.GetCount(item) : 0;

        if (item.Icon != null)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(go.transform, false);
            UI_Builder.Stretch((RectTransform)iconGo.transform, 4f);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = item.Icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = new Color(1f, 1f, 1f, count > 0 ? 1f : emptyIconAlpha);
        }

        if (count > 0)
        {
            TextMeshProUGUI t = UI_Builder.CreateText("Count", go.transform, Mathf.Max(13f, CellSizeNow * 0.2f), TextAlignmentOptions.BottomRight);
            UI_Builder.Stretch(t.rectTransform, 3f);
            t.text = count.ToString();
        }
    }

    // ------------------------------------------------------------------
    // TƯƠNG TÁC
    // ------------------------------------------------------------------

    public void HandleCellEnter(Special_Stash_Cell cell)
    {
        if (cell.item == null || Item_Drag_Controller.IsHoldingItem) return;
        int count = special != null ? special.GetCount(cell.item) : 0;
        Item_Tooltip_UI.Instance.Show(cell.item, Mathf.Max(1, count), $"In stash: {count}");
    }

    public void HandleCellClick(Special_Stash_Cell cell, PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || special == null) return;
        Item_Drag_Controller drag = Item_Drag_Controller.Instance;

        // Đang cầm đồ: gửi vào đúng chỗ của món (ô nào được click không quan trọng).
        if (!drag.Held.IsEmpty)
        {
            Grid_Placement held = drag.Held;
            if (held.Instance != null || !Deposit(held.Item, held.Count, out int left)) return;
            if (left > 0) drag.SetHeld(new Grid_Placement(held.Item, null, left, default));
            else drag.Clear();
            return;
        }

        if (cell.item == null) return;
        int have = special.GetCount(cell.item);
        if (have <= 0) return;
        int take = Mathf.Min(have, cell.item.MaxStack);

        if (Craft_UI.CtrlHeld)
        {
            // Bảng Craft/Forge đang mở và món hợp tab: lên bàn thẳng từ Stash (Q6c).
            if (Craft_UI.IsShowing)
            {
                int onTable = Craft_UI.Instance.AddToTable(cell.item, take);
                if (onTable >= 0)
                {
                    if (onTable > 0) special.TryRemove(cell.item, onTable);
                    return;
                }
            }

            Inventory inventory = FindInventory();
            if (inventory == null) return;
            int notFit = inventory.Add(cell.item, take);
            int moved = take - notFit;
            if (moved > 0) special.TryRemove(cell.item, moved);
            return;
        }

        if (special.TryRemove(cell.item, take))
        {
            Item_Tooltip_UI.HideIfExists();
            drag.SetHeld(new Grid_Placement(cell.item, null, take, default));
        }
    }

    /// <summary>
    /// Deposit All (Q6c): gửi mọi món trong Inventory có chỗ cố định trong Layout và thuộc nhóm Deposit All Filters vào kho đặc biệt.
    /// Gắn vào OnClick của nút, hoặc gán Deposit All Button. Trả về số chồng đã gửi.
    /// </summary>
    public int DepositAll()
    {
        Inventory inventory = FindInventory();
        if (inventory == null || special == null || layout == null) return 0;

        var list = new List<Grid_Placement>();
        for (int i = 0; i < inventory.PlacementCount; i++) list.Add(inventory.GetPlacement(i));

        int moved = 0;
        foreach (Grid_Placement p in list)
        {
            if (p.Instance != null || !Special_Stash.CanStore(p.Item) || !InDepositFilters(p.Item)) continue;
            if (!layout.TryFind(p.Item, out _, out _)) continue;

            int space = special.SpaceFor(p.Item);
            int n = Mathf.Min(space, p.Count);
            if (n <= 0 || !inventory.TryRemove(p.Item, n)) continue;
            int left = special.Add(p.Item, n);
            if (left > 0) inventory.Add(p.Item, left);
            moved++;
        }
        return moved;
    }

    private bool InDepositFilters(Item_Data item)
    {
        foreach (Stash_Filter f in depositAllFilters) if (Stash_Layout.Matches(f, item)) return true;
        return false;
    }

    /// <summary>
    /// Gửi count món vào chỗ của nó: Layout có chỗ thì vào kho đặc biệt (chuyển tab tới đó), không thì vào Stash thường.
    /// left = phần không vừa. False nếu không gửi được gì vào đâu.
    /// </summary>
    public bool Deposit(Item_Data item, int count, out int left)
    {
        left = count;
        if (item == null || count <= 0) return false;

        if (special != null && layout != null && Special_Stash.CanStore(item) && layout.TryFind(item, out int t, out int s))
        {
            left = special.Add(item, count);
            if (t != currentTab || s != currentSub) Select(t, s);
            return left < count;
        }

        Stash stash = Stash.Active;
        if (stash == null || !stash.Accepts(item)) return false;
        left = stash.Add(item, count);
        return left < count;
    }

    /// <summary>
    /// Ctrl + chuột trái ở Inventory (panel Stash đang mở): món có chỗ trong Layout thì gửi vào kho đặc biệt.
    /// False = không thuộc kho đặc biệt (Inventory_UI tự đưa vào Stash thường).
    /// </summary>
    public static bool TryDepositFromInventory(Grid_Item_Container from, Vector2Int cell, Grid_Placement placement)
    {
        Special_Stash_UI ui = instance;
        if (ui == null || !ui.isActiveAndEnabled || ui.layout == null || ui.special == null) return false;
        if (placement.Instance != null || !Special_Stash.CanStore(placement.Item)) return false;
        if (!ui.layout.TryFind(placement.Item, out _, out _)) return false;
        if (ui.special.SpaceFor(placement.Item) <= 0) return true; // đầy: coi như đã xử lý, không rơi sang việc khác

        if (!from.TryRemoveAt(cell, out Grid_Placement removed)) return false;
        ui.Deposit(removed.Item, removed.Count, out int left);
        if (left > 0 && !from.TryPlace(new Grid_Placement(removed.Item, null, left, removed.Origin), removed.Origin))
            from.Add(removed.Item, left);
        return true;
    }

    private static Inventory FindInventory()
    {
        Stash stash = Stash.Active;
        Inventory inv = stash != null ? stash.GetComponent<Inventory>() : null;
        return inv != null ? inv : FindFirstObjectByType<Inventory>();
    }
}
