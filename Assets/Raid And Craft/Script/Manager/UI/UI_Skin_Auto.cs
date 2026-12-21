using UnityEngine;

/// <summary>
/// Gắn vào Canvas dựng bằng code (UI_Builder.CreateOverlayCanvas): tự áp UI_Skin khi bật và mỗi khi cây con thay đổi
/// (hàng/ô/thẻ tạo thêm lúc chạy). Không có UI_Skin trong Resources thì không làm gì.
/// </summary>
[DisallowMultipleComponent]
public class UI_Skin_Auto : MonoBehaviour
{
    private int lastCount = -1;

    private void OnEnable() { lastCount = -1; }

    private void LateUpdate()
    {
        int count = transform.hierarchyCount;
        if (count == lastCount) return;
        lastCount = count;
        UI_Skin_Styler.Apply(transform);
    }
}
