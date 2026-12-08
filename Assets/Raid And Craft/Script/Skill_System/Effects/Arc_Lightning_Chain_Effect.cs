using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arc Lightning Chain: skill KÉNH (channeling). Trong lúc giữ phím, mỗi nhịp (Tick Interval) bắn một tia sét vào kẻ địch gần
/// nhất phía trước người cast, rồi nảy (chain) sang kẻ địch gần nhất tiếp theo.
///
///   Số lần nảy = Base Chain Count + chỉ số ChainProjectile của người cast (nếu bật Use Chain Stat).
///   Tổng số mục tiêu mỗi nhịp = 1 (mục tiêu đầu) + số lần nảy.
///
/// Sát thương mỗi nhịp lấy từ asset Damage_Effect gán ở 'Damage Source' (Damage Multiplier, Damage Types / Skill Damage
/// Configuration của Skill_Data); phần Delivery của asset đó bị bỏ qua. Mỗi lần nảy nhân thêm Chain Damage Falloff.
///
/// Theo mẫu effect KÉO DÀI như Blade_Storm_Effect: BeginChannel() lúc bắt đầu, EndChannel() trong finally, dừng khi
/// context.IsAlive = false. Muốn vừa đi vừa kênh: bật Skill_Data > Timing > Allow Movement.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Skill Effects/Arc Lightning Chain", fileName = "Effect_Arc_Lightning_Chain")]
public class Arc_Lightning_Chain_Effect : Skill_Effect
{
    [Header("Sát thương mỗi nhịp")]
    [Tooltip("Asset Damage_Effect dùng để TÍNH sát thương mỗi nhịp (chỉ lấy multiplier/loại damage, bỏ qua Delivery). " +
             "Nên đặt Damage Types = Lightning.")]
    public Damage_Effect damageSource;

    [Tooltip("Giây giữa hai nhịp gây sát thương. 1 = sát thương mỗi giây.")]
    [Min(0.05f)] public float tickInterval = 1f;

    [Header("Kênh (Channeling)")]
    [Tooltip("Bật: Player thả phím thì dừng kênh. Enemy (không có Player_Combat) luôn kênh đủ Max Duration.")]
    public bool stopOnRelease = true;

    [Tooltip("Giây ân hạn sau khi thả phím trước khi dừng (tránh ngắt vì trễ 1-2 frame).")]
    [Min(0f)] public float releaseGrace = 0.15f;

    [Tooltip("Thời gian kênh tối đa (giây). Nên < 60 (Skill_Caster tự gỡ khoá sau 60s).")]
    [Min(0.1f)] public float maxDuration = 10f;

    [Tooltip("Mana tiêu mỗi giây khi kênh (trừ theo từng nhịp). Hết mana thì dừng. 0 = chỉ tốn Mana Cost lúc bấm.")]
    [Min(0f)] public float manaPerSecond = 5f;

    [Header("Mục tiêu đầu")]
    [Tooltip("Tầm tìm mục tiêu đầu tiên tính từ người cast.")]
    [Min(0.1f)] public float range = 8f;

    [Tooltip("Góc quạt phía trước người cast để tìm mục tiêu đầu (360 = mọi hướng).")]
    [Range(1f, 360f)] public float searchAngle = 90f;

    [Header("Chain")]
    [Tooltip("Số lần nảy mặc định của skill (chưa tính chỉ số). 0 = chỉ đánh mục tiêu đầu.")]
    [Min(0)] public int baseChainCount = 2;

    [Tooltip("Bật: cộng thêm chỉ số ChainProjectile (Misc) của người cast vào số lần nảy.")]
    public bool useChainStat = true;

    [Tooltip("Tầm nảy từ mục tiêu này sang mục tiêu kế tiếp.")]
    [Min(0.1f)] public float chainRange = 5f;

    [Tooltip("Hệ số sát thương mỗi lần nảy (1 = không giảm; 0.8 = mỗi lần nảy còn 80% so với lần trước).")]
    [Range(0f, 2f)] public float chainDamageFalloff = 1f;

    [Header("Hiển thị (tuỳ chọn)")]
    [Tooltip("Prefab LineRenderer cho tia sét. Bỏ trống = tự tạo tia vàng đơn giản để thử nghiệm.")]
    public LineRenderer boltPrefab;

    [Min(0.02f)] public float boltLifetime = 0.15f;
    [Tooltip("Chiều cao tia sét so với chân nhân vật.")]
    public float boltHeight = 1f;
    [Tooltip("Số đoạn gấp khúc mỗi tia.")]
    [Range(1, 16)] public int boltSegments = 6;
    [Tooltip("Độ lệch ngang của các điểm gấp khúc.")]
    [Min(0f)] public float boltJitter = 0.35f;

    private static Material defaultBoltMaterial;

    // ------------------------------------------------------------------
    // Chạy
    // ------------------------------------------------------------------

    public override void Execute(Skill_Context context)
    {
        if (damageSource == null)
        {
            Debug.LogWarning($"[{nameof(Arc_Lightning_Chain_Effect)}] '{name}' chưa gán Damage Source.", this);
            return;
        }

        context.BeginChannel(); // Gọi ĐỒNG BỘ, trước StartCoroutine.
        context.Caster.StartCoroutine(Routine(context));
    }

    private IEnumerator Routine(Skill_Context context)
    {
        try
        {
            // Chỉ Player (có Player_Combat gọi lại TryCast khi giữ phím) mới dừng khi thả phím.
            bool useRelease = stopOnRelease && !context.IsTriggered &&
                              context.Caster.GetComponent<Player_Combat>() != null;

            float elapsed = 0f;
            float nextTick = 0f;

            while (elapsed < maxDuration && context.IsAlive)
            {
                if (useRelease && Time.time - context.LastHoldTime > releaseGrace) break;

                if (elapsed >= nextTick)
                {
                    if (!TrySpendTickMana(context)) break;

                    FireTick(context);
                    nextTick += tickInterval;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        finally
        {
            context.EndChannel();
        }
    }

    private bool TrySpendTickMana(Skill_Context context)
    {
        if (manaPerSecond <= 0f || context.IsTriggered) return true;
        return context.Stats.TrySpendMana(manaPerSecond * tickInterval);
    }

    /// <summary>Số lần nảy thực tế = mặc định + chỉ số ChainProjectile (làm tròn xuống, tối thiểu 0).</summary>
    public int GetChainCount(Character_Stats stats)
    {
        int bonus = useChainStat && stats != null
            ? Mathf.FloorToInt(stats.GetValue(Player_Stat_Type.ChainProjectile))
            : 0;

        return Mathf.Max(0, baseChainCount + bonus);
    }

    private void FireTick(Skill_Context context)
    {
        Skill_Caster caster = context.Caster;
        Vector3 origin = caster.transform.position;

        // Hướng hiện tại của người cast (Player_Combat xoay theo chuột mỗi frame khi giữ phím), không phải hướng lúc bấm.
        Vector3 forward = caster.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = context.Direction;
        forward.Normalize();

        List<Character_Stats> found = Skill_Targeting.Rent();
        var chain = new List<Character_Stats>(4);

        // 1. Mục tiêu đầu: gần nhất trong quạt phía trước.
        Skill_Targeting.FindInArc(origin, forward, range, searchAngle, 1,
                                  caster.TargetMask, context.Stats, found);

        if (found.Count > 0)
        {
            chain.Add(found[0]);

            // 2. Nảy: từ mục tiêu cuối sang mục tiêu gần nhất CHƯA bị trúng trong nhịp này.
            int jumps = GetChainCount(context.Stats);
            for (int j = 0; j < jumps; j++)
            {
                Character_Stats last = chain[chain.Count - 1];
                found.Clear();
                Skill_Targeting.FindInArc(last.transform.position, forward, chainRange, 360f, 0,
                                          caster.TargetMask, context.Stats, found);

                Character_Stats next = null;
                for (int k = 0; k < found.Count; k++)
                {
                    if (!chain.Contains(found[k])) { next = found[k]; break; }
                }

                if (next == null) break;
                chain.Add(next);
            }
        }

        Skill_Targeting.Release(found);

        if (chain.Count == 0) return;

        // 3. Gây sát thương (mỗi mục tiêu roll riêng) + vẽ tia.
        Vector3 from = caster.transform.TransformPoint(caster.MuzzleOffset);
        float scale = 1f;

        for (int i = 0; i < chain.Count; i++)
        {
            Character_Stats target = chain[i];
            if (target == null || target.IsDead) continue; // Có thể đã chết bởi tia trước (phản đòn, Influ...).

            Vector3 to = target.transform.position + Vector3.up * boltHeight;
            SpawnBolt(from, to);
            from = to;

            Damage_Info info = damageSource.BuildSpellDamage(context);
            if (!Mathf.Approximately(scale, 1f)) info = info.Scaled(scale);

            Damage_Result result = target.TakeDamage(info);
            Combat_Events.Report(context.Stats, target, result);
            if (result.WasSuccessfulHit) context.AddHit(target);

            scale *= chainDamageFalloff;
        }
    }

    // ------------------------------------------------------------------
    // Hiển thị
    // ------------------------------------------------------------------

    private void SpawnBolt(Vector3 from, Vector3 to)
    {
        LineRenderer line = boltPrefab != null ? Instantiate(boltPrefab) : CreateDefaultBolt();

        int points = boltSegments + 1;
        line.useWorldSpace = true;
        line.positionCount = points;

        Vector3 dir = to - from;
        Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
        if (side.sqrMagnitude < 0.0001f) side = Vector3.right;

        for (int i = 0; i < points; i++)
        {
            float t = (float)i / boltSegments;
            Vector3 p = from + dir * t;

            // Hai đầu giữ nguyên, các điểm giữa lệch ngẫu nhiên cho ra hình gấp khúc.
            if (i > 0 && i < points - 1)
            {
                p += side * Random.Range(-boltJitter, boltJitter) + Vector3.up * Random.Range(-boltJitter, boltJitter) * 0.5f;
            }

            line.SetPosition(i, p);
        }

        Destroy(line.gameObject, boltLifetime);
    }

    private static LineRenderer CreateDefaultBolt()
    {
        var go = new GameObject("Arc_Lightning_Bolt");
        var line = go.AddComponent<LineRenderer>();

        if (defaultBoltMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) defaultBoltMaterial = new Material(shader);
        }

        if (defaultBoltMaterial != null) line.sharedMaterial = defaultBoltMaterial;
        line.startWidth = 0.12f;
        line.endWidth = 0.06f;
        line.startColor = new Color(1f, 0.95f, 0.45f);
        line.endColor = new Color(0.6f, 0.85f, 1f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    // ------------------------------------------------------------------
    // AI / Tooltip
    // ------------------------------------------------------------------

    public override float GetReach(Skill_Caster caster, Skill_Data skill) => range * 0.9f;

    public override void Describe(Skill_Caster caster, Skill_Data skill, Skill_Preview preview)
    {
        Character_Stats stats = caster.Stats;

        if (damageSource != null && stats != null)
        {
            float min = damageSource.BuildSpellDamage(stats, skill, Combat_Formulas.Damage_Roll.Min).TotalRaw;
            float max = damageSource.BuildSpellDamage(stats, skill, Combat_Formulas.Damage_Roll.Max).TotalRaw;

            preview.Add("Damage / tick", Mathf.Approximately(min, max) ? $"{max:0.##}" : $"{min:0.##}-{max:0.##}");
            preview.Add("DPS / target", $"{(min + max) * 0.5f / tickInterval:0.##}");
        }

        int chains = GetChainCount(stats);
        preview.Add("Chain", $"{chains} ({baseChainCount} base" + (useChainStat ? " + Chain stat)" : ")") +
                             $", max {chains + 1} targets");
        preview.Add("Channel", $"tick {tickInterval:0.##}s, max {maxDuration:0.#}s" +
                               (stopOnRelease ? ", hold to channel" : ""));
        if (manaPerSecond > 0f) preview.Add("Mana / s", $"{manaPerSecond:0.##}");
        preview.Add("Range", $"{range:0.#}m (chain {chainRange:0.#}m)");
    }
}
