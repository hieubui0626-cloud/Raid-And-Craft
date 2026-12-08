using UnityEngine;

/// <summary>Loại trang sức. QUY TẮC: chỉ thêm mục mới ở CUỐI enum.</summary>
public enum Jewelry_Kind
{
    Ring = 0,
    Belt = 1,
    Amulet = 2
}

/// <summary>
/// Trang sức: Nhẫn (1 kháng nguyên tố), Đai (4 kháng), Dây chuyền (1 thuộc tính).
/// Nhẫn mặc được ở cả Ring_R và Ring_L (Equip Slot trên asset là ô mặc định).
/// Tạo asset: Create -> Raid And Craft -> Items -> Jewelry (hoặc sinh tự động bằng Craft_Catalog).
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Jewelry", fileName = "Jewelry_New")]
public class Jewelry_Data : Equippable_Item_Data
{
    [Header("Jewelry")]
    public Jewelry_Kind kind = Jewelry_Kind.Ring;

    public override bool CanEquipInSlot(Equipment_Slot targetSlot)
    {
        if (kind == Jewelry_Kind.Ring)
            return targetSlot == Equipment_Slot.Ring_R || targetSlot == Equipment_Slot.Ring_L;

        return base.CanEquipInSlot(targetSlot);
    }
}
