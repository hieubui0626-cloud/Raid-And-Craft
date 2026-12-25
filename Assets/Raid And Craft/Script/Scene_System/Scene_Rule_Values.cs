using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quy chế Scene SAU KHI áp modifier (dữ liệu chạy, không lưu). Scene_Info dựng ra từ Scene_Rules gốc + danh sách Scene_Rule_Modifier.
/// Modifier chỉ cần chỉnh các field public ở đây; mọi bonus CỘNG DỒN (phần thưởng và level có trần theo Scene_Rules, phần khó khác không trần).
/// Enemy_Reward / Enemy_Scene_Level chỉ đọc lớp này, nên thêm modifier mới không phải sửa code quái.
/// </summary>
public class Scene_Rule_Values
{
    public Scene_Rules Base { get; }

    /// <summary>Cộng vào level sàn của Scene (Rank Farming và modifier). Dùng Level để lấy giá trị đã kẹp trong sàn/trần của Scene_Rules.</summary>
    public int levelOffset;

    /// <summary>Cộng vào tier chính của món rơi (trước trần). Dùng TierOffset để lấy giá trị đã kẹp theo Scene_Rules.</summary>
    public int tierOffset;

    // PHẦN THƯỞNG: bonus CỘNG DỒN (0.1 = +10%). Hệ số cuối = hệ số Scene x min(1 + bonus, trần của Scene_Rules).
    public float expBonus;
    public float coinBonus;
    public float dropChanceBonus;
    public float dropCountBonus;

    /// <summary>Họ nguyên liệu thêm vào (ví dụ modifier "Hầm mỏ" thêm họ quặng) - cộng vào danh sách của Scene_Rules.</summary>
    public readonly List<Scene_Family_Entry> extraFamilies = new List<Scene_Family_Entry>();

    // PHẦN KHÓ: không có trần.
    /// <summary>Chỉ số cộng cho quái xuất hiện SAU khi modifier có hiệu lực (đã nhân số stack).</summary>
    public readonly List<Stat_Modifier_Entry> enemyStatModifiers = new List<Stat_Modifier_Entry>();

    /// <summary>+% số quái sống cùng lúc, +% kill để gọi boss, +% tốc độ spawn (cộng dồn).</summary>
    public float maxAliveBonus;
    public float killQuotaBonus;
    public float spawnRateBonus;

    /// <summary>Family do modifier thêm vào danh sách bốc (family đặc biệt).</summary>
    public readonly List<Enemy_Family_Entry> extraEnemyFamilies = new List<Enemy_Family_Entry>();
    /// <summary>Số family trộn thêm mỗi Rank.</summary>
    public int extraMixedFamilies;

    public Scene_Rule_Values(Scene_Rules baseRules)
    {
        Base = baseRules;
    }

    /// <summary>Level quái hiện tại, luôn nằm trong [sàn, trần] của Scene.</summary>
    public int Level => Mathf.Clamp(Base.MinLevel + levelOffset, Base.MinLevel, Base.MaxLevel);

    /// <summary>Level đã chạm trần của Scene chưa (để HUD báo). Scene level cố định thì không báo.</summary>
    public bool IsLevelCapped => Base.MaxLevel > Base.MinLevel && Level >= Base.MaxLevel;

    /// <summary>Tier offset sau trần của Scene (Max Tier Offset).</summary>
    public int TierOffset => Mathf.Min(tierOffset, Base.MaxTierOffset);

    public int MainTier => Mathf.Max(1, 1 + (Level - 1) / Base.LevelsPerTier + TierOffset);

    // ------------------------------------------------------------------
    // Hệ số cuối
    // ------------------------------------------------------------------

    /// <summary>1 + bonus, kẹp trong [0, trần thưởng của Scene].</summary>
    private float RewardFactor(float bonus) => Mathf.Clamp(1f + bonus, 0f, Base.MaxRewardMultiplier);

    public float ExpMultiplier => Base.ExpMultiplier * RewardFactor(expBonus);
    public float CoinMultiplier => Base.CoinMultiplier * RewardFactor(coinBonus);
    public float DropChanceMultiplier => Base.DropChanceMultiplier * RewardFactor(dropChanceBonus);
    public float DropCountMultiplier => Base.DropCountMultiplier * RewardFactor(dropCountBonus);

    /// <summary>Phần thưởng này đang chạm trần chưa (để HUD báo).</summary>
    public bool IsRewardCapped(float bonus) => bonus > 0f && 1f + bonus >= Base.MaxRewardMultiplier;
    public bool IsTierCapped => tierOffset > 0 && tierOffset >= Base.MaxTierOffset;

    public float MaxAliveMultiplier => Mathf.Max(0.1f, 1f + maxAliveBonus);
    public float KillQuotaMultiplier => Mathf.Max(0.1f, 1f + killQuotaBonus);
    /// <summary>Nhân vào khoảng nghỉ giữa 2 lần spawn: +100% tốc độ = 0.5.</summary>
    public float SpawnIntervalMultiplier => 1f / Mathf.Max(0.1f, 1f + spawnRateBonus);

    // ------------------------------------------------------------------
    // Thưởng theo hạng quái
    // ------------------------------------------------------------------

    public int ScaleExp(int baseExp, Enemy_Rank rank)
    {
        return Mathf.Max(0, Mathf.RoundToInt(baseExp * ExpMultiplier * Base.GetRankRule(rank).expMultiplier));
    }

    public int ScaleCoin(int baseCoin, Enemy_Rank rank)
    {
        return Mathf.Max(0, Mathf.RoundToInt(baseCoin * CoinMultiplier * Base.GetRankRule(rank).coinMultiplier));
    }

    /// <summary>Xác suất rơi cuối của một ô: chance gốc x Scene x modifier x hạng, kẹp 0..1.</summary>
    public float ScaleDropChance(float chance, Enemy_Rank rank)
    {
        return Mathf.Clamp01(chance * DropChanceMultiplier * Base.GetRankRule(rank).dropChanceMultiplier);
    }

    /// <summary>Hệ số xác suất tổng (cho Loot_Table).</summary>
    public float DropChanceFactor(Enemy_Rank rank) => DropChanceMultiplier * Base.GetRankRule(rank).dropChanceMultiplier;

    /// <summary>Hệ số số lượng tổng (cho Loot_Table).</summary>
    public float DropCountFactor(Enemy_Rank rank) => DropCountMultiplier * Base.GetRankRule(rank).dropCountMultiplier;

    /// <summary>Nhân số lượng, phần lẻ làm tròn ngẫu nhiên (1.5 -> 1 hoặc 2, trung bình 1.5). Tối thiểu 1 nếu count >= 1 và hệ số > 0.</summary>
    public int ScaleCount(int count, Enemy_Rank rank)
    {
        return RoundStochastic(count * DropCountFactor(rank));
    }

    public static int RoundStochastic(float value)
    {
        if (value <= 0f) return 0;
        int whole = Mathf.FloorToInt(value);
        return Random.value < value - whole ? whole + 1 : whole;
    }

    // ------------------------------------------------------------------
    // Chọn nguyên liệu
    // ------------------------------------------------------------------

    /// <summary>Tier một lần rơi: thường là tier chính, có xác suất lệch lên/xuống một bậc (không dưới 1).</summary>
    public int RollTier()
    {
        int tier = MainTier;
        float roll = Random.value;
        if (roll < Base.HigherTierChance) return tier + 1;
        if (roll < Base.HigherTierChance + Base.LowerTierChance) return Mathf.Max(1, tier - 1);
        return tier;
    }

    /// <summary>Chọn họ theo trọng số (gồm họ do modifier thêm) rồi lấy nguyên liệu đúng tier. Null nếu không có họ nào dùng được.</summary>
    public Material_Item_Data RollMaterial()
    {
        float total = 0f;
        foreach (Scene_Family_Entry e in Base.MaterialFamilies) if (e.family != null && e.weight > 0f) total += e.weight;
        foreach (Scene_Family_Entry e in extraFamilies) if (e.family != null && e.weight > 0f) total += e.weight;
        if (total <= 0f) return null;

        float pick = Random.value * total;
        Material_Family chosen = null;
        foreach (Scene_Family_Entry e in Base.MaterialFamilies)
        {
            if (e.family == null || e.weight <= 0f) continue;
            chosen = e.family;
            pick -= e.weight;
            if (pick < 0f) return chosen.GetForTier(RollTier());
        }

        foreach (Scene_Family_Entry e in extraFamilies)
        {
            if (e.family == null || e.weight <= 0f) continue;
            chosen = e.family;
            pick -= e.weight;
            if (pick < 0f) return chosen.GetForTier(RollTier());
        }

        return chosen != null ? chosen.GetForTier(RollTier()) : null;
    }
}
