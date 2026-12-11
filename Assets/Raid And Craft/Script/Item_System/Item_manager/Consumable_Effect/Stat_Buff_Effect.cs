using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Cộng chỉ số trong một khoảng thời gian (dùng chung Stat_Modifier_Entry như trang bị, Rune, Influ).</summary>
[CreateAssetMenu(menuName = "RAC/Item/Consumable/Effect/Stat Buff", fileName = "Buff_Stat")]
public class Stat_Buff_Effect : Buff_Effect
{
    [SerializeField] private List<Stat_Modifier_Entry> modifiers = new List<Stat_Modifier_Entry>();

    public override void OnStart(Character_Stats user, object source)
    {
        foreach (Stat_Modifier_Entry m in modifiers)
        {
            user.AddModifier(m.stat, new Player_Stat_Modifier(m.value, m.modifierType, source));
        }
    }

    public override void OnEnd(Character_Stats user, object source)
    {
        user.RemoveModifiersFromSource(source);
    }

    protected override string DescribeEffect()
    {
        var sb = new StringBuilder();
        foreach (Stat_Modifier_Entry m in modifiers)
        {
            if (sb.Length > 0) sb.Append('\n');

            string value;
            switch (m.modifierType)
            {
                case Player_Stat_Modifier_Type.PercentAdd: value = (m.value >= 0f ? "+" : string.Empty) + (m.value * 100f).ToString("0.##") + "%"; break;
                case Player_Stat_Modifier_Type.PercentMult: value = "x" + (1f + m.value).ToString("0.##"); break;
                default: value = (m.value >= 0f ? "+" : string.Empty) + m.value.ToString("0.##"); break;
            }

            sb.Append("<color=#7FB2FF>").Append(value).Append("</color> ").Append(Humanize(m.stat.ToString()));
        }
        return sb.ToString();
    }
}
