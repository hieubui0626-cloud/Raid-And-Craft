using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Giao diện MỘT ô kỹ năng. Gắn lên Button của ô (1-5, Q-T); Skill_Bar_UI điều khiển.
/// Các phần hiển thị (icon, nhãn phím, tên skill, vòng hồi chiêu) tự được tạo thành object con nếu bạn chưa gán,
/// nên chỉ cần có sẵn Button + hình nền của ô. Muốn tuỳ biến kiểu dáng: tự tạo các object đó rồi kéo vào ô tương ứng.
/// </summary>
[RequireComponent(typeof(Button))]
public class Skill_Slot_UI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    /// <summary>Bắn khi người chơi bấm chuột vào ô này.</summary>
    public event Action<Skill_Slot_UI> OnClicked;

    /// <summary>Bắn khi con trỏ đi vào/rời ô (dùng cho tooltip). Chỉ cần quan tâm khi ô đang có skill.</summary>
    public event Action<Skill_Slot_UI> OnHoverEnter;
    public event Action<Skill_Slot_UI> OnHoverExit;

    [Header("Tuỳ chọn (bỏ trống thì tự tạo)")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI hotkeyText;
    [SerializeField] private TextMeshProUGUI nameText;
    [Tooltip("Lớp phủ tối thể hiện hồi chiêu (thu nhỏ dần về đáy ô khi sắp hết hồi chiêu). Bỏ trống = tự tạo.")]
    [SerializeField] private RectTransform cooldownOverlay;

    [Header("Màu")]
    [SerializeField] private Color normalColor = Color.white;
    [Tooltip("Màu icon khi không đủ mana.")]
    [SerializeField] private Color noManaColor = new Color(0.4f, 0.4f, 0.6f);
    [Tooltip("Màu icon khi vũ khí hiện tại không đáp ứng Weapon Requirement của skill.")]
    [SerializeField] private Color unavailableWeaponColor = new Color(0.35f, 0.35f, 0.35f);

    private TextMeshProUGUI countText;
    private TextMeshProUGUI cooldownText;
    private Button button;
    private Skill_Data skill;
    private Item_Data quickItem;
    private int quickCount;
    private bool built;

    public int Index { get; private set; }

    /// <summary>Skill đang gán trong ô (null = trống).</summary>
    public Skill_Data Skill => skill;

    /// <summary>Vật phẩm dùng nhanh đang gán trong ô (null = không có). Ô chứa skill HOẶC vật phẩm.</summary>
    public Item_Data QuickItem => quickItem;
    public RectTransform Rect => (RectTransform)transform;

    private void Awake()
    {
        Build();
    }

    // Idempotent: object ô có thể đang tắt (Awake chưa chạy) khi Skill_Bar_UI gọi Init, nên Init cũng gọi Build.
    private void Build()
    {
        if (built) return;
        built = true;

        button = GetComponent<Button>();
        button.onClick.AddListener(() => OnClicked?.Invoke(this));

        EnsureParts();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        OnHoverEnter?.Invoke(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        OnHoverExit?.Invoke(this);
    }

    /// <summary>Skill_Bar_UI gọi một lần: chỉ số ô (0..9) và nhãn phím.</summary>
    public void Init(int index, string hotkeyLabel)
    {
        Build();
        Index = index;
        if (hotkeyText != null) hotkeyText.text = hotkeyLabel;
    }

    /// <summary>Đổi skill hiển thị trong ô (null = ô trống). Có skill thì ô không còn hiện vật phẩm.</summary>
    public void SetSkill(Skill_Data newSkill)
    {
        skill = newSkill;
        if (newSkill != null) quickItem = null;
        Refresh();
    }

    /// <summary>Đổi vật phẩm dùng nhanh hiển thị trong ô (null = bỏ). count = số món đang có trong Inventory.</summary>
    public void SetQuickItem(Item_Data item, int count)
    {
        quickItem = item;
        quickCount = count;
        if (item != null) skill = null;
        Refresh();
    }

    /// <summary>Chỉ cập nhật số lượng (Inventory đổi).</summary>
    public void SetQuickCount(int count)
    {
        if (quickItem == null || quickCount == count) return;

        quickCount = count;
        Refresh();
    }

    private void Refresh()
    {
        Sprite sprite = null;
        string label = string.Empty;

        if (skill != null)
        {
            sprite = skill.icon;
            if (sprite == null) label = skill.displayName;
        }
        else if (quickItem != null)
        {
            sprite = quickItem.Icon;
            if (sprite == null) label = quickItem.DisplayName;
        }

        iconImage.enabled = sprite != null;
        iconImage.sprite = sprite;
        nameText.text = label;

        // Vật phẩm: hiện số lượng; hết hàng thì mờ đi.
        countText.text = quickItem != null ? quickCount.ToString() : string.Empty;
        Color tint = (quickItem != null && quickCount <= 0) ? noManaColor : normalColor;
        iconImage.color = tint;
        nameText.color = tint;
        countText.color = quickItem != null && quickCount <= 0 ? new Color(1f, 0.5f, 0.5f) : Color.white;

        if (skill == null) SetCooldownFraction(0f);
    }

    /// <summary>Cập nhật vòng hồi chiêu và màu thiếu mana (gọi mỗi frame).</summary>
    public void UpdateState(Skill_Caster caster, Character_Stats stats)
    {
        // Ô vật phẩm tiêu hao: hồi chiêu dùng chung theo family (Consumable_Family_Data).
        if (skill == null)
        {
            if (quickItem is Consumable_Item_Data consumable)
            {
                SetCooldownFraction(consumable.GetCooldownFraction(stats));
                SetCooldownText(consumable.GetCooldownRemaining(stats));
            }
            else SetCooldownText(0f);
            return;
        }

        SetCooldownText(0f);

        if (caster == null) return;

        float duration = caster.GetCooldownDuration(skill);
        float remaining = caster.GetCooldownRemaining(skill);

        float fraction;
        if (remaining <= 0f) fraction = 0f;
        else if (float.IsInfinity(duration) || float.IsInfinity(remaining) || duration <= 0f) fraction = 1f;
        else fraction = Mathf.Clamp01(remaining / duration);

        SetCooldownFraction(fraction);

        bool weaponUnavailable = !caster.CanUseWeaponRequirement(skill);
        bool lackMana = stats != null && skill.manaCost > 0f && stats.CurrentMana < skill.manaCost;
        Color tint = weaponUnavailable
            ? unavailableWeaponColor
            : lackMana ? noManaColor : normalColor;
        iconImage.color = tint;
        nameText.color = tint;
    }

    // Lớp phủ che từ đáy lên: anchorMax.y = phần hồi chiêu còn lại (1 = che kín, 0 = không che).
    public void SetCooldownFraction(float fraction)
    {
        bool visible = fraction > 0.001f;
        if (cooldownOverlay.gameObject.activeSelf != visible) cooldownOverlay.gameObject.SetActive(visible);
        if (visible) cooldownOverlay.anchorMax = new Vector2(1f, fraction);
    }

    private void SetCooldownText(float remaining)
    {
        if (cooldownText == null) return;

        cooldownText.text = remaining <= 0f
            ? string.Empty
            : remaining >= 10f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0");
    }

    // ------------------------------------------------------------------
    // Tự tạo các phần còn thiếu
    // ------------------------------------------------------------------

    private void EnsureParts()
    {
        if (iconImage == null)
        {
            RectTransform rect = CreateChild("Icon");
            UI_Builder.Stretch(rect, 6f);

            iconImage = rect.gameObject.AddComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.enabled = false;
        }

        if (nameText == null)
        {
            nameText = UI_Builder.CreateText("Skill_Name", transform, 14f, TextAlignmentOptions.Center);
            UI_Builder.Stretch(nameText.rectTransform, 4f);
        }

        if (hotkeyText == null)
        {
            hotkeyText = UI_Builder.CreateText("Hotkey", transform, 16f, TextAlignmentOptions.TopLeft);
            UI_Builder.Stretch(hotkeyText.rectTransform, 4f);
            hotkeyText.fontStyle = FontStyles.Bold;
        }

        if (cooldownOverlay == null)
        {
            RectTransform rect = CreateChild("Cooldown_Overlay");
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.65f);
            image.raycastTarget = false;

            cooldownOverlay = rect;
            cooldownOverlay.gameObject.SetActive(false);
        }
        else
        {
            // Overlay tự gán: cần anchor dạng co giãn theo chiều cao để thu nhỏ được.
            cooldownOverlay.anchorMin = Vector2.zero;
            cooldownOverlay.anchorMax = new Vector2(1f, 0f);
            cooldownOverlay.offsetMin = Vector2.zero;
            cooldownOverlay.offsetMax = Vector2.zero;
            cooldownOverlay.gameObject.SetActive(false);
        }

        if (countText == null)
        {
            countText = UI_Builder.CreateText("Quick_Count", transform, 16f, TextAlignmentOptions.BottomRight);
            UI_Builder.Stretch(countText.rectTransform, 4f);
            countText.fontStyle = FontStyles.Bold;
            countText.raycastTarget = false;
        }

        if (cooldownText == null)
        {
            cooldownText = UI_Builder.CreateText("Cooldown_Text", transform, 20f, TextAlignmentOptions.Center);
            UI_Builder.Stretch(cooldownText.rectTransform, 0f);
            cooldownText.fontStyle = FontStyles.Bold;
            cooldownText.raycastTarget = false;
            cooldownText.text = string.Empty;
        }
        cooldownText.transform.SetAsLastSibling();

        // Hotkey và cooldown nằm trên cùng để luôn thấy.
        hotkeyText.transform.SetAsLastSibling();
        countText.transform.SetAsLastSibling();
    }

    private RectTransform CreateChild(string childName)
    {
        var childObject = new GameObject(childName, typeof(RectTransform));
        childObject.transform.SetParent(transform, false);
        return (RectTransform)childObject.transform;
    }
}
