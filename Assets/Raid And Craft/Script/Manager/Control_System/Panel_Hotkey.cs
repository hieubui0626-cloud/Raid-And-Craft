/// <summary>
/// Phím tắt mở/đóng các panel lớn. Thứ tự khớp Input_Manager.PanelHotkeyKeys (C, V, B, N, M).
/// QUY TẮC: không đổi số mục đã có, chỉ thêm ở CUỐI enum (và thêm phím tương ứng ở CUỐI PanelHotkeyKeys).
/// </summary>
public enum Panel_Hotkey
{
    CharacterOverview = 0, // C
    MagicCircuit = 1,      // V
    Inventory = 2,         // B
    Atlas = 3,             // N (Atlas_UI chỉ dùng khi bật Open With Hotkey; mặc định mở từ World Map)
    WorldMap = 4,          // M
    Craft = 5,             // N (Player_Craft, chỉ ở Town / Safe_Zone)
}
