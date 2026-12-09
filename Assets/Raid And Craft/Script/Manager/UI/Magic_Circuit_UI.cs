using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Canvas Magic Circuit (phím Panel_Hotkey.MagicCircuit = V, Esc đóng). Cấu trúc giống Atlas_UI:
/// Panel Root (bật/tắt) > Viewport (RectMask2D) > Content (nền + mọi nút node có Magic_Circuit_Node_View).
/// - Nút node: tự vẽ (điền Node Id) HOẶC kéo Node Prefab vào: Content chưa có nút nào thì script sinh nút tại Circuit_Node.position.
/// - Đường nối: tự vẽ giữa các nút theo Layout (tắt Auto Lines nếu bạn tự vẽ).
/// - Node là ô chứa Rune / Skill Rune: cầm Rune từ Inventory (mở cùng lúc phím B) rồi click vào node. Xem Magic_Circuit_Node_View.
/// - Bảng tổng chỉ số (Stats Text): cộng dồn mọi Rune đang lắp (đã nhân hệ số zone) + skill từ Skill Rune.
/// Đặt lên object LUÔN BẬT.
/// </summary>
[DisallowMultipleComponent]
public class Magic_Circuit_UI : MonoBehaviour
{
    public static Magic_Circuit_UI Instance { get; private set; }

    /// <summary>Panel đang mở (Inventory_UI dùng cho Ctrl + click lắp nhanh).</summary>
    public static bool IsShowing => Instance != null && Instance.IsOpen;

    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform content;
    [SerializeField] private Button closeButton;

    [Header("Chữ (không bắt buộc)")]
    [Tooltip("Ví dụ \"Circuit Points: 3 / 10\".")]
    [SerializeField] private TMP_Text pointsText;
    [Tooltip("Báo lý do không mở / lắp / gỡ được.")]
    [SerializeField] private TMP_Text messageText;
    [Tooltip("Bảng tổng chỉ số đến từ Magic Circuit (rich text). Nên đặt trong ScrollRect nếu dài.")]
    [SerializeField] private TMP_Text statsText;

    [Header("Tự sinh nút node (không bắt buộc)")]
    [Tooltip("Prefab có Magic_Circuit_Node_View. Content chưa có nút nào thì sinh một nút cho mỗi node tại Circuit_Node.position. " +
             "Để trống: script tự tạo nút vuông đơn giản (to theo số ô).")]
    [SerializeField] private Magic_Circuit_Node_View nodePrefab;
    [Tooltip("Cạnh nút tự tạo cho node 1 ô; mỗi ô thêm cộng Size Per Socket.")]
    [SerializeField, Min(8f)] private float defaultNodeSize = 44f;
    [SerializeField, Min(0f)] private float sizePerSocket = 14f;
    [Tooltip("Khi tự sinh nút: nới Content cho vừa toàn bộ Layout (cộng lề này mỗi cạnh).")]
    [SerializeField, Min(0f)] private float contentPadding = 150f;
    [Tooltip("Nhân Circuit_Node.position khi sinh nút (đơn vị Canvas).")]
    [SerializeField, Min(0.01f)] private float positionScale = 1f;

    [Header("Đường nối")]
    [SerializeField] private bool autoLines = true;
    [SerializeField, Min(1f)] private float lineWidth = 6f;
    [SerializeField] private Color lineLocked = new Color(0.3f, 0.3f, 0.33f, 0.8f);
    [SerializeField] private Color lineAvailable = new Color(0.55f, 0.8f, 1f, 0.8f);
    [SerializeField] private Color lineUnlocked = new Color(1f, 0.85f, 0.35f, 1f);

    [Header("Pan / Zoom")]
    [SerializeField, Min(0.05f)] private float minZoom = 0.5f;
    [SerializeField, Min(0.05f)] private float maxZoom = 2f;
    [SerializeField, Min(0.05f)] private float openZoom = 1f;

    private struct Line
    {
        public string A;
        public string B;
        public Image Image;
    }

    private Magic_Circuit circuit;
    private Player_Circuit_Points points;
    private Map_Pan_Zoom panZoom;
    private readonly Dictionary<string, Magic_Circuit_Node_View> views = new Dictionary<string, Magic_Circuit_Node_View>();
    private readonly List<Line> lines = new List<Line>();
    private RectTransform lineRoot;
    private Magic_Circuit_Layout builtFor;

    private readonly StringBuilder sb = new StringBuilder();
    private readonly List<Skill_Data> skillBuffer = new List<Skill_Data>();
    private readonly List<Item_Data> otherBuffer = new List<Item_Data>();

    // Đổi vật phẩm đang cầm -> vẽ lại viền sáng.
    private Item_Data lastHeldItem;
    private int lastHeldCount;

    public bool IsOpen => panelRoot != null && panelRoot.gameObject.activeInHierarchy;

    // Script nằm trong chính Panel Root (bị tắt theo panel): mở/đóng qua OnEnable/OnDisable.
    private bool insidePanel;

    // ------------------------------------------------------------------
    // VÒNG ĐỜI
    // ------------------------------------------------------------------

    private void Awake()
    {
        if (panelRoot == null || viewport == null || content == null)
        {
            Debug.LogError($"[{nameof(Magic_Circuit_UI)}] Chưa kéo đủ Panel Root / Viewport / Content.", this);
            enabled = false;
            return;
        }

        Instance = this;

        panZoom = viewport.GetComponent<Map_Pan_Zoom>();
        if (panZoom == null) panZoom = viewport.gameObject.AddComponent<Map_Pan_Zoom>();
        panZoom.Configure(content, minZoom, maxZoom);

        if (closeButton != null) closeButton.onClick.AddListener(Close);

        insidePanel = transform.IsChildOf(panelRoot);
        if (!insidePanel) panelRoot.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        // Panel được bật từ chỗ khác (nút UI, Panel_Hotkey_Toggle) hoặc script nằm trong panel.
        if (panZoom != null && IsOpen && circuit == null) Attach();
    }

    private void OnDisable()
    {
        if (insidePanel) Detach();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        Input_Manager input = Input_Manager.Instance;
        // Script nằm trong panel: phím V do Panel_Hotkey_Toggle (object luôn bật) lo, ở đây bỏ qua để không bật/tắt hai lần.
        bool hotkey = !insidePanel && input != null && input.IsPanelHotkeyPressed(Panel_Hotkey.MagicCircuit);

        if (IsOpen && circuit == null) Attach(); // Panel vừa được bật từ chỗ khác.

        if (IsOpen)
        {
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (hotkey || esc) { Close(); return; }

            Grid_Placement held = Item_Drag_Controller.IsHoldingItem ? Item_Drag_Controller.Instance.Held : default;
            if (held.Item != lastHeldItem || held.Count != lastHeldCount) Refresh();
        }
        else if (hotkey) Open();
    }

    public void Toggle() { if (IsOpen) Close(); else Open(); }

    public void Open()
    {
        panelRoot.gameObject.SetActive(true);
        if (circuit == null) Attach();
    }

    public void Close()
    {
        Detach();
        if (panelRoot != null) panelRoot.gameObject.SetActive(false);
    }

    // Nối với Magic_Circuit của Player, dựng nút (lần đầu) và vẽ.
    private bool attaching;
    private bool warnedMissing;
    private void Attach()
    {
        if (attaching) return;
        attaching = true;
        try
        {
            Unsubscribe();
            circuit = FindFirstObjectByType<Magic_Circuit>();
            if (circuit == null || circuit.Layout == null || !circuit.enabled)
            {
                if (!warnedMissing) Debug.LogWarning($"[{nameof(Magic_Circuit_UI)}] Không tìm thấy Magic_Circuit (hoặc thiếu Layout) trên Player.", this);
                warnedMissing = true;
                circuit = null;
                return;
            }

            points = circuit.Points;
            circuit.OnCircuitChanged += Refresh;
            if (points != null) points.OnPointsChanged += Refresh;

            SetMessage(string.Empty);
            if (builtFor != circuit.Layout) BuildViews(circuit.Layout);
            Refresh();
            panZoom.ResetView(openZoom);
        }
        finally { attaching = false; }
    }

    private void Detach()
    {
        Unsubscribe();
        Item_Tooltip_UI.HideIfExists();
        Item_Drag_Controller.ReturnHeldIfAny(); // Rune nhấc khỏi node còn trên con trỏ: trả về Inventory.
    }

    private void Unsubscribe()
    {
        if (circuit != null) circuit.OnCircuitChanged -= Refresh;
        if (points != null) points.OnPointsChanged -= Refresh;
        circuit = null;
        points = null;
    }

    // ------------------------------------------------------------------
    // DỰNG NÚT + ĐƯỜNG NỐI
    // ------------------------------------------------------------------

    private void BuildViews(Magic_Circuit_Layout layout)
    {
        builtFor = layout;
        views.Clear();

        Magic_Circuit_Node_View[] existing = content.GetComponentsInChildren<Magic_Circuit_Node_View>(true);
        if (existing.Length == 0)
        {
            Vector2 extent = Vector2.zero;
            foreach (Circuit_Node node in layout.Nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.id)) continue;
                Magic_Circuit_Node_View v = nodePrefab != null ? Instantiate(nodePrefab, content) : CreateDefaultNode(node);
                v.name = "Node_" + node.id;
                v.SetNodeId(node.id);
                v.SetSocketCount(node.socketCount);
                Vector2 pos = node.position * positionScale;
                v.Rect.anchoredPosition = pos;
                extent = Vector2.Max(extent, new Vector2(Mathf.Abs(pos.x), Mathf.Abs(pos.y)));
            }
            existing = content.GetComponentsInChildren<Magic_Circuit_Node_View>(true);

            // Content phải đủ to để kéo xem hết bản đồ (Map_Pan_Zoom kẹp theo kích thước Content).
            Vector2 need = (extent + Vector2.one * contentPadding) * 2f;
            content.sizeDelta = Vector2.Max(content.sizeDelta, need);
        }

        foreach (Magic_Circuit_Node_View v in existing)
        {
            if (v == null) continue;
            if (!layout.TryGetNode(v.NodeId, out _))
            {
                Debug.LogWarning($"[{nameof(Magic_Circuit_UI)}] Nút '{v.name}' có Node Id '{v.NodeId}' không có trong Layout, ẩn nút.", v);
                v.gameObject.SetActive(false);
                continue;
            }
            if (views.ContainsKey(v.NodeId))
            {
                Debug.LogWarning($"[{nameof(Magic_Circuit_UI)}] Trùng nút cho node '{v.NodeId}'.", v);
                continue;
            }
            v.Initialize(this);
            views.Add(v.NodeId, v);
        }

        BuildLines(layout);
        Debug.Log($"[{nameof(Magic_Circuit_UI)}] Layout '{layout.name}': {layout.Nodes.Count} node, đã dựng {views.Count} nút, {lines.Count} đường nối. " +
                  $"Content '{content.name}' size {content.sizeDelta}.", this);
    }

    // Nút vuông đơn giản khi không có Node Prefab: neo giữa Content, to theo số ô.
    private Magic_Circuit_Node_View CreateDefaultNode(Circuit_Node node)
    {
        var go = new GameObject("Node", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(content, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        float size = defaultNodeSize + sizePerSocket * Mathf.Max(0, node.socketCount - 1);
        rect.sizeDelta = new Vector2(size, size);
        return go.AddComponent<Magic_Circuit_Node_View>();
    }

    private void BuildLines(Magic_Circuit_Layout layout)
    {
        foreach (Line l in lines) if (l.Image != null) Destroy(l.Image.gameObject);
        lines.Clear();
        if (!autoLines) return;

        if (lineRoot == null)
        {
            lineRoot = UI_Builder.CreateStretchedChild("Circuit_Lines", content);
        }

        // Ngay dưới nút node đầu tiên: trên nền (nếu nền là con của Content), dưới mọi nút.
        int index = content.childCount - 1;
        foreach (Magic_Circuit_Node_View v in views.Values)
        {
            Transform t = v.transform;
            while (t.parent != null && t.parent != content) t = t.parent;
            if (t.parent == content && t != lineRoot) index = Mathf.Min(index, t.GetSiblingIndex());
        }
        lineRoot.SetSiblingIndex(Mathf.Max(0, index));

        Canvas.ForceUpdateCanvases();
        var done = new HashSet<string>();

        foreach (KeyValuePair<string, Magic_Circuit_Node_View> pair in views)
        {
            foreach (string other in layout.GetNeighbors(pair.Key))
            {
                if (!views.TryGetValue(other, out Magic_Circuit_Node_View otherView)) continue;
                string key = string.CompareOrdinal(pair.Key, other) < 0 ? pair.Key + "|" + other : other + "|" + pair.Key;
                if (!done.Add(key)) continue;

                Vector2 a = lineRoot.InverseTransformPoint(pair.Value.Rect.position);
                Vector2 b = lineRoot.InverseTransformPoint(otherView.Rect.position);

                var go = new GameObject("Line_" + key, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(lineRoot, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localPosition = (a + b) * 0.5f;
                rect.sizeDelta = new Vector2(Vector2.Distance(a, b), lineWidth);
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);

                var image = go.GetComponent<Image>();
                image.raycastTarget = false;
                lines.Add(new Line { A = pair.Key, B = other, Image = image });
            }
        }
    }

    // ------------------------------------------------------------------
    // VẼ LẠI
    // ------------------------------------------------------------------

    private void Refresh()
    {
        if (circuit == null) return;

        Grid_Placement held = Item_Drag_Controller.IsHoldingItem ? Item_Drag_Controller.Instance.Held : default;
        lastHeldItem = held.Item;
        lastHeldCount = held.Count;
        bool holdingSocketable = !held.IsEmpty && held.Instance == null && Magic_Circuit.IsSocketable(held.Item) && !circuit.IsDuplicateSkill(held.Item);

        foreach (KeyValuePair<string, Magic_Circuit_Node_View> pair in views)
        {
            string id = pair.Key;
            bool unlocked = circuit.IsUnlocked(id);
            var state = unlocked ? Magic_Circuit_Node_View.State.Unlocked
                : circuit.CanUnlock(id) ? Magic_Circuit_Node_View.State.Available
                : Magic_Circuit_Node_View.State.Locked;

            int total = circuit.GetSocketCount(id);
            int last = circuit.LastFilledSocket(id);
            int filled = 0;
            for (int i = 0; i < total; i++) if (circuit.GetSocketItem(id, i) != null) filled++;

            bool canDrop = holdingSocketable && unlocked && circuit.FirstEmptySocket(id) >= 0;
            pair.Value.Apply(state, last >= 0 ? circuit.GetSocketItem(id, last) : null, filled, total, canDrop, circuit.GetZoneOf(id));
        }

        foreach (Line l in lines)
        {
            bool a = circuit.IsUnlocked(l.A), b = circuit.IsUnlocked(l.B);
            l.Image.color = a && b ? lineUnlocked : a || b ? lineAvailable : lineLocked;
        }

        if (pointsText != null)
            pointsText.text = points != null ? $"Circuit Points: {points.AvailablePoints} / {points.TotalPoints}" : string.Empty;

        RefreshStats();
    }

    private void RefreshStats()
    {
        if (statsText == null) return;

        List<Magic_Circuit.Stat_Total> totals = circuit.GetStatTotals(skillBuffer, otherBuffer);
        circuit.CountSockets(out int filled, out int total);

        sb.Clear();
        sb.Append("<b>Magic Circuit</b>\n");
        sb.Append("<color=#8FA3BF>Nodes: ").Append(circuit.UnlockedCount)
          .Append("   Sockets: ").Append(filled).Append('/').Append(total).Append("</color>\n\n");

        sb.Append("<b>Stats</b>\n");
        if (totals.Count == 0) sb.Append("<color=#8FA3BF>No Rune socketed.</color>\n");
        foreach (Magic_Circuit.Stat_Total t in totals)
        {
            sb.Append("<color=#7FB2FF>").Append(FormatModifier(t.Stat, t.Type, t.Value)).Append("</color>\n");
        }

        if (skillBuffer.Count > 0)
        {
            sb.Append("\n<b>Skills</b>\n");
            foreach (Skill_Data s in skillBuffer) sb.Append("<color=#F2C94C>").Append(s.displayName).Append("</color>\n");
        }

        if (otherBuffer.Count > 0)
        {
            sb.Append("\n<b>Other</b>\n");
            foreach (Item_Data i in otherBuffer) sb.Append(i.DisplayName).Append('\n');
        }

        statsText.text = sb.ToString();
    }

    // ------------------------------------------------------------------
    // CHUỘT (Magic_Circuit_Node_View gọi)
    // ------------------------------------------------------------------

    public void OnNodeLeftClick(string nodeId)
    {
        if (circuit == null) return;

        Item_Drag_Controller drag = Item_Drag_Controller.Instance;
        Grid_Placement held = drag.Held;

        if (!circuit.IsUnlocked(nodeId))
        {
            if (!held.IsEmpty) { SetMessage("Unlock this node first."); return; }
            if (circuit.TryUnlock(nodeId)) SetMessage(string.Empty);
            else SetMessage(UnlockFailReason(nodeId));
            OnNodeHover(nodeId);
            return;
        }

        if (!held.IsEmpty)
        {
            if (held.Instance != null || !Magic_Circuit.IsSocketable(held.Item))
            {
                SetMessage("Only Runes and Skill Runes can be socketed.");
                return;
            }

            if (circuit.IsDuplicateSkill(held.Item))
            {
                SetMessage("This skill is already in your Magic Circuit.");
                return;
            }

            int empty = circuit.FirstEmptySocket(nodeId);
            if (empty >= 0)
            {
                if (circuit.TrySocketFromHand(nodeId, empty, held.Item))
                {
                    drag.SetHeld(new Grid_Placement(held.Item, null, held.Count - 1, default));
                    SetMessage(string.Empty);
                }
                else SetMessage("Cannot socket here.");
            }
            else if (held.Count == 1)
            {
                // Node đầy: đổi món đang cầm với món cuối trong node.
                int last = circuit.LastFilledSocket(nodeId);
                if (last >= 0 && circuit.TryTakeSocketed(nodeId, last, out Item_Data old))
                {
                    circuit.TrySocketFromHand(nodeId, last, held.Item);
                    drag.SetHeld(new Grid_Placement(old, null, 1, default));
                    SetMessage(string.Empty);
                }
                else SetMessage(RemovalCostMessage());
            }
            else SetMessage("This node is full. Hold a single item to swap.");

            OnNodeHover(nodeId);
            return;
        }

        int filled = circuit.LastFilledSocket(nodeId);
        if (filled < 0) return;

        if (circuit.TryTakeSocketed(nodeId, filled, out Item_Data taken))
        {
            Item_Tooltip_UI.HideIfExists();
            drag.SetHeld(new Grid_Placement(taken, null, 1, default));
            SetMessage(string.Empty);
        }
        else SetMessage(RemovalCostMessage());
    }

    public void OnNodeRightClick(string nodeId)
    {
        if (circuit == null || Item_Drag_Controller.IsHoldingItem) return;

        int filled = circuit.LastFilledSocket(nodeId);
        if (filled >= 0)
        {
            if (circuit.TryUnsocket(nodeId, filled)) SetMessage(string.Empty);
            else SetMessage(circuit.CanUnsocket(nodeId, filled) ? "Cannot remove." : "Inventory is full or not enough removal cost.");
        }
        else if (circuit.IsUnlocked(nodeId))
        {
            if (circuit.TryLock(nodeId)) SetMessage(string.Empty);
            else SetMessage(LockFailReason(nodeId));
        }
        OnNodeHover(nodeId);
    }

    public void OnNodeHover(string nodeId)
    {
        if (circuit == null || !circuit.Layout.TryGetNode(nodeId, out Circuit_Node node)) return;

        bool unlocked = circuit.IsUnlocked(nodeId);

        sb.Clear();
        sb.Append("<b>").Append(string.IsNullOrEmpty(node.displayName) ? node.id : node.displayName).Append("</b>\n");

        Circuit_Zone zone = circuit.Layout.GetZone(node.zoneId);
        if (zone != null)
        {
            sb.Append("<color=#C58BFF>").Append(zone.displayName);
            sb.Append("</color>\n");
            if (zone.runeEffectBonus > 0f)
            {
                sb.Append("<color=#C58BFF><size=85%>+").Append((zone.runeEffectBonus * 100f).ToString("0.#")).Append("% effect of Rune ");
                if (zone.affectedStats == null || zone.affectedStats.Count == 0) sb.Append("stats");
                else
                {
                    sb.Append("stats:");
                    // 3 chỉ số một dòng để tooltip không tràn ngang.
                    for (int i = 0; i < zone.affectedStats.Count; i++)
                    {
                        sb.Append(i % 3 == 0 ? "\n  " : ", ");
                        sb.Append(Regex.Replace(zone.affectedStats[i].ToString(), "(?<=[a-z])(?=[A-Z])", " "));
                    }
                }
                sb.Append("</size></color>\n");
            }
        }

        if (unlocked)
        {
            int total = circuit.GetSocketCount(nodeId);
            for (int i = 0; i < total; i++)
            {
                Item_Data item = circuit.GetSocketItem(nodeId, i);
                if (item == null) { sb.Append("<color=#8FA3BF>[Empty]</color>\n"); continue; }

                sb.Append("<b>").Append(item.DisplayName).Append("</b>\n");
                if (item is Rune_Data rune)
                {
                    foreach (Stat_Modifier_Entry m in rune.StatModifiers)
                    {
                        float mult = circuit.GetStatMultiplier(nodeId, m.stat);
                        sb.Append("  <color=#7FB2FF>").Append(FormatModifier(m.stat, m.modifierType, m.value * mult)).Append("</color>");
                        if (mult > 1f) sb.Append(" <color=#C58BFF><size=85%>(zone)</size></color>");
                        sb.Append('\n');
                    }
                }
                else if (item is Skill_Rune_Data stone && stone.Skill != null)
                {
                    sb.Append("  <color=#F2C94C>Skill: ").Append(stone.Skill.displayName).Append("</color>\n");
                }
            }

            sb.Append("<color=#8FA3BF><size=85%>");
            if (Item_Drag_Controller.IsHoldingItem) sb.Append("Left click: socket");
            else if (circuit.LastFilledSocket(nodeId) >= 0) sb.Append("Left click: pick up   Right click: return to Inventory");
            else if (node.isStart) sb.Append("Start node. Hold a Rune and left click to socket");
            else sb.Append("Hold a Rune and left click to socket   Right click: remove node (refund)");
            sb.Append("</size></color>");
        }
        else
        {
            sb.Append("<color=#8FA3BF>Sockets: ").Append(node.socketCount).Append('\n')
              .Append("Cost: ").Append(node.unlockCost).Append(" point(s). Left click: unlock</color>");
        }

        Item_Tooltip_UI.Instance.ShowText(sb.ToString());
    }

    // ------------------------------------------------------------------
    // TIỆN ÍCH
    // ------------------------------------------------------------------

    private string UnlockFailReason(string nodeId)
    {
        if (!circuit.Layout.TryGetNode(nodeId, out Circuit_Node node)) return string.Empty;
        if (points != null && points.AvailablePoints < node.unlockCost) return "Not enough Circuit Points.";
        return "Must connect to an unlocked node.";
    }

    private string LockFailReason(string nodeId)
    {
        if (circuit.Layout.TryGetNode(nodeId, out Circuit_Node node) && node.isStart) return "The start node cannot be removed.";
        return "Removing this node would disconnect other nodes.";
    }

    private string RemovalCostMessage()
    {
        return circuit.RemovalCostItem != null && circuit.RemovalCostCount > 0
            ? $"Need {circuit.RemovalCostCount} {circuit.RemovalCostItem.DisplayName} to remove."
            : "Cannot remove.";
    }

    private void SetMessage(string message)
    {
        if (messageText != null) messageText.text = message;
    }

    /// <summary>"+5 Strength", "+10% Physic Damage", "x1.1 Fire Damage".</summary>
    public static string FormatModifier(Player_Stat_Type stat, Player_Stat_Modifier_Type type, float value)
    {
        string name = Regex.Replace(stat.ToString(), "(?<=[a-z])(?=[A-Z])", " ");
        switch (type)
        {
            case Player_Stat_Modifier_Type.PercentAdd:
                return Signed(value * 100f) + "% " + name;
            case Player_Stat_Modifier_Type.PercentMult:
                return "x" + (1f + value).ToString("0.##") + " " + name;
            default:
                return Signed(value) + " " + name;
        }
    }

    private static string Signed(float value) => (value >= 0f ? "+" : "") + value.ToString("0.##");
}
