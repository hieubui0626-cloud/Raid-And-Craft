using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Modifier dựng sẵn (Create -> Raid And Craft -> Scene Modifier -> Basic): chỉnh level/tier, nhân hệ số EXP/Coin/rơi đồ, thêm họ nguyên liệu.
/// Đủ cho đa số modifier kiểu "+2 level", "rơi nhiều gấp đôi", "thêm quặng". Cái phức tạp hơn thì viết lớp kế thừa Scene_Rule_Modifier.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Scene Modifier/Basic", fileName = "Scene_Modifier")]
public class Basic_Scene_Rule_Modifier : Scene_Rule_Modifier
{
    [SerializeField] private int levelOffset;
    [SerializeField] private int tierOffset;
    [SerializeField, Min(0f)] private float expMultiplier = 1f;
    [SerializeField, Min(0f)] private float coinMultiplier = 1f;
    [SerializeField, Min(0f)] private float dropChanceMultiplier = 1f;
    [SerializeField, Min(0f)] private float dropCountMultiplier = 1f;
    [SerializeField] private List<Scene_Family_Entry> extraFamilies = new List<Scene_Family_Entry>();

    [Header("Phần khó")]
    [SerializeField] private List<Stat_Modifier_Entry> enemyStatModifiers = new List<Stat_Modifier_Entry>();
    [SerializeField, Min(0f)] private float maxAliveMultiplier = 1f;
    [SerializeField, Min(0f)] private float killQuotaMultiplier = 1f;
    [SerializeField, Min(0f)] private float spawnIntervalMultiplier = 1f;

    [Tooltip("Family thêm vào danh sách bốc của Scene (từ Rank kế tiếp).")]
    [SerializeField] private List<Enemy_Family_Entry> addEnemyFamilies = new List<Enemy_Family_Entry>();
    [SerializeField, Min(0)] private int extraMixedFamilies;

    public override void Apply(Scene_Rule_Values values)
    {
        values.levelOffset += levelOffset;
        values.tierOffset += tierOffset;
        values.expMultiplier *= expMultiplier;
        values.coinMultiplier *= coinMultiplier;
        values.dropChanceMultiplier *= dropChanceMultiplier;
        values.dropCountMultiplier *= dropCountMultiplier;
        values.extraFamilies.AddRange(extraFamilies);
        values.enemyStatModifiers.AddRange(enemyStatModifiers);
        values.maxAliveMultiplier *= maxAliveMultiplier;
        values.killQuotaMultiplier *= killQuotaMultiplier;
        values.spawnIntervalMultiplier *= spawnIntervalMultiplier;
        values.extraEnemyFamilies.AddRange(addEnemyFamilies);
        values.extraMixedFamilies += extraMixedFamilies;
    }

    public override bool HasDifficulty =>
    levelOffset > 0 || enemyStatModifiers.Count > 0 ||
    maxAliveMultiplier > 1f || killQuotaMultiplier > 1f || spawnIntervalMultiplier < 1f
    || addEnemyFamilies.Count > 0 || extraMixedFamilies > 0;
    public override bool HasReward =>
    tierOffset > 0 || extraFamilies.Count > 0 || expMultiplier > 1f ||
    coinMultiplier > 1f || dropChanceMultiplier > 1f || dropCountMultiplier > 1f;

    public override void GetEffectLines(List<string> lines)
    {
        const string hard = "<color=#FF7A6B>", reward = "<color=#F2C94C>", end = "</color>";

        if (levelOffset != 0) lines.Add($"{hard}{(levelOffset > 0 ? "+" : "")}{levelOffset} Level quái{end}");
        foreach (Stat_Modifier_Entry e in enemyStatModifiers) lines.Add($"{hard}Quái: {FormatStat(e)}{end}");
        if (maxAliveMultiplier != 1f) lines.Add($"{hard}{Percent(maxAliveMultiplier, "số quái cùng lúc")}{end}");
        if (killQuotaMultiplier != 1f) lines.Add($"{hard}{Percent(killQuotaMultiplier, "kill cần để gọi boss")}{end}");
        if (spawnIntervalMultiplier != 1f) lines.Add($"{hard}{Percent(1f / Mathf.Max(0.01f, spawnIntervalMultiplier), "tốc độ spawn")}{end}");

        if (tierOffset != 0) lines.Add($"{reward}{(tierOffset > 0 ? "+" : "")}{tierOffset} Tier đồ rơi{end}");
        if (expMultiplier != 1f) lines.Add($"{reward}{Percent(expMultiplier, "EXP")}{end}");
        if (coinMultiplier != 1f) lines.Add($"{reward}{Percent(coinMultiplier, "Coin")}{end}");
        if (dropChanceMultiplier != 1f) lines.Add($"{reward}{Percent(dropChanceMultiplier, "tỉ lệ rơi")}{end}");
        if (dropCountMultiplier != 1f) lines.Add($"{reward}{Percent(dropCountMultiplier, "số lượng rơi")}{end}");
        foreach (Scene_Family_Entry f in extraFamilies)
        if (f.family != null) lines.Add($"{reward}Thêm nguyên liệu: {f.family.name}{end}");
        foreach (var f in addEnemyFamilies) if (f.family != null) lines.Add($"{hard}Thêm quái: {f.family.DisplayName}{end}");
        if (extraMixedFamilies > 0) lines.Add($"{hard}+{extraMixedFamilies} family trộn mỗi Rank{end}");
    }
}
