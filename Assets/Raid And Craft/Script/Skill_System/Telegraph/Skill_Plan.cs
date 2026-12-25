using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kế hoạch của MỘT lần ra đòn có báo trước, chốt ngay lúc bắt đầu gồng: đứng đâu, hướng nào, sẽ lao bao xa.
/// Dấu hiệu trên đất và vùng gây sát thương cùng đọc từ đây nên thấy ở đâu là trúng ở đó.
/// Thời gian "clip" = giây theo clip ở tốc độ 1 (tự nhân tốc độ đánh).
/// </summary>
public sealed class Skill_Plan
{
    public Skill_Caster Caster { get; }
    public Skill_Data Skill { get; }
    /// <summary>Điểm dưới chân lúc bắt đầu gồng.</summary>
    public Vector3 Origin { get; }
    public Vector3 Direction { get; }
    /// <summary>Quãng sẽ lao tới (Unit_Attack_Lunge).</summary>
    public float Travel { get; }
    public float Speed { get; }
    public float StartTime { get; }
    public bool IsCancelled { get; private set; }

    /// <summary>Đường quét trên đất (chiêu tia): hai đầu, chốt lúc khoá ngắm.</summary>
    public bool HasPath { get; private set; }
    public Vector3 PathStart { get; private set; }
    public Vector3 PathEnd { get; private set; }
    public void SetPath(Vector3 start, Vector3 end) { PathStart = start; PathEnd = end; HasPath = true; }

    /// <summary>Giây theo clip đã trôi qua.</summary>
    public float ClipTime => (Time.time - StartTime) * Speed;

    private readonly List<Skill_Hint> marks = new List<Skill_Hint>();
    public event Action OnCancelled;

    public Skill_Plan(Skill_Caster caster, Skill_Data skill, float travel, float speed)
    {
        Caster = caster;
        Skill = skill;
        Origin = Feet(caster);
        Direction = caster.transform.forward;
        Travel = travel;
        Speed = Mathf.Max(0.05f, speed);
        StartTime = Time.time;
    }

    public void Add(Skill_Hint mark) { if (mark != null) marks.Add(mark); }

    public void Cancel()
    {
        if (IsCancelled) return;
        IsCancelled = true;
        foreach (Skill_Hint m in marks) m.Fade();
        OnCancelled?.Invoke();
    }

    /// <summary>Tốc độ clip của skill trên unit này = Action Speed (nếu skill bật) x Base Speed của dòng Action.</summary>
    public static float ClipSpeed(Skill_Caster caster, Skill_Data skill)
    {
        float speed = skill.animationConfig.scaleSpeedWithActionSpeed ? caster.ActionSpeedMultiplier : 1f;
        var locomotion = caster.GetComponentInChildren<Unit_Locomotion_Animator>();
        Unit_Action_Clip action = locomotion != null && locomotion.AnimationSet != null
            ? locomotion.AnimationSet.FindAction(caster.ResolveAnimation(skill)) : null;
        return action != null ? speed * Mathf.Max(0.05f, action.baseSpeed) : speed;
    }

    /// <summary>Điểm dưới chân unit (gốc của unit nằm giữa thân).</summary>
    public static Vector3 Feet(Skill_Caster caster)
    {
        Vector3 p = caster.transform.position;
        var agent = caster.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) p.y -= agent.baseOffset * caster.transform.lossyScale.y;
        return p;
    }
}

/// <summary>Hiệu ứng có dấu hiệu báo trước: Skill_Telegraph_Driver gọi Prepare lúc bắt đầu gồng.</summary>
public interface ISkill_Telegraphed
{
    void Prepare(Skill_Plan plan);
}
