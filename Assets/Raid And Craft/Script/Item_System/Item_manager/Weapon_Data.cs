
using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Phân loại chi tiết loại vũ khí.
/// Không thay thế Weapon_Class hiện tại.
/// </summary>
public enum Weapon_Kind
{
    Unclassified = 0,
    Sword = 1,
    Axe = 2,
    Dagger = 3,
    Bow = 4,
    Staff = 5,
    Shield = 6,
    Other = 7,
    Saber = 8,  // Đao
    Mace = 9,   // Chuỳ
    Spear = 10, // Giáo
    Wand = 11,
    Crossbow = 12,
    Wrist_Bow = 13,
    Gauntlet = 14,
    Darts = 15,
    Blade = 16,
    Scepter = 17
}

/// <summary>
/// Kiểu đánh theo Weight Map (trục y): Melee = cận, Hybrid = cận + đòn xa ngắn, Ranged = xa.
/// </summary>
public enum Weapon_Attack_Mode
{
    Unspecified = 0,
    Melee = 1,
    Hybrid = 2,
    Ranged = 3
}

/// <summary>
/// Phân loại số tay cần để sử dụng vũ khí.
/// </summary>
public enum Weapon_Hand_Type
{
    Unspecified = 0,
    OneHand = 1,
    TwoHand = 2
}

/// <summary>
/// Dữ liệu một loại vũ khí.
/// Kế thừa Equippable_Item_Data.
/// </summary>
[CreateAssetMenu(
    menuName = "RAC/Item/Equipment/Weapon",
    fileName = "Weapon_New")]
public class Weapon_Data : Equippable_Item_Data
{
    // Thứ tự theo quy chuẩn: Phân loại (Kind, số tay, kiểu đánh) -> Đòn đánh (cách ra đòn, tầm) -> Sát thương.

    [Header("Phân loại")]

    [Tooltip("Loại vũ khí (Weapon Kind) = một điểm trên Weight Map: Sword, Axe, Bow, Staff...")]
    public Weapon_Kind weaponKind =
        Weapon_Kind.Unclassified;

    [Tooltip("Số tay cần để sử dụng vũ khí.")]
    public Weapon_Hand_Type handType =
        Weapon_Hand_Type.Unspecified;

    [Tooltip("Kiểu đánh theo Weight Map: Melee (cận), Hybrid (cận + đòn xa ngắn), Ranged (xa). " +
             "Unspecified = asset cũ, suy theo Attack Delivery.")]
    public Weapon_Attack_Mode attackMode =
        Weapon_Attack_Mode.Unspecified;

    [Tooltip("Chỉ dùng khi Attack Mode = Unspecified (asset cũ). Bình thường Weapon Class tự suy từ Kind, số tay, kiểu đánh.")]
    [FormerlySerializedAs("weaponFamily")]
    [HideInInspector]
    public Weapon_Class weaponClass =
        Weapon_Class.Unclassified;


    [Header("Đòn đánh mặc định")]

    [Tooltip("Cách ra đòn chính. Melee: Melee_Arc với tầm với. Ranged: Projectile (quãng bay = tốc độ x thời gian).")]
    public Skill_Delivery attackDelivery =
        new Skill_Delivery();

    [Tooltip("Chỉ cho Hybrid: đòn xa ngắn (ví dụ kiếm khí, chưởng, phi tiêu). Chưa dùng trong combat, sẽ nối ở bước sau.")]
    public Skill_Delivery rangedDelivery =
        new Skill_Delivery { type = Skill_Delivery_Type.Projectile };

    [Tooltip("Loại animation của đòn đánh mặc định khi cầm vũ khí này.")]
    public Skill_Animation_Type attackAnimation =
        Skill_Animation_Type.None;


    [Header("Sát thương")]

    [Tooltip("Hệ số nhân sát thương của đòn đánh mặc định.")]
    [Min(0f)]
    public float damageMultiplier = 1f;

    [Tooltip("Để trống = tự suy từ dòng sát thương base (Physic, Magic hoặc cả hai) + các nguyên tố. " +
             "Chỉ điền khi vũ khí cần cấu hình đặc biệt.")]
    public Damage_Type[] attackSources =
        new Damage_Type[0];

    // =====================================================
    // SUY RA TỪ DỮ LIỆU (không khai báo lặp)
    // =====================================================

    /// <summary>Tổng giá trị dòng sát thương base Physic / Magic (Flat) trong Stat Modifiers.</summary>
    public void GetBaseDamage(out float physic, out float magic)
    {
        physic = 0f;
        magic = 0f;
        if (statModifiers == null) return;

        foreach (Stat_Modifier_Entry m in statModifiers)
        {
            if (m.modifierType != Player_Stat_Modifier_Type.Flat) continue;
            if (m.stat == Player_Stat_Type.PhysicDamageMin || m.stat == Player_Stat_Type.PhysicDamageMax) physic += m.value;
            else if (m.stat == Player_Stat_Type.MagicDamageMin || m.stat == Player_Stat_Type.MagicDamageMax) magic += m.value;
        }
    }

    /// <summary>Physical / Magic / Hybrid theo dòng sát thương base. Không có dòng nào = Physical.</summary>
    public Weapon_Attack_Archetype Archetype
    {
        get
        {
            GetBaseDamage(out float physic, out float magic);
            if (physic > 0f && magic > 0f) return Weapon_Attack_Archetype.Hybrid;
            return magic > 0f ? Weapon_Attack_Archetype.Magic : Weapon_Attack_Archetype.Physical;
        }
    }

    /// <summary>Loại sát thương base của vũ khí (hiển thị tooltip, kiểm tra nguồn).</summary>
    public Damage_Type[] BaseDamageTypes
    {
        get
        {
            switch (Archetype)
            {
                case Weapon_Attack_Archetype.Hybrid: return new[] { Damage_Type.Physic, Damage_Type.Magic };
                case Weapon_Attack_Archetype.Magic: return new[] { Damage_Type.Magic };
                default: return new[] { Damage_Type.Physic };
            }
        }
    }

    /// <summary>Kiểu đánh thực tế: asset cũ (Unspecified) suy theo Attack Delivery.</summary>
    public Weapon_Attack_Mode EffectiveAttackMode =>
        attackMode != Weapon_Attack_Mode.Unspecified ? attackMode
        : attackDelivery != null && attackDelivery.type == Skill_Delivery_Type.Projectile ? Weapon_Attack_Mode.Ranged
        : Weapon_Attack_Mode.Melee;

    /// <summary>
    /// Weapon Class cho Skill Requirement: Ranged + thiên Magic = Magic, Ranged còn lại = Ranged, Melee/Hybrid = Melee; kèm số tay.
    /// </summary>
    public Weapon_Class WeaponClass
    {
        get
        {
            if (attackMode == Weapon_Attack_Mode.Unspecified) return weaponClass;
            return DeriveClass(attackMode, IsTwoHanded(), MagicLeaning());
        }
    }

    private bool MagicLeaning()
    {
        GetBaseDamage(out float physic, out float magic);
        return magic > physic;
    }

    public static Weapon_Class DeriveClass(Weapon_Attack_Mode mode, bool twoHand, bool magicLeaning)
    {
        if (mode == Weapon_Attack_Mode.Ranged)
        {
            if (magicLeaning) return twoHand ? Weapon_Class.Magic_Two_Hand : Weapon_Class.Magic_One_Hand;
            return twoHand ? Weapon_Class.Ranged_Two_Hand : Weapon_Class.Ranged_One_Hand;
        }
        return twoHand ? Weapon_Class.Melee_Two_Hand : Weapon_Class.Melee_One_Hand;
    }

    /// <summary>Tầm đánh chính (m): Melee_Arc = range, Projectile = tốc độ x thời gian bay.</summary>
    public float AttackRange =>
        attackDelivery == null ? 0f
        : attackDelivery.type == Skill_Delivery_Type.Projectile ? attackDelivery.projectileSpeed * attackDelivery.projectileLifetime
        : attackDelivery.range;

    // =====================================================
    // WEAPON EQUIPMENT RULES
    // =====================================================

    /// <summary>
    /// Kiểm tra vũ khí có phải vũ khí hai tay hay không.
    /// </summary>
    public bool IsTwoHanded()
    {
        return handType == Weapon_Hand_Type.TwoHand;
    }

    /// <summary>
    /// Kiểm tra vũ khí có phải Shield hay không.
    /// </summary>
    public bool IsShield()
    {
        return weaponKind == Weapon_Kind.Shield;
    }

    /// <summary>
    /// Kiểm tra vũ khí có được phép trang bị vào slot chỉ định.
    ///
    /// EquipSlot là vị trí mặc định của Asset,
    /// không phải giới hạn duy nhất của vũ khí.
    /// </summary>
    public override bool CanEquipInSlot(Equipment_Slot targetSlot)
    {
        // Chỉ xử lý MainHand và OffHand.
        if (targetSlot != Equipment_Slot.MainHand &&
            targetSlot != Equipment_Slot.OffHand)
        {
            return targetSlot == EquipSlot;
        }

        // Shield chỉ được phép ở OffHand.
        if (IsShield())
        {
            return targetSlot == Equipment_Slot.OffHand;
        }

        // Vũ khí hai tay chỉ được phép ở MainHand.
        if (IsTwoHanded())
        {
            return targetSlot == Equipment_Slot.MainHand;
        }

        // Vũ khí một tay được phép ở cả hai tay.
        if (handType == Weapon_Hand_Type.OneHand)
        {
            return true;
        }

        // Tương thích ngược:
        // Asset cũ chưa được phân loại chỉ sử dụng slot mặc định.
        return targetSlot == EquipSlot;
    }

    /// <summary>
    /// Kiểm tra vũ khí có thể trở thành nguồn tấn công
    /// từ slot đang sử dụng hay không.
    /// Shield không phải nguồn Default Attack.
    /// </summary>
    public bool CanAttackFromSlot(Equipment_Slot sourceSlot)
    {
        if (!CanEquipInSlot(sourceSlot))
            return false;

        if (IsShield())
            return false;

        return sourceSlot == Equipment_Slot.MainHand ||
               sourceSlot == Equipment_Slot.OffHand;
    }

}
