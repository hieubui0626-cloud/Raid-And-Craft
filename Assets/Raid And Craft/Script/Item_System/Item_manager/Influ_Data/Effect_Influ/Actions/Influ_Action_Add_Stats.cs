using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Cộng chỉ số. Giá trị thật = value của từng dòng x roll.
/// - Dùng trong rule On_Equip: buff thường trực khi mặc (ví dụ Saint Force +20% all Damage).
/// - Dùng trong rule sự kiện (On_Hit, On_Kill...): buff có thời hạn Duration giây (qua Status_Effect_Controller).
/// </summary>
[Serializable]
public sealed class Influ_Action_Add_Stats : Influ_Action
{
    [Tooltip("Tên gộp hiện trong tooltip, ví dụ \"all Damage\". Để trống thì liệt kê từng chỉ số.")]
    public string label;

    public List<Stat_Modifier_Entry> modifiers = new List<Stat_Modifier_Entry>();

    [Header("Chỉ dùng khi rule là sự kiện (On_Hit, On_Kill...)")]
    [Tooltip("Thời gian buff (giây).")]
    [Min(0.1f)] public float duration = 4f;

    public Status_Stack_Mode stackMode = Status_Stack_Mode.Refresh;

    public override void Apply(Influ_Context context, float roll, object source)
    {
        if (context.Stats == null) return;

        foreach (Stat_Modifier_Entry m in modifiers)
        {
            context.Stats.AddModifier(m.stat, new Player_Stat_Modifier(m.value * roll, m.modifierType, source));
        }
    }

    public override void Remove(Influ_Context context, float roll, object source)
    {
        if (context.Stats != null) context.Stats.RemoveModifiersFromSource(source);
    }

    public override void Execute(in Influ_Event_Context context, float roll)
    {
        if (context.Owner == null) return;

        Status_Effect_Controller controller = Status_Effect_Controller.GetOrAdd(context.Owner);

        // Source = chính action này: cùng Influ kích hoạt lại thì Refresh đúng buff cũ.
        foreach (Stat_Modifier_Entry m in modifiers)
        {
            controller.Apply(
                this,
                m.stat,
                new Player_Stat_Modifier(m.value * roll, m.modifierType, this),
                duration,
                stackMode);
        }
    }

    public override string Describe(float roll)
    {
        if (modifiers == null || modifiers.Count == 0) return string.Empty;

        if (!string.IsNullOrWhiteSpace(label))
        {
            Stat_Modifier_Entry first = modifiers[0];
            return Influ_Text.Modifier_Value(first.modifierType, first.value * roll) + " " + label.Trim();
        }

        var builder = new StringBuilder();
        for (int i = 0; i < modifiers.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            Stat_Modifier_Entry m = modifiers[i];
            builder.Append(Influ_Text.Modifier_Value(m.modifierType, m.value * roll));
            builder.Append(' ');
            builder.Append(Influ_Text.Humanize(m.stat.ToString()));
        }

        return builder.ToString();
    }

    /// <summary>Phần đuôi "for 4s" khi dùng trong rule sự kiện. Influ_Rule tự gọi.</summary>
    public string Describe_Duration() => "for " + Influ_Text.Number(duration) + "s";
}
