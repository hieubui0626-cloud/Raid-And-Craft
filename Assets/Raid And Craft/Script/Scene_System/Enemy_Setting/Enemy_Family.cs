using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public struct Enemy_Creep_Entry { public GameObject prefab; [Min(0f)] public float weight; }
[Serializable] public struct Enemy_Boss_Entry { public GameObject prefab; [Min(0f)] public float weight; [Min(1)] public int minRank; }
[Serializable] public struct Enemy_Family_Entry { public Enemy_Family family; [Min(0f)] public float weight; }

/// <summary>Một nhóm quái theo chủ đề (Create -> Raid And Craft -> Enemy Family): creep + boss. Weight = 0 là bị bỏ qua.</summary>
[CreateAssetMenu(menuName = "Raid And Craft/Enemy Family", fileName = "Enemy_Family")]
public class Enemy_Family : ScriptableObject
{
    [Tooltip("Id ổn định để lưu. Trống = tên asset.")]
    [SerializeField] private string familyId;
    [SerializeField] private string displayName = "Family";
    [SerializeField] private List<Enemy_Creep_Entry> creeps = new List<Enemy_Creep_Entry>();
    [SerializeField] private List<Enemy_Boss_Entry> bosses = new List<Enemy_Boss_Entry>();

    public string FamilyId => string.IsNullOrEmpty(familyId) ? name : familyId;
    public string DisplayName => displayName;
    public IReadOnlyList<Enemy_Creep_Entry> Creeps => creeps;
    public IReadOnlyList<Enemy_Boss_Entry> Bosses => bosses;

    public GameObject PickCreep()
    {
        float total = 0f;
        foreach (var c in creeps) if (c.prefab != null && c.weight > 0f) total += c.weight;
        if (total <= 0f) return null;

        float pick = UnityEngine.Random.value * total;
        GameObject last = null;
        foreach (var c in creeps)
        {
            if (c.prefab == null || c.weight <= 0f) continue;
            last = c.prefab;
            if ((pick -= c.weight) < 0f) return c.prefab;
        }
        return last;
    }

    /// <summary>Bốc boss có MinRank <= rank theo trọng số. Không có boss nào đủ điều kiện thì lấy boss có MinRank thấp nhất.</summary>
    public GameObject PickBoss(int rank)
    {
        float total = 0f;
        Enemy_Boss_Entry? lowest = null;
        foreach (var b in bosses)
        {
            if (b.prefab == null || b.weight <= 0f) continue;
            if (b.minRank <= rank) total += b.weight;
            if (lowest == null || b.minRank < lowest.Value.minRank) lowest = b;
        }

        if (total <= 0f) return lowest?.prefab;

        float pick = UnityEngine.Random.value * total;
        GameObject last = null;
        foreach (var b in bosses)
        {
            if (b.prefab == null || b.weight <= 0f || b.minRank > rank) continue;
            last = b.prefab;
            if ((pick -= b.weight) < 0f) return b.prefab;
        }
        return last;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        foreach (var c in creeps) if (c.prefab != null && c.weight <= 0f) Debug.LogWarning($"{name}: creep '{c.prefab.name}' có Weight = 0 nên không bao giờ spawn.", this);
        foreach (var b in bosses) if (b.prefab != null && b.weight <= 0f) Debug.LogWarning($"{name}: boss '{b.prefab.name}' có Weight = 0 nên không bao giờ spawn.", this);
    }
#endif
}