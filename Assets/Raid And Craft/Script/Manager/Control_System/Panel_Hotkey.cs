/// <summary>
/// Phím tắt mở/đóng các panel lớn. Phím của từng mục nằm ở Game_Keys.PanelKey.
/// QUY TẮC: số đã lưu trong prefab, không đổi số mục đã có; mục mới dùng số mới (số 3 cũ là Atlas, bỏ trống).
/// </summary>
public enum Panel_Hotkey
{
    CharacterOverview = 0, // C
    MagicCircuit = 1,      // V
    Inventory = 2,         // B
    // 3: Atlas cũ (đã bỏ, Atlas mở từ nút trên World Map)
    WorldMap = 4,          // M
    Craft = 5,             // N (Player_Craft, chỉ ở Town / Safe_Zone)
}
