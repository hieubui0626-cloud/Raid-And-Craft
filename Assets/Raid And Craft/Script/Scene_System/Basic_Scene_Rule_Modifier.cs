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

    public override void GetEffectLines(List<string> lines, float magnitude)
    {
        const string hard = "<color=#FF7A6B>", reward = "<color=#F2C94C>", end = "</color>";

        int level = Mathf.RoundToInt(levelOffset * magnitude);
        if (level != 0) lines.Add($"{hard}{(level > 0 ? "+" : "")}{level} Level quái{end}");
        foreach (Stat_Modifier_Entry e in enemyStatModifiers)
            lines.Add($"{hard}Quái: {FormatStat(new Stat_Modifier_Entry { stat = e.stat, modifierType = e.modifierType, value = e.value * magnitude })}{end}");
        if (maxAliveBonus != 0f) lines.Add($"{hard}{Bonus(maxAliveBonus * magnitude, "số quái cùng lúc")}{end}");
        if (killQuotaBonus != 0f) lines.Add($"{hard}{Bonus(killQuotaBonus * magnitude, "kill cần để gọi boss")}{end}");
        if (spawnRateBonus != 0f) lines.Add($"{hard}{Bonus(spawnRateBonus * magnitude, "tốc độ spawn")}{end}");
        foreach (var f in addEnemyFamilies) if (f.family != null) lines.Add($"{hard}Thêm quái: {f.family.DisplayName}{end}");
        if (extraMixedFamilies > 0) lines.Add($"{hard}+{extraMixedFamilies} family trộn mỗi Rank{end}");

        int tier = Mathf.RoundToInt(tierOffset * magnitude);
        if (tier != 0) lines.Add($"{reward}{(tier > 0 ? "+" : "")}{tier} Tier đồ rơi{end}");
        if (expBonus != 0f) lines.Add($"{reward}{Bonus(expBonus * magnitude, "EXP")}{end}");
        if (coinBonus != 0f) lines.Add($"{reward}{Bonus(coinBonus * magnitude, "Coin")}{end}");
        if (dropChanceBonus != 0f) lines.Add($"{reward}{Bonus(dropChanceBonus * magnitude, "tỉ lệ rơi")}{end}");
        if (dropCountBonus != 0f) lines.Add($"{reward}{Bonus(dropCountBonus * magnitude, "số lượng rơi")}{end}");
        foreach (Scene_Family_Entry f in extraFamilies)
            if (f.family != null) lines.Add($"{reward}Thêm nguyên liệu: {f.family.name}{end}");
    }
}
