using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gắn lên MỖI nút node trong canvas Atlas (bạn tự vẽ). Điền Node Id trùng Atlas_Layout.
/// Chuột trái = lên 1 cấp (cấp 1 = mở node), chuột phải = hạ 1 cấp (hoàn điểm). Rê chuột = tooltip.
/// Hình theo trạng thái (không bắt buộc): Locked (chưa mở được), Available (mở được ngay), Allocated (đã mở), Maxed (cấp tối đa).
/// Level Text (không bắt buộc, trống thì tự tạo khi node có hơn 1 cấp): hiện "2/5".
/// </summary>
[DisallowMultipleComponent]
public class Atlas_Node_View : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public enum State { Locked, Available, Allocated, Maxed }

    [SerializeField] private string nodeId;

    [Header("Hình theo trạng thái (không bắt buộc)")]
    [SerializeField] private GameObject lockedVisual;
    [SerializeField] private GameObject availableVisual;
    [SerializeField] private GameObject allocatedVisual;

    [Header("Hoặc đổi màu Image (trống = Image trên nút này)")]
    [SerializeField] private Image stateImage;
    [SerializeField] private Color lockedColor = new Color(0.35f, 0.35f, 0.35f, 1f);
    [SerializeField] private Color availableColor = new Color(0.55f, 0.8f, 1f, 1f);
    [SerializeField] private Color allocatedColor = new Color(1f, 0.85f, 0.35f, 1f);
    [SerializeField] private Color maxedColor = new Color(1f, 0.6f, 0.2f, 1f);

    [Header("Cấp (node nhiều cấp)")]
    [Tooltip("Chữ hiện cấp, ví dụ 2/5. Trống thì tự tạo ở góc dưới nút khi node có hơn 1 cấp.")]
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private float autoLevelFontSize = 16f;

    private Atlas_UI owner;

    public string NodeId => nodeId;

    public void Initialize(Atlas_UI ui)
    {
        owner = ui;
        if (stateImage == null) stateImage = GetComponent<Image>();
    }

    public void Apply(State state) => Apply(state, 0, 1);

    public void Apply(State state, int level, int maxLevel)
    {
        bool allocated = state == State.Allocated || state == State.Maxed;
        if (lockedVisual != null) lockedVisual.SetActive(state == State.Locked);
        if (availableVisual != null) availableVisual.SetActive(state == State.Available);
        if (allocatedVisual != null) allocatedVisual.SetActive(allocated);
        if (stateImage != null)
            stateImage.color = state == State.Maxed ? maxedColor : state == State.Allocated ? allocatedColor
                : state == State.Available ? availableColor : lockedColor;

        if (maxLevel > 1 && levelText == null) levelText = CreateLevelText();
        if (levelText != null) levelText.text = maxLevel > 1 ? $"{level}/{maxLevel}" : string.Empty;
    }

    private TMP_Text CreateLevelText()
    {
        var go = new GameObject("Level", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -2f);
        rect.sizeDelta = new Vector2(0f, autoLevelFontSize + 4f);

        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = autoLevelFontSize;
        text.alignment = TextAlignmentOptions.Top;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner == null) return;
        if (eventData.button == PointerEventData.InputButton.Left) owner.OnNodeClicked(nodeId, false);
        else if (eventData.button == PointerEventData.InputButton.Right) owner.OnNodeClicked(nodeId, true);
    }

    public void OnPointerEnter(PointerEventData eventData) { if (owner != null) owner.OnNodeHover(nodeId); }
    public void OnPointerExit(PointerEventData eventData) => Item_Tooltip_UI.HideIfExists();
}
