using System;
using UnityEngine;

public enum Influ_Cast_Aim
{
    /// <summary>Bắn về phía Other (mục tiêu bị đánh / kẻ đánh mình).</summary>
    Toward_Other = 0,

    /// <summary>Bắn thẳng phía trước mặt chủ nhân.</summary>
    Owner_Forward = 1,
}

/// <summary>
/// Thi triển một Skill_Data "miễn phí" (không tốn mana, không hồi chiêu, không ngắt skill đang dùng).
/// Damage của skill này được đánh dấu isTriggered nên KHÔNG kích hoạt Influ thêm lần nữa (chống vòng lặp).
/// Ví dụ Phoenix: On_Hit, Chance 15%, Cast_Skill (Fire_Phoenix), Toward_Other.
/// </summary>
[Serializable]
public sealed class Influ_Action_Cast_Skill : Influ_Action
{
    [Tooltip("Skill được thi triển. Nên để Attack Mode = Weapon Independent để không phụ thuộc vũ khí.")]
    public Skill_Data skill;

    public Influ_Cast_Aim aim = Influ_Cast_Aim.Toward_Other;

    public override void Execute(in Influ_Event_Context context, float roll)
    {
        if (skill == null || context.Caster == null || context.Owner == null) return;

        Transform owner = context.Owner.transform;
        Vector3 aimPoint = aim == Influ_Cast_Aim.Toward_Other && context.Has_Other
            ? context.Other_Position
            : owner.position + owner.forward * 5f;

        context.Caster.CastTriggered(skill, aimPoint);
    }

    public override string Describe(float roll)
    {
        return "cast " + (skill != null ? skill.displayName : "(no skill)");
    }
}
