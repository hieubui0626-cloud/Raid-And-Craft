using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gây sát thương: quạt cận chiến hoặc đạn. Có thể lấy cách đánh/loại sát thương từ vũ khí đang cầm.
/// Mục tiêu trúng đòn tức thì được ghi vào context.HitTargets để hiệu ứng sau dùng lại.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Skill/Effect/Damage", fileName = "Effect_Damage")]
public class Damage_Effect : Skill_Effect
{
    [Header("Sát thương")]
    [Tooltip("Hệ số riêng của skill, nhân thêm sau scaling profile.")]
    [Min(0f)] public float damageMultiplier = 1f;
    public Damage_Type[] damageTypes = { Damage_Type.Physic };

    [Header("Damage Scaling")]
    [Tooltip("Bật để lấy multiplier từ Damage_Balance_Config. Weapon Attack tự bật và tự chọn profile theo vũ khí.")]
    public bool useBalanceProfile;

    [SerializeField]
    private Damage_Scaling_Profile_Type scalingProfile =
        Damage_Scaling_Profile_Type.PureMagicSpell;

    [Tooltip("Dùng chung một asset cho nhiều skill để cân bằng toàn cục. Để trống sẽ dùng baseline mặc định trong code.")]
    [SerializeField] private Damage_Balance_Config balanceConfig;

    [Header("Cách ra đòn")]
    [Tooltip(
        "Bật: lấy delivery và profile Physical/Magic từ vũ khí đang cầm. " +
        "Attack Mode Alternate giữ fallback tương thích với hành vi cũ."
    )]
    public bool useWeaponAttack;

    public Skill_Delivery delivery = new Skill_Delivery();

    [Tooltip("Tầm đạn dùng cho AI/tooltip (≈ tốc độ × thời gian sống của đạn). Chỉ dùng khi delivery là Projectile.")]
    [Min(0f)] public float projectileReach = 10f;

    public override void Execute(Skill_Context context)
    {
        if (!UsesWeapon(context.Skill))
        {
            ExecuteDamageEvent(
                context,
                delivery,
                BuildIndependent(context.Stats, context.Skill, Combat_Formulas.Damage_Roll.Random)
            );
            return;
        }

        var sources = new List<Skill_Attack_Source>();

        Skill_Attack_Source_Resolver.Resolve(
            context.Caster.WeaponSource,
            context.Skill.attackMode,
            sources
        );

        if (sources.Count == 0)
        {
            // Tay không: giữ hành vi cũ của Alternate.
            if (context.Skill.attackMode == Skill_Attack_Mode.Alternate)
            {
                ExecuteDamageEvent(
                    context,
                    delivery,
                    BuildUnarmed(context.Stats, context.Skill, Combat_Formulas.Damage_Roll.Random)
                );
            }

            return;
        }

        for (int i = 0; i < sources.Count; i++)
        {
            Skill_Attack_Source source = sources[i];

            Damage_Info info = BuildWeaponDamageInfo(
                context.Stats,
                context.Skill,
                source.Attack,
                GetFlatDamageScale(
                    context.Skill.flatDamageDistribution,
                    source.Slot,
                    sources.Count
                ),
                Combat_Formulas.Damage_Roll.Random
            );

            ExecuteDamageEvent(
                context,
                source.Attack.Delivery,
                info
            );
        }
    }

    /// <summary>
    /// Dựng MỘT Damage_Info (chưa có hình dạng ra đòn) cho effect khác tự quyết định trúng ai (Arc Lightning Chain...).
    /// Luôn tính như skill không dùng vũ khí: Skill Damage Configuration nếu Skill_Data bật, không thì Damage Multiplier +
    /// Damage Types / Balance Profile của asset này. Phần 'Cách ra đòn' (Delivery) bị bỏ qua.
    /// </summary>
    public Damage_Info BuildSpellDamage(
        Skill_Context context,
        Combat_Formulas.Damage_Roll roll = Combat_Formulas.Damage_Roll.Random)
    {
        Damage_Info info = BuildIndependent(context.Stats, context.Skill, roll);
        if (context.IsTriggered) info.isTriggered = true;
        return info;
    }

    /// <summary>Như BuildSpellDamage nhưng cho tooltip (không cần context).</summary>
    public Damage_Info BuildSpellDamage(
        Character_Stats stats,
        Skill_Data skill,
        Combat_Formulas.Damage_Roll roll)
    {
        return BuildIndependent(stats, skill, roll);
    }

    // ------------------------------------------------------------------
    // DỰNG ĐÒN: dùng chung cho combat và tooltip
    // ------------------------------------------------------------------

    private bool UsesWeapon(Skill_Data skill)
    {
        return useWeaponAttack &&
               skill.attackMode != Skill_Attack_Mode.WeaponIndependent;
    }

    private Damage_Info BuildIndependent(
        Character_Stats stats,
        Skill_Data skill,
        Combat_Formulas.Damage_Roll roll)
    {
        if (skill.useSkillDamageConfiguration)
        {
            return Combat_Formulas.BuildSkillAttack(
                stats,
                damageMultiplier,
                skill.damageEntries,
                roll: roll
            );
        }

        return Combat_Formulas.BuildAttack(
            stats,
            damageMultiplier,
            useBalanceProfile
                ? GetProfile(scalingProfile)
                : ToProfile(damageTypes),
            null,
            roll
        );
    }

    private Damage_Info BuildUnarmed(
        Character_Stats stats,
        Skill_Data skill,
        Combat_Formulas.Damage_Roll roll)
    {
        if (skill.useSkillDamageConfiguration)
        {
            return Combat_Formulas.BuildSkillAttack(
                stats,
                damageMultiplier,
                skill.damageEntries,
                DefaultPhysicalAttackSources,
                roll: roll
            );
        }

        return Combat_Formulas.BuildAttack(
            stats,
            damageMultiplier,
            GetProfile(Damage_Scaling_Profile_Type.PhysicalWeapon),
            null,
            roll
        );
    }

    private Damage_Info BuildWeaponDamageInfo(
        Character_Stats stats,
        Skill_Data skill,
        Skill_Weapon_Attack attack,
        float flatDamageScale,
        Combat_Formulas.Damage_Roll roll)
    {
        float multiplier =
            damageMultiplier *
            attack.DamageMultiplier;

        if (skill.useSkillDamageConfiguration)
        {
            // Vũ khí để trống Attack Sources -> suy ra theo Archetype.
            Damage_Type[] attackSources =
                attack.AttackSources != null && attack.AttackSources.Length > 0
                    ? attack.AttackSources
                    : GetLegacyAttackSources(attack.Archetype);

            return Combat_Formulas.BuildSkillAttack(
                stats,
                multiplier,
                skill.damageEntries,
                attackSources,
                attack.ExcludedStatSource,
                flatDamageScale,
                roll
            );
        }

        Damage_Scaling_Profile_Type profileType =
            attack.Archetype == Weapon_Attack_Archetype.Magic ? Damage_Scaling_Profile_Type.MagicWeapon
            : attack.Archetype == Weapon_Attack_Archetype.Hybrid ? Damage_Scaling_Profile_Type.HybridWeapon
            : Damage_Scaling_Profile_Type.PhysicalWeapon;

        return Combat_Formulas.BuildAttack(
            stats,
            multiplier,
            GetProfile(profileType),
            attack.ExcludedStatSource,
            roll
        );
    }

    // Danh sách loại sát thương -> profile hệ số 1. Trống = mọi loại.
    private static Damage_Scaling_Profile ToProfile(Damage_Type[] types)
    {
        float Has(Damage_Type type) =>
            types == null || types.Length == 0 || Array.IndexOf(types, type) >= 0 ? 1f : 0f;

        return new Damage_Scaling_Profile(
            Has(Damage_Type.Physic),
            Has(Damage_Type.Magic),
            Has(Damage_Type.Fire),
            Has(Damage_Type.Cold),
            Has(Damage_Type.Lightning),
            Has(Damage_Type.Chaos)
        );
    }

    private static float GetFlatDamageScale(
        Skill_Flat_Damage_Distribution distribution,
        Skill_Weapon_Source_Slot slot,
        int eventCount)
    {
        switch (distribution)
        {
            case Skill_Flat_Damage_Distribution.Split:
                return eventCount > 0
                    ? 1f / eventCount
                    : 0f;

            case Skill_Flat_Damage_Distribution.MainHandOnly:
                return slot == Skill_Weapon_Source_Slot.MainHand
                    ? 1f
                    : 0f;

            case Skill_Flat_Damage_Distribution.OffHandOnly:
                return slot == Skill_Weapon_Source_Slot.OffHand
                    ? 1f
                    : 0f;

            case Skill_Flat_Damage_Distribution.Each:
            default:
                return 1f;
        }
    }

    private static void ExecuteDamageEvent(
        Skill_Context context,
        Skill_Delivery damageDelivery,
        Damage_Info info)
    {
        // Cast do Influ kích hoạt: đánh dấu để đòn này không kích hoạt Influ lần nữa.
        if (context.IsTriggered) info.isTriggered = true;

        switch (damageDelivery.type)
        {
            case Skill_Delivery_Type.Melee_Arc:
                PerformMeleeArc(
                    context,
                    damageDelivery,
                    info
                );
                break;

            case Skill_Delivery_Type.Projectile:
                FireProjectile(
                    context,
                    damageDelivery,
                    info
                );
                break;
        }
    }

    public override float GetReach(Skill_Caster caster, Skill_Data skill)
    {
        Skill_Delivery d = delivery;

        if (useWeaponAttack &&
            caster.WeaponSource != null &&
            caster.WeaponSource.TryGetWeaponAttack(out Skill_Weapon_Attack weapon))
        {
            d = weapon.Delivery;
        }

        return d.type == Skill_Delivery_Type.Melee_Arc
            ? d.range
            : projectileReach * 0.9f;
    }

    // Một đòn xem trước: khoảng damage sau Convert/Extra, chưa chí mạng.
    private struct Preview_Hit
    {
        public string suffix;
        public Damage_Info min;
        public Damage_Info max;
        public Skill_Delivery delivery;
        public object excludedSource; // vũ khí tay kia (dual wield)
    }

    public override void Describe(
        Skill_Caster caster,
        Skill_Data skill,
        Skill_Preview preview)
    {
        Character_Stats stats = caster.Stats;
        if (stats == null)
            return;

        List<Preview_Hit> hits = BuildPreviewHits(caster, skill);
        if (hits.Count == 0)
        {
            preview.Add("Damage", "0 (no usable weapon)");
            return;
        }

        float averageSum = 0f;

        foreach (Preview_Hit hit in hits)
        {
            float min = hit.min.TotalRaw;
            float max = hit.max.TotalRaw;
            float crit = Combat_Formulas.CritMultiplier(
                stats.GetValueExcludingSource(Player_Stat_Type.CriticalDamage, hit.excludedSource));
            averageSum += (min + max) * 0.5f;

            if (max <= 0f)
            {
                preview.Add("Damage" + hit.suffix, "0 (damage stat is 0)");
                continue;
            }

            preview.Add("Damage" + hit.suffix, FormatRange(min, max) + FormatByType(hit.min, hit.max));
            preview.Add("Critical" + hit.suffix, FormatRange(min * crit, max * crit));
        }

        // Alternate đánh luân phiên: DPS lấy trung bình hai tay; các chế độ khác cộng mọi đòn.
        float perUse = skill.attackMode == Skill_Attack_Mode.Alternate
            ? averageSum / hits.Count
            : averageSum;

        if (perUse > 0f && preview.Cooldown > 0f)
        {
            preview.Add("DPS", $"{perUse / preview.Cooldown:0.##}");
        }

        Skill_Delivery d = hits[0].delivery;
        preview.Add(
            "Delivery",
            d.type == Skill_Delivery_Type.Melee_Arc
                ? $"Melee {d.range:0.#}m / {d.arcAngle:0}°"
                : "Projectile"
        );
    }

    // Không gọi Skill_Attack_Source_Resolver cho Alternate vì nó đổi lượt tay đánh.
    private List<Preview_Hit> BuildPreviewHits(Skill_Caster caster, Skill_Data skill)
    {
        var hits = new List<Preview_Hit>();
        Character_Stats stats = caster.Stats;

        if (!UsesWeapon(skill))
        {
            hits.Add(new Preview_Hit
            {
                suffix = "",
                min = BuildIndependent(stats, skill, Combat_Formulas.Damage_Roll.Min),
                max = BuildIndependent(stats, skill, Combat_Formulas.Damage_Roll.Max),
                delivery = delivery
            });
            return hits;
        }

        var weapons = new List<Skill_Weapon_Attack>();
        ISkill_Weapon_Source source = caster.WeaponSource;

        if (source != null)
        {
            if (skill.attackMode != Skill_Attack_Mode.OffHand &&
                source.TryGetWeaponAttack(Skill_Weapon_Source_Slot.MainHand, out Skill_Weapon_Attack main))
                weapons.Add(main);

            if (skill.attackMode != Skill_Attack_Mode.MainHand &&
                source.TryGetWeaponAttack(Skill_Weapon_Source_Slot.OffHand, out Skill_Weapon_Attack off))
                weapons.Add(off);
        }

        foreach (Skill_Weapon_Attack weapon in weapons)
        {
            // Alternate: mỗi lần chỉ có một đòn nên flat không bị chia.
            int eventCount = skill.attackMode == Skill_Attack_Mode.Alternate ? 1 : weapons.Count;
            float flatScale = GetFlatDamageScale(skill.flatDamageDistribution, weapon.SourceSlot, eventCount);

            hits.Add(new Preview_Hit
            {
                suffix = weapons.Count < 2
                    ? ""
                    : weapon.SourceSlot == Skill_Weapon_Source_Slot.MainHand ? " (Main)" : " (Off)",
                min = BuildWeaponDamageInfo(stats, skill, weapon, flatScale, Combat_Formulas.Damage_Roll.Min),
                max = BuildWeaponDamageInfo(stats, skill, weapon, flatScale, Combat_Formulas.Damage_Roll.Max),
                delivery = weapon.Delivery,
                excludedSource = weapon.ExcludedStatSource
            });
        }

        if (hits.Count == 0 && skill.attackMode == Skill_Attack_Mode.Alternate)
        {
            hits.Add(new Preview_Hit
            {
                suffix = "",
                min = BuildUnarmed(stats, skill, Combat_Formulas.Damage_Roll.Min),
                max = BuildUnarmed(stats, skill, Combat_Formulas.Damage_Roll.Max),
                delivery = delivery
            });
        }

        return hits;
    }

    private static string FormatRange(float min, float max)
    {
        return Mathf.Approximately(min, max)
            ? $"{max:0.##}"
            : $"{min:0.##}-{max:0.##}";
    }

    // Mỗi loại damage một dòng, tô màu theo nguyên tố.
    private static string FormatByType(Damage_Info min, Damage_Info max)
    {
        var text = new System.Text.StringBuilder();

        foreach (Damage_Type type in Damage_Info.AllTypes)
        {
            if (max.Get(type) <= 0f)
                continue;

            text.Append("\n  <color=").Append(TypeColor(type)).Append('>')
                .Append(FormatRange(min.Get(type), max.Get(type)))
                .Append(' ').Append(type == Damage_Type.Physic ? "Physical" : type.ToString())
                .Append("</color>");
        }

        return text.ToString();
    }

    private static string TypeColor(Damage_Type type)
    {
        switch (type)
        {
            case Damage_Type.Magic: return "#B48CFF";
            case Damage_Type.Fire: return "#FF7A45";
            case Damage_Type.Cold: return "#7FD4FF";
            case Damage_Type.Lightning: return "#FFE95C";
            case Damage_Type.Chaos: return "#D45CC8";
            default: return "#E0E0E0";
        }
    }

    private Damage_Scaling_Profile GetProfile(
        Damage_Scaling_Profile_Type type)
    {
        return balanceConfig != null
            ? balanceConfig.GetProfile(type)
            : Damage_Balance_Config.GetBuiltInProfile(type);
    }

    private static readonly Damage_Type[] DefaultPhysicalAttackSources =
    {
        Damage_Type.Physic,
        Damage_Type.Fire,
        Damage_Type.Cold,
        Damage_Type.Lightning,
        Damage_Type.Chaos
    };

    private static readonly Damage_Type[] DefaultMagicAttackSources =
    {
        Damage_Type.Magic,
        Damage_Type.Fire,
        Damage_Type.Cold,
        Damage_Type.Lightning,
        Damage_Type.Chaos
    };

    private static readonly Damage_Type[] DefaultHybridAttackSources =
    {
        Damage_Type.Physic,
        Damage_Type.Magic,
        Damage_Type.Fire,
        Damage_Type.Cold,
        Damage_Type.Lightning,
        Damage_Type.Chaos
    };

    private static Damage_Type[] GetLegacyAttackSources(
        Weapon_Attack_Archetype archetype)
    {
        if (archetype == Weapon_Attack_Archetype.Magic) return DefaultMagicAttackSources;
        if (archetype == Weapon_Attack_Archetype.Hybrid) return DefaultHybridAttackSources;
        return DefaultPhysicalAttackSources;
    }

    private static void PerformMeleeArc(
        Skill_Context context,
        Skill_Delivery d,
        Damage_Info info)
    {
        Skill_Caster caster = context.Caster;
        List<Character_Stats> found = Skill_Targeting.Rent();

        Skill_Targeting.FindInArc(
            caster.transform.position,
            context.Direction,
            d.range,
            d.arcAngle,
            d.maxTargets,
            caster.TargetMask,
            context.Stats,
            found
        );

        Melee_Sweep_Path path = Melee_Sweep_Path.Resolve(context, d);
        if ((path.duration > 0f || path.delay > 0f) && found.Count > 0)
        {
            StartSweep(context, d, path, info, found);
            Skill_Targeting.Release(found);
            return;
        }

        for (int i = 0; i < found.Count; i++)
        {
            Character_Stats target = found[i];
            Damage_Result result = target.TakeDamage(info);

            Combat_Events.Report(
                context.Stats,
                target,
                result
            );

            if (result.WasSuccessfulHit)
                context.AddHit(target);
        }

        Skill_Targeting.Release(found);
    }

    // ------------------------------------------------------------------
    // Arc Sweep: mục tiêu chọn NGAY lúc ra đòn (như cũ), sát thương tới lần lượt khi cạnh quét đi qua.
    // HitTargets được ghi ngay để hiệu ứng sau trong cùng skill (Stat_Modifier...) vẫn thấy mục tiêu.
    // ------------------------------------------------------------------

    private struct Sweep_Hit
    {
        public Character_Stats target;
        public float at; // 0..1 tiến độ quét
    }

    private static void StartSweep(Skill_Context context, Skill_Delivery d, Melee_Sweep_Path path, Damage_Info info, List<Character_Stats> found)
    {
        Skill_Caster caster = context.Caster;
        Vector3 origin = caster.transform.position;
        Vector3 forward = context.Direction;
        float halfArc = Mathf.Min(d.arcAngle, 360f) * 0.5f;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float range = Mathf.Max(0.01f, d.range);

        var hits = new List<Sweep_Hit>(found.Count);
        foreach (Character_Stats target in found)
        {
            Vector3 to = target.transform.position - origin;
            to.y = 0f;

            float at;
            if (path.useLine)
            {
                // Toạ độ cục bộ: X trái/phải, Y gần/xa, chia tầm đánh.
                var local = new Vector2(Vector3.Dot(to, right) / range, Vector3.Dot(to, forward) / range);
                at = path.LineProgress(local);
            }
            else if (path.order == Melee_Sweep_Order.Near_To_Far)
            {
                at = Mathf.Clamp01(to.magnitude / Mathf.Max(0.01f, d.range));
            }
            else
            {
                // SignedAngle > 0 = bên phải (nhìn từ trên xuống).
                float angle = to.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(forward, to, Vector3.up) : 0f;
                at = Mathf.Clamp01((angle + halfArc) / Mathf.Max(1f, halfArc * 2f));
                if (path.order == Melee_Sweep_Order.Right_To_Left) at = 1f - at;
            }

            hits.Add(new Sweep_Hit { target = target, at = at });
            context.AddHit(target);
        }
        hits.Sort((a, b) => a.at.CompareTo(b.at));

        float speed = caster.ActionSpeedMultiplier;
        float duration = path.duration / Mathf.Max(0.01f, speed);
        float delay = Melee_Sweep_Path.RemainingDelay(context, path.delay);
        caster.StartCoroutine(SweepRoutine(context, info, hits, delay, duration));
    }

    private static System.Collections.IEnumerator SweepRoutine(
        Skill_Context context, Damage_Info info, List<Sweep_Hit> hits, float delay, float duration)
    {
        Animator animator = context.Caster.GetComponentInChildren<Animator>();

        // Chờ tới đoạn vung tay của clip (theo tốc độ Animator như phần quét).
        float waited = 0f;
        while (waited < delay)
        {
            if (!context.IsAlive) yield break;
            yield return null;
            waited += Time.deltaTime * (animator != null ? animator.speed : 1f);
        }

        // Không có thời gian quét: mọi mục tiêu trúng cùng lúc ngay sau phần chờ.
        float progress = duration > 0f ? 0f : 1f;
        int next = 0;

        while (next < hits.Count)
        {
            // Đòn bị ngắt / bên đánh chết: phần quét còn lại huỷ.
            if (!context.IsAlive) yield break;

            while (next < hits.Count && hits[next].at <= progress)
            {
                Character_Stats target = hits[next].target;
                next++;
                if (target == null || target.IsDead) continue;

                Damage_Result result = target.TakeDamage(info);
                Combat_Events.Report(context.Stats, target, result);
            }

            if (next >= hits.Count) yield break;

            yield return null;
            // Theo tốc độ Animator: hit-stop làm chậm Animator thì lưỡi quét cũng chậm theo.
            float animSpeed = animator != null ? animator.speed : 1f;
            progress += Time.deltaTime * animSpeed / Mathf.Max(0.0001f, duration);
        }
    }

    private static void FireProjectile(
        Skill_Context context,
        Skill_Delivery d,
        Damage_Info info)
    {
        // Đạn rời tay đúng lúc clip đẩy tay ra (Sweep Delay của dòng Action), không bay ra trước động tác.
        float delay = Melee_Sweep_Path.RemainingDelay(context, Melee_Sweep_Path.ActionDelay(context));
        if (delay > 0f)
        {
            context.Caster.StartCoroutine(FireProjectileAfter(context, d, info, delay));
            return;
        }

        SpawnProjectile(context, d, info);
    }

    private static System.Collections.IEnumerator FireProjectileAfter(
        Skill_Context context, Skill_Delivery d, Damage_Info info, float delay)
    {
        Animator animator = context.Caster.GetComponentInChildren<Animator>();
        float waited = 0f;
        while (waited < delay)
        {
            // Đòn bị ngắt / bên đánh chết trước khi buông tay: không bắn.
            if (!context.IsAlive) yield break;
            yield return null;
            waited += Time.deltaTime * (animator != null ? animator.speed : 1f);
        }

        if (!context.IsAlive) yield break;
        SpawnProjectile(context, d, info);
    }

    private static void SpawnProjectile(
        Skill_Context context,
        Skill_Delivery d,
        Damage_Info info)
    {
        Skill_Caster caster = context.Caster;

        Vector3 spawnPosition = GetProjectileOrigin(context, d, out Vector3 direction);

        Quaternion rotation = Quaternion.LookRotation(
            direction
        );

        Skill_Projectile projectile = d.projectilePrefab != null
            ? UnityEngine.Object.Instantiate(
                d.projectilePrefab,
                spawnPosition,
                rotation
            )
            : Skill_Projectile.Create_Default(
                spawnPosition,
                rotation
            );

        projectile.Launch(
            context.Stats,
            info,
            direction,
            d,
            caster.TargetMask,
            caster.ObstacleMask
        );
    }

    // Đạn ngắm ít nhất xa chừng này (m): con trỏ ở sát người thì đường đạn không bị bẻ xéo.
    private const float MinConvergeDistance = 1.5f;
    private const float OriginProbeRadius = 0.2f;

    /// <summary>
    /// Chỗ đạn xuất phát và hướng bay (ngang). Vũ khí có điểm bắn riêng (IProjectile_Origin) thì đạn ra từ tay / đầu nòng
    /// và chụm về điểm nhắm, nên lệch sang bên vài chục cm vẫn trúng chỗ con trỏ. Không có thì như cũ: Muzzle Offset, bay thẳng.
    /// </summary>
    private static Vector3 GetProjectileOrigin(Skill_Context context, Skill_Delivery d, out Vector3 direction)
    {
        Skill_Caster caster = context.Caster;
        direction = context.Direction;

        IProjectile_Origin source = context.IsTriggered ? null : caster.GetComponentInChildren<IProjectile_Origin>();
        if (source == null || !source.TryGetProjectileOrigin(d, out Vector3 origin))
            return caster.transform.TransformPoint(caster.MuzzleOffset);

        // Đứng sát quái hoặc tường, tay / nòng súng có thể đã xuyên qua: lùi đạn về phía người để vẫn chạm.
        Vector3 body = caster.transform.position;
        body.y = origin.y;
        Vector3 reach = origin - body;
        float distance = reach.magnitude;
        int mask = caster.TargetMask | caster.ObstacleMask;
        if (Physics.CheckSphere(body, OriginProbeRadius, mask, QueryTriggerInteraction.Ignore))
            origin = body;
        else if (distance > 0.01f && Physics.SphereCast(body, OriginProbeRadius, reach / distance, out RaycastHit hit,
                     distance, mask, QueryTriggerInteraction.Ignore))
            origin = body + reach / distance * hit.distance;

        Vector3 aim = context.AimPoint - body;
        aim.y = 0f;
        Vector3 converge = body + context.Direction * Mathf.Max(MinConvergeDistance, Vector3.Dot(aim, context.Direction));
        Vector3 toAim = converge - origin;
        toAim.y = 0f;
        if (toAim.sqrMagnitude > 0.01f) direction = toAim.normalized;
        return origin;
    }
}