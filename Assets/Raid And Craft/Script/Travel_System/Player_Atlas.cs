using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Atlas của nhân vật (S7, Q5 nhiều cấp). Gắn lên PlayerPrefab cạnh Player_Map_Progress.
/// - Điểm Atlas = số Instance đã Complete + số lần hạ boss đầu tiên của mỗi family ở mỗi Scene (Boss_First_Kill_Store). Điểm đã tiêu = tổng cost các cấp.
/// - Mỗi node có Max Level cấp. Chuột trái lên 1 cấp (cấp 1 = mở, phải kề node đã mở). Chuột phải hạ 1 cấp, hoàn điểm;
///   hạ về 0 (gỡ node) chỉ khi các node còn lại vẫn nối với node xuất phát. Node xuất phát luôn ít nhất cấp 1.
/// - Hiệu ứng: modifier của node, giá trị x (1 + (cấp - 1) x Level Scale), cho Scene Instance hiện tại (theo vùng).
/// Player_Save lưu id + cấp node (RestoreUnlocked).
/// </summary>
[DisallowMultipleComponent]
public class Player_Atlas : MonoBehaviour
{
    [SerializeField] private Atlas_Layout layout;

    [Tooltip("Điểm cộng thêm để TEST (không lưu save). Chuột phải component -> Test: +1 / +5 điểm.")]
    [SerializeField, Min(0)] private int debugBonusPoints;

    // id node -> cấp (>= 1). Không có trong dict = chưa mở.
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private Player_Map_Progress mapProgress;
    private static Player_Atlas active;

    public static Player_Atlas Active => active != null ? active : (active = FindFirstObjectByType<Player_Atlas>());
    public Atlas_Layout Layout => layout;
    public IEnumerable<string> UnlockedIds => levels.Keys;

    /// <summary>Bắn khi lên/hạ cấp node, nạp save hoặc điểm đổi. UI vẽ lại.</summary>
    public event Action OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Awake()
    {
        active = this;
        mapProgress = GetComponent<Player_Map_Progress>();
        EnsureStart();
    }

    private void OnEnable() { if (mapProgress != null) mapProgress.OnChanged += HandleMapChanged; }
    private void OnDisable() { if (mapProgress != null) mapProgress.OnChanged -= HandleMapChanged; }
    private void OnDestroy() { if (active == this) active = null; }

    private void Start() => ApplyEffects();

    private void HandleMapChanged() => OnChanged?.Invoke();

    // ------------------------------------------------------------------
    // ĐIỂM
    // ------------------------------------------------------------------

    public int EarnedPoints
    {
        get
        {
            int completed = 0;
            if (mapProgress != null) foreach (string _ in mapProgress.CompletedNodeIds) completed++;
            return completed + Boss_First_Kill_Store.Count + debugBonusPoints;
        }
    }

    public int SpentPoints
    {
        get
        {
            int spent = 0;
            if (layout == null) return 0;
            foreach (KeyValuePair<string, int> p in levels)
                if (layout.TryGetNode(p.Key, out Atlas_Node n)) spent += n.TotalCost(p.Value);
            return spent;
        }
    }

    public int AvailablePoints => Mathf.Max(0, EarnedPoints - SpentPoints);

    // ------------------------------------------------------------------
    // TRẠNG THÁI NODE
    // ------------------------------------------------------------------

    public bool IsUnlocked(string id) => !string.IsNullOrEmpty(id) && levels.ContainsKey(id);

    /// <summary>Cấp hiện tại (0 = chưa mở).</summary>
    public int GetLevel(string id) => !string.IsNullOrEmpty(id) && levels.TryGetValue(id, out int l) ? l : 0;

    /// <summary>Đã đạt cấp tối đa.</summary>
    public bool IsMaxed(string id) => layout != null && layout.TryGetNode(id, out Atlas_Node n) && GetLevel(id) >= n.maxLevel;

    /// <summary>Lên thêm 1 cấp được ngay không (cấp 1: phải kề node đã mở; đủ điểm; chưa tối đa).</summary>
    public bool CanUnlock(string id, out string reason)
    {
        reason = string.Empty;
        if (layout == null || !layout.TryGetNode(id, out Atlas_Node node)) { reason = "Unknown node."; return false; }

        int level = GetLevel(id);
        if (level >= node.maxLevel) { reason = node.maxLevel > 1 ? "Already at max level." : "Already allocated."; return false; }

        if (level == 0)
        {
            bool adjacent = false;
            foreach (string n in layout.GetNeighbors(id)) if (levels.ContainsKey(n)) { adjacent = true; break; }
            if (!adjacent) { reason = "Must connect to an allocated node."; return false; }
        }

        int cost = node.CostOfLevel(level + 1);
        if (AvailablePoints < cost) { reason = $"Needs {cost} Atlas point(s)."; return false; }
        return true;
    }

    /// <summary>Lên 1 cấp (cấp 1 = mở node).</summary>
    public bool TryUnlock(string id, out string reason)
    {
        if (!CanUnlock(id, out reason)) return false;
        levels[id] = GetLevel(id) + 1;
        Changed();
        return true;
    }

    /// <summary>Hạ 1 cấp, hoàn điểm. Node xuất phát không hạ dưới cấp 1; hạ về 0 thì không được làm đứt node khác khỏi node xuất phát.</summary>
    public bool TryRefund(string id, out string reason)
    {
        reason = string.Empty;
        if (layout == null || !layout.TryGetNode(id, out Atlas_Node node) || !levels.TryGetValue(id, out int level)) { reason = "Not allocated."; return false; }

        if (level > 1)
        {
            levels[id] = level - 1;
            Changed();
            return true;
        }

        if (node.isStart) { reason = "The start node cannot be removed."; return false; }

        levels.Remove(id);
        if (!AllConnected())
        {
            levels[id] = level;
            reason = "Other nodes depend on this one.";
            return false;
        }

        Changed();
        return true;
    }

    private bool AllConnected()
    {
        Atlas_Node start = layout.StartNode;
        if (start == null) return true;

        var seen = new HashSet<string> { start.id };
        var queue = new Queue<string>();
        queue.Enqueue(start.id);
        while (queue.Count > 0)
            foreach (string n in layout.GetNeighbors(queue.Dequeue()))
                if (levels.ContainsKey(n) && seen.Add(n)) queue.Enqueue(n);

        foreach (string id in levels.Keys) if (!seen.Contains(id)) return false;
        return true;
    }

    /// <summary>
    /// Player_Save gọi khi nạp. lvls cùng thứ tự với ids; thiếu (save cũ) = cấp 1. Id không còn trong layout bị bỏ; cấp kẹp theo Max Level.
    /// </summary>
    public void RestoreUnlocked(IList<string> ids, IList<int> lvls = null)
    {
        levels.Clear();
        EnsureStart();
        if (ids != null && layout != null)
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!layout.TryGetNode(id, out Atlas_Node node)) continue;
                int level = lvls != null && i < lvls.Count ? lvls[i] : 1;
                levels[id] = Mathf.Clamp(level, 1, node.maxLevel);
            }
        Changed();
    }

    private void EnsureStart()
    {
        if (layout != null && layout.StartNode != null && !levels.ContainsKey(layout.StartNode.id)) levels[layout.StartNode.id] = 1;
    }

    private void Changed()
    {
        ApplyEffects();
        OnChanged?.Invoke();
    }

    // ------------------------------------------------------------------
    // HIỆU ỨNG
    // ------------------------------------------------------------------

    /// <summary>Modifier Atlas cho node World Map mapNodeId (đã lọc theo vùng), kèm hệ số theo cấp node.</summary>
    public void CollectModifiers(string mapNodeId, List<KeyValuePair<Scene_Rule_Modifier, float>> into)
    {
        if (layout == null) return;
        foreach (KeyValuePair<string, int> p in levels)
        {
            if (!layout.TryGetNode(p.Key, out Atlas_Node n) || !layout.AffectsMapNode(n, mapNodeId)) continue;
            float magnitude = n.MagnitudeAt(p.Value);
            foreach (Scene_Rule_Modifier m in n.modifiers)
                if (m != null) into.Add(new KeyValuePair<Scene_Rule_Modifier, float>(m, magnitude));
        }
    }

    /// <summary>Áp lại hiệu ứng: modifier Atlas cho Scene Instance hiện tại.</summary>
    public void ApplyEffects()
    {
        Scene_Info info = Scene_Info.Active;
        if (info == null) return;

        Map_Node_Data current = mapProgress != null ? mapProgress.CurrentNode : null;
        var mods = new List<KeyValuePair<Scene_Rule_Modifier, float>>();
        if (current != null && current.type == Map_Node_Type.Instance) CollectModifiers(current.id, mods);
        info.SetModifiers(mods, Scene_Modifier_Source.Atlas);
    }

    /// <summary>Cộng điểm test (không lưu save). Có thể nối vào nút debug.</summary>
    public void AddDebugPoints(int amount)
    {
        debugBonusPoints = Mathf.Max(0, debugBonusPoints + amount);
        OnChanged?.Invoke();
    }

#if UNITY_EDITOR
    [ContextMenu("Test: +1 điểm Atlas")] private void DebugAdd1() => AddDebugPoints(1);
    [ContextMenu("Test: +5 điểm Atlas")] private void DebugAdd5() => AddDebugPoints(5);
    [ContextMenu("Test: xoá điểm test")] private void DebugClear() => AddDebugPoints(-debugBonusPoints);

    private void OnValidate() { if (Application.isPlaying) OnChanged?.Invoke(); }
#endif
}
