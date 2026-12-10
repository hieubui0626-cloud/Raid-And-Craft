using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Vùng của Atlas: nhóm node trên World Map. Node Atlas thuộc vùng chỉ tác động lên các Scene của nhóm này.</summary>
[Serializable]
public class Atlas_Region
{
    public string id = "Region";
    public string displayName = "Region";
    [Tooltip("Id node trên World_Map_Layout thuộc vùng này.")]
    public List<string> mapNodeIds = new List<string>();
}

/// <summary>Một node của Atlas: mở bằng điểm Atlas, mang hiệu ứng lâu dài cho các Scene Instance.</summary>
[Serializable]
public class Atlas_Node
{
    [Tooltip("Khoá duy nhất (save/load, nút UI, node khác nối tới).")]
    public string id;
    public string displayName;
    [TextArea] public string description;

    [Tooltip("Các node nối với node này. Chỉ cần khai báo MỘT phía, hệ thống tự nối hai chiều.")]
    public List<string> neighborIds = new List<string>();

    [Tooltip("Điểm cho MỖI cấp (khi Cost Per Level trống).")]
    [Min(0)] public int unlockCost = 1;

    [Header("Cấp độ (Q5)")]
    [Tooltip("Số cấp tối đa. 1 = node thường (mở một lần).")]
    [Min(1)] public int maxLevel = 1;
    [Tooltip("Điểm riêng cho từng cấp (phần tử 0 = cấp 1). Trống hoặc thiếu = dùng Unlock Cost.")]
    public List<int> costPerLevel = new List<int>();
    [Tooltip("Hệ số tăng mỗi cấp: giá trị modifier ở cấp N = 1 + (N - 1) x Level Scale. Ví dụ 0.5: cấp 1..5 = x1, x1.5, x2, x2.5, x3.")]
    [Min(0f)] public float levelScale = 0.5f;

    /// <summary>Điểm để lên cấp 'level' (1 = mở node).</summary>
    public int CostOfLevel(int level)
    {
        int i = level - 1;
        return costPerLevel != null && i >= 0 && i < costPerLevel.Count ? Mathf.Max(0, costPerLevel[i]) : unlockCost;
    }

    /// <summary>Tổng điểm đã tiêu khi node ở cấp 'level' (node xuất phát: cấp 1 miễn phí).</summary>
    public int TotalCost(int level)
    {
        int total = 0;
        for (int l = isStart ? 2 : 1; l <= level; l++) total += CostOfLevel(l);
        return total;
    }

    /// <summary>Hệ số giá trị modifier ở cấp 'level' (0 = chưa mở).</summary>
    public float MagnitudeAt(int level) => level <= 0 ? 0f : 1f + (level - 1) * levelScale;

    [Tooltip("Node xuất phát: tự mở miễn phí, không gỡ được. Cần đúng một node.")]
    public bool isStart;

    [Header("Hiệu ứng")]
    [Tooltip("Modifier thêm vào Scene Instance (nguồn Atlas).")]
    public List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();
    [Tooltip("Vùng tác động (khớp Atlas_Region.id). Trống = toàn bản đồ.")]
    public string regionId;
}

/// <summary>
/// Bản đồ Atlas (S7, Create -> Raid And Craft -> Atlas Layout): node, đường nối, vùng. Chỉ là dữ liệu; node nào đã mở nằm ở Player_Atlas.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Atlas Layout", fileName = "Atlas_Layout")]
public class Atlas_Layout : ScriptableObject
{
    [SerializeField] private List<Atlas_Region> regions = new List<Atlas_Region>();
    [SerializeField] private List<Atlas_Node> nodes = new List<Atlas_Node>();

    private Dictionary<string, Atlas_Node> nodeById;
    private Dictionary<string, List<string>> adjacency;
    private Atlas_Node startNode;

    public IReadOnlyList<Atlas_Node> Nodes => nodes;
    public IReadOnlyList<Atlas_Region> Regions => regions;
    public Atlas_Node StartNode { get { EnsureBuilt(); return startNode; } }

    public bool TryGetNode(string id, out Atlas_Node node)
    {
        EnsureBuilt();
        node = null;
        return !string.IsNullOrEmpty(id) && nodeById.TryGetValue(id, out node);
    }

    public IReadOnlyList<string> GetNeighbors(string id)
    {
        EnsureBuilt();
        return !string.IsNullOrEmpty(id) && adjacency.TryGetValue(id, out List<string> list) ? list : (IReadOnlyList<string>)Array.Empty<string>();
    }

    public Atlas_Region GetRegion(string id) => string.IsNullOrEmpty(id) ? null : regions.Find(r => r != null && r.id == id);

    /// <summary>Node Atlas này có tác động lên node World Map mapNodeId không (không có vùng = mọi node).</summary>
    public bool AffectsMapNode(Atlas_Node node, string mapNodeId)
    {
        if (node == null) return false;
        if (string.IsNullOrEmpty(node.regionId)) return true;
        Atlas_Region region = GetRegion(node.regionId);
        return region != null && region.mapNodeIds.Contains(mapNodeId);
    }

    private void OnEnable() => Invalidate();

    private void OnValidate()
    {
        Invalidate();
        EnsureBuilt();
    }

    private void Invalidate()
    {
        nodeById = null;
        adjacency = null;
        startNode = null;
    }

    private void EnsureBuilt()
    {
        if (nodeById != null) return;

        nodeById = new Dictionary<string, Atlas_Node>();
        adjacency = new Dictionary<string, List<string>>();
        startNode = null;

        foreach (Atlas_Node node in nodes)
        {
            if (node == null || string.IsNullOrEmpty(node.id)) continue;
            if (!nodeById.TryAdd(node.id, node)) { Debug.LogWarning($"[{nameof(Atlas_Layout)}] Trùng node id '{node.id}'.", this); continue; }
            adjacency[node.id] = new List<string>();

            if (node.isStart)
            {
                if (startNode != null) Debug.LogWarning($"[{nameof(Atlas_Layout)}] Có hơn một node xuất phát ('{startNode.id}', '{node.id}').", this);
                else startNode = node;
            }

            if (!string.IsNullOrEmpty(node.regionId) && GetRegion(node.regionId) == null)
                Debug.LogWarning($"[{nameof(Atlas_Layout)}] Node '{node.id}' dùng vùng '{node.regionId}' không có trong Regions.", this);
        }

        foreach (Atlas_Node node in nodes)
        {
            if (node == null || string.IsNullOrEmpty(node.id) || !adjacency.ContainsKey(node.id)) continue;
            foreach (string other in node.neighborIds)
            {
                if (string.IsNullOrEmpty(other) || other == node.id) continue;
                if (!adjacency.ContainsKey(other)) { Debug.LogWarning($"[{nameof(Atlas_Layout)}] Node '{node.id}' nối tới '{other}' không có.", this); continue; }
                if (!adjacency[node.id].Contains(other)) adjacency[node.id].Add(other);
                if (!adjacency[other].Contains(node.id)) adjacency[other].Add(node.id);
            }
        }

        if (startNode == null && nodes.Count > 0) Debug.LogWarning($"[{nameof(Atlas_Layout)}] Chưa có node xuất phát (Is Start).", this);
    }
}
