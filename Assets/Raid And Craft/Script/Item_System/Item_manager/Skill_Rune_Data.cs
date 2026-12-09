using UnityEngine;

/// <summary>
/// Skill Rune (trước đây gọi là Spell Stone): lắp vào ô Magic Circuit thì nhân vật có thêm một skill
/// (tạo asset: Create -> Raid And Craft -> Items -> Skill Rune).
/// Magic Circuit là NGUỒN SKILL DUY NHẤT của Player (chốt 09-12-2026): kho skill = skill của các Skill Rune đang lắp.
/// Gỡ ra thì skill biến mất khỏi kho và khỏi ô kỹ năng đã gán. Không lắp được 2 Skill Rune cùng skill.
/// Hệ số hiệu ứng của vùng chưa tác động lên skill.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Skill Rune", fileName = "SkillRune_New")]
public class Skill_Rune_Data : Circuit_Item_Data
{
    [Header("Skill được thêm khi lắp")]
    [SerializeField] private Skill_Data skill;

    public Skill_Data Skill => skill;

    public override void Apply(Magic_Circuit circuit, object source, float effectMultiplier)
    {
        circuit.AcquireSkill(skill);
    }

    public override void Remove(Magic_Circuit circuit, object source)
    {
        circuit.ReleaseSkill(skill);
    }
}
