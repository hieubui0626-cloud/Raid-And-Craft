using UnityEngine;

/// <summary>
/// Nghe mọi đòn đánh (Combat_Events) và roll Ailment cho mục tiêu. Không cần gắn lên object nào.
/// Chỉ đòn Damage_Result.CanApplyAilment mới gây được Ailment: trúng, có sát thương, KHÔNG bị đỡ,
/// không mang cannotApplyAilments (DoT tick, nổ Poison đều mang cờ này nên không tạo vòng lặp).
/// </summary>
public static class Ailment_Applier
{
    /// <summary>DEBUG (Ailment_Debug): cơ hội ép (%) cho đòn Player -> quái và quái -> Player. Âm = tắt (dùng cơ hội thật).</summary>
    public static float DebugChancePlayerToEnemy = -1f;
    public static float DebugChanceEnemyToPlayer = -1f;

    /// <summary>DEBUG: chỉ ép loại này (null = mọi loại có sát thương phù hợp trong đòn).</summary>
    public static Ailment_Type? DebugOnlyType;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        DebugChancePlayerToEnemy = -1f;
        DebugChanceEnemyToPlayer = -1f;
        DebugOnlyType = null;
        Combat_Events.OnAnyAttackResolved -= HandleAttack;
        Combat_Events.OnAnyAttackResolved += HandleAttack;
    }

    private static void HandleAttack(Character_Stats attacker, Character_Stats target, Damage_Result result)
    {
        if (target == null || target.IsDead || !result.CanApplyAilment) return;

        Damage_Info hit = result.mitigatedDamage;
        Ailment_Controller controller = null;
        float forced = DebugForcedChance(attacker, target);

        foreach (Ailment_Data data in Ailment_Database.All)
        {
            float damage = hit.Get(data.triggerDamage);
            if (damage <= 0f) continue;

            float chance = data.baseChance;
            if (attacker != null) chance += attacker.GetValue(Ailment_Stats.Chance(data.type));
            if (forced >= 0f && (!DebugOnlyType.HasValue || DebugOnlyType.Value == data.type)) chance = forced;
            if (chance <= 0f || Random.value * 100f >= chance) continue;

            if (controller == null) controller = Ailment_Controller.GetOrAdd(target);
            controller.Apply(data, attacker, damage);
        }
    }

    private static float DebugForcedChance(Character_Stats attacker, Character_Stats target)
    {
        if (DebugChancePlayerToEnemy < 0f && DebugChanceEnemyToPlayer < 0f) return -1f;

        bool attackerIsPlayer = attacker != null && attacker.GetComponent<Player_Skill_Slots>() != null;
        bool targetIsPlayer = target.GetComponent<Player_Skill_Slots>() != null;

        if (attackerIsPlayer && !targetIsPlayer) return DebugChancePlayerToEnemy;
        if (!attackerIsPlayer && targetIsPlayer) return DebugChanceEnemyToPlayer;
        return -1f;
    }
}
