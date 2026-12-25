using UnityEngine;

/// <summary>
/// Nơi đạn rời khỏi người bắn (đầu nòng, cung, bàn tay...). Damage_Effect hỏi ở con của Skill_Caster lúc bắn;
/// không có hoặc trả false thì dùng Muzzle Offset của Skill_Caster như trước.
/// </summary>
public interface IProjectile_Origin
{
    /// <param name="delivery">Cách ra đòn của viên đạn: so tham chiếu với Weapon_Data để biết vũ khí nào bắn.</param>
    bool TryGetProjectileOrigin(Skill_Delivery delivery, out Vector3 position);
}
