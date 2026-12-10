using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Một ô của Special_Stash_UI (tự tạo bằng code): chuyển click / rê chuột về UI.</summary>
public class Special_Stash_Cell : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public Special_Stash_UI owner;
    public Item_Data item; // null = ô trống (vẫn nhận thả đồ)

    public void OnPointerClick(PointerEventData eventData) { if (owner != null) owner.HandleCellClick(this, eventData); }
    public void OnPointerEnter(PointerEventData eventData) { if (owner != null) owner.HandleCellEnter(this); }
    public void OnPointerExit(PointerEventData eventData) => Item_Tooltip_UI.HideIfExists();
}
