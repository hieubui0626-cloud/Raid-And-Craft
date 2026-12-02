using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Một dòng luật của Influ: KHI (Trigger) + NẾU (Chance, Cooldown, Conditions) -> LÀM (Actions).
/// Một Effect_Influ_Data có thể có nhiều rule (ví dụ vừa +stat khi mặc, vừa cast skill khi đánh).
/// </summary>
[Serializable]
public class Influ_Rule
{
    public Influ_Trigger_Type trigger = Influ_Trigger_Type.On_Hit;

    [Tooltip("Tỉ lệ kích hoạt mỗi lần trigger (1 = 100%). Bỏ qua với On_Equip.")]
    [Range(0f, 1f)] public float chance = 1f;

    [Tooltip("Thời gian chờ tối thiểu giữa 2 lần kích hoạt (giây). Bỏ qua với On_Equip.")]
    [Min(0f)] public float internalCooldown;

    [SerializeReference, Type_Picker_Attribute]
    public List<Influ_Condition> conditions = new List<Influ_Condition>();

    [SerializeReference, Type_Picker_Attribute]
    public List<Influ_Action> actions = new List<Influ_Action>();

    public bool Is_Passive => trigger == Influ_Trigger_Type.On_Equip;

    /// <summary>Rule có ít nhất một khối Action hợp ô này không.</summary>
    public bool Has_Action_For(Equipment_Slot slot)
    {
        if (actions == null) return false;

        foreach (Influ_Action action in actions)
        {
            if (action != null && action.Allows_Slot(slot)) return true;
        }

        return false;
    }

    public bool Passes_Conditions(in Influ_Event_Context context)
    {
        if (conditions == null) return true;

        for (int i = 0; i < conditions.Count; i++)
        {
            if (conditions[i] != null && !conditions[i].Check(context)) return false;
        }

        return true;
    }

    /// <summary>
    /// Ví dụ: "On Hit: 15% chance to cast Fire Phoenix (Cooldown 1s)".
    /// Chỉ mô tả các khối hợp slot (None = mọi khối). Không khối nào hợp thì trả về rỗng.
    /// </summary>
    public string Describe(float roll, Equipment_Slot slot = Equipment_Slot.None)
    {
        if (!Has_Action_For(slot)) return string.Empty;

        var builder = new StringBuilder();

        string prefix = Trigger_Text(trigger);
        if (prefix.Length > 0) builder.Append(prefix).Append(": ");

        if (!Is_Passive && chance < 1f)
        {
            builder.Append(Influ_Text.Percent(chance)).Append(" chance to ");
        }

        bool first = true;
        if (actions != null)
        {
            foreach (Influ_Action action in actions)
            {
                if (action == null || !action.Allows_Slot(slot)) continue;

                string text = action.Describe(roll);
                if (string.IsNullOrEmpty(text)) continue;

                if (!first) builder.Append(" and ");
                builder.Append(text);

                if (!Is_Passive && action is Influ_Action_Add_Stats stats)
                {
                    builder.Append(' ').Append(stats.Describe_Duration());
                }

                first = false;
            }
        }

        if (conditions != null)
        {
            foreach (Influ_Condition condition in conditions)
            {
                string text = condition != null ? condition.Describe() : null;
                if (!string.IsNullOrEmpty(text)) builder.Append(' ').Append(text);
            }
        }

        if (!Is_Passive && internalCooldown > 0f)
        {
            builder.Append(" (Cooldown ").Append(Influ_Text.Number(internalCooldown)).Append("s)");
        }

        return builder.ToString();
    }

    private static string Trigger_Text(Influ_Trigger_Type type)
    {
        switch (type)
        {
            case Influ_Trigger_Type.On_Hit: return "On Hit";
            case Influ_Trigger_Type.On_Critical: return "On Critical Hit";
            case Influ_Trigger_Type.On_Kill: return "On Kill";
            case Influ_Trigger_Type.On_Take_Hit: return "When Hit";
            default: return string.Empty;
        }
    }
}
