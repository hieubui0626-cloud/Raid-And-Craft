using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Một ô Ailment (Ailment_Bar_UI điều khiển). Chưa có icon thì hiện ô màu (Ailment_Data.color) + chữ viết tắt.
/// Tự tìm / tự tạo các con: Icon (ô màu hoặc icon), Fill (phủ tối theo thời gian còn lại), Label (viết tắt), Stacks (số stack, góc trên phải), Timer (đếm ngược).
/// </summary>
public class Ailment_Slot_UI : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text label;
    [SerializeField] private TMP_Text stacks;
    [SerializeField] private TMP_Text timer;

    public UI_Pointer_Relay Relay { get; private set; }

    /// <summary>Loại Ailment đang hiện (null = ô trống).</summary>
    public Ailment_Data Data { get; private set; }

    private static Sprite whiteSprite;

    private void Awake()
    {
        if (icon == null) icon = FindChild<Image>("Icon");
        if (fill == null) fill = FindChild<Image>("Fill");
        if (label == null) label = FindChild<TMP_Text>("Label");
        if (stacks == null) stacks = FindChild<TMP_Text>("Stacks");
        if (timer == null) timer = FindChild<TMP_Text>("Timer");

        if (icon == null) icon = CreateImage("Icon", Color.white, 2f);
        if (fill == null) fill = CreateImage("Fill", new Color(0f, 0f, 0f, 0.55f), 2f);
        if (label == null) label = CreateText("Label", 18f, TextAlignmentOptions.Center, FontStyles.Bold);
        if (stacks == null) stacks = CreateText("Stacks", 13f, TextAlignmentOptions.TopRight, FontStyles.Bold);
        if (timer == null) timer = CreateText("Timer", 12f, TextAlignmentOptions.Bottom, FontStyles.Normal);

        if (icon.sprite == null) icon.sprite = WhiteSprite();
        if (fill.sprite == null) fill.sprite = WhiteSprite();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Vertical;
        fill.fillOrigin = (int)Image.OriginVertical.Top;

        if (GetComponent<Graphic>() == null) gameObject.AddComponent<Image>().color = Color.clear;

        Relay = GetComponent<UI_Pointer_Relay>();
        if (Relay == null) Relay = gameObject.AddComponent<UI_Pointer_Relay>();

        Clear();
    }

    /// <summary>fraction = phần thời gian còn lại (0..1) của stack lâu nhất.</summary>
    public void Show(Ailment_Data data, int stackCount, float remaining, float fraction)
    {
        Data = data;

        bool hasIcon = data.icon != null;
        icon.enabled = true;
        icon.sprite = hasIcon ? data.icon : WhiteSprite();
        icon.color = hasIcon ? Color.white : data.color;

        label.text = hasIcon ? string.Empty : Abbreviation(data);
        label.color = ReadableOn(data.color);

        stacks.text = stackCount > 1 ? stackCount.ToString() : string.Empty;

        fill.enabled = true;
        fill.fillAmount = 1f - Mathf.Clamp01(fraction); // phần đã trôi qua phủ tối từ trên xuống

        timer.text = Buff_Slot_UI.FormatTime(Mathf.Max(0f, remaining));
    }

    public void Clear()
    {
        Data = null;
        if (icon != null) icon.enabled = false;
        if (fill != null) fill.enabled = false;
        if (label != null) label.text = string.Empty;
        if (stacks != null) stacks.text = string.Empty;
        if (timer != null) timer.text = string.Empty;
    }

    private static string Abbreviation(Ailment_Data data)
    {
        string n = string.IsNullOrEmpty(data.displayName) ? data.type.ToString() : data.displayName;
        return n.Length <= 2 ? n : n.Substring(0, 2);
    }

    // Chữ đen trên màu sáng, chữ trắng trên màu tối.
    private static Color ReadableOn(Color background)
    {
        float luminance = 0.299f * background.r + 0.587f * background.g + 0.114f * background.b;
        return luminance > 0.6f ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
    }

    private T FindChild<T>(string childName) where T : Component
    {
        foreach (T c in GetComponentsInChildren<T>(true))
            if (c.gameObject != gameObject && string.Equals(c.gameObject.name, childName, System.StringComparison.OrdinalIgnoreCase)) return c;
        return null;
    }

    private Image CreateImage(string childName, Color color, float inset)
    {
        var go = new GameObject(childName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        Stretch((RectTransform)go.transform, inset);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text CreateText(string childName, float size, TextAlignmentOptions alignment, FontStyles style)
    {
        var go = new GameObject(childName, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        Stretch((RectTransform)go.transform, 3f);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = alignment;
        text.fontStyle = style;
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

    private static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;
        var tex = new Texture2D(2, 2);
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return whiteSprite;
    }
}
