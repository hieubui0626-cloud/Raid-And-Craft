using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tia bắn từ một điểm trên thân (con mắt giữa của Thiên Lộc) xuống đất rồi QUÉT một đường thẳng, để lại vết nứt.
///   Gồng: dải trên đất chỉ đúng đường sẽ quét (đi qua chỗ mục tiêu), hạt sáng tụ về mắt. Trước khi bắn một chút thì KHOÁ đường.
///   Bắn: điểm chạm chạy dọc đường đã khoá. Chỉ điểm chạm gây sát thương, mỗi mục tiêu trúng một lần.
/// Windup Time của skill = lúc tia bắt đầu trong clip. Cần Skill_Telegraph_Driver trên unit.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Skill/Effect/Eye Beam", fileName = "Effect_Eye_Beam")]
public class Eye_Beam_Effect : Skill_Effect, ISkill_Telegraphed
{
    [Header("Sát thương")]
    public Damage_Effect damageSource;
    [Tooltip("Hệ số sát thương khi điểm chạm quét qua người (một lần mỗi mục tiêu).")]
    [Min(0f)] public float damageScale = 1.8f;

    [Header("Đường quét")]
    [Tooltip("Tên Transform bắn ra tia (con của xương đầu).")]
    public string originName = "Eye_Point";
    [Tooltip("Tầm AI bắt đầu bắn.")]
    [Min(1f)] public float reach = 8.5f;
    [Tooltip("Tâm đường quét cách boss tối đa bao xa (m).")]
    [Min(1f)] public float range = 9f;
    [Tooltip("Tâm đường quét cách boss tối thiểu bao xa (m), để tia không quét vào chân mình.")]
    [Min(0f)] public float minRange = 2.6f;
    [Tooltip("Chiều dài đường quét (m). Chỗ mục tiêu đứng nằm ở giữa.")]
    [Min(1f)] public float sweepLength = 8.5f;
    [Tooltip("Góc giữa đường quét và hướng nhìn khi mục tiêu ở xa. 90 = quét ngang; ở gần luôn quét ngang.")]
    [Range(20f, 90f)] public float sweepAngle = 60f;
    [Tooltip("Nửa bề rộng đường quét (m).")]
    [Min(0.05f)] public float radius = 0.5f;
    [Tooltip("Quét hết đường trong bao lâu (giây theo clip).")]
    [Min(0.1f)] public float duration = 1.4f;
    [Tooltip("Thân xoay theo đầu đường / điểm chạm (độ/giây).")]
    [Min(0f)] public float turnSpeed = 140f;
    [Tooltip("Khoá đường trước khi bắn (giây): khoảng để Player bước ra khỏi dải.")]
    [Min(0f)] public float lockTime = 0.45f;

    [Header("Hình")]
    [Tooltip("Bộ hình báo đòn dùng chung (màu gió, viền, lá, nứt).")]
    public Telegraph_Theme theme;
    public Telegraph_Hint hint = Telegraph_Hint.Leaf_Stream;
    public Material beamMaterial;
    [Tooltip("Độ mảnh của tia từ mắt tới đất (m).")]
    [Min(0.02f)] public float beamWidth = 0.15f;
    [Tooltip("Cỡ quầng sáng ở điểm chạm (m).")]
    [Min(0.1f)] public float impactSize = 1.5f;
    [Tooltip("Đèn hắt sáng ở điểm chạm. 0 = tắt.")]
    [Min(0f)] public float impactLight = 5f;
    [ColorUsage(false, true)] public Color coreColor = new Color(0.46f, 0.56f, 0.34f, 1f);
    [ColorUsage(false, true)] public Color glowColor = new Color(0.13f, 0.26f, 0.13f, 1f);
    public Material leafMaterial;
    public Material dustMaterial;
    public Color dustColor = new Color(0.3f, 0.38f, 0.25f, 0.45f);
    [Tooltip("Vết nứt để lại trên đường quét.")]
    public Material crackMaterial;
    [ColorUsage(true, true)] public Color crackColor = new Color(0.2f, 0.42f, 0.16f, 0.9f);
    [Min(0.1f)] public float crackWidth = 1.7f;
    [Tooltip("Vết nứt còn lại bao lâu sau khi quét xong (giây).")]
    [Min(0f)] public float crackHold = 2.2f;

    private const float TargetRadius = 0.25f; // thân Player

    public override float GetReach(Skill_Caster caster, Skill_Data skill) => reach;

    public void Prepare(Skill_Plan plan) => plan.Caster.StartCoroutine(Aim(plan));

    private Transform Eye(Skill_Caster caster)
    {
        foreach (Transform t in caster.GetComponentsInChildren<Transform>())
            if (t.name == originName) return t;
        return caster.transform;
    }

    private static void Turn(Skill_Caster caster, Vector3 point, float speed)
    {
        Vector3 d = point - caster.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.25f) return;
        caster.transform.rotation = Quaternion.RotateTowards(caster.transform.rotation, Quaternion.LookRotation(d), speed * Time.deltaTime);
    }

    // Đường quét đi qua chỗ mục tiêu, chéo ra xa boss. side: +1 quét sang phải, -1 sang trái.
    private void SetPath(Skill_Plan plan, float side)
    {
        Skill_Caster caster = plan.Caster;
        Vector3 feet = Skill_Plan.Feet(caster), toTarget = caster.transform.forward * (reach * 0.6f);
        var ai = caster.GetComponent<Enemy_AI>();
        if (ai != null && ai.Target != null) toTarget = ai.Target.transform.position - feet;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        Vector3 forward = distance > 0.1f ? toTarget / distance : caster.transform.forward;
        float angle = Mathf.Lerp(90f, sweepAngle, Mathf.InverseLerp(3.5f, 7f, distance));
        Vector3 along = Quaternion.AngleAxis(angle * side, Vector3.up) * forward;
        Vector3 centre = feet + forward * Mathf.Clamp(distance, minRange, Mathf.Max(minRange, range));
        plan.SetPath(centre - along * (sweepLength * 0.5f), centre + along * (sweepLength * 0.5f));
    }

    private IEnumerator Aim(Skill_Plan plan)
    {
        Skill_Caster caster = plan.Caster;
        float side = Random.value < 0.5f ? -1f : 1f;
        float total = plan.Skill.timing.windupTime / (plan.Skill.timing.scaleWithActionSpeed ? caster.ActionSpeedMultiplier : 1f);
        SetPath(plan, side);
        Skill_Hint mark = theme != null ? theme.Show(hint, Telegraph_Shape.Lane, plan.PathStart, plan.PathEnd - plan.PathStart,
                                                     new Vector2(radius * 2f, sweepLength), 0f, total, duration / plan.Speed) : null;
        if (mark != null) plan.Add(mark);
        Beam_Visual charge = Beam_Visual.Charge(beamMaterial, leafMaterial, Eye(caster), glowColor, coreColor, total);

        while (!plan.IsCancelled && caster != null)
        {
            float t = Time.time - plan.StartTime;
            if (t >= total) break;
            if (t < total - lockTime)
            {
                SetPath(plan, side);
                if (mark != null) mark.Place(plan.PathStart, plan.PathEnd - plan.PathStart);
            }
            Turn(caster, plan.PathStart, turnSpeed);
            yield return null;
        }
        if (charge != null) charge.End();
    }

    public override void Execute(Skill_Context context)
    {
        if (damageSource == null)
        {
            Debug.LogWarning($"[{nameof(Eye_Beam_Effect)}] '{name}' chưa gán Damage Source.", this);
            return;
        }
        context.BeginChannel();
        context.Caster.StartCoroutine(Fire(context));
    }

    private IEnumerator Fire(Skill_Context context)
    {
        Skill_Caster caster = context.Caster;
        Transform eye = Eye(caster);
        Skill_Plan plan = Skill_Telegraph_Driver.PlanFor(context);
        if (!plan.HasPath) SetPath(plan, 1f);

        Vector3 start = plan.PathStart, path = plan.PathEnd - start, along = path.normalized;
        float elapsed = 0f, total = duration / plan.Speed, nextDust = 0f;
        Beam_Visual beam = Beam_Visual.Sweep(beamMaterial, leafMaterial, eye, glowColor, coreColor, beamWidth, impactSize, impactLight);
        Ground_Telegraph crack = Ground_Telegraph.Show(crackMaterial, Telegraph_Shape.Lane, start, path,
                                                       new Vector2(crackWidth, sweepLength), 0f, total, crackColor, crackHold, 0.9f);
        int walls = ~LayerMask.GetMask("Enemy", "Player", "Ignore Raycast", "Water");
        var struck = new HashSet<Character_Stats>();
        Vector3 last = Ground_Telegraph.OnGround(start);
        try
        {
            while (elapsed < total && context.IsAlive)
            {
                elapsed += Time.deltaTime;
                Vector3 contact = Ground_Telegraph.OnGround(start + path * Mathf.Clamp01(elapsed / total));
                Turn(caster, contact, turnSpeed);

                // Vật cản đứng giữa mắt và đất thì tia dừng ở đó, không trúng người phía sau.
                Vector3 from = eye.position, d = contact - from;
                bool blocked = Physics.Raycast(from, d.normalized, out RaycastHit hit, d.magnitude, walls, QueryTriggerInteraction.Ignore)
                               && hit.distance < d.magnitude - 0.8f;
                Vector3 end = blocked ? hit.point : contact;
                if (!blocked) Hit(context, last, contact, struck);
                last = contact;

                if (beam != null) beam.Set(from, end, along);
                if (Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.07f;
                    Impact_FX.Dust(dustMaterial, end, 0.35f, 1.5f, 0.9f, 3, dustColor);
                }
                yield return null;
            }
        }
        finally
        {
            if (beam != null) beam.End();
            if (crack != null && elapsed < total) crack.Fade();
            context.EndChannel();
        }
    }

    // Trúng khi điểm chạm đi qua người: khoảng cách từ mục tiêu tới đoạn vừa quét trong khung hình này.
    private void Hit(Skill_Context context, Vector3 from, Vector3 to, HashSet<Character_Stats> struck)
    {
        List<Character_Stats> found = Skill_Targeting.Rent();
        Skill_Targeting.FindInArc(to, Vector3.forward, radius + 2f, 360f, 0, context.Caster.TargetMask, context.Stats, found);
        foreach (Character_Stats target in found)
        {
            if (struck.Contains(target)) continue;
            Vector3 p = target.transform.position, a = from, b = to;
            if (Mathf.Abs(p.y - 1f - to.y) > 1.6f) continue;
            p.y = a.y = b.y = 0f;
            Vector3 ab = b - a;
            float k = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            if ((p - (a + ab * k)).magnitude > radius + TargetRadius * 0.7f) continue;

            struck.Add(target);
            Skill_Hit.Apply(context, target, damageSource, damageScale, null, 0f, 0f, 0f, this);
        }
        Skill_Targeting.Release(found);
    }
}
