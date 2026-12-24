using UnityEngine;

/// <summary>
/// Gắn vào Canvas dựng bằng code (UI_Builder.CreateOverlayCanvas): tự áp UI_Skin khi bật, khi cây con đổi số lượng
/// và định kỳ (hàng/ô/thẻ dựng lại lúc chạy với cùng số lượng). Không có UI_Skin trong Resources thì không làm gì.
/// </summary>
[DisallowMultipleComponent]
public class UI_Skin_Auto : MonoBehaviour
{
    private const float RecheckInterval = 0.25f;

    private int lastCount = -1;
    private float nextCheck;

    private void OnEnable() { lastCount = -1; nextCheck = 0f; }

    private void LateUpdate()
    {
        int count = transform.hierarchyCount;
        if (count == lastCount && Time.unscaledTime < nextCheck) return;
        lastCount = count;
        nextCheck = Time.unscaledTime + RecheckInterval;
        UI_Skin_Styler.Apply(transform);
    }
}
