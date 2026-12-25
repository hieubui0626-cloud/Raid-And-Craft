using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Một họ nguyên liệu mà Scene cho phép rơi, kèm trọng số (họ nào nhiều trọng số hơn thì rơi nhiều hơn).</summary>
[Serializable]
public struct Scene_Family_Entry
{
    public Material_Family family;

    [Tooltip("Trọng số tương đối. Hai họ cùng trọng số = rơi ngang nhau.")]
    [Min(0f)] public float weight;
}

/// <summary>
/// Hệ số theo HẠNG quái (thường, boss...) trong một Scene. Nhân với hệ số chung của Scene (và modifier) khi tính thưởng.
/// Hạng không có trong danh sách = mọi hệ số bằng 1.
/// </summary>
[Serializable]
public struct Rank_Rule
{
    public Enemy_Rank rank;

    [Tooltip("Nhân vào xác suất rơi của từng ô (kết quả kẹp tối đa 100%). Boss thường > 1.")]
    [Min(0f)] public float dropChanceMultiplier;

    [Tooltip("Nhân vào số lượng rơi (số lẻ được làm tròn ngẫu nhiên: 1.5 = 1 hoặc 2).")]
    [Min(0f)] public float dropCountMultiplier;

    [Tooltip("Nhân vào EXP gốc của quái.")]
    [Min(0f)] public float expMultiplier;

    [Tooltip("Nhân vào Coin.")]
    [Min(0f)] public float coinMultiplier;

    public static Rank_Rule Neutral(Enemy_Rank rank)
    {
        return new Rank_Rule { rank = rank, dropChanceMultiplier = 1f, dropCountMultiplier = 1f, expMultiplier = 1f, coinMultiplier = 1f };
    }
}

/// <summary>
/// QUY CHẾ CỦA SCENE (tạo asset: Create -> RAC -> Scene -> Scene Rules, kéo vào ô Rules của Scene_Info).
/// Scene quyết định cho quái ở đó: level, hệ số EXP, những họ nguyên liệu có thể rơi và tier của món rơi.
/// Nhờ vậy CÙNG MỘT loại quái rơi đồ khác nhau tuỳ Scene: quái chỉ khai báo "rơi nguyên liệu với xác suất/số lượng này" (Enemy_Reward),
/// Scene chọn cụ thể rơi họ nào, tier nào.
/// - Level quái nằm trong [Min Level, Max Level]: Farming bắt đầu ở sàn, mỗi Rank tăng thêm, chạm trần thì đứng yên (Rank và modifier vẫn tiếp tục).
///   Enemy_Scene_Level đặt level cho quái lúc xuất hiện.
/// - Scene Boss Rush gắn với một Scene Farming (Boss Rush Of): mọi quái lấy level TRẦN của Scene Farming đó.
/// - Tier chính của món rơi = 1 + (level hiện tại - 1) / Levels Per Tier; mỗi lần rơi có thể lệch lên/xuống một bậc theo xác suất.
/// Một asset dùng chung được cho nhiều Scene cùng cấp.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Scene/Scene Rules", fileName = "Scene_Rules")]
public class Scene_Rules : ScriptableObject
{
    [Header("Cấp độ và EXP")]
    [Tooltip("Level SÀN: level quái ở Rank 1, đồng thời là cơ sở tính tier của món rơi.")]
    [FormerlySerializedAs("sceneLevel")]
    [SerializeField, Min(1)] private int minLevel = 1;

    [Tooltip("Level TRẦN: lên Rank (hoặc modifier cộng level) không đẩy quái vượt mức này. Bằng Min Level = level cố định.")]
    [SerializeField, Min(1)] private int maxLevel = 10;

    [Tooltip("Chỉ dùng cho Scene Boss Rush: kéo Scene_Rules của Scene Farming mà nó gắn vào. Mọi quái lấy level TRẦN của Scene đó, bỏ qua Min/Max Level ở trên. Trống = dùng Min/Max Level.")]
    [SerializeField] private Scene_Rules bossRushOf;

    [Tooltip("Nhân với EXP gốc của quái (Enemy_Reward) khi hạ quái trong Scene này.")]
    [SerializeField, Min(0f)] private float expMultiplier = 1f;

    [Tooltip("Nhân với Coin của quái trong Scene này.")]
    [SerializeField, Min(0f)] private float coinMultiplier = 1f;

    [Header("Độ mạnh quái (cân bằng theo Scene)")]
    [Tooltip("Phần trăm MÁU tối đa của mọi quái trong Scene này so với prefab (100 = giữ nguyên, 60 = còn 60%). Áp lúc quái xuất hiện, kể cả boss.")]
    [SerializeField, Min(1f)] private float enemyHealthPercent = 100f;

    [Tooltip("Phần trăm SÁT THƯƠNG của mọi quái trong Scene này so với prefab (100 = giữ nguyên, 50 = còn một nửa). Nhân vào mọi chỉ số tấn công (Physic/Magic/Fire/Cold/Lightning/Chaos).")]
    [SerializeField, Min(1f)] private float enemyDamagePercent = 100f;

    [Header("Nhịp ra quái riêng cho Scene này (ghi đè Encounter Profile, 0 = dùng số của Profile)")]
    [Tooltip("Số quái sống cùng lúc tối đa (Farming). 0 = dùng Max Alive của Encounter Profile.")]
    [SerializeField, Min(0)] private int maxAliveOverride = 0;

    [Tooltip("Giây giữa hai lần ra quái (Farming). 0 = dùng Spawn Interval của Encounter Profile.")]
    [SerializeField, Min(0f)] private float spawnIntervalOverride = 0f;

    [Tooltip("Số kill để gọi boss (Farming). 0 = dùng Kill Quota của Encounter Profile.")]
    [SerializeField, Min(0)] private int killQuotaOverride = 0;

    [Header("Trạng thái Scene (quái đã hạ có được nhớ không)")]
    [Tooltip("Bật: quái đã hạ (qua Enemy_Spawn_Point) được nhớ theo nhân vật, vào lại vẫn chưa hồi sinh cho tới khi Scene được reset. Tắt: mỗi lần vào là một lượt mới đầy quái.")]
    [SerializeField] private bool persistState = true;

    [Tooltip("Rời Scene quá số phút này thì lần vào sau Scene được reset (quái hồi sinh đầy đủ). 0 = không reset theo thời gian.")]
    [SerializeField, Min(0f)] private float resetAfterMinutes = 30f;

    [Tooltip("Hạ hết mọi điểm spawn rồi rời Scene thì lần vào sau là lượt mới (vòng farm: dọn sạch, ra, vào lại).")]
    [SerializeField] private bool resetWhenCleared = true;

    [Header("Hệ số rơi (không phải lúc nào quái chết cũng rớt đồ)")]
    [Tooltip("Nhân vào xác suất rơi của MỌI ô rơi trong Scene này (0.5 = rơi ít một nửa). Kết quả từng ô kẹp trong 0..100%.")]
    [SerializeField, Min(0f)] private float dropChanceMultiplier = 1f;

    [Tooltip("Nhân vào số lượng rơi trong Scene này.")]
    [SerializeField, Min(0f)] private float dropCountMultiplier = 1f;

    [Header("Trần phần thưởng từ modifier (phần khó không có trần)")]
    [Tooltip("Hệ số tối đa mà modifier đẩy được cho EXP / Coin / tỉ lệ rơi / số lượng rơi (3 = tối đa x3, tức +200%). Nhân với hệ số của Scene ở trên.")]
    [SerializeField, Min(1f)] private float maxRewardMultiplier = 3f;

    [Tooltip("Tier Offset tối đa mà modifier cộng được vào tier đồ rơi của Scene.")]
    [SerializeField, Min(0)] private int maxTierOffset = 2;

    [Tooltip("Hệ số riêng cho từng HẠNG quái (nhân thêm vào hệ số chung ở trên). Mặc định: boss rơi chắc hơn, nhiều hơn, thưởng nhiều hơn.")]
    [SerializeField] private List<Rank_Rule> rankRules = new List<Rank_Rule>
    {
        new Rank_Rule { rank = Enemy_Rank.Normal, dropChanceMultiplier = 1f, dropCountMultiplier = 1f, expMultiplier = 1f, coinMultiplier = 1f },
        new Rank_Rule { rank = Enemy_Rank.Boss, dropChanceMultiplier = 3f, dropCountMultiplier = 2f, expMultiplier = 5f, coinMultiplier = 5f },
    };

    [Header("Nguyên liệu rơi")]
    [Tooltip("Các họ nguyên liệu quái trong Scene có thể rơi. Trống = Scene này không rơi nguyên liệu theo quy chế.")]
    [SerializeField] private List<Scene_Family_Entry> materialFamilies = new List<Scene_Family_Entry>();

    [Tooltip("Bao nhiêu level Scene thì tier chính tăng 1 bậc. Ví dụ 10: Lv 1-10 = T1, Lv 11-20 = T2...")]
    [SerializeField, Min(1)] private int levelsPerTier = 10;

    [Tooltip("Xác suất một món rơi cao hơn tier chính 1 bậc (rơi may).")]
    [SerializeField, Range(0f, 1f)] private float higherTierChance = 0.1f;

    [Tooltip("Xác suất một món rơi thấp hơn tier chính 1 bậc. Còn lại rơi đúng tier chính.")]
    [SerializeField, Range(0f, 1f)] private float lowerTierChance = 0.15f;

    /// <summary>Level sàn của Scene. Boss Rush gắn với Scene Farming thì sàn = trần của Scene Farming.</summary>
    public int MinLevel => bossRushOf != null ? bossRushOf.OwnMaxLevel : OwnMinLevel;

    /// <summary>Level trần của Scene (không thấp hơn sàn).</summary>
    public int MaxLevel => bossRushOf != null ? bossRushOf.OwnMaxLevel : OwnMaxLevel;

    // Số khai báo trên chính asset này; chỉ tra một bậc nên gán vòng cũng không lặp vô hạn.
    private int OwnMinLevel => Mathf.Max(1, minLevel);
    private int OwnMaxLevel => Mathf.Max(OwnMinLevel, maxLevel);

    public float ExpMultiplier => expMultiplier;
    public float CoinMultiplier => coinMultiplier;
    public float EnemyHealthPercent => Mathf.Max(1f, enemyHealthPercent);
    public float EnemyDamagePercent => Mathf.Max(1f, enemyDamagePercent);
    public int MaxAliveOverride => maxAliveOverride;
    public float SpawnIntervalOverride => spawnIntervalOverride;
    public int KillQuotaOverride => killQuotaOverride;
    public bool PersistState => persistState;
    public float ResetAfterMinutes => resetAfterMinutes;
    public bool ResetWhenCleared => resetWhenCleared;
    public float DropChanceMultiplier => dropChanceMultiplier;
    public float DropCountMultiplier => dropCountMultiplier;
    public float MaxRewardMultiplier => Mathf.Max(1f, maxRewardMultiplier);
    public int MaxTierOffset => Mathf.Max(0, maxTierOffset);
    public IReadOnlyList<Scene_Family_Entry> MaterialFamilies => materialFamilies;
    public int LevelsPerTier => Mathf.Max(1, levelsPerTier);
    public float HigherTierChance => higherTierChance;
    public float LowerTierChance => lowerTierChance;

    /// <summary>Hệ số của một hạng quái; hạng chưa khai báo thì mọi hệ số bằng 1.</summary>
    public Rank_Rule GetRankRule(Enemy_Rank rank)
    {
        foreach (Rank_Rule rule in rankRules)
        {
            if (rule.rank == rank) return rule;
        }

        return Rank_Rule.Neutral(rank);
    }

    private void OnValidate()
    {
        if (maxLevel < minLevel) maxLevel = minLevel;
        if (bossRushOf == this)
        {
            Debug.LogWarning($"[{nameof(Scene_Rules)}] '{name}': Boss Rush Of không thể trỏ tới chính nó.", this);
            bossRushOf = null;
        }
    }
}
