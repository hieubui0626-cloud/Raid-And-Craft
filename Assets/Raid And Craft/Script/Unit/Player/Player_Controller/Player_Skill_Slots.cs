using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kho kỹ năng của Player và 10 ô kỹ năng (phím 1-5 và Q-W-E-R-T).
/// - Available Skills: các skill Player ĐÃ CÓ (danh sách để chọn gán vào ô).
///   Magic Circuit là NGUỒN SKILL DUY NHẤT: kho chỉ gồm skill của Skill Rune đang lắp (Magic_Circuit gọi Learn/Forget).
///   Available Skills / Initial Slots trong Inspector chỉ dùng khi bật Debug Inspector Skills (thử skill không cần Rune).
/// - Slots: skill đang gán vào từng ô. Giữ phím của ô nào thì Player thi triển skill của ô đó về phía con trỏ (Player_Combat.CastAtMouse).
/// - Đòn đánh mặc định (chuột phải) không nằm trong ô, vẫn do Player_Combat lo.
/// Chỉ lo DỮ LIỆU và nhận phím; hiển thị là việc của Skill_Bar_UI. Gắn lên PlayerPrefab.
/// Player_Save lưu kho skill (trừ skill do Magic Circuit thêm) và 10 ô theo SkillId, tra lại qua Skill_Database.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Player_Combat))]
public class Player_Skill_Slots : MonoBehaviour
{
    public const int SlotCount = Input_Manager.SkillSlotCount;

    /// <summary>Nhãn phím của từng ô, theo thứ tự ô 0..9.</summary>
    public static readonly string[] HotkeyLabels = { "1", "2", "3", "4", "5", "Q", "W", "E", "R", "T" };

    /// <summary>Bắn khi một ô đổi skill (chỉ số ô, skill mới hoặc null).</summary>
    public event Action<int, Skill_Data> OnSlotChanged;

    /// <summary>Bắn khi Player có thêm skill mới (Learn).</summary>
    public event Action OnAvailableSkillsChanged;

    [Header("Debug")]
    [Tooltip("Tắt (mặc định): Magic Circuit là nguồn skill duy nhất, bỏ qua Available Skills / Initial Slots bên dưới và kho skill trong save. " +
             "Bật: dùng 2 danh sách bên dưới để thử skill không cần Skill Rune.")]
    [SerializeField] private bool debugInspectorSkills = false;

    [Header("Kho kỹ năng (chỉ dùng khi bật Debug Inspector Skills)")]
    [Tooltip("Các skill Player đang có. Danh sách này hiện ra khi bấm vào một ô để chọn skill gán vào.")]
    [SerializeField] private List<Skill_Data> availableSkills = new List<Skill_Data>();

    [Header("Gán sẵn lúc bắt đầu (tuỳ chọn)")]
    [Tooltip("10 phần tử theo thứ tự ô: 1,2,3,4,5,Q,W,E,R,T. Để trống ô nào thì ô đó trống. Skill gán sẵn tự được thêm vào kho.")]
    [SerializeField] private Skill_Data[] initialSlots = new Skill_Data[SlotCount];

    private readonly Skill_Data[] slots = new Skill_Data[SlotCount];
    private Player_Combat combat;

    public IReadOnlyList<Skill_Data> AvailableSkills => availableSkills;

    /// <summary>True: skill chỉ đến từ Magic Circuit (Player_Save không nạp kho skill gốc).</summary>
    public bool CircuitIsOnlySource => !debugInspectorSkills;

    private void Awake()
    {
        combat = GetComponent<Player_Combat>();

        if (!debugInspectorSkills)
        {
            availableSkills.Clear();
            return;
        }

        for (int i = 0; i < SlotCount && i < initialSlots.Length; i++)
        {
            Skill_Data skill = initialSlots[i];
            if (skill == null) continue;

            if (!availableSkills.Contains(skill)) availableSkills.Add(skill);
            slots[i] = skill;
        }
    }

    private void OnValidate()
    {
        // Giữ đúng 10 phần tử khi chỉnh trong Inspector.
        if (initialSlots == null || initialSlots.Length != SlotCount) Array.Resize(ref initialSlots, SlotCount);
    }

    private void Update()
    {
        Input_Manager input = Input_Manager.Instance;
        if (input == null) return;

        for (int i = 0; i < SlotCount; i++)
        {
            // Giữ phím thì lặp lại theo hồi chiêu của skill (TryCast tự bỏ qua khi chưa sẵn sàng).
            if (!input.IsSkillSlotHeld(i)) continue;

            Skill_Data skill = slots[i];
            if (skill == null || HeldEarlier(i, skill, input)) continue; // cùng skill ở nhiều ô đang giữ: chỉ cast một lần mỗi frame
            combat.CastAtMouse(skill);
        }
    }

    // Skill này đã được thử cast ở một ô đứng trước (cũng đang giữ phím) trong frame này chưa.
    private bool HeldEarlier(int index, Skill_Data skill, Input_Manager input)
    {
        for (int j = 0; j < index; j++)
        {
            if (slots[j] == skill && input.IsSkillSlotHeld(j)) return true;
        }
        return false;
    }

    /// <summary>Đang giữ phím của một ô có skill bật Timing > Allow Movement (Player_Controller dùng để tự đổi sang Cursor Anchor).</summary>
    public bool IsHoldingMovableSkill(Input_Manager input)
    {
        if (input == null) return false;
        for (int i = 0; i < SlotCount; i++)
        {
            Skill_Data skill = slots[i];
            if (skill != null && skill.timing.allowMovement && input.IsSkillSlotHeld(i)) return true;
        }
        return false;
    }

    public Skill_Data GetSlot(int index)
    {
        return IsValidSlot(index) ? slots[index] : null;
    }

    /// <summary>Ô ĐẦU TIÊN chứa skill này (-1 nếu chưa gán). Một skill có thể nằm ở nhiều ô: xem FindAllSlots.</summary>
    public int FindSlot(Skill_Data skill)
    {
        if (skill == null) return -1;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == skill) return i;
        }
        return -1;
    }

    /// <summary>Mọi ô đang chứa skill này (ghi vào list truyền vào, xoá list trước).</summary>
    public void FindAllSlots(Skill_Data skill, System.Collections.Generic.List<int> into)
    {
        into.Clear();
        if (skill == null) return;
        for (int i = 0; i < SlotCount; i++) if (slots[i] == skill) into.Add(i);
    }

    /// <summary>
    /// Gán skill vào ô (null = bỏ trống ô). Skill phải nằm trong kho. Một skill được nằm ở NHIỀU ô cùng lúc (ô khác giữ nguyên).
    /// Hồi chiêu tính theo skill nên các ô cùng skill dùng chung hồi chiêu. Trả về false nếu ô không hợp lệ hoặc skill chưa có trong kho.
    /// </summary>
    public bool Assign(int index, Skill_Data skill)
    {
        if (!IsValidSlot(index)) return false;
        if (skill != null && !availableSkills.Contains(skill)) return false;
        if (slots[index] == skill) return true;

        slots[index] = skill;
        OnSlotChanged?.Invoke(index, skill);
        return true;
    }

    public void Clear(int index)
    {
        Assign(index, null);
    }

    /// <summary>Thêm skill vào kho (Magic Circuit gọi khi mở khoá). Có sẵn rồi thì bỏ qua. Trả về true nếu thêm mới.</summary>
    public bool Learn(Skill_Data skill)
    {
        if (skill == null || availableSkills.Contains(skill)) return false;

        availableSkills.Add(skill);
        OnAvailableSkillsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Gỡ skill khỏi kho (Magic Circuit gọi khi gỡ Skill Rune). Skill đang nằm ở ô nào thì ô đó bị bỏ trống.
    /// Trả về true nếu skill có trong kho và đã gỡ.
    /// </summary>
    public bool Forget(Skill_Data skill)
    {
        if (skill == null || !availableSkills.Remove(skill)) return false;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] != skill) continue;

            slots[i] = null;
            OnSlotChanged?.Invoke(i, null);
        }

        OnAvailableSkillsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Load save: thay TOÀN BỘ kho skill bằng danh sách này và bỏ trống cả 10 ô (gán lại sau bằng Assign).
    /// Chỉ truyền skill KHÔNG do Magic Circuit thêm; Magic Circuit tự Learn lại skill của nó khi nạp.
    /// </summary>
    public void ReplaceAvailableSkills(IEnumerable<Skill_Data> skills)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == null) continue;

            slots[i] = null;
            OnSlotChanged?.Invoke(i, null);
        }

        availableSkills.Clear();
        if (skills != null)
        {
            foreach (Skill_Data skill in skills)
            {
                if (skill != null && !availableSkills.Contains(skill)) availableSkills.Add(skill);
            }
        }

        OnAvailableSkillsChanged?.Invoke();
    }

    private static bool IsValidSlot(int index)
    {
        return index >= 0 && index < SlotCount;
    }
}
