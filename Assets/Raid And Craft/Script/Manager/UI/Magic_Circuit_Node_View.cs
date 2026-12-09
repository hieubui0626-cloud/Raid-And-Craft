using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gắn lên MỖI nút node trong canvas Magic Circuit (bạn tự vẽ, hoặc Magic_Circuit_UI tự sinh từ Node Prefab). Node Id trùng Magic_Circuit_Layout.
/// Node chính là ô (slot) chứa Rune / Skill Rune lấy từ Inventory:
/// - Chuột trái, node chưa mở: mở node (tốn điểm).
/// - Chuột trái, đang cầm Rune/Skill Rune: lắp vào ô trống (node đầy thì đổi với món trong node, món cũ lên con trỏ).
/// - Chuột trái, tay trống: nhấc món trong node lên con trỏ.
/// - Chuột phải: node có đồ = gỡ món về Inventory; node trống = gỡ node (hoàn điểm).
/// Script tự tạo hình vật phẩm, nhãn số ô (node nhiều ô) và viền sáng bên trong nút.
/// </summary>
[DisallowMultipleComponent]
public class Magic_Circuit_Node_View : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public enum State { Locked, Available, Unlocked }

    [SerializeField] private string nodeId;

    [Header("Hình theo trạng thái (không bắt buộc)")]
    [SerializeField] private GameObject lockedVisual;
    [SerializeField] private GameObject availableVisual;
    [SerializeField] private GameObject unlockedVisual;

    [Header("Hoặc đổi màu Image (trống = Image trên nút này)")]
    [SerializeField] private Image stateImage;
    [SerializeField] private Color lockedColor = new Color(0.3f, 0.3f, 0.33f, 1f);
    [SerializeField] private Color availableColor = new Color(0.55f, 0.8f, 1f, 1f);
    [SerializeField] private Color unlockedColor = new Color(1f, 0.85f, 0.35f, 1f);

    [Header("Viền màu Zone (Outline trên Image của nút)")]
    [SerializeField] private bool showZoneOutline = true;
    [SerializeField] private Vector2 zoneOutlineDistance = new Vector2(3f, -3f);

    [Header("Hình vật phẩm")]
    [SerializeField, Min(0f)] private float iconInset = 6f;
    [SerializeField] private Color fitColor = new Color(0.2f, 0.9f, 0.3f, 0.35f);

    private Magic_Circuit_UI owner;
    private Image iconImage;
    private TextMeshProUGUI nameLabel;
    private TextMeshProUGUI socketLabel;
    private Image highlightImage;
    private Outline zoneOutline;
    private bool built;

    public string NodeId => nodeId;
    public RectTransform Rect => (RectTransform)transform;

    /// <summary>Gán Node Id bằng code (Magic_Circuit_UI tự sinh nút từ Layout).</summary>
    public void SetNodeId(string id) => nodeId = id;

    public void Initialize(Magic_Circuit_UI ui)
    {
        owner = ui;
        if (stateImage == null) stateImage = GetComponent<Image>();
        EnsureBuilt();
    }

    /// <summary>shown: vật phẩm hiện trên nút (ô có đồ cuối cùng). filled/total: số ô đã lắp / tổng ô.</summary>
    public void Apply(State state, Item_Data shown, int filled, int total, bool canDropHeld, Circuit_Zone zone = null)
    {
        if (zoneOutline != null)
        {
            bool show = zone != null && zone.runeEffectBonus > 0f;
            zoneOutline.enabled = show;
            if (show) zoneOutline.effectColor = new Color(zone.color.r, zone.color.g, zone.color.b, state == State.Locked ? 0.45f : 1f);
        }

        if (lockedVisual != null) lockedVisual.SetActive(state == State.Locked);
        if (availableVisual != null) availableVisual.SetActive(state == State.Available);
        if (unlockedVisual != null) unlockedVisual.SetActive(state == State.Unlocked);
        if (stateImage != null)
            stateImage.color = state == State.Unlocked ? unlockedColor : state == State.Available ? availableColor : lockedColor;

        Sprite sprite = shown != null ? shown.Icon : null;
        iconImage.sprite = sprite;
        iconImage.enabled = sprite != null;

        bool showName = shown != null && sprite == null;
        nameLabel.gameObject.SetActive(showName);
        if (showName) nameLabel.text = shown.DisplayName;

        bool showCount = state == State.Unlocked && total > 1;
        socketLabel.gameObject.SetActive(showCount);
        if (showCount) socketLabel.text = filled + "/" + total;

        highlightImage.gameObject.SetActive(canDropHeld);
        if (canDropHeld) highlightImage.color = fitColor;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner == null) return;
        if (eventData.button == PointerEventData.InputButton.Left) owner.OnNodeLeftClick(nodeId);
        else if (eventData.button == PointerEventData.InputButton.Right) owner.OnNodeRightClick(nodeId);
    }

    public void OnPointerEnter(PointerEventData eventData) { if (owner != null) owner.OnNodeHover(nodeId); }
    public void OnPointerExit(PointerEventData eventData) => Item_Tooltip_UI.HideIfExists();

    // ------------------------------------------------------------------
    // DỰNG GIAO DIỆN
    // ------------------------------------------------------------------

    private void EnsureBuilt()
    {
        if (built) return;
        built = true;

        if (showZoneOutline && stateImage != null)
        {
            zoneOutline = stateImage.GetComponent<Outline>();
            if (zoneOutline == null) zoneOutline = stateImage.gameObject.AddComponent<Outline>();
            zoneOutline.effectDistance = zoneOutlineDistance;
            zoneOutline.enabled = false;
        }

        highlightImage = CreateImage("Node_Highlight", Color.clear, false, 0f);
        highlightImage.gameObject.SetActive(false);

        iconImage = CreateImage("Node_Icon", Color.white, false, iconInset);
        iconImage.preserveAspect = true;
        iconImage.enabled = false;

        nameLabel = UI_Builder.CreateText("Node_Item_Name", transform, 12f, TextAlignmentOptions.Center);
        UI_Builder.Stretch((RectTransform)nameLabel.transform, iconInset);
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 6f;
        nameLabel.fontSizeMax = 12f;
        nameLabel.color = Color.black;
        nameLabel.gameObject.SetActive(false);

        socketLabel = UI_Builder.CreateText("Node_Socket_Count", transform, 12f, TextAlignmentOptions.BottomRight);
        UI_Builder.Stretch((RectTransform)socketLabel.transform, 2f);
        socketLabel.fontStyle = FontStyles.Bold;
        socketLabel.gameObject.SetActive(false);

        // Cần một Graphic bật Raycast Target để nhận click.
        Graphic existing = GetComponent<Graphic>();
        if (existing == null || !existing.raycastTarget)
        {
            Image hit = CreateImage("Node_Hit", new Color(1f, 1f, 1f, 0.004f), true, 0f);
            hit.transform.SetAsLastSibling();
        }
    }

    private Image CreateImage(string objectName, Color color, bool raycast, float inset)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        UI_Builder.Stretch((RectTransform)go.transform, inset);

        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }
}
