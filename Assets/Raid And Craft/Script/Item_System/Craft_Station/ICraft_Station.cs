using UnityEngine;

/// <summary>
/// Nguồn mở Craft_UI: NPC (Npc_Craft) hoặc chính Player (Player_Craft, phím N ở vùng an toàn).
/// Cung cấp dữ liệu Craft/Forge và điều kiện để bảng còn mở.
/// </summary>
public interface ICraft_Station
{
    /// <summary>Tiêu đề bảng (tên NPC hoặc "Crafting").</summary>
    string StationName { get; }
    Recipe_Database Recipes { get; }
    Affix_Database AffixDatabase { get; }
    int TableColumns { get; }
    int TableRows { get; }
    /// <summary>Cạnh một ô; 0 = theo Cell Size của Inventory_UI.</summary>
    float CellSize { get; }

    /// <summary>False thì Craft_UI tự đóng (NPC: đi quá xa; Player: rời Town / vùng an toàn).</summary>
    bool IsUsableBy(Transform player);
}
