using System;
using UnityEngine;

/// <summary>Chỉ kích hoạt khi máu (của chủ nhân hoặc của Other) dưới một tỉ lệ.</summary>
[Serializable]
public sealed class Influ_Condition_Health_Below : Influ_Condition
{
    [Tooltip("0.5 = dưới 50% máu.")]
    [Range(0.01f, 1f)] public float healthPercent = 0.5f;

    [Tooltip("Tắt: xét máu chủ nhân. Bật: xét máu Other (mục tiêu / kẻ đánh).")]
    public bool checkOther;

    public override bool Check(in Influ_Event_Context context)
    {
        Character_Stats unit = checkOther ? context.Other : context.Owner;
        if (unit == null || unit.MaxHealth <= 0f) return false;

        return unit.CurrentHealth / unit.MaxHealth < healthPercent;
    }

    public override string Describe()
    {
        string who = checkOther ? "Enemy is" : "you are";
        return "while " + who + " below " + (healthPercent * 100f).ToString("0.##") + "% Life";
    }
}
