using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Atlas của nhân vật (S7). Gắn lên PlayerPrefab cạnh Player_Map_Progress.
/// - Điểm Atlas = số Instance đã Complete + số lần hạ boss đầu tiên của mỗi family ở mỗi Scene (Boss_First_Kill_Store). Điểm đã tiêu = tổng Unlock Cost.
/// - Mở node kề node đã mở (TryUnlock). Gỡ node (TryRefund) hoàn điểm, chỉ khi các node còn lại vẫn nối với node xuất phát.
/// - Hiệu ứng: modifier nguồn Atlas cho Scene Instance hiện tại (theo vùng).
/// Player_Save lưu id node đã mở (RestoreUnlocked).
/// </summary>
[DisallowMultipleComponent]
public class Player_Atlas : MonoBehaviour
{
    [SerializeField] private Atlas_Layout layout;

    [Tooltip("Điểm cộng thêm để TEST (không lưu save). Chuột phải component -> Test: +1 / +5 điểm.")]
    [SerializeField, Min(0)] private int debugBonusPoints;

    private readonly HashSet<string> unlocked = new HashSet<string>();
    private Player_Map_Progress mapProgress;
    private static Player_Atlas active;

    public static Player_Atlas Active => active != null ? active : (active = FindFirstObjectByType<Player_Atlas>());
    public Atlas_Layout Layout => layout;
    public IEnumerable<string> UnlockedIds => unlocked;

    /// <summary>Bắn khi mở/gỡ node, nạp save hoặc điểm đổi. UI vẽ lại.</summary>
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
            foreach (string id in unlocked)
                if (layout.TryGetNode(id, out Atlas_Node n) && !n.isStart) spent += n.unlockCost;
            return spent;
        }
    }

    public int AvailablePoints => Mathf.Max(0, EarnedPoints - SpentPoints);

    // ------------------------------------------------------------------
    // TRẠNG THÁI NODE
    // ------------------------------------------------------------------

    public bool IsUnlocked(string id) => unlocked.Contains(id);

    /// <summary>Mở được ngay không (kề node đã mở, đủ điểm).</summary>
    public bool CanUnlock(string id, out string reason)
    {
        reason = string.Empty;
        if (layout == null || !layout.TryGetNode(id, out Atlas_Node node)) { reason = "Unknown node."; return false; }
        if (unlocked.Contains(id)) { reason = "Already allocated."; return false; }

        bool adjacent = false;
        foreach (string n in layout.GetNeighbors(id)) if (unlocked.Contains(n)) { adjacent = true; break; }
        if (!adjacent) { reason = "Must connect to an allocated node."; return false; }
        if (AvailablePoints < node.unlockCost) { reason = $"Needs {node.unlockCost} Atlas point(s)."; return false; }
        return true;
    }

    public bool TryUnlock(string id, out string reason)
    {
        if (!CanUnlock(id, out reason)) return false;
        unlocked.Add(id);
        Changed();
        return true;
    }

    /// <summary>Gỡ node, hoàn điểm. Không gỡ node xuất phát; không gỡ nếu làm đứt node khác khỏi node xuất phát.</summary>
    public bool TryRefund(string id, out string reason)
    {
        reason = string.Empty;
        if (layout == null || !layout.TryGetNode(id, out Atlas_Node node) || !unlocked.Contains(id)) { reason = "Not allocated."; return false; }
        if (node.isStart) { reason = "The start node cannot be removed."; return false; }

        unlocked.Remove(id);
        if (!AllConnected())
        {
            unlocked.Add(id);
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
                if (unlocked.Contains(n) && seen.Add(n)) queue.Enqueue(n);

        foreach (string id in unlocked) if (!seen.Contains(id)) return false;
        return true;
    }

    /// <summary>Player_Save gọi khi nạp. Id không còn trong layout bị bỏ.</summary>
    public void RestoreUnlocked(IEnumerable<string> ids)
    {
        unlocked.Clear();
        EnsureStart();
        if (ids != null && layout != null)
            foreach (string id in ids) if (layout.TryGetNode(id, out _)) unlocked.Add(id);
        Changed();
    }

    private void EnsureStart()
    {
        if (layout != null && layout.StartNode != null) unlocked.Add(layout.StartNode.id);
    }

    private void Changed()
    {
        ApplyEffects();
        OnChanged?.Invoke();
    }

    // ------------------------------------------------------------------
    // HIỆU ỨNG
    // ------------------------------------------------------------------

    /// <summary>Modifier Atlas cho node World Map mapNodeId (đã lọc theo vùng).</summary>
    public void CollectModifiers(string mapNodeId, List<Scene_Rule_Modifier> into)
    {
        if (layout == null) return;
        foreach (string id in unlocked)
        {
            if (!layout.TryGetNode(id, out Atlas_Node n) || !layout.AffectsMapNode(n, mapNodeId)) continue;
            foreach (Scene_Rule_Modifier m in n.modifiers) if (m != null) into.Add(m);
        }
    }

    /// <summary>Áp lại hiệu ứng: modifier Atlas cho Scene Instance hiện tại.</summary>
    public void ApplyEffects()
    {
        Scene_Info info = Scene_Info.Active;
        if (info == null) return;

        Map_Node_Data current = mapProgress != null ? mapProgress.CurrentNode : null;
        var mods = new List<Scene_Rule_Modifier>();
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
