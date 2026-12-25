/// <summary>
/// Nguồn vũ khí độc lập với Equipment_Slot.
/// </summary>
public enum Skill_Weapon_Source_Slot
{
    MainHand = 0,
    OffHand = 1
}

/// <summary>
/// Cầu nối giữa skill và vũ khí, để skill system KHÔNG phụ thuộc trực tiếp Character_Equipment/Weapon_Data.
/// Character_Equipment implement ISkill_Weapon_Source.
/// </summary>
public interface ISkill_Weapon_Source
{
    /// <summary>
    /// Trả false nếu đang tay không.
    /// </summary>
    bool TryGetWeaponAttack(out Skill_Weapon_Attack attack);

    /// <summary>
    /// Lấy dữ liệu tấn công từ một tay cụ thể.
    /// </summary>
    bool TryGetWeaponAttack(
        Skill_Weapon_Source_Slot sourceSlot,
        out Skill_Weapon_Attack attack);

    /// <summary>Đòn luân phiên kế tiếp bắt đầu lại từ tay phải (MainHand). Gọi khi chuỗi đòn bắt đầu lại từ đầu.</summary>
    void ResetAlternateWeaponAttack();

    /// <summary>
    /// Lấy dữ liệu tấn công kế tiếp theo cơ chế Alternate.
    /// </summary>
    bool TryGetAlternateWeaponAttack(
        out Skill_Weapon_Attack attack);

    /// <summary>
    /// Action Speed thực tế (số hành động mỗi giây). Dual wield: mỗi tay tính theo tốc độ vũ khí của tay đó.
    /// </summary>
    float GetActionSpeed();
}

public readonly struct Skill_Weapon_Attack
{
    public readonly Skill_Delivery Delivery;
    public readonly Damage_Type[] DamageTypes;
    public readonly Damage_Type[] AttackSources;
    public readonly float DamageMultiplier;
    public readonly Weapon_Attack_Archetype Archetype;
    public readonly Weapon_Class WeaponClass;

    /// <summary>
    /// Loại animation đòn đánh của vũ khí.
    /// </summary>
    public readonly Skill_Animation_Type Animation;

    /// <summary>
    /// Modifier source của vũ khí đối diện cần loại trừ (sát thương, chí mạng, Accuracy, tốc độ). Null = không dual wield.
    /// </summary>
    public readonly object ExcludedStatSource;

    /// <summary>
    /// Tay tạo ra Attack này.
    /// </summary>
    public readonly Skill_Weapon_Source_Slot SourceSlot;

    public Skill_Weapon_Attack(
        Skill_Delivery delivery,
        Damage_Type[] damageTypes,
        float damageMultiplier,
        Skill_Animation_Type animation =
            Skill_Animation_Type.None,
        Weapon_Attack_Archetype archetype =
            Weapon_Attack_Archetype.Auto,
        Weapon_Class weaponClass =
            Weapon_Class.Unclassified,
        Damage_Type[] attackSources = null,
        object excludedStatSource = null,
        Skill_Weapon_Source_Slot sourceSlot =
            Skill_Weapon_Source_Slot.MainHand)
    {
        Delivery = delivery;
        DamageTypes = damageTypes;
        AttackSources = attackSources;
        DamageMultiplier = damageMultiplier;
        Animation = animation;
        WeaponClass = weaponClass;
        ExcludedStatSource = excludedStatSource;
        SourceSlot = sourceSlot;

        if (archetype == Weapon_Attack_Archetype.Auto)
        {
            Archetype =
                damageTypes != null &&
                damageTypes.Length > 0 &&
                damageTypes[0] == Damage_Type.Magic
                    ? Weapon_Attack_Archetype.Magic
                    : Weapon_Attack_Archetype.Physical;
        }
        else
        {
            Archetype = archetype;
        }
    }
}
