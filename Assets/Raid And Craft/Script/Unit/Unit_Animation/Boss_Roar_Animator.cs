using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Boss gầm khi vào phase mới (Boss_Signature.OnPhaseEntered): đánh nốt đòn đang dở, đứng lại gầm hết clip rồi đánh tiếp.
/// Trong lúc gầm Enemy_AI bị tắt nên không đòn nào đè lên clip gầm. Boss vẫn nhận sát thương bình thường.
/// Gắn cùng GameObject với Boss_Signature. Clip lấy từ dòng Action có Type = Roar Type trong Unit_Animation_Set.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Boss_Signature))]
public class Boss_Roar_Animator : MonoBehaviour
{
    [Tooltip("Dòng Action chứa clip gầm trong Unit_Animation_Set (tên state trong layer Action).")]
    [SerializeField] private Skill_Animation_Type roarType = Skill_Animation_Type.Cast_Spell;
    [Min(0f)] [SerializeField] private float blendIn = 0.15f;

    private Boss_Signature signature;
    private Enemy_AI ai;
    private Skill_Caster caster;
    private Character_Stats stats;
    private NavMeshAgent agent;
    private Animator animator;
    private Unit_Action_Clip roar;
    private Coroutine routine;

    private void Awake()
    {
        signature = GetComponent<Boss_Signature>();
        ai = GetComponent<Enemy_AI>();
        caster = GetComponent<Skill_Caster>();
        stats = GetComponent<Character_Stats>();
        agent = GetComponent<NavMeshAgent>();

        var locomotion = GetComponentInChildren<Unit_Locomotion_Animator>();
        if (locomotion == null) return;
        animator = locomotion.GetComponent<Animator>();
        if (locomotion.AnimationSet != null) roar = locomotion.AnimationSet.FindAction(roarType);
    }

    private void OnEnable() => signature.OnPhaseEntered += HandlePhase;

    private void OnDisable()
    {
        signature.OnPhaseEntered -= HandlePhase;
        if (routine == null) return;
        StopCoroutine(routine);
        Finish();
    }

    private void HandlePhase(int phase)
    {
        if (routine != null || animator == null || roar == null || roar.clip == null || stats.IsDead) return;
        routine = StartCoroutine(Roar());
    }

    private IEnumerator Roar()
    {
        if (ai != null) ai.enabled = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();

        // Đang đánh dở hoặc đang bị đóng băng: chờ xong mới gầm.
        while (caster != null && !stats.IsDead && (caster.IsBusy || caster.IsControlled)) yield return null;

        if (!stats.IsDead)
        {
            animator.SetFloat("Skill_Anim_Speed", 1f); // gầm luôn đúng tốc độ gốc, không theo Action Speed
            animator.CrossFadeInFixedTime(roarType.ToString(), blendIn, animator.GetLayerIndex("Action"), 0f);
            float end = Time.time + roar.clip.length * roar.exitTime / Mathf.Max(0.05f, roar.baseSpeed);
            while (Time.time < end && !stats.IsDead) yield return null;
        }
        Finish();
    }

    // Chết giữa chừng: Enemy_AI phải giữ nguyên trạng thái tắt.
    private void Finish()
    {
        routine = null;
        if (ai != null && !stats.IsDead) ai.enabled = true;
    }
}
