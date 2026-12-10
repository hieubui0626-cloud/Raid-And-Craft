using System;
using UnityEngine;

/// <summary>
/// Dùng nhanh vật phẩm bằng phím của thanh kỹ năng (1-5, Q-W-E-R-T): mỗi ô có thể gán MỘT loại vật phẩm tiêu hao
/// (Consumable_Item_Data, công dụng QuickUse) lấy từ Inventory. Bấm phím ô đó thì dùng 1 món trong Inventory.
/// - Một ô chứa skill HOẶC vật phẩm: gán vật phẩm thì skill của ô bị bỏ, gán skill thì vật phẩm bị bỏ.
/// - Ô giữ loại vật phẩm; hết hàng trong Inventory thì ô vẫn nhớ (hiện số 0, mờ) và dùng được lại khi có hàng.
/// Skill_Bar_UI tự thêm component này lên Player (cùng object với Player_Skill_Slots) nếu chưa có.
/// Player_Save lưu loại vật phẩm của từng ô (itemId).
/// </summary>
[DisallowMultipleComponent]
public class Player_Quick_Use : MonoBehaviour
{
    public const int SlotCount = Player_Skill_Slots.SlotCount;

    /// <summary>Bắn khi một ô đổi vật phẩm (chỉ số ô, vật phẩm mới hoặc null).</summary>
    public event Action<int, Item_Data> OnSlotChanged;

    [Tooltip("Kho lấy đồ. Bỏ trống thì lấy Inventory cùng object.")]
    [SerializeField] private Inventory inventory;

    private readonly Item_Data[] slots = new Item_Data[SlotCount];
    private Player_Skill_Slots skillSlots;
    private Character_Stats stats;

    public Inventory Inventory => inventory;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        skillSlots = GetComponent<Player_Skill_Slots>();
        stats = GetComponent<Character_Stats>();
    }

    private void OnEnable()
    {
        if (skillSlots == null) skillSlots = GetComponent<Player_Skill_Slots>();
        if (skillSlots != null) skillSlots.OnSlotChanged += HandleSkillChanged;
    }

    private void OnDisable()
    {
        if (skillSlots != null) skillSlots.OnSlotChanged -= HandleSkillChanged;
    }

    private void Update()
    {
        Input_Manager input = Input_Manager.Instance;
        if (input == null || inventory == null) return;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == null || !input.IsSkillSlotPressed(i) || PressedEarlier(i, input)) continue;

            if (slots[i] is Consumable_Item_Data consumable) consumable.TryConsume(stats, inventory);
        }
    }

    // Cùng loại vật phẩm ở nhiều ô bấm cùng frame: chỉ dùng một lần.
    private bool PressedEarlier(int index, Input_Manager input)
    {
        for (int j = 0; j < index; j++)
        {
            if (slots[j] == slots[index] && input.IsSkillSlotPressed(j)) return true;
        }
        return false;
    }

    public Item_Data GetSlot(int index)
    {
        return index >= 0 && index < SlotCount ? slots[index] : null;
    }

    /// <summary>Số món loại này đang có trong Inventory (để hiện trên ô).</summary>
    public int CountOf(Item_Data item)
    {
        return item != null && inventory != null ? inventory.CountOf(item) : 0;
    }

    /// <summary>
    /// Gán vật phẩm vào ô (null = bỏ trống). Chỉ nhận vật phẩm tiêu hao có công dụng QuickUse.
    /// Một loại được nằm ở NHIỀU ô cùng lúc (cùng trừ vào một chồng trong Inventory). Gán vào ô thì skill của ô đó bị bỏ.
    /// </summary>
    public bool Assign(int index, Item_Data item)
    {
        if (index < 0 || index >= SlotCount) return false;
        if (item != null && !(item is Consumable_Item_Data && item.CanBeUsedFor(Item_Usage.QuickUse))) return false;
        if (slots[index] == item) return true;

        slots[index] = item;
        OnSlotChanged?.Invoke(index, item);

        if (item != null && skillSlots != null && skillSlots.GetSlot(index) != null) skillSlots.Clear(index);
        return true;
    }

    public void Clear(int index)
    {
        Assign(index, null);
    }

    /// <summary>Bỏ trống cả 10 ô (load save).</summary>
    public void ClearAll()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == null) continue;

            slots[i] = null;
            OnSlotChanged?.Invoke(i, null);
        }
    }

    public int FindSlot(Item_Data item)
    {
        if (item == null) return -1;
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == item) return i;
        }
        return -1;
    }

    // Skill được gán vào ô thì vật phẩm của ô đó bị bỏ.
    private void HandleSkillChanged(int index, Skill_Data skill)
    {
        if (skill != null && slots[index] != null)
        {
            slots[index] = null;
            OnSlotChanged?.Invoke(index, null);
        }
    }
}
