using UnityEngine;
using UnityEngine.InputSystem;

public class Input_Manager : MonoBehaviour
{
    // Singleton để gọi nhanh từ các script khác: Input_Manager.Instance
    public static Input_Manager Instance { get; private set; }

    // --- Mouse ---
    public bool LeftClickPressed { get; private set; }
    public bool LeftClickHeld { get; private set; }
    public bool RightClickPressed { get; private set; }
    public bool RightClickHeld { get; private set; }
    public Vector2 MousePosition { get; private set; }

    // --- Keyboard ---
    public bool SpacePressed { get; private set; }

    /// <summary>Số ô kỹ năng: 1-5 và Q-W-E-R-T.</summary>
    public const int SkillSlotCount = 10;

    /// <summary>Phím của từng ô kỹ năng theo thứ tự ô 0..9 (bảng phím ở Game_Keys).</summary>
    public static Key[] SkillSlotKeys => Game_Keys.SkillSlots;

    /// <summary>Phím mở/đóng panel này vừa được nhấn trong frame này (phím lấy từ Game_Keys.PanelKey).</summary>
    public bool IsPanelHotkeyPressed(Panel_Hotkey hotkey)
    {
        Keyboard keyboard = Keyboard.current;
        Key key = Game_Keys.PanelKey(hotkey);
        return keyboard != null && key != Key.None && keyboard[key].wasPressedThisFrame;
    }

    private readonly bool[] skillSlotPressed = new bool[SkillSlotCount];
    private readonly bool[] skillSlotHeld = new bool[SkillSlotCount];

    /// <summary>Phím của ô kỹ năng này vừa được nhấn trong frame này (index 0..9).</summary>
    public bool IsSkillSlotPressed(int index) => index >= 0 && index < SkillSlotCount && skillSlotPressed[index];

    /// <summary>Phím của ô kỹ năng này đang được giữ (index 0..9).</summary>
    public bool IsSkillSlotHeld(int index) => index >= 0 && index < SkillSlotCount && skillSlotHeld[index];

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject); // Giữ lại khi chuyển Scene (chỉ chạy với object gốc)
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // Mỗi thiết bị đọc độc lập: thiếu chuột không làm mất input bàn phím và ngược lại.
        ReadMouse(Mouse.current);
        ReadKeyboard(Keyboard.current);
    }

    private void ReadMouse(Mouse mouse)
    {
        if (mouse == null)
        {
            LeftClickPressed = false;
            LeftClickHeld = false;
            RightClickPressed = false;
            RightClickHeld = false;
            MousePosition = Vector2.zero;
            return;
        }

        LeftClickPressed = mouse.leftButton.wasPressedThisFrame;
        LeftClickHeld = mouse.leftButton.isPressed;
        RightClickPressed = mouse.rightButton.wasPressedThisFrame;
        RightClickHeld = mouse.rightButton.isPressed;
        MousePosition = mouse.position.ReadValue();
    }

    private void ReadKeyboard(Keyboard keyboard)
    {
        if (keyboard == null)
        {
            SpacePressed = false;
            for (int i = 0; i < SkillSlotCount; i++)
            {
                skillSlotPressed[i] = false;
                skillSlotHeld[i] = false;
            }
            return;
        }

        SpacePressed = keyboard.spaceKey.wasPressedThisFrame;

        for (int i = 0; i < SkillSlotCount; i++)
        {
            var key = keyboard[SkillSlotKeys[i]];
            skillSlotPressed[i] = key.wasPressedThisFrame;
            skillSlotHeld[i] = key.isPressed;
        }
    }
}
