using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Điều kiện mặc CHUNG theo Tier (ví dụ Tier 3 luôn cần Level 20), cộng với điều kiện riêng của từng món.
/// Tier không có dòng riêng dùng dòng có Tier cao nhất không vượt quá; thấp hơn dòng đầu thì không có điều kiện chung.
/// Gán vào ô 'Tier Requirements' của Character_Equipment (Player). Tạo asset: Create -> Raid And Craft -> Items -> Equip Tier Requirements.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Equip Tier Requirements", fileName = "Equip_Tier_Requirements")]
public class Equip_Tier_Requirement_Table : ScriptableObject
{
    [Serializable]
    public class Row
    {
        [Min(1)] public int tier = 1;
        public List<Equip_Requirement> requirements = new List<Equip_Requirement>();
    }

    [SerializeField] private List<Row> rows = new List<Row>();

    private static readonly List<Equip_Requirement> Empty = new List<Equip_Requirement>();

    public IReadOnlyList<Equip_Requirement> GetRequirements(int tier)
    {
        Row best = null;
        foreach (Row row in rows)
        {
            if (row == null || row.tier > tier) continue;
            if (best == null || row.tier > best.tier) best = row;
        }
        return best != null ? best.requirements : Empty;
    }
}
