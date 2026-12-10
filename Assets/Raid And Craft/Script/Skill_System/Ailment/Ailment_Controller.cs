using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Các Ailment đang có trên MỘT nhân vật (Player hoặc Enemy). Tự thêm ở lần đầu bị Ailment (GetOrAdd).
/// - Bleed/Burn: trừ máu mỗi Tick Interval. Poison: nổ khi hết thời gian. Hai loại này đi qua TakeDamage với
///   ignoreMitigation (đã trừ kháng lúc gây), cannotApplyAilments, isDamageOverTime: không bị né/đỡ, không kích on-hit, không gây Ailment.
/// - Chill/Shock/Arcane: modifier stat có thời hạn (bản mạnh nhất).
/// - Freeze: khoá Skill_Caster (đi/xoay/cast) + ngắt skill đang chạy (cả Channeling), dừng Animator; hết thì miễn nhiễm ngắn.
/// Chết / tắt object thì xoá hết. Không lưu save.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
public class Ailment_Controller : MonoBehaviour
{
    public sealed class Instance
    {
        public Ailment_Data Data;
        public Character_Stats Source;
        public float Duration;
        public float Remaining;
        /// <summary>DoT: sát thương/giây. Poison: sát thương khi nổ. StatDebuff: hiệu lực %.</summary>
        public float Magnitude;
        internal float TickTimer;
        internal float Pending; // DoT cộng dồn chờ trừ ở tick kế
        internal Player_Stat_Modifier[] Modifiers;
        internal Player_Stat_Type[] ModifierStats;

        public float Fraction => Duration > 0f ? Mathf.Clamp01(Remaining / Duration) : 0f;
    }

    /// <summary>Bắn khi một Ailment vừa được gây lên ai đó (cho chữ nổi / VFX).</summary>
    public static event Action<Character_Stats, Ailment_Data> OnAnyAilmentApplied;

    /// <summary>Bắn khi danh sách Ailment của nhân vật này đổi (thêm/bớt) - cho icon UI.</summary>
    public event Action OnAilmentsChanged;

    private readonly List<Instance> active = new List<Instance>();
    private Character_Stats stats;
    private Skill_Caster caster;
    private Animator animator;
    private bool isBoss;
    private float freezeImmuneUntil;
    private float savedAnimatorSpeed = 1f;
    private bool frozenApplied;

    public IReadOnlyList<Instance> Active => active;

    public static Ailment_Controller GetOrAdd(Character_Stats target)
    {
        var c = target.GetComponent<Ailment_Controller>();
        return c != null ? c : target.gameObject.AddComponent<Ailment_Controller>();
    }

    public bool Has(Ailment_Type type) => Count(type) > 0;

    public int Count(Ailment_Type type)
    {
        int n = 0;
        foreach (Instance i in active) if (i.Data.type == type) n++;
        return n;
    }

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
        caster = GetComponent<Skill_Caster>();
        animator = GetComponentInChildren<Animator>();
        isBoss = GetComponent<Boss_Signature>() != null;
        stats.OnDeath += ClearAll;
    }

    private void OnDestroy()
    {
        if (stats != null) stats.OnDeath -= ClearAll;
    }

    private void OnDisable() => ClearAll();

    // ------------------------------------------------------------------
    // GÂY AILMENT
    // ------------------------------------------------------------------

    /// <summary>Gây Ailment. hitDamage = sát thương (đã trừ kháng) của loại kích hoạt trong đòn gây ra nó.</summary>
    public void Apply(Ailment_Data data, Character_Stats source, float hitDamage)
    {
        if (data == null || stats == null || stats.IsDead || hitDamage <= 0f || !isActiveAndEnabled) return;

        float durationBonus = source != null ? source.GetValue(Ailment_Stats.Duration(data.type)) / 100f : 0f;
        float effectMult = 1f + (source != null ? source.GetValue(Ailment_Stats.Effect(data.type)) / 100f : 0f);
        float duration = data.baseDuration * Mathf.Max(0.1f, 1f + durationBonus) * (isBoss ? data.bossDurationMultiplier : 1f);
        if (duration <= 0f) return;

        float maxHealth = Mathf.Max(1f, stats.MaxHealth);
        float hitPercent = hitDamage / maxHealth * 100f;

        bool applied;
        switch (data.kind)
        {
            case Ailment_Kind.DamageOverTime:
                applied = AddInstance(data, source, duration, hitDamage * data.power / 100f * effectMult);
                break;

            case Ailment_Kind.DelayedBurst:
                applied = AddInstance(data, source, duration, hitDamage * data.power / 100f * effectMult);
                break;

            case Ailment_Kind.StatDebuff:
                float effect = Mathf.Clamp(hitPercent * data.power * effectMult, data.minEffect, data.maxEffect);
                applied = effect > 0f && AddInstance(data, source, duration, effect);
                break;

            case Ailment_Kind.Control:
                if (hitPercent < data.minHitPercent || Time.time < freezeImmuneUntil) return;
                applied = AddInstance(data, source, duration, 0f);
                break;

            default:
                return;
        }

        if (!applied) return;
        OnAnyAilmentApplied?.Invoke(stats, data);
        OnAilmentsChanged?.Invoke();
    }

    private bool AddInstance(Ailment_Data data, Character_Stats source, float duration, float magnitude)
    {
        if (data.stackMode == Ailment_Stack_Mode.Strongest || data.maxStacks <= 1)
        {
            Instance existing = Find(data.type);
            if (existing != null && data.kind == Ailment_Kind.Control)
            {
                // Đang đóng băng: chỉ kéo dài nếu lần mới dài hơn (không gỡ rồi áp lại).
                if (duration <= existing.Remaining) return false;
                existing.Duration = existing.Remaining = duration;
                existing.Source = source;
                return true;
            }
            if (existing != null)
            {
                // Chỉ giữ bản mạnh nhất. Control (độ mạnh 0): làm mới thời gian nếu dài hơn.
                if (magnitude < existing.Magnitude) return false;
                if (Mathf.Approximately(magnitude, existing.Magnitude) && duration <= existing.Remaining) return false;
                Remove(existing);
            }
        }
        else if (Count(data.type) >= data.maxStacks)
        {
            // Đầy stack: bỏ stack yếu nhất (bằng nhau thì bỏ cái sắp hết). Bản mới yếu hơn tất cả thì bỏ qua.
            Instance weakest = null;
            foreach (Instance i in active)
            {
                if (i.Data.type != data.type) continue;
                if (weakest == null || i.Magnitude < weakest.Magnitude ||
                    (Mathf.Approximately(i.Magnitude, weakest.Magnitude) && i.Remaining < weakest.Remaining)) weakest = i;
            }
            if (weakest == null || magnitude < weakest.Magnitude) return false;
            Remove(weakest);
        }

        var inst = new Instance
        {
            Data = data, Source = source, Duration = duration, Remaining = duration,
            Magnitude = magnitude, TickTimer = data.tickInterval,
        };
        active.Add(inst);
        OnAdded(inst);
        return true;
    }

    private void OnAdded(Instance inst)
    {
        switch (inst.Data.type)
        {
            case Ailment_Type.Chill:
                float keep = -inst.Magnitude / 100f;
                AddModifiers(inst,
                    (Player_Stat_Type.MovementSpeed, new Player_Stat_Modifier(keep, Player_Stat_Modifier_Type.PercentMult, this)),
                    (Player_Stat_Type.ActionSpeed, new Player_Stat_Modifier(keep, Player_Stat_Modifier_Type.PercentMult, this)));
                break;
            case Ailment_Type.Shock:
                AddModifiers(inst, (Player_Stat_Type.DamageTakenIncrease, new Player_Stat_Modifier(inst.Magnitude, Player_Stat_Modifier_Type.Flat, this)));
                break;
            case Ailment_Type.Arcane:
                AddModifiers(inst, (Player_Stat_Type.DamageDealtReduction, new Player_Stat_Modifier(inst.Magnitude, Player_Stat_Modifier_Type.Flat, this)));
                break;
            case Ailment_Type.Freeze:
                RefreshFreeze();
                break;
        }
    }

    private void AddModifiers(Instance inst, params (Player_Stat_Type stat, Player_Stat_Modifier mod)[] list)
    {
        inst.ModifierStats = new Player_Stat_Type[list.Length];
        inst.Modifiers = new Player_Stat_Modifier[list.Length];
        for (int i = 0; i < list.Length; i++)
        {
            inst.ModifierStats[i] = list[i].stat;
            inst.Modifiers[i] = list[i].mod;
            stats.AddModifier(list[i].stat, list[i].mod);
        }
    }

    // ------------------------------------------------------------------
    // CHẠY THEO THỜI GIAN
    // ------------------------------------------------------------------

    private void Update()
    {
        if (active.Count == 0) return;

        float dt = Time.deltaTime;
        bool changed = false;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (i >= active.Count) continue; // nhân vật chết giữa vòng lặp -> danh sách đã bị xoá
            Instance inst = active[i];
            float effective = Mathf.Min(dt, Mathf.Max(0f, inst.Remaining)); // phần thời gian còn hiệu lực trong frame
            inst.Remaining -= dt;

            if (inst.Data.kind == Ailment_Kind.DamageOverTime)
            {
                // Cộng dồn liên tục, trừ máu theo Tick Interval (và một lần cuối khi hết hạn).
                inst.Pending += inst.Magnitude * effective;
                inst.TickTimer -= dt;
                if (inst.TickTimer <= 0f || inst.Remaining <= 0f)
                {
                    inst.TickTimer = inst.Data.tickInterval;
                    float amount = inst.Pending;
                    inst.Pending = 0f;
                    DealDamage(inst, amount);
                    if (stats.IsDead || i >= active.Count) return;
                }
            }

            if (inst.Remaining > 0f) continue;

            if (inst.Data.kind == Ailment_Kind.DelayedBurst)
            {
                DealDamage(inst, inst.Magnitude);
                if (stats.IsDead || i >= active.Count) return;
            }

            Remove(inst);
            changed = true;
        }

        if (changed) OnAilmentsChanged?.Invoke();
    }

    private void DealDamage(Instance inst, float amount)
    {
        if (amount <= 0f || stats.IsDead) return;

        Character_Stats source = inst.Source != null ? inst.Source : null; // nguồn đã bị huỷ -> null
        var info = new Damage_Info
        {
            source = source,
            ignoreMitigation = true,
            cannotBeEvaded = true,
            cannotBeBlocked = true,
            cannotApplyAilments = true,
            isDamageOverTime = true,
        };
        info.Set(inst.Data.triggerDamage, amount);

        Damage_Result result = stats.TakeDamage(info);
        Combat_Events.Report(source, stats, result);
    }

    // ------------------------------------------------------------------
    // GỠ
    // ------------------------------------------------------------------

    public void ClearAll()
    {
        if (active.Count == 0) return;
        for (int i = active.Count - 1; i >= 0; i--) Remove(active[i]);
        OnAilmentsChanged?.Invoke();
    }

    private void Remove(Instance inst)
    {
        if (!active.Remove(inst)) return;

        if (inst.Modifiers != null && stats != null)
            for (int i = 0; i < inst.Modifiers.Length; i++) stats.RemoveModifier(inst.ModifierStats[i], inst.Modifiers[i]);

        if (inst.Data.type == Ailment_Type.Freeze)
        {
            if (!Has(Ailment_Type.Freeze)) freezeImmuneUntil = Time.time + inst.Data.immunityTime;
            RefreshFreeze();
        }
    }

    private Instance Find(Ailment_Type type)
    {
        foreach (Instance i in active) if (i.Data.type == type) return i;
        return null;
    }

    // Bật/tắt trạng thái đóng băng theo việc còn Freeze hay không.
    private void RefreshFreeze()
    {
        bool frozen = Has(Ailment_Type.Freeze) && stats != null && !stats.IsDead;
        if (frozen == frozenApplied) return;
        frozenApplied = frozen;

        if (caster != null)
            caster.SetExternalLock(frozen ? (Skill_Lock.Movement | Skill_Lock.Rotation | Skill_Lock.Casting) : Skill_Lock.None);

        if (animator != null)
        {
            if (frozen) { savedAnimatorSpeed = animator.speed; animator.speed = 0f; }
            else animator.speed = savedAnimatorSpeed;
        }
    }
}
