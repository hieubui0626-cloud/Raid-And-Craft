using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lao tới trong lúc vung đòn để vũ khí / móng CHẠM mục tiêu đúng khung gây sát thương.
/// Trong clip chỉ lao tới, không lùi (chân không bước thì lùi sẽ trượt). Đứng lồng vào mục tiêu thì đánh xong mới bước lùi
/// bằng clip chạy lùi (StepBack, Enemy_AI gọi).
/// Range của skill chỉ cần bằng chỗ móng với tới thật; Enemy_AI cộng thêm Extra Reach để bắt đầu đòn từ xa hơn.
/// Hướng lao khoá từ lúc bắt đầu đòn (Player né sang bên vẫn thoát). Đi bằng NavMeshAgent.Move nên không ra khỏi NavMesh.
/// Gắn cùng GameObject với Skill_Caster. Thời gian tính theo clip (giây, tốc độ 1).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Skill_Caster))]
public class Unit_Attack_Lunge : MonoBehaviour
{
    [Serializable]
    public class Lunge
    {
        public Skill_Animation_Type type = Skill_Animation_Type.Attack_Slash;
        [Tooltip("Quãng lao tối đa (m).")]
        [Min(0f)] public float distance = 1f;
        [Tooltip("Lao từ giây này tới giây kia của clip. End nên bằng khung chạm.")]
        [Min(0f)] public float start = 0.2f;
        [Min(0f)] public float end = 0.4f;
        [Tooltip("Chốt quãng lao ngay lúc bắt đầu gồng (đòn có dấu hiệu báo trước), không tính lại theo mục tiêu.")]
        public bool lockAtStart;
        [Tooltip("Luôn lao hết quãng, chạy xuyên qua mục tiêu (cú húc).")]
        public bool fullDistance;
    }

    [SerializeField] private List<Lunge> lunges = new List<Lunge>();
    [Tooltip("Đánh xong mà gần mục tiêu hơn khoảng này (m) thì bước lùi.")]
    [Min(0f)] [SerializeField] private float crowdDistance = 1.5f;
    [Tooltip("Bước lùi tới khoảng cách này (m).")]
    [Min(0f)] [SerializeField] private float restDistance = 2.5f;
    [Tooltip("Lùi tối đa (m) mỗi lần.")]
    [Min(0f)] [SerializeField] private float maxStepBack = 1.7f;
    [Tooltip("Tốc độ bước lùi (m/s).")]
    [Min(0.1f)] [SerializeField] private float stepBackSpeed = 2.6f;

    private Skill_Caster caster;
    private NavMeshAgent agent;
    private Character_Stats stats;
    private Enemy_AI ai;

    private Lunge current;
    private Skill_Data skill;
    private Vector3 direction;
    private float startTime, speed, planned, moved, stepLeft;
    private bool planReady, checkCrowd;

    /// <summary>Quãng cộng thêm vào tầm ra đòn (Enemy_AI dùng để bắt đầu đòn từ xa).</summary>
    public float ExtraReach(Skill_Data data)
    {
        Lunge l = Find(data);
        return l != null ? l.distance * 0.9f : 0f;
    }

    /// <summary>Quãng sẽ lao nếu ra đòn ngay bây giờ (Skill_Telegraph_Driver vẽ dấu hiệu theo số này).</summary>
    public float PredictTravel(Skill_Data data)
    {
        Lunge l = Find(data);
        if (l == null) return 0f;
        return l.fullDistance ? l.distance : Mathf.Clamp(TargetDistance() - caster.GetReach(data), 0f, l.distance);
    }

    private void Awake()
    {
        caster = GetComponent<Skill_Caster>();
        agent = GetComponent<NavMeshAgent>();
        stats = GetComponent<Character_Stats>();
        ai = GetComponent<Enemy_AI>();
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
        current = null;
    }

    private Lunge Find(Skill_Data data)
    {
        if (data == null || caster == null) return null;
        Skill_Animation_Type type = caster.ResolveAnimation(data);
        foreach (Lunge l in lunges)
            if (l != null && l.type == type) return l;
        return null;
    }

    private void HandleInterrupted(Skill_Data data) => current = null;

    /// <summary>Gọi mỗi frame khi không ra đòn. true = đang bước lùi, AI chờ.</summary>
    public bool StepBack()
    {
        if (checkCrowd)
        {
            checkCrowd = false;
            float d = TargetDistance();
            stepLeft = d < crowdDistance ? Mathf.Min(restDistance - d, maxStepBack) : 0f;
        }
        if (stepLeft <= 0f || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;

        float step = Mathf.Min(stepLeft, stepBackSpeed * Time.deltaTime);
        stepLeft -= step;
        agent.Move(-transform.forward * step);
        return true;
    }

    private void HandleState(Skill_State state, Skill_Data data)
    {
        if (state == Skill_State.Idle) { checkCrowd = true; return; }
        if (state != Skill_State.Windup) return;
        stepLeft = 0f;
        checkCrowd = false;
        current = Find(data);
        if (current == null) return;

        skill = data;
        startTime = Time.time;
        speed = Skill_Plan.ClipSpeed(caster, data);
        direction = transform.forward;
        planReady = false;
        planned = moved = 0f;
        if (current.lockAtStart || current.fullDistance)
        {
            planReady = true;
            planned = PredictTravel(data);
        }
    }

    private void Update()
    {
        if (current == null) return;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || (stats != null && stats.IsDead)) { current = null; return; }

        float t = (Time.time - startTime) * speed;
        if (t < current.start) return;

        if (!planReady)
        {
            planReady = true;
            planned = Mathf.Clamp(TargetDistance() - caster.GetReach(skill), 0f, current.distance);
        }
        float k = Mathf.InverseLerp(current.start, current.end, t);
        float next = k >= 1f ? planned : planned * Mathf.SmoothStep(0f, 1f, k);
        agent.Move(direction * Mathf.Max(0f, next - moved));
        moved = Mathf.Max(moved, next);
        if (k >= 1f) current = null;
    }

    private float TargetDistance()
    {
        Character_Stats target = ai != null ? ai.Target : null;
        if (target == null) return 0f;
        Vector3 d = target.transform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }
}
