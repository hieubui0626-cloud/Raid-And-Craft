using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Modifier dựng sẵn (Create -> Raid And Craft -> Scene Modifier -> Basic).
/// Mọi giá trị là MỘT stack; Scene cộng dồn theo số stack và hệ số bậc Rank (magnitude).
/// Bonus dạng phần trăm: 0.1 = +10% mỗi stack (cộng, không nhân). Level/Tier cộng thẳng, làm tròn theo magnitude.
/// Danh sách (họ nguyên liệu, family quái) chỉ thêm một lần dù nhiều stack.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Scene Modifier/Basic", fileName = "Scene_Modifier")]
public class Basic_Scene_Rule_Modifier : Scene_Rule_Modifier
{
    [Header("Phần khó (không có trần)")]
    [SerializeField] private int levelOffset;
    [Tooltip("Chỉ số cộng cho quái mới, mỗi stack. PercentAdd 0.1 = +10%.")]
    [SerializeField] private List<Stat_Modifier_Entry> enemyStatModifiers = new List<Stat_Modifier_Entry>();
    [Tooltip("+% số quái sống cùng lúc mỗi stack (0.1 = +10%).")]
    [SerializeField] private float maxAliveBonus;
    [Tooltip("+% số kill cần để gọi boss mỗi stack.")]
    [SerializeField] private float killQuotaBonus;
    [Tooltip("+% tốc độ spawn mỗi stack (0.1 = spawn nhanh hơn 10%).")]
    [SerializeField] private float spawnRateBonus;
    [Tooltip("Family thêm vào danh sách bốc của Scene (từ Rank kế tiếp).")]
    [SerializeField] private List<Enemy_Family_Entry> addEnemyFamilies = new List<Enemy_Family_Entry>();
    [SerializeField, Min(0)] private int extraMixedFamilies;

    [Header("Phần thưởng (có trần theo Scene_Rules)")]
    [SerializeField] private int tierOffset;
    [Tooltip("+% EXP mỗi stack (0.1 = +10%).")]
    [SerializeField] private float expBonus;
    [SerializeField] private float coinBonus;
    [SerializeField] private float dropChanceBonus;
    [SerializeField] private float dropCountBonus;
    [SerializeField] private List<Scene_Family_Entry> extraFamilies = new List<Scene_Family_Entry>();

    public override void Apply(Scene_Rule_Values values, float magnitude)
    {
        values.levelOffset += Mathf.RoundToInt(levelOffset * magnitude);
        foreach (Stat_Modifier_Entry e in enemyStatModifiers)
            values.enemyStatModifiers.Add(new Stat_Modifier_Entry { stat = e.stat, modifierType = e.modifierType, value = e.value * magnitude });
        values.maxAliveBonus += maxAliveBonus * magnitude;
        values.killQuotaBonus += killQuotaBonus * magnitude;
        values.spawnRateBonus += spawnRateBonus * magnitude;
        values.extraEnemyFamilies.AddRange(addEnemyFamilies);
        values.extraMixedFamilies += extraMixedFamilies;

        values.tierOffset += Mathf.RoundToInt(tierOffset * magnitude);
        values.expBonus += expBonus * magnitude;
        values.coinBonus += coinBonus * magnitude;
        values.dropChanceBonus += dropChanceBonus * magnitude;
        values.dropCountBonus += dropCountBonus * magnitude;
        values.extraFamilies.AddRange(extraFamilies);
    }

    public override bool HasDifficulty =>
        levelOffset > 0 || enemyStatModifiers.Count > 0 || maxAliveBonus > 0f || killQuotaBonus > 0f || spawnRateBonus > 0f
        || addEnemyFamilies.Count > 0 || extraMixedFamilies > 0;

    public override bool HasReward =>
        tierOffset > 0 || extraFamilies.Count > 0 || expBonus > 0f || coinBonus > 0f || dropChanceBonus > 0f || dropCountBonus > 0f;

    public override void GetEffectLines(List<string> hard, List<string> reward, float magnitude, Scene_Rule_Values values = null)
    {
        int level = Mathf.RoundToInt(levelOffset * magnitude);
        if (level != 0) hard.Add($"{(level > 0 ? "+" : "")}{level} Level quái");
        foreach (Stat_Modifier_Entry e in enemyStatModifiers)
            hard.Add($"Quái: {FormatStat(new Stat_Modifier_Entry { stat = e.stat, modifierType = e.modifierType, value = e.value * magnitude })}");
        if (maxAliveBonus != 0f) hard.Add(Bonus(maxAliveBonus * magnitude, "số quái cùng lúc"));
        if (killQuotaBonus != 0f) hard.Add(Bonus(killQuotaBonus * magnitude, "kill cần để gọi boss"));
        if (spawnRateBonus != 0f) hard.Add(Bonus(spawnRateBonus * magnitude, "tốc độ spawn"));
        foreach (var f in addEnemyFamilies) if (f.family != null) hard.Add($"Thêm quái: {f.family.DisplayName}");
        if (extraMixedFamilies > 0) hard.Add($"+{extraMixedFamilies} family trộn mỗi Rank");

        int tier = Mathf.RoundToInt(tierOffset * magnitude);
        if (tier != 0)
        {
            bool tierCapped = values != null && values.IsTierCapped;
            int shown = tierCapped ? Mathf.Min(tier, values.Base.MaxTierOffset) : tier;
            reward.Add($"{(shown > 0 ? "+" : "")}{shown} Tier đồ rơi" + (tierCapped ? " <b>MAX</b>" : ""));
        }
        if (expBonus != 0f) reward.Add(CappedBonus(expBonus * magnitude, values != null ? values.expBonus : 0f, "EXP", values));
        if (coinBonus != 0f) reward.Add(CappedBonus(coinBonus * magnitude, values != null ? values.coinBonus : 0f, "Coin", values));
        if (dropChanceBonus != 0f) reward.Add(CappedBonus(dropChanceBonus * magnitude, values != null ? values.dropChanceBonus : 0f, "tỉ lệ rơi", values));
        if (dropCountBonus != 0f) reward.Add(CappedBonus(dropCountBonus * magnitude, values != null ? values.dropCountBonus : 0f, "số lượng rơi", values));
        foreach (Scene_Family_Entry f in extraFamilies)
            if (f.family != null) reward.Add($"Thêm nguyên liệu: {f.family.name}");
    }

    /// <summary>Mọi dòng thưởng (bonus, tier) đều đã chạm trần; họ nguyên liệu tính là đủ khi đã có trong Scene. Không có dòng thưởng = false.</summary>
    public override bool IsRewardCapped(Scene_Rule_Values values)
    {
        if (values == null || !HasReward) return false;
        if (tierOffset > 0 && !values.IsTierCapped) return false;
        if (expBonus > 0f && !values.IsRewardCapped(values.expBonus)) return false;
        if (coinBonus > 0f && !values.IsRewardCapped(values.coinBonus)) return false;
        if (dropChanceBonus > 0f && !values.IsRewardCapped(values.dropChanceBonus)) return false;
        if (dropCountBonus > 0f && !values.IsRewardCapped(values.dropCountBonus)) return false;
        foreach (Scene_Family_Entry f in extraFamilies)
            if (f.family != null && !values.extraFamilies.Exists(x => x.family == f.family)) return false;
        return true;
    }
}
