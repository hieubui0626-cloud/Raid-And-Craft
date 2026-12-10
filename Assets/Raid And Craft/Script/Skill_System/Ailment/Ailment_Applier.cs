using UnityEngine;

/// <summary>
/// Nghe mọi đòn đánh (Combat_Events) và roll Ailment cho mục tiêu. Không cần gắn lên object nào.
/// Chỉ đòn Damage_Result.CanApplyAilment mới gây được Ailment: trúng, có sát thương, KHÔNG bị đỡ,
/// không mang cannotApplyAilments (DoT tick, nổ Poison đều mang cờ này nên không tạo vòng lặp).
/// </summary>
public static class Ailment_Applier
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Combat_Events.OnAnyAttackResolved -= HandleAttack;
        Combat_Events.OnAnyAttackResolved += HandleAttack;
    }

    private static void HandleAttack(Character_Stats attacker, Character_Stats target, Damage_Result result)
    {
        if (target == null || target.IsDead || !result.CanApplyAilment) return;

        Damage_Info hit = result.mitigatedDamage;
        Ailment_Controller controller = null;

        foreach (Ailment_Data data in Ailment_Database.All)
        {
            float damage = hit.Get(data.triggerDamage);
            if (damage <= 0f) continue;

            float chance = data.baseChance;
            if (attacker != null) chance += attacker.GetValue(Ailment_Stats.Chance(data.type));
            if (chance <= 0f || Random.value * 100f >= chance) continue;

            if (controller == null) controller = Ailment_Controller.GetOrAdd(target);
            controller.Apply(data, attacker, damage);
        }
    }
}
