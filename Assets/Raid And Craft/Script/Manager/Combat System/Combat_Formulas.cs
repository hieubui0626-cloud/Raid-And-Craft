using System.Collections.Generic;
using UnityEngine;
using System;
using Random = UnityEngine.Random; // Fixes the ambiguity

/// <summary>
/// Nơi DUY NHẤT chứa công thức chiến đấu và các hằng số cân bằng (balance). Muốn chỉnh độ khó/cảm giác game: sửa ở đây.
///
/// Quy ước đơn vị chỉ số (khớp với Player_Stats_UI):
/// - CriticalChance, CriticalDamage, BlockChance, *Resistance, MagicResistance: PHẦN TRĂM (5 = 5%).
///   CriticalDamage là phần cộng thêm: 50 nghĩa là chí mạng gây x1.5 sát thương.
/// - Accuracy, Evade, Armor: điểm thường (không phải %).
/// - Player_Stat kẹp giá trị cuối tối thiểu 0 nên hiện chưa có kháng âm (debuff giảm kháng).
///
/// Thứ tự xử lý một đòn: (bên đánh) dựng đòn + roll chí mạng -> (bên nhận) né -> roll đỡ -> giảm sát thương từng loại -> đỡ được thì giảm thêm % -> trừ máu.
/// </summary>
public static class Combat_Formulas
{
    /// <summary>Random = đòn thật (có roll chí mạng). Min/Max = xem trước cho tooltip (không chí mạng).</summary>
    public enum Damage_Roll { Random, Min, Max }

    // ------------------------------------------------------------------
    // HẰNG SỐ CÂN BẰNG
    // ------------------------------------------------------------------

    /// <summary>Tỉ lệ trúng tối thiểu/tối đa: luôn có cơ hội trúng và luôn có cơ hội trượt.</summary>
    public const float MinHitChance = 0.05f;
    public const float MaxHitChance = 0.95f;

    /// <summary>Trần tỉ lệ đỡ đòn.</summary>
    public const float MaxBlockChance = 0.75f;

    /// <summary>Đỡ được đòn thì giảm sẵn phần trăm sát thương này (30%). Stat BlockDamageReduction cộng thêm vào.</summary>
    public const float BaseBlockReduction = 0.30f;

    /// <summary>Trần giảm sát thương khi đỡ đòn (gốc + stat).</summary>
    public const float MaxBlockReduction = 0.75f;

    /// <summary>Trần DamageTakenIncrease (Shock...) và DamageDealtReduction (Arcane...).</summary>
    public const float MaxDamageTakenIncrease = 2f;
    public const float MaxDamageDealtReduction = 0.9f;

    /// <summary>Trần kháng (Magic/Fire/Cold/Lightning/Chaos).</summary>
    public const float MaxResistance = 0.75f;

    /// <summary>Trần giảm sát thương vật lý từ Armor.</summary>
    public const float MaxArmorReduction = 0.90f;

    /// <summary>
    /// Armor giảm sát thương vật lý theo Armor / (Armor + ArmorFactor * Sát thương đòn).
    /// Armor càng cao so với đòn đánh càng giảm nhiều; đòn càng mạnh thì Armor càng kém hiệu quả.
    /// </summary>
    public const float ArmorFactor = 10f;

    /// <summary>
    /// Dual wield (hai tay đều là vũ khí đánh được): Action Speed nhân thêm 1 + giá trị này.
    /// Mỗi đòn chỉ dùng chỉ số của MỘT vũ khí nên bù bằng tốc độ, để DPS ngang vũ khí 2 tay cùng loại
    /// (2 tay: đòn nặng, tầm xa hơn; dual: đòn nhanh, thêm một món có Affix/Influ).
    /// </summary>
    public const float DualWieldActionSpeedBonus = 0.20f;

    // ------------------------------------------------------------------
    // CÔNG THỨC THÀNH PHẦN (thuần, dễ test)
    // ------------------------------------------------------------------

    /// <summary>Tỉ lệ trúng (0..1) = Accuracy / (Accuracy + Evade), kẹp trong [MinHitChance, MaxHitChance].</summary>
    public static float HitChance(float accuracy, float evade)
    {
        float total = accuracy + evade;
        if (total <= 0f) return MaxHitChance;

        return Mathf.Clamp(accuracy / total, MinHitChance, MaxHitChance);
    }

    /// <summary>Phần sát thương bị giảm khi đỡ đòn (0..MaxBlockReduction) = 30% gốc + BlockDamageReduction (%).</summary>
    public static float BlockReduction(float bonusPercent)
    {
        return Mathf.Clamp(BaseBlockReduction + bonusPercent / 100f, 0f, MaxBlockReduction);
    }

    /// <summary>Hệ số sát thương bên nhận phải chịu thêm: 1 + DamageTakenIncrease (%), kẹp trần.</summary>
    public static float TakenMultiplier(Character_Stats defender)
    {
        if (defender == null) return 1f;
        return 1f + Mathf.Clamp(defender.GetValue(Player_Stat_Type.DamageTakenIncrease) / 100f, 0f, MaxDamageTakenIncrease);
    }

    /// <summary>Hệ số sát thương bên đánh gây ra: 1 - DamageDealtReduction (%), kẹp trần.</summary>
    public static float DealtMultiplier(Character_Stats attacker)
    {
        if (attacker == null) return 1f;
        return 1f - Mathf.Clamp(attacker.GetValue(Player_Stat_Type.DamageDealtReduction) / 100f, 0f, MaxDamageDealtReduction);
    }

    /// <summary>Tỉ lệ đỡ đòn (0..MaxBlockChance) từ chỉ số BlockChance (%).</summary>
    public static float BlockProbability(float blockChancePercent)
    {
        return Mathf.Clamp(blockChancePercent / 100f, 0f, MaxBlockChance);
    }

    /// <summary>Tỉ lệ chí mạng (0..1) từ chỉ số CriticalChance (%).</summary>
    public static float CritProbability(float critChancePercent)
    {
        return Mathf.Clamp01(critChancePercent / 100f);
    }

    /// <summary>Hệ số nhân khi chí mạng: 1 + CriticalDamage/100 (50 -> x1.5).</summary>
    public static float CritMultiplier(float critDamagePercent)
    {
        return 1f + Mathf.Max(0f, critDamagePercent) / 100f;
    }

    /// <summary>Phần trăm (0..MaxArmorReduction) sát thương vật lý bị Armor chặn.</summary>
    public static float ArmorReduction(float armor, float physicalDamage)
    {
        if (physicalDamage <= 0f || armor <= 0f) return 0f;

        float reduction = armor / (armor + ArmorFactor * physicalDamage);
        return Mathf.Min(reduction, MaxArmorReduction);
    }

    /// <summary>Phần trăm (0..MaxResistance) sát thương bị kháng chặn từ chỉ số kháng (%).</summary>
    public static float ResistanceReduction(float resistancePercent)
    {
        return Mathf.Clamp(resistancePercent / 100f, 0f, MaxResistance);
    }

    /// <summary>Chỉ số tấn công tương ứng với một loại sát thương.</summary>
    public static Player_Stat_Type GetOffenceStat(Damage_Type type) // giá trị MIN
    {
        switch (type)
        {
            case Damage_Type.Physic: return Player_Stat_Type.PhysicDamageMin;
            case Damage_Type.Magic: return Player_Stat_Type.MagicDamageMin;
            case Damage_Type.Fire: return Player_Stat_Type.FireDamage;
            case Damage_Type.Cold: return Player_Stat_Type.ColdDamage;
            case Damage_Type.Lightning: return Player_Stat_Type.LightningDamage;
            default: return Player_Stat_Type.ChaosDamage;
        }
    }

    public static Player_Stat_Type GetOffenceMaxStat(Damage_Type type)
    {
        switch (type)
        {
            case Damage_Type.Physic: return Player_Stat_Type.PhysicDamageMax;
            case Damage_Type.Magic: return Player_Stat_Type.MagicDamageMax;
            default: return GetOffenceStat(type); // loại khác chưa có khoảng: min = max
        }
    }

    /// <summary>Khoảng sát thương của một loại. Nếu modifier làm Max thấp hơn Min thì tự hoán đổi.</summary>
    /// <summary>
    /// Khoảng sát thương của một loại damage.
    /// </summary>
    public static void GetDamageRange(
        Character_Stats stats,
        Damage_Type type,
        out float min,
        out float max)
    {
        GetDamageRange(
            stats,
            type,
            null,
            out min,
            out max
        );
    }

    /// <summary>
    /// Khoảng sát thương nhưng bỏ qua modifier của một nguồn.
    /// </summary>
    public static void GetDamageRange(
        Character_Stats stats,
        Damage_Type type,
        object excludedSource,
        out float min,
        out float max)
    {
        float a = stats.GetValueExcludingSource(
            GetOffenceStat(type),
            excludedSource
        );

        float b = stats.GetValueExcludingSource(
            GetOffenceMaxStat(type),
            excludedSource
        );

        min = Mathf.Min(a, b);
        max = Mathf.Max(a, b);
    }

    public static float RollDamage(
        Character_Stats stats,
        Damage_Type type)
    {
        return RollDamage(
            stats,
            type,
            null
        );
    }

    public static float RollDamage(
        Character_Stats stats,
        Damage_Type type,
        object excludedSource,
        Damage_Roll roll = Damage_Roll.Random)
    {
        GetDamageRange(
            stats,
            type,
            excludedSource,
            out float min,
            out float max
        );

        if (roll == Damage_Roll.Min) return min;
        if (roll == Damage_Roll.Max) return max;
        return Random.Range(min, max);
    }

    /// <summary>Chỉ số kháng tương ứng (Physic dùng Armor nên không có kháng, trả về false).</summary>
    public static bool TryGetResistanceStat(Damage_Type type, out Player_Stat_Type stat)
    {
        switch (type)
        {
            case Damage_Type.Magic: stat = Player_Stat_Type.MagicResistance; return true;
            case Damage_Type.Fire: stat = Player_Stat_Type.FireResistance; return true;
            case Damage_Type.Cold: stat = Player_Stat_Type.ColdResistance; return true;
            case Damage_Type.Lightning: stat = Player_Stat_Type.LightningResistance; return true;
            case Damage_Type.Chaos: stat = Player_Stat_Type.ChaosResistance; return true;
            default: stat = default; return false;
        }
    }

    /// <summary>
    /// Action Speed khi dual wield. Mỗi giá trị vào là Action Speed đã bỏ vũ khí tay kia.
    /// Hai tay đánh luân phiên nên lấy trung bình điều hoà (= thời gian trung bình mỗi đòn), rồi nhân bonus dual wield.
    /// </summary>
    public static float DualWieldActionSpeed(float mainSpeed, float offSpeed)
    {
        if (mainSpeed <= 0f || offSpeed <= 0f) return 0f;
        return 2f / (1f / mainSpeed + 1f / offSpeed) * (1f + DualWieldActionSpeedBonus);
    }

    /// <summary>Số giây giữa hai đòn đánh = 1 / Action Speed (số hành động mỗi giây).</summary>
    public static float ActionInterval(float actionSpeed)
    {
        return actionSpeed > 0f ? 1f / actionSpeed : float.PositiveInfinity;
    }

    // ------------------------------------------------------------------
    // BÊN ĐÁNH: dựng đòn
    // ------------------------------------------------------------------

    /// <summary>
    /// Dựng một đòn đánh từ chỉ số của attacker.
    /// - multiplier: hệ số của kỹ năng (đòn thường = 1, kỹ năng mạnh > 1).
    /// - types: các loại sát thương đòn này mang theo. Bỏ trống = mang đủ mọi loại (chỉ loại có chỉ số > 0 mới có tác dụng).
    ///   Ví dụ đòn thường vật lý: BuildAttack(stats, 1f, Damage_Type.Physic); quả cầu lửa: BuildAttack(stats, 1.5f, Damage_Type.Fire).
    /// Chí mạng được roll MỘT lần cho cả đòn, sát thương đã được nhân sẵn hệ số chí mạng.
    /// </summary>
    public static Damage_Info BuildAttack(Character_Stats attacker, float multiplier = 1f, params Damage_Type[] types)
    {
        return BuildAttack(attacker, Random.value, multiplier, types);
    }

    /// <summary>Như trên nhưng truyền sẵn kết quả roll chí mạng (0..1) để test hoặc replay.</summary>
    public static Damage_Info BuildAttack(Character_Stats attacker, float critRoll, float multiplier, params Damage_Type[] types)
    {
        var info = new Damage_Info { source = attacker };
        if (attacker == null) return info;

        Damage_Type[] carried = (types == null || types.Length == 0) ? Damage_Info.AllTypes : types;
        foreach (Damage_Type type in carried)
        {
            info.Set(
                type,
                RollDamage(attacker, type) * multiplier
            );
        }

        info = attacker.ApplyDamageConversionAndExtra(
            info
        );

        info.accuracy = attacker.GetValue(
            Player_Stat_Type.Accuracy
        );

        float critChance = CritProbability(attacker.GetValue(Player_Stat_Type.CriticalChance));
        if (critRoll < critChance)
        {
            info.isCritical = true;
            float critMultiplier = CritMultiplier(attacker.GetValue(Player_Stat_Type.CriticalDamage));
            info = info.Scaled(critMultiplier);
        }

        return info;
    }

    /// <summary>
    /// Dựng đòn theo profile: mỗi stat nguồn có multiplier riêng. Các loại có multiplier = 0 sẽ bị bỏ qua.
    /// Dùng chung cho Weapon Attack và Spell; vẫn roll crit một lần cho toàn bộ đòn.
    /// </summary>
    public static Damage_Info BuildAttack(Character_Stats attacker, float multiplier, Damage_Scaling_Profile profile)
    {
        return BuildAttack(
            attacker,
            multiplier,
            profile,
            null
        );
    }

    public static Damage_Info BuildAttack(
        Character_Stats attacker,
        float multiplier,
        Damage_Scaling_Profile profile,
        object excludedSource,
        Damage_Roll roll = Damage_Roll.Random)
    {
        var info = new Damage_Info
        {
            source = attacker
        };

        if (attacker == null)
            return info;

        float safeMultiplier = Mathf.Max(0f, multiplier);

        foreach (Damage_Type type in Damage_Info.AllTypes)
        {
            float typeMultiplier = profile.GetMultiplier(type);

            if (typeMultiplier <= 0f)
                continue;

            info.Set(
                type,
                RollDamage(
                    attacker,
                    type,
                    excludedSource,
                    roll
                ) *
                safeMultiplier *
                typeMultiplier
            );
        }

        return FinishAttack(info, attacker, excludedSource, roll);
    }

    /// <summary>
    /// Dựng damage theo cấu hình riêng của Skill: mỗi Damage Type có multiplier và flat damage độc lập.
    /// Flat damage vẫn gây sát thương khi Attack Stat tương ứng bằng 0.
    /// Global multiplier (effect/weapon) được áp dụng sau khi cộng scaling và flat của từng type.
    /// </summary>
    public static Damage_Info BuildSkillAttack(
        Character_Stats attacker,
        float globalMultiplier,
        List<Skill_Damage_Entry> entries,
        Damage_Type[] availableSources = null,
        object excludedSource = null,
        float flatDamageScale = 1f,
        Damage_Roll roll = Damage_Roll.Random)
    {
        var info = new Damage_Info
        {
            source = attacker
        };

        if (attacker == null)
            return info;

        float safeGlobalMultiplier =
            IsFinite(globalMultiplier)
                ? Mathf.Max(0f, globalMultiplier)
                : 0f;
        float safeFlatDamageScale =
            IsFinite(flatDamageScale)
                ? Mathf.Max(0f, flatDamageScale)
                : 0f;

        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                Skill_Damage_Entry entry = entries[i];

                if (entry == null)
                    continue;

                float sourceMultiplier =
                    IsFinite(entry.damageMultiplier)
                        ? Mathf.Max(0f, entry.damageMultiplier)
                        : 0f;

                float flatDamage =
                    IsFinite(entry.flatDamage)
                        ? Mathf.Max(0f, entry.flatDamage) *
                          safeFlatDamageScale
                        : 0f;

                bool sourceAvailable =
                    availableSources == null ||
                    Array.IndexOf(
                        availableSources,
                        entry.damageType
                    ) >= 0;

                float rolledSourceDamage =
                    sourceMultiplier > 0f &&
                    sourceAvailable
                        ? RollDamage(
                            attacker,
                            entry.damageType,
                            excludedSource,
                            roll
                        ) *
                          sourceMultiplier
                        : 0f;

                float value =
                    (rolledSourceDamage + flatDamage) *
                    safeGlobalMultiplier;

                info.Set(
                    entry.damageType,
                    info.Get(entry.damageType) + value
                );
            }
        }

        return FinishAttack(info, attacker, excludedSource, roll);
    }

    // Bước chung của mọi đòn: Convert/Extra -> Accuracy -> chí mạng (chỉ đòn thật).
    private static Damage_Info FinishAttack(
        Damage_Info info,
        Character_Stats attacker,
        object excludedSource,
        Damage_Roll roll)
    {
        info = attacker.ApplyDamageConversionAndExtra(info, excludedSource);
        info.accuracy = attacker.GetValueExcludingSource(Player_Stat_Type.Accuracy, excludedSource);

        if (roll == Damage_Roll.Random &&
            Random.value < CritProbability(attacker.GetValueExcludingSource(Player_Stat_Type.CriticalChance, excludedSource)))
        {
            info.isCritical = true;
            info = info.Scaled(CritMultiplier(attacker.GetValueExcludingSource(Player_Stat_Type.CriticalDamage, excludedSource)));
        }

        return info;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    // ------------------------------------------------------------------
    // BÊN NHẬN: xử lý đòn
    // ------------------------------------------------------------------

    /// <summary>
    /// Xử lý một đòn lên defender và trả về kết cục. Nếu là Hit thì finalDamage là tổng sát thương sau giảm.
    /// Né/đỡ roll bằng Random.value.
    /// </summary>
    public static Damage_Outcome Resolve(Damage_Info info, Character_Stats defender, out float finalDamage)
    {
        Damage_Info ignoredBreakdown;
        return Resolve(info, defender, Random.value, Random.value, out finalDamage, out ignoredBreakdown);
    }

    /// <summary>Như trên nhưng truyền sẵn hai kết quả roll (0..1) cho né và đỡ để test hoặc replay.</summary>
    public static Damage_Outcome Resolve(Damage_Info info, Character_Stats defender, float hitRoll, float blockRoll, out float finalDamage)
    {
        Damage_Info ignoredBreakdown;
        return Resolve(info, defender, hitRoll, blockRoll, out finalDamage, out ignoredBreakdown);
    }

    /// <summary>
    /// Resolve mở rộng: ngoài tổng sát thương trả về breakdown theo từng Damage_Type sau mitigation.
    /// Các overload cũ vẫn được giữ nguyên để tương thích với call-site hiện tại.
    /// </summary>
    public static Damage_Outcome Resolve(
        Damage_Info info, Character_Stats defender, float hitRoll, float blockRoll,
        out float finalDamage, out Damage_Info mitigatedBreakdown)
    {
        finalDamage = 0f;
        mitigatedBreakdown = default;
        if (defender == null || info.TotalRaw <= 0f) return Damage_Outcome.Ignored;

        // Sát thương Ailment đã tính sẵn: không né/đỡ/giảm, chỉ nhân thêm sát thương nhận (Shock).
        if (info.ignoreMitigation)
        {
            mitigatedBreakdown = info.Scaled(TakenMultiplier(defender));
            finalDamage = mitigatedBreakdown.TotalRaw;
            return Damage_Outcome.Hit;
        }

        if (!info.cannotBeEvaded)
        {
            float hitChance = HitChance(info.accuracy, defender.GetValue(Player_Stat_Type.Evade));
            if (hitRoll >= hitChance) return Damage_Outcome.Evaded;
        }

        bool blocked = false;
        if (!info.cannotBeBlocked)
        {
            float blockChance = BlockProbability(defender.GetValue(Player_Stat_Type.BlockChance));
            blocked = blockRoll < blockChance;
        }

        mitigatedBreakdown = MitigateByType(info, defender);

        // Đỡ đòn: không chặn hết nữa mà giảm thêm một phần trăm trên MỌI loại sát thương (sau Armor/kháng).
        if (blocked)
        {
            float keep = 1f - BlockReduction(defender.GetValue(Player_Stat_Type.BlockDamageReduction));
            foreach (Damage_Type type in Damage_Info.AllTypes)
                mitigatedBreakdown.Set(type, mitigatedBreakdown.Get(type) * keep);
        }

        // Shock của bên nhận (nhận thêm) và Arcane của bên đánh (gây ít đi).
        float extra = TakenMultiplier(defender) * DealtMultiplier(info.source);
        if (!Mathf.Approximately(extra, 1f)) mitigatedBreakdown = mitigatedBreakdown.Scaled(extra);

        finalDamage = mitigatedBreakdown.TotalRaw;
        return blocked ? Damage_Outcome.Blocked : Damage_Outcome.Hit;
    }

    /// <summary>
    /// Trả về breakdown sát thương sau mitigation theo từng Damage_Type.
    /// Metadata từ đòn gốc được giữ lại, nhưng các giá trị damage được thay bằng lượng sau giảm.
    /// </summary>
    public static Damage_Info MitigateByType(Damage_Info info, Character_Stats defender)
    {
        Damage_Info result = info;
        foreach (Damage_Type type in Damage_Info.AllTypes)
        {
            float raw = info.Get(type);
            if (raw <= 0f)
            {
                result.Set(type, 0f);
                continue;
            }

            float reduction;
            if (TryGetResistanceStat(type, out Player_Stat_Type resistStat))
                reduction = ResistanceReduction(defender.GetValue(resistStat));
            else
                reduction = ArmorReduction(defender.GetValue(Player_Stat_Type.Armor), raw);

            result.Set(type, raw * (1f - reduction));
        }
        return result;
    }

    /// <summary>Tổng sát thương sau khi áp Armor (vật lý) và kháng (các loại còn lại).</summary>
    public static float MitigatedTotal(Damage_Info info, Character_Stats defender)
    {
        return MitigateByType(info, defender).TotalRaw;
    }

    
    

    
}
