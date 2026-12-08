using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gắn lên MỖI nút node trong canvas Atlas (bạn tự vẽ). Điền Node Id trùng Atlas_Layout.
/// Chuột trái = mở node, chuột phải = gỡ node (hoàn điểm). Rê chuột = tooltip.
/// Hình theo trạng thái (không bắt buộc): Locked (chưa mở được), Available (mở được ngay), Allocated (đã mở).
/// </summary>
[DisallowMultipleComponent]
public class Atlas_Node_View : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public enum State { Locked, Available, Allocated }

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

    private Atlas_UI owner;

    public string NodeId => nodeId;

    public void Initialize(Atlas_UI ui)
    {
        owner = ui;
        if (stateImage == null) stateImage = GetComponent<Image>();
    }

    public void Apply(State state)
    {
        if (lockedVisual != null) lockedVisual.SetActive(state == State.Locked);
        if (availableVisual != null) availableVisual.SetActive(state == State.Available);
        if (allocatedVisual != null) allocatedVisual.SetActive(state == State.Allocated);
        if (stateImage != null)
            stateImage.color = state == State.Allocated ? allocatedColor : state == State.Available ? availableColor : lockedColor;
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
