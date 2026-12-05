using UnityEngine;

public enum Scene_Spawn_Mode { BossRush = 0, Farming = 1 }

/// <summary>Nhịp spawn của Farming, dùng chung nhiều Scene (Create -> Raid And Craft -> Encounter Profile).</summary>
[CreateAssetMenu(menuName = "Raid And Craft/Encounter Profile", fileName = "Encounter_Profile")]
public class Encounter_Profile : ScriptableObject
{
    [SerializeField, Min(1)] private int maxAlive = 8;
    [SerializeField, Min(0.05f)] private float spawnInterval = 1.5f;
    [Tooltip("Số kill để gọi boss (S3).")]
    [SerializeField, Min(1)] private int killQuota = 30;
    [Tooltip("Bán kính quanh điểm neo để chọn vị trí trên NavMesh.")]
    [SerializeField, Min(0f)] private float anchorRadius = 4f;
    [Tooltip("Không spawn gần Player hơn khoảng này (mét).")]
    [SerializeField, Min(0f)] private float minPlayerDistance = 8f;

    public float AnchorRadius => anchorRadius;
    public float MinPlayerDistance => minPlayerDistance;

    public int MaxAlive(Scene_Rule_Values v) => Mathf.Max(1, Mathf.RoundToInt(maxAlive * (v != null ? v.MaxAliveMultiplier : 1f)));
    public float SpawnInterval(Scene_Rule_Values v) => Mathf.Max(0.05f, spawnInterval * (v != null ? v.SpawnIntervalMultiplier : 1f));
    public int KillQuota(Scene_Rule_Values v) => Mathf.Max(1, Mathf.RoundToInt(killQuota * (v != null ? v.KillQuotaMultiplier : 1f)));
}