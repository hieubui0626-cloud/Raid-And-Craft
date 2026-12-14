using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Công thức của Tiêu chuẩn cân bằng (thuần, không đổi asset nào). Dùng cho cửa sổ xem trước và generator.
/// Khớp với /mnt/project-files/balance/standard/balance_standard.py.
/// </summary>
public static class Balance_Math
{
    // ------------------------------------------------------------------
    // ĐƯỜNG CONG
    // ------------------------------------------------------------------

    public static int TierOfLevel(Balance_Standard b, int level)
    {
        return Mathf.Clamp(1 + (Mathf.Max(1, level) - 1) / Mathf.Max(1, b.levelsPerTier), 1, Balance_Standard.TierCount);
    }

    public static float S(Balance_Standard b, int tier) => Pick(b.sTier, tier);
    public static float Q(Balance_Standard b, int tier) => Pick(b.qTier, tier);

    private static float Pick(float[] arr, int tier)
    {
        if (arr == null || arr.Length == 0) return 1f;
        return arr[Mathf.Clamp(tier, 1, arr.Length) - 1];
    }

    /// <summary>Hệ số quái theo level (liên tục): nội suy giữa trung điểm các Tier, sau T5 tăng chậm.</summary>
    public static float EnemyScale(Balance_Standard b, int level)
    {
        int per = Mathf.Max(1, b.levelsPerTier);
        int n = Balance_Standard.TierCount;
        float Mid(int i) => i * per + per / 2f + 0.5f;

        float L = Mathf.Max(1, level);
        if (L <= Mid(0))
            return S(b, 1) * Mathf.Lerp(b.enemyLevel1Factor, 1f, (L - 1f) / Mathf.Max(0.001f, Mid(0) - 1f));

        for (int i = 0; i < n - 1; i++)
            if (L <= Mid(i + 1))
                return Mathf.Lerp(S(b, i + 1), S(b, i + 2), (L - Mid(i)) / (Mid(i + 1) - Mid(i)));

        return S(b, n) * Mathf.Pow(1f + b.postCapGrowthPerLevel, L - Mid(n - 1));
    }

    // ------------------------------------------------------------------
    // QUY ĐỔI PP
    // ------------------------------------------------------------------

    public static bool TryGetUnit(Balance_Standard b, Player_Stat_Type stat, Player_Stat_Modifier_Type type, out Balance_Standard.Stat_Unit unit)
    {
        foreach (var u in b.statUnits)
        {
            if (u.stat == stat && u.modifierType == type)
            {
                unit = u;
                return true;
            }
        }

        unit = default;
        return false;
    }

    /// <summary>Có đơn vị cho chỉ số này ở kiểu modifier KHÁC không (để báo affix đặt sai kiểu, ví dụ Crit đang PercentAdd).</summary>
    public static bool TryGetOtherTypeUnit(Balance_Standard b, Player_Stat_Type stat, Player_Stat_Modifier_Type type, out Balance_Standard.Stat_Unit unit)
    {
        foreach (var u in b.statUnits)
        {
            if (u.stat == stat && u.modifierType != type)
            {
                unit = u;
                return true;
            }
        }

        unit = default;
        return false;
    }

    /// <summary>Giá trị của pp Power Point cho một chỉ số ở Tier (phẳng nhân S, % thì không).</summary>
    public static float ValueOfPP(Balance_Standard b, Balance_Standard.Stat_Unit unit, float pp, int tier)
    {
        return pp * unit.perPP * (unit.scalesWithTier ? S(b, tier) : 1f);
    }

    // ------------------------------------------------------------------
    // AFFIX
    // ------------------------------------------------------------------

    public struct Affix_Proposal
    {
        public Player_Stat_Type stat;
        public Player_Stat_Modifier_Type modifierType;
        public bool hasUnit;
        /// <summary>Có đơn vị ở kiểu modifier khác: affix nên đổi sang kiểu này.</summary>
        public bool suggestTypeChange;
        public Player_Stat_Modifier_Type suggestedType;
        public float[] mid; // T1..T5
        public float[] min;
        public float[] max;
    }

    private static bool IsMinStat(Player_Stat_Type s) => s == Player_Stat_Type.PhysicDamageMin || s == Player_Stat_Type.MagicDamageMin;
    private static bool IsMaxStat(Player_Stat_Type s) => s == Player_Stat_Type.PhysicDamageMax || s == Player_Stat_Type.MagicDamageMax;

    private static Player_Stat_Type PairOf(Player_Stat_Type s)
    {
        switch (s)
        {
            case Player_Stat_Type.PhysicDamageMin: return Player_Stat_Type.PhysicDamageMax;
            case Player_Stat_Type.PhysicDamageMax: return Player_Stat_Type.PhysicDamageMin;
            case Player_Stat_Type.MagicDamageMin: return Player_Stat_Type.MagicDamageMax;
            case Player_Stat_Type.MagicDamageMax: return Player_Stat_Type.MagicDamageMin;
            default: return s;
        }
    }

    /// <summary>
    /// Khoảng roll đề xuất cho từng thành phần của affix.
    /// Ngân sách 1 dòng = affixLinePP x Q(t) (x weaponAffixMultiplier nếu là affix sát thương cộng thêm), chia đều cho các NHÓM thành phần;
    /// cặp Min/Max (Adds X-Y) tính là một nhóm: Min = giữa x lowFactor, Max = giữa x (2 - lowFactor).
    /// </summary>
    public static List<Affix_Proposal> ProposeAffix(Balance_Standard b, Affix_Data affix)
    {
        var result = new List<Affix_Proposal>();
        if (b == null || affix == null || affix.Components == null) return result;

        var comps = affix.Components;

        // Đếm nhóm
        int groups = 0;
        bool weaponAffix = false;
        for (int i = 0; i < comps.Count; i++)
        {
            var c = comps[i];
            if (c == null) continue;
            if (c.modifierType == Player_Stat_Modifier_Type.Flat && b.weaponAffixStats.Contains(c.stat)) weaponAffix = true;

            bool pairedEarlier = false;
            if (IsMaxStat(c.stat) || IsMinStat(c.stat))
            {
                for (int j = 0; j < i; j++)
                    if (comps[j] != null && comps[j].stat == PairOf(c.stat) && comps[j].modifierType == c.modifierType)
                        pairedEarlier = true;
            }

            if (!pairedEarlier) groups++;
        }

        groups = Mathf.Max(1, groups);
        float linePP = b.affixLinePP * (weaponAffix ? b.weaponAffixMultiplier : 1f) / groups;

        foreach (var c in comps)
        {
            if (c == null) continue;

            bool hasPair = false;
            foreach (var o in comps)
                if (o != null && o != c && o.stat == PairOf(c.stat) && o.modifierType == c.modifierType && o.stat != c.stat)
                    hasPair = true;

            float pairFactor = 1f;
            if (hasPair && c.modifierType == Player_Stat_Modifier_Type.Flat)
                pairFactor = IsMinStat(c.stat) ? b.minMaxPairLowFactor : 2f - b.minMaxPairLowFactor;

            var p = new Affix_Proposal
            {
                stat = c.stat,
                modifierType = c.modifierType,
                mid = new float[Balance_Standard.TierCount],
                min = new float[Balance_Standard.TierCount],
                max = new float[Balance_Standard.TierCount],
            };

            Balance_Standard.Stat_Unit unit;
            p.hasUnit = TryGetUnit(b, c.stat, c.modifierType, out unit);
            if (!p.hasUnit && TryGetOtherTypeUnit(b, c.stat, c.modifierType, out Balance_Standard.Stat_Unit other))
            {
                p.suggestTypeChange = true;
                p.suggestedType = other.modifierType;
                unit = other;
            }

            if (p.hasUnit || p.suggestTypeChange)
            {
                for (int t = 1; t <= Balance_Standard.TierCount; t++)
                {
                    float mid = ValueOfPP(b, unit, linePP * Q(b, t), t) * pairFactor;
                    p.mid[t - 1] = mid;
                    p.min[t - 1] = mid * (1f - b.affixRollSpread);
                    p.max[t - 1] = mid * (1f + b.affixRollSpread);
                }
            }

            result.Add(p);
        }

        return result;
    }

    /// <summary>Giá trị giữa hiện tại của một thành phần ở Tier.</summary>
    public static float CurrentMid(Affix_Data.Affix_Component c, int tier)
    {
        return Affix_Data.TryGetRange(c, tier, out float min, out float max) ? (min + max) * 0.5f : 0f;
    }

    // ------------------------------------------------------------------
    // WEIGHT MAP VŨ KHÍ
    // ------------------------------------------------------------------

    public static readonly string[] CornerNames = { "Phys Range", "Magic Cast", "Phys Melee", "Magic Melee" };
    private static readonly Vector2[] Corners = { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) };

    /// <summary>Trọng số song tuyến 4 góc (tổng = 1): Phys Range, Magic Cast, Phys Melee, Magic Melee.</summary>
    public static float[] CornerWeights(float x, float y)
    {
        var w = new float[4];
        for (int i = 0; i < 4; i++)
            w[i] = (1f + Corners[i].x * x) * (1f + Corners[i].y * y) / 4f;
        return w;
    }

    public struct Weapon_Result
    {
        public bool twoHand;
        public Balance_Standard.Attack_Mode mode;
        public float attacksPerSecond;
        public float avgHit;
        public float physicalHit;
        public float magicHit;
        public float dps;
        /// <summary>Tầm: cận chiến = tầm với; xa = tầm bắn; lai = tầm đòn xa (đòn cận dùng meleeReach.y).</summary>
        public float range;
        public float[] cornerWeights;
        public List<(Player_Stat_Type stat, Player_Stat_Modifier_Type type, float value)> signature;
    }

    public static Balance_Standard.Attack_Mode AutoMode(Balance_Standard b, float y)
    {
        if (y >= b.rangedFromY) return Balance_Standard.Attack_Mode.Ranged;
        if (y > b.meleeBelowY) return Balance_Standard.Attack_Mode.Hybrid;
        return Balance_Standard.Attack_Mode.Melee;
    }

    public static Weapon_Result Weapon(Balance_Standard b, Balance_Standard.Weapon_Map_Entry e, int tier, bool twoHand)
    {
        var r = new Weapon_Result { twoHand = twoHand };
        float x = Mathf.Clamp(e.x, -1f, 1f), y = Mathf.Clamp(e.y, -1f, 1f);
        float handMult = twoHand ? b.twoHandMultiplier : 1f;
        float dps = b.weaponDpsOneHand * S(b, tier) * handMult;

        r.mode = e.modeOverride == Balance_Standard.Attack_Mode.Auto ? AutoMode(b, y) : e.modeOverride;
        switch (r.mode)
        {
            case Balance_Standard.Attack_Mode.Ranged:
            {
                float k = Mathf.Clamp01((y - b.rangedFromY) / Mathf.Max(0.001f, 1f - b.rangedFromY));
                r.range = Mathf.Lerp(b.rangedRange.x, b.rangedRange.y, k);
                dps *= 1f - b.rangedTax * k;
                break;
            }
            case Balance_Standard.Attack_Mode.Hybrid:
                r.range = b.hybridRange;
                dps *= 1f - b.hybridTax;
                break;
            default:
            {
                float k = Mathf.Clamp01((y + 1f) / Mathf.Max(0.001f, 1f + b.meleeBelowY));
                r.range = Mathf.Lerp(b.meleeReach.x, b.meleeReach.y, k) + (twoHand ? b.twoHandReachBonus : 0f);
                break;
            }
        }

        if (e.rangeOverride > 0f)
            r.range = e.rangeOverride + (twoHand && r.mode == Balance_Standard.Attack_Mode.Melee ? b.twoHandReachBonus : 0f);

        float radius = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
        r.attacksPerSecond = b.speedAtCenter - (b.speedAtCenter - b.speedAtCorner) * radius;
        r.dps = dps * (1f - b.signatureShare);
        r.avgHit = r.dps / Mathf.Max(0.01f, r.attacksPerSecond);
        r.physicalHit = r.avgHit * (1f - x) * 0.5f;
        r.magicHit = r.avgHit * (1f + x) * 0.5f;
        r.cornerWeights = CornerWeights(x, y);

        // Chỉ số đặc trưng: phẳng nhân S, % nhân Q
        r.signature = new List<(Player_Stat_Type, Player_Stat_Modifier_Type, float)>();
        float sigPP = b.signaturePP * handMult;
        if (e.signature != null && e.signature.Count > 0)
        {
            foreach (var s in e.signature) AddSignature(b, r.signature, s.stat, s.modifierType, sigPP * s.share, tier);
        }
        else if (b.cornerSignatures != null)
        {
            for (int i = 0; i < 4 && i < b.cornerSignatures.Length; i++)
                AddSignature(b, r.signature, b.cornerSignatures[i].stat, b.cornerSignatures[i].modifierType, sigPP * r.cornerWeights[i], tier);
        }

        return r;
    }

    private static void AddSignature(Balance_Standard b, List<(Player_Stat_Type, Player_Stat_Modifier_Type, float)> list,
        Player_Stat_Type stat, Player_Stat_Modifier_Type type, float pp, int tier)
    {
        if (pp <= 0.0001f || !TryGetUnit(b, stat, type, out var unit)) return;
        float value = unit.scalesWithTier ? ValueOfPP(b, unit, pp, tier) : pp * unit.perPP * Q(b, tier);
        list.Add((stat, type, value));

        // % sát thương: chỉ cần khai báo dòng Min, dòng Max tự đi kèm cùng giá trị.
        if (type != Player_Stat_Modifier_Type.Flat && (stat == Player_Stat_Type.PhysicDamageMin || stat == Player_Stat_Type.MagicDamageMin))
            list.Add((stat == Player_Stat_Type.PhysicDamageMin ? Player_Stat_Type.PhysicDamageMax : Player_Stat_Type.MagicDamageMax, type, value));
    }
}
