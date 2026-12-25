using System;
using UnityEngine;

/// <summary>
/// Cổng báo kết quả đòn đánh toàn game. Mọi thứ gây sát thương (Skill_Caster, Skill_Projectile...)
/// gọi Report sau khi đòn chạm mục tiêu; UI số sát thương nổi, âm thanh trúng đòn... chỉ cần nghe MỘT chỗ này.
/// (event C# chỉ được bắn từ bên trong class khai báo nó, nên các nơi khác phải gọi Report.)
/// </summary>
public static class Combat_Events
{
    /// <summary>Bắn mỗi khi một đòn chạm một mục tiêu: (bên đánh, bên nhận, kết quả).</summary>
    public static event Action<Character_Stats, Character_Stats, Damage_Result> OnAnyAttackResolved;

    public static void Report(Character_Stats attacker, Character_Stats target, Damage_Result result)
    {
        OnAnyAttackResolved?.Invoke(attacker, target, result);
    }

    /// <summary>
    /// Đạn vừa rời tay: (bên bắn, cách ra đòn, vị trí, hướng bay). Chỉ để làm hiệu ứng.
    /// Cách ra đòn là của vũ khí đã bắn (Weapon_Data.attackDelivery) hoặc của skill: so tham chiếu để biết vũ khí nào.
    /// </summary>
    public static event Action<Character_Stats, Skill_Delivery, Vector3, Vector3> OnProjectileLaunched;

    /// <summary>Đạn chạm mục tiêu (không tính bị né) hoặc vật cản: (bên bắn, cách ra đòn, điểm chạm, hướng bay).</summary>
    public static event Action<Character_Stats, Skill_Delivery, Vector3, Vector3> OnProjectileImpact;

    public static void ReportProjectileLaunched(Character_Stats owner, Skill_Delivery delivery, Vector3 position, Vector3 direction)
    {
        OnProjectileLaunched?.Invoke(owner, delivery, position, direction);
    }

    public static void ReportProjectileImpact(Character_Stats owner, Skill_Delivery delivery, Vector3 position, Vector3 direction)
    {
        OnProjectileImpact?.Invoke(owner, delivery, position, direction);
    }
}
