using UnityEngine;

public enum Scene_Spawn_Mode { BossRush = 0, Farming = 1 }

/// <summary>Nhịp spawn của Farming, dùng chung nhiều Scene (Create -> RAC -> Scene -> Encounter Profile).</summary>
[CreateAssetMenu(menuName = "RAC/Scene/Encounter Profile", fileName = "Encounter_Profile")]
public class Encounter_Profile : ScriptableObject
{
    [SerializeField, Min(1)] private int maxAlive = 8;
    [SerializeField, Min(0.05f)] private float spawnInterval = 1.5f;
    [Tooltip("Số kill để gọi boss.")]
    [SerializeField, Min(1)] private int killQuota = 30;
    [Tooltip("Bán kính quanh điểm neo để chọn vị trí trên NavMesh.")]
    [SerializeField, Min(0f)] private float anchorRadius = 4f;
    [Tooltip("Không spawn gần Player hơn khoảng này (mét).")]
    [SerializeField, Min(0f)] private float minPlayerDistance = 8f;

    [Header("Boss và Rank")]
    [Tooltip("Ngừng spawn creep mới trong lúc đánh boss.")]
    [SerializeField] private bool pauseCreepsDuringBoss = true;
    [Tooltip("Giây chờ từ lúc đủ kill tới lúc boss xuất hiện.")]
    [SerializeField, Min(0f)] private float bossSpawnDelay = 1.5f;
    [Tooltip("Mỗi Rank tăng bao nhiêu level Scene (0 = không tăng, độ khó chỉ đến từ modifier).")]
    [SerializeField, Min(0)] private int levelsPerRank = 1;

    public float AnchorRadius => anchorRadius;
    public float MinPlayerDistance => minPlayerDistance;
    public bool PauseCreepsDuringBoss => pauseCreepsDuringBoss;
    public float BossSpawnDelay => bossSpawnDelay;
    public int LevelsPerRank => levelsPerRank;

    public int MaxAlive(Scene_Rule_Values v) => Mathf.Max(1, Mathf.RoundToInt(Pick(maxAlive, v?.Base.MaxAliveOverride ?? 0) * (v != null ? v.MaxAliveMultiplier : 1f)));
    public float SpawnInterval(Scene_Rule_Values v) => Mathf.Max(0.05f, Pick(spawnInterval, v?.Base.SpawnIntervalOverride ?? 0f) * (v != null ? v.SpawnIntervalMultiplier : 1f));
    public int KillQuota(Scene_Rule_Values v) => Mathf.Max(1, Mathf.RoundToInt(Pick(killQuota, v?.Base.KillQuotaOverride ?? 0) * (v != null ? v.KillQuotaMultiplier : 1f)));

    // Scene_Rules ghi đè riêng (> 0) thắng số chung của Profile.
    private static float Pick(float profileValue, float sceneOverride) => sceneOverride > 0f ? sceneOverride : profileValue;
}
