using UnityEngine;

/// <summary>
/// Thông tin của MỘT lần trigger, đưa cho Condition và Action.
/// - On_Hit / On_Critical / On_Kill: Other = mục tiêu bị đánh.
/// - On_Take_Hit: Other = kẻ đã đánh chủ nhân (có thể null: bẫy, môi trường).
/// </summary>
public readonly struct Influ_Event_Context
{
    public readonly Influ_Trigger_Type Trigger;
    public readonly Character_Stats Owner;
    public readonly Skill_Caster Caster;
    public readonly Character_Stats Other;
    public readonly Damage_Result Result;

    public Influ_Event_Context(
        Influ_Trigger_Type trigger,
        Character_Stats owner,
        Skill_Caster caster,
        Character_Stats other,
        Damage_Result result)
    {
        Trigger = trigger;
        Owner = owner;
        Caster = caster;
        Other = other;
        Result = result;
    }

    public bool Has_Other => Other != null;

    /// <summary>Vị trí của Other; không có Other thì trả về vị trí chủ nhân.</summary>
    public Vector3 Other_Position =>
        Other != null ? Other.transform.position :
        Owner != null ? Owner.transform.position : Vector3.zero;
}
