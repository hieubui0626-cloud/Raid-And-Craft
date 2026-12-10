using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh trượt (Slider) có núm tròn điều khiển một trục của ScrollRect (ngang hoặc dọc), hai chiều:
/// kéo núm thì cuộn, cuộn chuột thì núm chạy theo. Nội dung vừa khung thì tự ẩn.
/// Dựng bằng Scroll_Slider_Link.Create(...) (chạy được cả trong Editor lẫn lúc chơi).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Slider), typeof(CanvasGroup))]
public class Scroll_Slider_Link : MonoBehaviour
{
    public enum Axis { Horizontal, Vertical }

    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Axis axis = Axis.Vertical;
    [Tooltip("Ẩn thanh trượt khi nội dung vừa khung (không cần cuộn).")]
    [SerializeField] private bool hideWhenFits = true;

    private Slider slider;
    private CanvasGroup group;

    public ScrollRect Scroll => scroll;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        group = GetComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        if (slider == null) Awake();
        slider.onValueChanged.AddListener(HandleSlider);
        if (scroll != null) scroll.onValueChanged.AddListener(HandleScroll);
        SyncFromScroll();
    }

    private void OnDisable()
    {
        slider.onValueChanged.RemoveListener(HandleSlider);
        if (scroll != null) scroll.onValueChanged.RemoveListener(HandleScroll);
    }

    private void LateUpdate()
    {
        if (scroll == null || scroll.content == null) return;

        bool needed = !Fits();
        if (hideWhenFits) group.alpha = needed ? 1f : 0f;
        group.blocksRaycasts = needed;
        group.interactable = needed;

        if (needed) SyncFromScroll();
        else slider.SetValueWithoutNotify(0f); // vừa khung: núm nằm ở đầu, không kéo được
    }

    private bool Fits()
    {
        RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        return axis == Axis.Vertical
            ? scroll.content.rect.height <= view.rect.height + 0.5f
            : scroll.content.rect.width <= view.rect.width + 0.5f;
    }

    private void HandleSlider(float value)
    {
        if (scroll == null) return;
        if (axis == Axis.Vertical) scroll.verticalNormalizedPosition = 1f - value;
        else scroll.horizontalNormalizedPosition = value;
    }

    private void HandleScroll(Vector2 _) => SyncFromScroll();

    private void SyncFromScroll()
    {
        if (scroll == null || slider == null) return;
        float v = axis == Axis.Vertical ? 1f - scroll.verticalNormalizedPosition : scroll.horizontalNormalizedPosition;
        slider.SetValueWithoutNotify(Mathf.Clamp01(v));
    }

    // ------------------------------------------------------------------
    // DỰNG
    // ------------------------------------------------------------------

    /// <summary>
    /// Tạo thanh trượt con của parent (người gọi tự đặt neo/kích thước RectTransform trả về).
    /// Dọc: núm chạy từ trên xuống. Ngang: từ trái sang phải.
    /// </summary>
    public static Scroll_Slider_Link Create(string name, Transform parent, ScrollRect scroll, Axis axis,
        float thickness, Sprite knobSprite, Color trackColor, Color knobColor, bool hideWhenFits = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.SetActive(false); // gán xong tham chiếu rồi mới bật (OnEnable cần scroll)
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;

        // Rãnh mảnh ở giữa
        var track = new GameObject("Track", typeof(RectTransform));
        track.transform.SetParent(rect, false);
        var trackRect = (RectTransform)track.transform;
        float line = Mathf.Max(2f, thickness * 0.3f);
        if (axis == Axis.Vertical)
        {
            trackRect.anchorMin = new Vector2(0.5f, 0f);
            trackRect.anchorMax = new Vector2(0.5f, 1f);
            trackRect.sizeDelta = new Vector2(line, 0f);
        }
        else
        {
            trackRect.anchorMin = new Vector2(0f, 0.5f);
            trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.sizeDelta = new Vector2(0f, line);
        }
        var trackImage = track.AddComponent<Image>();
        trackImage.color = trackColor;

        // Vùng trượt (chừa nửa núm ở hai đầu)
        var area = new GameObject("Handle_Area", typeof(RectTransform));
        area.transform.SetParent(rect, false);
        var areaRect = (RectTransform)area.transform;
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        float half = thickness * 0.5f;
        areaRect.offsetMin = axis == Axis.Vertical ? new Vector2(0f, half) : new Vector2(half, 0f);
        areaRect.offsetMax = axis == Axis.Vertical ? new Vector2(0f, -half) : new Vector2(-half, 0f);

        var handle = new GameObject("Knob", typeof(RectTransform));
        handle.transform.SetParent(areaRect, false);
        var handleRect = (RectTransform)handle.transform;
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(0.5f, 0.5f);
        handleRect.sizeDelta = new Vector2(thickness, thickness);
        var knob = handle.AddComponent<Image>();
        knob.sprite = knobSprite;
        knob.color = knobColor;

        var slider = go.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.targetGraphic = knob;
        slider.handleRect = handleRect;
        slider.direction = axis == Axis.Vertical ? Slider.Direction.TopToBottom : Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(0f);

        // Bấm vào rãnh cũng nhảy tới (Slider nhận raycast qua graphic trong suốt phủ cả vùng)
        var hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.004f);

        var link = go.AddComponent<Scroll_Slider_Link>();
        link.scroll = scroll;
        link.axis = axis;
        link.hideWhenFits = hideWhenFits;
        go.SetActive(true);
        return link;
    }
}
