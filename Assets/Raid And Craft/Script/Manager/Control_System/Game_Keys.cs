using UnityEngine.InputSystem;

/// <summary>
/// BẢNG PHÍM DUY NHẤT của game. Mọi script đọc phím từ đây, không tự khai báo Key riêng.
/// Sau này menu Settings đổi phím chỉ cần sửa các giá trị trong lớp này.
/// </summary>
public static class Game_Keys
{
    // --- Kỹ năng: ô 0..9 ---
    public static readonly Key[] SkillSlots =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
        Key.Q, Key.W, Key.E, Key.R, Key.T,
    };

    // --- Panel ---
    public static Key PanelKey(Panel_Hotkey panel)
    {
        switch (panel)
        {
            case Panel_Hotkey.CharacterOverview: return Key.C;
            case Panel_Hotkey.MagicCircuit: return Key.V;
            case Panel_Hotkey.Inventory: return Key.B;
            case Panel_Hotkey.WorldMap: return Key.M;
            case Panel_Hotkey.Craft: return Key.N; // chỉ ở Town / Safe_Zone (Player_Craft)
            default: return Key.None;
        }
    }

    // --- Giao diện ---
    /// <summary>Đóng panel đang mở / mở Pause Menu. Xem UI_Escape.</summary>
    public const Key Escape = Key.Escape;
    /// <summary>Giữ để hiện bảng modifier của Scene (Scene_Modifier_HUD).</summary>
    public const Key ShowSceneModifiers = Key.Tab;

    /// <summary>Giữ Alt: tooltip so sánh / xem chi tiết.</summary>
    public static bool DetailHeld => Keyboard.current != null && Keyboard.current.altKey.isPressed;
    /// <summary>Giữ Ctrl + click: chuyển nhanh vật phẩm (Stash, Craft, tháo trang bị).</summary>
    public static bool QuickMoveHeld => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;

    // --- Debug (chỉ chạy trong Editor / Development Build) ---
    public const Key DebugCircuitPoints = Key.F7;
    public const Key DebugCircuitItems = Key.F8;
    public const Key DebugAilmentToPlayer = Key.F9;
    public const Key DebugAilmentToEnemies = Key.F10;
    public const Key DebugAilmentCycleType = Key.F11;
    public const Key DebugAilmentClear = Key.F12;

    /// <summary>Phím debug vừa nhấn (luôn false ở bản build thật).</summary>
    public static bool DebugPressed(Key key)
    {
        if (!UnityEngine.Debug.isDebugBuild || Keyboard.current == null) return false;
        return Keyboard.current[key].wasPressedThisFrame;
    }
}
