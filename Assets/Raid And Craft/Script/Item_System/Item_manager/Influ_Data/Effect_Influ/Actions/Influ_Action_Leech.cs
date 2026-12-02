using System;
using UnityEngine;

public enum Influ_Resource
{
    Life = 0,
    Mana = 1,
}

/// <summary>
/// Hút một phần sát thương vừa gây ra thành Máu/Mana. Lượng = damageDealt x percent x roll.
/// Chỉ có nghĩa với rule On_Hit / On_Critical / On_Kill.
/// </summary>
[Serializable]
public sealed class Influ_Action_Leech : Influ_Action
{
    public Influ_Resource resource = Influ_Resource.Life;

    [Tooltip("0.05 = 5% sát thương gây ra.")]
    [Min(0f)] public float percent = 0.05f;

    public override void Execute(in Influ_Event_Context context, float roll)
    {
        if (context.Owner == null || context.Owner.IsDead) return;

        float amount = context.Result.damageDealt * percent * roll;
        if (amount <= 0f) return;

        if (resource == Influ_Resource.Life) context.Owner.Heal(amount);
        else context.Owner.ModifyMana(amount);
    }

    public override string Describe(float roll)
    {
        return "leech " + Influ_Text.Percent(percent * roll) + " of damage dealt as " + resource;
    }
}
