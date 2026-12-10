using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ScrollRect chỉ cuộn bằng con lăn chuột và thanh trượt (Scroll_Slider_Link), KHÔNG kéo bằng chuột:
/// tránh lưới bị trượt khi người chơi nhấc/thả vật phẩm.
/// </summary>
public class Wheel_Scroll_Rect : ScrollRect
{
    public override void OnBeginDrag(PointerEventData eventData) { }
    public override void OnDrag(PointerEventData eventData) { }
    public override void OnEndDrag(PointerEventData eventData) { }
}
