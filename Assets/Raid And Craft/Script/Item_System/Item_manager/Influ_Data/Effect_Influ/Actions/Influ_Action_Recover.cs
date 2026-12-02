using System;
using UnityEngine;

/// <summary>Hồi Máu/Mana một lần. Lượng = (flatAmount + Max x percentOfMax) x roll.</summary>
[Serializable]
public sealed class Influ_Action_Recover : Influ_Action
{
    public Influ_Resource resource = Influ_Resource.Life;

    [Min(0f)] public float flatAmount;

    [Tooltip("0.05 = 5% Max Life/Mana.")]
    [Min(0f)] public float percentOfMax = 0.05f;

    public override void Execute(in Influ_Event_Context context, float roll)
    {
        Character_Stats owner = context.Owner;
        if (owner == null || owner.IsDead) return;

        float max = resource == Influ_Resource.Life ? owner.MaxHealth : owner.MaxMana;
        float amount = (flatAmount + max * percentOfMax) * roll;
        if (amount <= 0f) return;

        if (resource == Influ_Resource.Life) owner.Heal(amount);
        else owner.ModifyMana(amount);
    }

    public override string Describe(float roll)
    {
        string text = "recover ";
        bool hasFlat = flatAmount > 0f;
        bool hasPercent = percentOfMax > 0f;

        if (hasFlat) text += Influ_Text.Number(flatAmount * roll) + " ";
        if (hasFlat && hasPercent) text += "+ ";
        if (hasPercent) text += Influ_Text.Percent(percentOfMax * roll) + " of Max ";

        return text + resource;
    }
}
