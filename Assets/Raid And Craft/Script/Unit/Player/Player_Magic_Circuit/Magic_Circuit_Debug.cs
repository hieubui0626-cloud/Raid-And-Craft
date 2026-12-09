using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// DEBUG Magic Circuit (gắn lên Player, cùng Magic_Circuit). Chỉ để thử, xoá/tắt khi build thật.
/// - Phím Add Points Key (mặc định F7) hoặc chuột phải component -> "Debug: Cộng điểm": +Points Per Press điểm Circuit.
///   Điểm debug KHÔNG lưu save (tải lại thì mất; node đã mở vẫn được lưu nên có thể thiếu điểm -> cộng lại).
/// - Phím Give Items Key (mặc định F8) hoặc "Debug: Nhận Rune": thêm toàn bộ danh sách Items vào Inventory.
/// - "Debug: Mở toàn bộ node" (chỉ ContextMenu): cộng đủ điểm rồi mở hết node.
/// </summary>
[DisallowMultipleComponent]
public class Magic_Circuit_Debug : MonoBehaviour
{
    [Serializable]
    public struct Debug_Item
    {
        public Item_Data item;
        [Min(1)] public int count;
    }

    [SerializeField] private bool enableHotkeys = true;
    [SerializeField] private Key addPointsKey = Key.F7;
    [SerializeField] private Key giveItemsKey = Key.F8;
    [SerializeField, Min(1)] private int pointsPerPress = 10;

    [Tooltip("Vật phẩm nhận khi bấm Give Items (Rune chỉ số, Skill Rune...).")]
    [SerializeField] private List<Debug_Item> items = new List<Debug_Item>();

    private Player_Circuit_Points points;
    private Magic_Circuit circuit;
    private Inventory inventory;

    private void Awake()
    {
        points = GetComponent<Player_Circuit_Points>();
        circuit = GetComponent<Magic_Circuit>();
        inventory = GetComponent<Inventory>();
    }

    private void Update()
    {
        if (!enableHotkeys || Keyboard.current == null) return;
        if (Keyboard.current[addPointsKey].wasPressedThisFrame) AddPoints();
        if (Keyboard.current[giveItemsKey].wasPressedThisFrame) GiveItems();
    }

    [ContextMenu("Debug: Cộng điểm Circuit")]
    public void AddPoints()
    {
        if (points == null) return;
        points.AddDebugPoints(pointsPerPress);
        Debug.Log($"[{nameof(Magic_Circuit_Debug)}] +{pointsPerPress} điểm Circuit (còn {points.AvailablePoints} / {points.TotalPoints}).", this);
    }

    [ContextMenu("Debug: Nhận Rune")]
    public void GiveItems()
    {
        if (inventory == null) return;
        foreach (Debug_Item entry in items)
        {
            if (entry.item == null) continue;
            int left = inventory.Add(entry.item, Mathf.Max(1, entry.count));
            if (left > 0) Debug.LogWarning($"[{nameof(Magic_Circuit_Debug)}] Inventory đầy: thiếu {left} '{entry.item.DisplayName}'.", this);
        }
        Debug.Log($"[{nameof(Magic_Circuit_Debug)}] Đã thêm {items.Count} loại vật phẩm vào Inventory.", this);
    }

    [ContextMenu("Debug: Mở toàn bộ node")]
    public void UnlockAll()
    {
        if (circuit == null || points == null || circuit.Layout == null) return;

        int cost = 0;
        foreach (Circuit_Node n in circuit.Layout.Nodes) if (n != null && !circuit.IsUnlocked(n.id)) cost += n.unlockCost;
        if (points.AvailablePoints < cost) points.AddDebugPoints(cost - points.AvailablePoints);

        // Mở lan dần từ node đã mở cho tới khi không mở thêm được.
        bool progress = true;
        while (progress)
        {
            progress = false;
            foreach (Circuit_Node n in circuit.Layout.Nodes)
                if (n != null && circuit.TryUnlock(n.id)) progress = true;
        }
        Debug.Log($"[{nameof(Magic_Circuit_Debug)}] Đã mở {circuit.UnlockedCount} node.", this);
    }
}
