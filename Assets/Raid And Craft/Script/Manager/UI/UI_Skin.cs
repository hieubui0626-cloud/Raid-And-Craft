using UnityEngine;

/// <summary>
/// Bộ giao diện dùng chung (UI Kit): mọi nút close, panel, slot, ô lưới, thanh... lấy sprite/màu từ một chỗ.
/// Hoạ sĩ chỉ cần thay sprite cùng tên trong thư mục Kit/Sprites (giữ nguyên viền slice) là cả game đổi theo.
/// Asset: Assets/Raid And Craft/in-game Activities/UI/Kit/UI_Skin.asset (tạo bằng menu Tools/UI/Build UI Kit).
/// </summary>
[CreateAssetMenu(menuName = "UI/UI Skin", fileName = "UI_Skin")]
public class UI_Skin : ScriptableObject
{
    private static UI_Skin current;

    /// <summary>Skin đang dùng, nạp từ Resources/UI_Skin (null nếu chưa có thì UI giữ nguyên giao diện cũ).</summary>
    public static UI_Skin Current
    {
        get
        {
            if (current == null) current = Resources.Load<UI_Skin>("UI_Skin");
            return current;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { current = null; }

    [Header("Khung & nền")]
    public Sprite panelFrame;
    public Sprite panelInset;
    public Sprite panelHeader;
    public Sprite tooltipBg;
    public Sprite divider;

    [Header("Nút thường (Normal / Hover / Pressed / Disabled)")]
    public Sprite buttonNormal;
    public Sprite buttonHover;
    public Sprite buttonPressed;
    public Sprite buttonDisabled;

    [Header("Nút close")]
    public Sprite closeNormal;
    public Sprite closeHover;
    public Sprite closePressed;

    [Header("Thẻ tab")]
    public Sprite tabOn;
    public Sprite tabOff;

    [Header("Slot (kỹ năng, trang bị, node)")]
    public Sprite slotNormal;
    public Sprite slotHover;
    public Sprite slotSelected;
    public Sprite slotLocked;

    [Header("Lưới inventory / stash")]
    public Sprite cell;
    public Sprite cellHover;
    public Sprite cellDropOk;
    public Sprite cellDropBad;
    public Sprite itemBack;

    [Header("Thanh trượt & thanh chỉ số")]
    public Sprite scrollTrack;
    public Sprite scrollHandle;
    public Sprite barBg;
    public Sprite barFill;

    [Header("Ô nhập & checkbox")]
    public Sprite inputField;
    public Sprite checkboxOff;
    public Sprite checkboxOn;

    [Header("Màu chuẩn")]
    public Color textPrimary = new Color(0.93f, 0.94f, 0.96f, 1f);
    public Color textSecondary = new Color(0.62f, 0.67f, 0.76f, 1f);
    public Color accent = new Color(0.86f, 0.74f, 0.42f, 1f);
    public Color good = new Color(0.35f, 0.85f, 0.45f, 1f);
    public Color bad = new Color(0.92f, 0.30f, 0.30f, 1f);
    public Color health = new Color(0.86f, 0.15f, 0.18f, 1f);
    public Color mana = new Color(0.22f, 0.45f, 0.95f, 1f);
    public Color experience = new Color(0.95f, 0.78f, 0.25f, 1f);
}
