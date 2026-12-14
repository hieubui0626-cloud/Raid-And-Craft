using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// DỮ LIỆU một kỹ năng (Create -> RAC -> Skill -> Skill Data).
/// Chỉ chứa thông tin chung: tên, icon, chi phí, hồi chiêu và DANH SÁCH HIỆU ỨNG.
/// Mọi hành vi (gây sát thương, hồi máu, làm chậm...) nằm trong các asset Skill_Effect.
/// Thêm hành vi mới = viết thêm một class kế thừa Skill_Effect, KHÔNG sửa file này.
/// </summary>
public enum Weapon_Class
{
    Unclassified = 0,
    Melee_One_Hand = 1,
    Melee_Two_Hand = 2,
    Ranged_One_Hand = 3,
    Ranged_Two_Hand = 4,
    Magic_One_Hand = 5,
    Magic_Two_Hand = 6
}

/// <summary>
/// Nguồn vũ khí được Skill sử dụng.
/// Giá trị số được serialize trong Skill Data.
/// Alternate = 0 để giữ hành vi cũ cho các asset được tạo trước Phase 4.
/// </summary>
public enum Skill_Attack_Mode
{
    Alternate = 0,
    MainHand = 1,
    OffHand = 2,
    DualSimultaneous = 3,
    WeaponIndependent = 4
}

/// <summary>
/// Cách phân bổ Flat Damage của Skill giữa các Damage Event.
/// Giá trị số được serialize trong Skill Data.
/// </summary>
public enum Skill_Flat_Damage_Distribution
{
    Each = 0,
    Split = 1,
    MainHandOnly = 2,
    OffHandOnly = 3
}

public enum Skill_Weapon_Requirement_Mode
{
    AllWeapons = 0,
    Restricted = 1,
    Unarmed = 2
}

[Serializable]
public class Skill_Weapon_Requirement
{
    public Skill_Weapon_Requirement_Mode mode = Skill_Weapon_Requirement_Mode.AllWeapons;
    [FormerlySerializedAs("allowedFamilies")]
    public List<Weapon_Class> allowedClasses = new List<Weapon_Class>();
    public bool allowUnarmed;
}

[Serializable]
public class Skill_Damage_Entry
{
    public Damage_Type damageType;
    [Min(0f)] public float flatDamage;
    [Min(0f)] public float damageMultiplier = 1f;
}

[CreateAssetMenu(menuName = "RAC/Skill/Skill Data", fileName = "Skill_New")]
public class Skill_Data : ScriptableObject
{
    [Header("Thông tin cơ bản")]
    [Tooltip("Id ổn định dùng cho save. Để trống = tên asset (đổi tên asset sẽ đổi id).")]
    [SerializeField] private string skillId;
    public string displayName = "New Skill";
    public Sprite icon;
    [TextArea(1, 4)] public string description;

    [Tooltip("Loại skill (Attack / Spell). Chỉ để phân loại/lọc/hiển thị, không đổi cách skill chạy.")]
    public Skill_Category category = Skill_Category.Attack;

    [Header("Weapon Requirement")]
    [Tooltip("AllWeapons = mọi vũ khí; Restricted = chỉ các Weapon Family được chọn; Unarmed = chỉ tay không.")]
    public Skill_Weapon_Requirement weaponRequirement = new Skill_Weapon_Requirement();

    [Header("Attack Configuration")]
    [Tooltip("Nguồn tấn công của Skill. Alternate giữ hành vi cũ của các Skill Weapon Attack hiện tại.")]
    public Skill_Attack_Mode attackMode = Skill_Attack_Mode.Alternate;

    [Tooltip("Cách phân bổ Flat Damage khi Skill tạo nhiều Damage Event. Each giữ toàn bộ Flat Damage cho mỗi Event.")]
    public Skill_Flat_Damage_Distribution flatDamageDistribution =
        Skill_Flat_Damage_Distribution.Each;

    [Header("Skill Damage Configuration")]
    [Tooltip("Bật để dùng multiplier/flat riêng của Skill thay cho Damage Scaling Profile dùng chung cũ.")]
    public bool useSkillDamageConfiguration;
    public List<Skill_Damage_Entry> damageEntries = new List<Skill_Damage_Entry>();

    [Header("Chi phí và hồi chiêu")]
    [Min(0f)] public float manaCost;
    [Tooltip("Bật: hồi chiêu = 1 / ActionSpeed. Tắt: dùng 'cooldown' bên dưới (giây).")]
    public bool usesActionSpeed = true;
    [Min(0f)] public float cooldown = 1f;

    [Header("Thi triển")]
    [Tooltip("Bật: nhân vật quay về phía điểm nhắm trước khi chạy hiệu ứng. Tắt cho skill tự buff.")]
    public bool faceAimDirection = true;

    [Tooltip("Gồng (cast time), hậu cast, kéo dài (channeling) và những gì bị khoá ở từng giai đoạn. Mặc định = tức thì.")]
    public Skill_Timing timing = new Skill_Timing();

    [Header("Animation (tuỳ chọn)")]
    [Tooltip("Cấu hình gửi cho Skill_Animation_Driver. Không có Driver hoặc loại = None thì skill không có animation.")]
    public Skill_Animation_Config animationConfig = new Skill_Animation_Config();

    [Header("Hiệu ứng (chạy lần lượt từ trên xuống)")]
    public Skill_Effect[] effects;

    public string SkillId => string.IsNullOrEmpty(skillId) ? name : skillId;

    public bool HasEffects
    {
        get
        {
            if (effects == null) return false;

            for (int i = 0; i < effects.Length; i++)
            {
                if (effects[i] != null) return true;
            }

            return false;
        }
    }
}
