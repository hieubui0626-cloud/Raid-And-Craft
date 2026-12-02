using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Một ô hiển thị buff. Gắn lên GameObject ô có sẵn trong UI (Buff_Bar_UI điều khiển).
/// - Icon: Image hiện icon buff (tự tìm Image con tên "Icon" nếu bỏ trống).
/// - Fill: Image phủ thể hiện thời gian còn lại, nên đặt Image Type = Filled (tự tìm Image con tên "Fill"). Bỏ trống = không hiện.
/// - Timer: chữ đếm ngược (tự tìm TMP con đầu tiên). Bỏ trống = không hiện.
/// Thiếu Icon/Fill/Timer thì tự tạo thành con của ô (Icon, Fill, Timer).
/// Ô trống: tắt icon/fill/chữ, giữ nguyên khung. Ô cần có một Graphic (Image) để rê chuột hiện tooltip; thiếu thì tự thêm Image trong suốt.
/// </summary>
public class Buff_Slot_UI : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text timer;

    public UI_Pointer_Relay Relay { get; private set; }
    public Buff_Instance Buff { get; private set; }

    private void Awake()
    {
        if (icon == null) icon = FindChildImage("Icon");
        if (fill == null) fill = FindChildImage("Fill");
        if (timer == null) timer = GetComponentInChildren<TMP_Text>(true);

        if (icon == null) icon = CreateImage("Icon", new Color(1f, 1f, 1f, 1f), 3f);
        if (fill == null) fill = CreateImage("Fill", new Color(0f, 0f, 0f, 0.55f), 0f);
        if (fill != null && fill.sprite == null) fill.sprite = WhiteSprite();
        if (timer == null) timer = CreateTimer();

        if (fill != null && fill.type != Image.Type.Filled)
        {
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
        }

        if (GetComponent<Graphic>() == null)
        {
            Image hit = gameObject.AddComponent<Image>();
            hit.color = Color.clear;
        }

        Relay = GetComponent<UI_Pointer_Relay>();
        if (Relay == null) Relay = gameObject.AddComponent<UI_Pointer_Relay>();

        Clear();
    }

    private Image CreateImage(string childName, Color color, float inset)
    {
        var go = new GameObject(childName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        Stretch((RectTransform)go.transform, inset);

        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    private TMP_Text CreateTimer()
    {
        var go = new GameObject("Timer", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        Stretch((RectTransform)go.transform, 0f);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Bottom;
        text.fontSize = 14f;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = string.Empty;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Sprite whiteSprite;

    private static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;

        var tex = new Texture2D(2, 2);
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return whiteSprite;
    }

    private Image FindChildImage(string childName)
    {
        foreach (Image image in GetComponentsInChildren<Image>(true))
        {
            if (image.gameObject != gameObject && string.Equals(image.gameObject.name, childName, System.StringComparison.OrdinalIgnoreCase)) return image;
        }
        return null;
    }

    public void Show(Buff_Instance buff)
    {
        Buff = buff;

        if (icon != null)
        {
            icon.sprite = buff.Effect.Icon;
            icon.enabled = buff.Effect.Icon != null;
        }

        if (fill != null)
        {
            fill.enabled = true;
            fill.fillAmount = buff.Fraction;
        }

        if (timer != null) timer.text = FormatTime(buff.Remaining);
    }

    public void Clear()
    {
        Buff = null;
        if (icon != null) icon.enabled = false;
        if (fill != null) fill.enabled = false;
        if (timer != null) timer.text = string.Empty;
    }

    public static string FormatTime(float seconds)
    {
        if (seconds >= 60f) return Mathf.CeilToInt(seconds / 60f) + "m";
        if (seconds >= 10f) return Mathf.CeilToInt(seconds).ToString();
        return seconds.ToString("0.0");
    }
}
