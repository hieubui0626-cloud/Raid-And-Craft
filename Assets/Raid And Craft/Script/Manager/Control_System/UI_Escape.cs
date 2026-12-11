using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Phân xử phím Esc giữa các panel và Pause Menu, để một lần bấm Esc không vừa đóng panel vừa mở Pause Menu.
/// - Panel đang mở gọi ClosePressed() trong Update: true = đóng panel. Mọi panel đang mở cùng đóng trong một lần bấm.
/// - Pause Menu (chạy sớm nhất) đóng chính nó trước và chặn panel; chỉ mở ở LateUpdate khi không panel nào dùng Esc.
/// </summary>
public static class UI_Escape
{
    private static int usedByPanelFrame = -1;
    private static int usedByPauseFrame = -1;

    /// <summary>Esc vừa được nhấn trong frame này (chưa xét ai dùng).</summary>
    public static bool Pressed => Keyboard.current != null && Keyboard.current[Game_Keys.Escape].wasPressedThisFrame;

    /// <summary>Panel đang mở hỏi: có đóng vì Esc không? Gọi chỉ khi panel đang mở.</summary>
    public static bool ClosePressed()
    {
        if (!Pressed || usedByPauseFrame == Time.frameCount) return false;
        usedByPanelFrame = Time.frameCount;
        return true;
    }

    /// <summary>Có panel nào đã đóng bằng Esc trong frame này.</summary>
    public static bool UsedByPanelThisFrame => usedByPanelFrame == Time.frameCount;

    /// <summary>Pause Menu đã dùng Esc trong frame này (để đóng chính nó).</summary>
    public static void MarkUsedByPause() => usedByPauseFrame = Time.frameCount;
}
