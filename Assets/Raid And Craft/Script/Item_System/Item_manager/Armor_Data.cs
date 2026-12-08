using UnityEngine;

/// <summary>
/// Loại Base của đồ phòng thủ (Mũ, Áo, Găng, Giày). Thuần = 1 họ Material, lai = 2 họ (mỗi chỉ số 50%).
/// QUY TẮC: giá trị số được serialize trong asset. Không đổi số mục đã có, chỉ thêm mục mới ở CUỐI enum.
/// </summary>
public enum Armor_Base_Type
{
    Armor = 0,          // Metal: Armor
    Evade = 1,          // Leather: Evade
    Ward = 2,           // Cloth: Max Health
    Arcane = 3,         // Crystal: Magic Resistance
    Armor_Evade = 4,    // Metal + Leather
    Armor_Ward = 5,     // Metal + Cloth
    Armor_Arcane = 6,   // Metal + Crystal
    Evade_Ward = 7,     // Leather + Cloth
    Evade_Arcane = 8,   // Leather + Crystal
    Ward_Arcane = 9     // Cloth + Crystal
}

/// <summary>
/// Đồ phòng thủ mặc lên người: Head, Body, Gloves, Boots. Khiên vẫn là Weapon_Data (Weapon Kind = Shield).
/// Chỉ số Base nằm ở Stat Modifiers / Base Rolls như mọi trang bị; Base Type chỉ để phân loại và hiển thị.
/// Tạo asset: Create -> Raid And Craft -> Items -> Armor (hoặc sinh tự động bằng Craft_Catalog).
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Armor", fileName = "Armor_New")]
public class Armor_Data : Equippable_Item_Data
{
    [Header("Armor")]
    public Armor_Base_Type baseType = Armor_Base_Type.Armor;
}
