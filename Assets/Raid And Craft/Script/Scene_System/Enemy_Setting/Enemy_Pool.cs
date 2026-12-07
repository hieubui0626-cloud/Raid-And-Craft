using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Các family đang dùng ở Rank hiện tại (1 family = không trộn). Family đầu tiên là family CHÍNH: boss lấy từ đây trước.
/// Creep: bốc family theo trọng số rồi bốc creep trong family đó.
/// </summary>
public class Enemy_Pool
{
    private readonly List<Enemy_Family_Entry> entries;

    public Enemy_Pool(List<Enemy_Family_Entry> entries) { this.entries = entries; }

    public IReadOnlyList<Enemy_Family_Entry> Entries => entries;
    public Enemy_Family Primary => entries.Count > 0 ? entries[0].family : null;
    public string DisplayName => entries.Count == 0 ? "-" : string.Join(" + ", entries.Select(e => e.family.DisplayName));

    public GameObject PickCreep()
    {
        float total = 0f;
        foreach (var e in entries) total += e.weight;
        float pick = Random.value * total;
        foreach (var e in entries)
        {
            if ((pick -= e.weight) < 0f) return e.family.PickCreep();
        }
        return entries.Count > 0 ? entries[entries.Count - 1].family.PickCreep() : null;
    }

    /// <summary>Family chứa prefab boss này (null nếu không thuộc family nào của pool).</summary>
    public Enemy_Family FindBossFamily(GameObject bossPrefab)
    {
        if (bossPrefab == null) return null;
        foreach (var e in entries)
        {
            if (e.family == null) continue;
            foreach (var b in e.family.Bosses) if (b.prefab == bossPrefab) return e.family;
        }
        return null;
    }

    public GameObject PickBoss(int rank)
    {
        foreach (var e in entries)
        {
            GameObject boss = e.family.PickBoss(rank);
            if (boss != null) return boss;
        }
        return null;
    }
}