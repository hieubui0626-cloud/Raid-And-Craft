using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum Strike_Anchor
{
    /// <summary>Tính từ chỗ unit sẽ đứng sau khi lao tới.</summary>
    After_Lunge = 0,
    /// <summary>Tính từ chỗ unit đứng lúc bắt đầu gồng.</summary>
    Start_Point = 1,
    /// <summary>Đi theo thân unit trong lúc lao: chạm ai trúng người đó.</summary>
    Body = 2,
}

public enum Strike_Impact { None = 0, Dust = 1, Spikes = 2 }

/// <summary>
/// Đòn nhiều nhịp có dấu hiệu báo trước (boss). Mỗi Strike là một vùng gây sát thương ở một thời điểm của clip;
/// dấu hiệu trên đất vẽ đúng vùng đó. Cần Skill_Telegraph_Driver trên unit. Windup Time của skill = Time của nhịp đầu.
/// Sát thương tính từ Damage Source (Delivery của asset đó bị bỏ qua).
/// </summary>
[CreateAssetMenu(menuName = "RAC/Skill/Effect/Timed Strike", fileName = "Effect_Timed_Strike")]
public class Timed_Strike_Effect : Skill_Effect, ISkill_Telegraphed
{
    [Serializable]
    public class Strike
    {
        [Tooltip("Giây theo clip lúc đòn chạm.")]
        [Min(0f)] public float time = 0.5f;
        public Telegraph_Shape shape = Telegraph_Shape.Circle;
        public Strike_Anchor anchor = Strike_Anchor.After_Lunge;
        [Tooltip("Tâm lệch ra trước (m).")]
        public float forward = 1f;
        [Tooltip("Tròn / quạt: bán kính. Làn: bề rộng.")]
        [Min(0.1f)] public float size = 1.5f;
        [Tooltip("Làn: chiều dài.")]
        [Min(0f)] public float length = 6f;
        [Tooltip("Quạt: góc.")]
        [Range(10f, 360f)] public float angle = 110f;
        [Tooltip("Làn: giây (theo clip) để sóng chạy hết làn. Body: giây thân còn gây sát thương.")]
        [Min(0f)] public float travel;
        [Min(0f)] public float damageScale = 1f;
        [Tooltip("Vẽ dấu hiệu trên đất từ giây này của clip. Âm = không vẽ.")]
        public float telegraphFrom;
        [Tooltip("Kiểu dấu hiệu trên đất.")]
        public Telegraph_Hint hint = Telegraph_Hint.Swirl_In;
        public Strike_Impact impact = Strike_Impact.Dust;
    }

    [Header("Sát thương")]
    public Damage_Effect damageSource;
    public List<Strike> strikes = new List<Strike> { new Strike() };
    [Tooltip("Tầm (m) để AI bắt đầu đòn, chưa tính quãng lao. Cũng là khoảng cách dừng khi lao tới.")]
    [Min(0.1f)] public float reach = 2f;

    [Header("Thêm khi trúng")]
    [Tooltip("Ailment gắn thêm (Bleed...). Trống = không.")]
    public Ailment_Data ailment;
    [Range(0f, 100f)] public float ailmentChance = 100f;
    [Tooltip("Giảm tốc độ chạy (0.35 = chậm 35%). 0 = không.")]
    [Range(0f, 0.9f)] public float slow;
    [Min(0f)] public float slowDuration = 2.5f;

    [Header("Hình")]
    [Tooltip("Bộ hình báo đòn dùng chung (màu gió, viền, lá, nứt).")]
    public Telegraph_Theme theme;
    public Material dustMaterial;
    public Color dustColor = new Color(0.35f, 0.32f, 0.28f, 0.5f);
    public Material spikeMaterial;
    [Min(0.1f)] public float spikeHeight = 0.8f;

    private const float TargetRadius = 0.25f; // thân Player

    public override float GetReach(Skill_Caster caster, Skill_Data skill) => reach;

    // ------------------------------------------------------------------
    // Dấu hiệu
    // ------------------------------------------------------------------

    public void Prepare(Skill_Plan plan)
    {
        foreach (Strike s in strikes)
            if (s.telegraphFrom >= 0f) plan.Caster.StartCoroutine(Mark(plan, s));
    }

    private IEnumerator Mark(Skill_Plan plan, Strike s)
    {
        while (plan.ClipTime < s.telegraphFrom)
        {
            if (plan.IsCancelled) yield break;
            yield return null;
        }
        Area(plan, s, out Vector3 center, out Vector2 size);
        if (theme == null) yield break;
        float hold = s.shape == Telegraph_Shape.Lane && s.anchor != Strike_Anchor.Body ? s.travel / plan.Speed : 0f;
        plan.Add(theme.Show(s.hint, s.anchor == Strike_Anchor.Body ? Telegraph_Shape.Lane : s.shape,
                                       center, plan.Direction, size, s.angle, (s.time - plan.ClipTime) / plan.Speed, hold));
    }

    private static void Area(Skill_Plan plan, Strike s, out Vector3 center, out Vector2 size)
    {
        if (s.anchor == Strike_Anchor.Body)
        {
            // Cả đường lao: từ thân tới hết quãng lao + tầm với.
            center = plan.Origin;
            size = new Vector2(s.size * 2f, plan.Travel + s.forward + s.size);
            return;
        }
        center = plan.Origin + plan.Direction * (s.forward + (s.anchor == Strike_Anchor.After_Lunge ? plan.Travel : 0f));
        size = new Vector2(s.size, s.length);
    }

    // ------------------------------------------------------------------
    // Gây sát thương
    // ------------------------------------------------------------------

    public override void Execute(Skill_Context context)
    {
        if (damageSource == null)
        {
            Debug.LogWarning($"[{nameof(Timed_Strike_Effect)}] '{name}' chưa gán Damage Source.", this);
            return;
        }
        Skill_Plan plan = Skill_Telegraph_Driver.PlanFor(context);
        foreach (Strike s in strikes) context.Caster.StartCoroutine(Run(context, plan, s));
    }

    private IEnumerator Run(Skill_Context context, Skill_Plan plan, Strike s)
    {
        while (plan.ClipTime < s.time - 0.001f)
        {
            if (!context.IsAlive || plan.IsCancelled) yield break;
            yield return null;
        }

        Area(plan, s, out Vector3 center, out _);
        center = Ground_Telegraph.OnGround(center);
        var hit = new HashSet<Character_Stats>();

        if (s.anchor == Strike_Anchor.Body)
        {
            float nextDust = 0f;
            while (plan.ClipTime < s.time + s.travel)
            {
                if (!context.IsAlive || plan.IsCancelled) yield break;
                Vector3 body = Skill_Plan.Feet(context.Caster);
                Vector3 front = body + plan.Direction * s.forward;
                Hit(context, s, hit, front, p => Planar(p - front).magnitude <= s.size + TargetRadius);
                if (Time.time >= nextDust && s.impact != Strike_Impact.None)
                {
                    nextDust = Time.time + 0.05f;
                    Impact_FX.Dust(dustMaterial, Ground_Telegraph.OnGround(body), 0.6f, 1.2f, 1.1f, 4, dustColor);
                }
                yield return null;
            }
            yield break;
        }

        if (s.shape == Telegraph_Shape.Lane && s.travel > 0f)
        {
            float done = 0f, nextSpike = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, plan.Direction);
            while (done < s.length)
            {
                if (!context.IsAlive || plan.IsCancelled) yield break;
                float front = Mathf.Min(s.length, s.length * (plan.ClipTime - s.time) / s.travel);
                float from = done;
                Hit(context, s, hit, center + plan.Direction * front, p =>
                {
                    Vector3 d = Planar(p - center);
                    float along = Vector3.Dot(d, plan.Direction);
                    return along >= from - TargetRadius && along <= front + TargetRadius && Mathf.Abs(Vector3.Dot(d, right)) <= s.size * 0.5f + TargetRadius * 0.6f;
                });
                while (nextSpike <= front)
                {
                    Vector3 at = Ground_Telegraph.OnGround(center + plan.Direction * nextSpike + right * UnityEngine.Random.Range(-0.4f, 0.4f) * s.size);
                    Impact(context, s, at, plan.Direction, 0.35f);
                    nextSpike += 0.38f;
                }
                done = front;
                yield return null;
            }
            yield break;
        }

        Hit(context, s, hit, center, p =>
        {
            Vector3 d = Planar(p - center);
            if (d.magnitude > s.size + TargetRadius) return false;
            return s.shape != Telegraph_Shape.Sector || d.magnitude < 0.6f || Vector3.Angle(plan.Direction, d) <= s.angle * 0.5f + 6f;
        });
        if (s.impact == Strike_Impact.Spikes)
        {
            for (int ring = 1; ring <= 3; ring++)
            {
                float r = s.size * ring / 3.2f;
                int count = 5 + ring * 3;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + UnityEngine.Random.value * 0.7f) * Mathf.PI * 2f / count;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Impact_FX.Spike(context.Caster, spikeMaterial, Ground_Telegraph.OnGround(center + d * r), d, spikeHeight * (1.15f - 0.2f * ring));
                }
            }
        }
        if (s.impact != Strike_Impact.None) Impact_FX.Dust(dustMaterial, center, s.size * 0.6f, 2.5f + s.size, 1f + s.size * 0.35f, 14 + (int)(s.size * 5f), dustColor);
    }

    private void Impact(Skill_Context context, Strike s, Vector3 at, Vector3 lean, float radius)
    {
        if (s.impact == Strike_Impact.Spikes)
        {
            Impact_FX.Spike(context.Caster, spikeMaterial, at, lean, spikeHeight);
            Impact_FX.Spike(context.Caster, spikeMaterial, at + UnityEngine.Random.insideUnitSphere * 0.3f, lean, spikeHeight * 0.6f);
        }
        if (s.impact != Strike_Impact.None) Impact_FX.Dust(dustMaterial, at, radius, 1.4f, 0.9f, 3, dustColor);
    }

    private static Vector3 Planar(Vector3 v) { v.y = 0f; return v; }

    private void Hit(Skill_Context context, Strike s, HashSet<Character_Stats> already, Vector3 around, Func<Vector3, bool> inside)
    {
        List<Character_Stats> found = Skill_Targeting.Rent();
        Skill_Targeting.FindInArc(around + Vector3.up, Vector3.forward, Mathf.Max(s.size, 1f) + 2f, 360f, 0, context.Caster.TargetMask, context.Stats, found);
        foreach (Character_Stats target in found)
        {
            if (already.Contains(target) || !inside(target.transform.position)) continue;
            already.Add(target);
            Skill_Hit.Apply(context, target, damageSource, s.damageScale, ailment, ailmentChance, slow, slowDuration, this);
        }
        Skill_Targeting.Release(found);
    }
}

/// <summary>Một lần trúng đòn: sát thương + báo Combat_Events + ailment + làm chậm.</summary>
public static class Skill_Hit
{
    public static bool Apply(Skill_Context context, Character_Stats target, Damage_Effect source, float scale,
                             Ailment_Data ailment, float ailmentChance, float slow, float slowDuration, object slowSource)
    {
        Damage_Info info = source.BuildSpellDamage(context);
        if (!Mathf.Approximately(scale, 1f)) info = info.Scaled(scale);
        Damage_Result result = target.TakeDamage(info);
        Combat_Events.Report(context.Stats, target, result);
        if (!result.WasSuccessfulHit) return false;

        context.AddHit(target);
        if (target.IsDead) return true;
        if (ailment != null && UnityEngine.Random.value * 100f < ailmentChance)
            Ailment_Controller.GetOrAdd(target).Apply(ailment, context.Stats, result.damageDealt);
        if (slow > 0f && slowDuration > 0f)
            Status_Effect_Controller.GetOrAdd(target).Apply(slowSource, Player_Stat_Type.MovementSpeed,
                new Player_Stat_Modifier(-slow, Player_Stat_Modifier_Type.PercentMult, slowSource), slowDuration, Status_Stack_Mode.Refresh);
        return true;
    }
}
