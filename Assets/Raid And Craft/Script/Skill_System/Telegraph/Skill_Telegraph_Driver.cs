using UnityEngine;

/// <summary>
/// Gắn cạnh Skill_Caster: lúc bắt đầu gồng thì lập Skill_Plan và cho các hiệu ứng ISkill_Telegraphed vẽ dấu hiệu báo trước.
/// Skill bị ngắt hoặc unit chết thì dấu hiệu biến mất.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Skill_Caster))]
public class Skill_Telegraph_Driver : MonoBehaviour
{
    private Skill_Caster caster;
    private Unit_Attack_Lunge lunge;

    public Skill_Plan Current { get; private set; }

    private void Awake()
    {
        caster = GetComponent<Skill_Caster>();
        lunge = GetComponent<Unit_Attack_Lunge>();
    }

    private void OnEnable()
    {
        caster.OnStateChanged += HandleState;
        caster.OnSkillInterrupted += HandleInterrupted;
    }

    private void OnDisable()
    {
        caster.OnStateChanged -= HandleState;
        caster.OnSkillInterrupted -= HandleInterrupted;
        if (Current != null) Current.Cancel();
        Current = null;
    }

    private void HandleInterrupted(Skill_Data skill)
    {
        if (Current != null) Current.Cancel();
        Current = null;
    }

    private void HandleState(Skill_State state, Skill_Data skill)
    {
        if (state == Skill_State.Windup) Begin(skill);
    }

    private void Begin(Skill_Data skill)
    {
        Current = null;
        if (skill == null || skill.effects == null) return;
        foreach (Skill_Effect e in skill.effects)
        {
            if (!(e is ISkill_Telegraphed telegraphed)) continue;
            if (Current == null)
                Current = new Skill_Plan(caster, skill, lunge != null ? lunge.PredictTravel(skill) : 0f,
                                         Skill_Plan.ClipSpeed(caster, skill));
            telegraphed.Prepare(Current);
        }
    }

    /// <summary>Kế hoạch của lần cast này (tự lập nếu unit không có Driver hoặc skill không gồng).</summary>
    public static Skill_Plan PlanFor(Skill_Context context)
    {
        var driver = context.Caster.GetComponent<Skill_Telegraph_Driver>();
        if (driver != null && driver.Current != null && driver.Current.Skill == context.Skill) return driver.Current;
        return new Skill_Plan(context.Caster, context.Skill, 0f, 1f);
    }
}
