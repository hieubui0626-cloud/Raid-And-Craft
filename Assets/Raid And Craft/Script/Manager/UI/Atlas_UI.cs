using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Canvas Atlas (S7). Bạn tự vẽ nền, nút node (Atlas_Node_View) và đường nối; script lo mở/đóng (phím Panel_Hotkey.Atlas = N, Esc),
/// pan/zoom (Map_Pan_Zoom), đổi hình node, tooltip, mở/gỡ node.
/// Đặt lên object LUÔN BẬT; Panel Root là object con bật/tắt. Cấu trúc: Panel Root > Viewport (RectMask2D) > Content (nền + mọi nút node).
/// Đường nối: Auto Lines tự vẽ giữa các nút theo Neighbor Ids của Atlas_Layout (lần mở đầu tiên), màu theo trạng thái. Tắt nếu bạn tự vẽ.
/// </summary>
[DisallowMultipleComponent]
public class Atlas_UI : MonoBehaviour
{
    [Tooltip("Mở/đóng Atlas bằng phím N. Mặc định tắt: N dành cho Craft (Player_Craft); Atlas mở từ nút World Map.")]
    [SerializeField] private bool openWithHotkey = false;

    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform content;
    [Tooltip("Hiện điểm Atlas, ví dụ \"Atlas Points: 3 / 7\". Không bắt buộc.")]
    [SerializeField] private TMP_Text pointsText;
    [Tooltip("Báo lý do không mở / gỡ được. Không bắt buộc.")]
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button closeButton;

    [Header("Pan / Zoom")]
    [SerializeField, Min(0.05f)] private float minZoom = 0.5f;
    [SerializeField, Min(0.05f)] private float maxZoom = 2f;
    [SerializeField, Min(0.05f)] private float openZoom = 1f;

    [Header("Đường nối tự vẽ")]
    [SerializeField] private bool autoLines = true;
    [SerializeField, Min(1f)] private float lineWidth = 6f;
    [SerializeField] private Color lineLocked = new Color(0.3f, 0.3f, 0.33f, 0.8f);
    [SerializeField] private Color lineAvailable = new Color(0.55f, 0.8f, 1f, 0.8f);
    [SerializeField] private Color lineAllocated = new Color(1f, 0.85f, 0.35f, 1f);

    private struct Line
    {
        public string A;
        public string B;
        public Image Image;
    }

    private readonly List<Line> lines = new List<Line>();
    private RectTransform lineRoot;
    private bool linesBuilt;

    private Player_Atlas atlas;
    private Map_Pan_Zoom panZoom;
    private Atlas_Node_View[] views = System.Array.Empty<Atlas_Node_View>();
    private readonly StringBuilder sb = new StringBuilder();

    public bool IsOpen => panelRoot != null && panelRoot.gameObject.activeSelf;

    private void Awake()
    {
        if (panelRoot == null || viewport == null || content == null)
        {
            Debug.LogError($"[{nameof(Atlas_UI)}] Chưa kéo đủ Panel Root / Viewport / Content.", this);
            enabled = false;
            return;
        }

        panZoom = viewport.GetComponent<Map_Pan_Zoom>();
        if (panZoom == null) panZoom = viewport.gameObject.AddComponent<Map_Pan_Zoom>();
        panZoom.Configure(content, minZoom, maxZoom);

        views = content.GetComponentsInChildren<Atlas_Node_View>(true);
        foreach (Atlas_Node_View v in views) v.Initialize(this);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        panelRoot.gameObject.SetActive(false);
    }

    private void OnDestroy() => Unsubscribe();

    private void Update()
    {
        Input_Manager input = Input_Manager.Instance;
        bool hotkey = openWithHotkey && input != null && input.IsPanelHotkeyPressed(Panel_Hotkey.Atlas);

        if (IsOpen)
        {
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (hotkey || esc) Close();
        }
        else if (hotkey) Open();
    }

    public void Toggle() { if (IsOpen) Close(); else Open(); }

    public void Open()
    {
        Unsubscribe();
        atlas = Player_Atlas.Active;
        if (atlas == null || atlas.Layout == null)
        {
            Scene_Transition.ReportMessage("The Atlas is not available right now.");
            return;
        }

        atlas.OnChanged += Refresh;
        SetMessage(string.Empty);
        panelRoot.gameObject.SetActive(true);
        panZoom.ResetView(openZoom);
        if (!linesBuilt) BuildLines(); // cần panel đang bật để có vị trí nút
        Refresh();
    }

    public void Close()
    {
        Unsubscribe();
        Item_Tooltip_UI.HideIfExists();
        if (panelRoot != null) panelRoot.gameObject.SetActive(false);
    }

    private void Unsubscribe()
    {
        if (atlas != null) atlas.OnChanged -= Refresh;
        atlas = null;
    }

    private void Refresh()
    {
        if (atlas == null) return;

        foreach (Atlas_Node_View v in views)
        {
            if (v == null) continue;
            if (!atlas.Layout.TryGetNode(v.NodeId, out _))
            {
                Debug.LogWarning($"[{nameof(Atlas_UI)}] Nút '{v.name}' có Node Id '{v.NodeId}' không có trong Atlas_Layout, ẩn nút.", v);
                v.gameObject.SetActive(false);
                continue;
            }

            atlas.Layout.TryGetNode(v.NodeId, out Atlas_Node node);
            int level = atlas.GetLevel(v.NodeId);
            Atlas_Node_View.State state = level >= node.maxLevel ? Atlas_Node_View.State.Maxed
                : level > 0 ? Atlas_Node_View.State.Allocated
                : atlas.CanUnlock(v.NodeId, out _) ? Atlas_Node_View.State.Available
                : Atlas_Node_View.State.Locked;
            v.Apply(state, level, node.maxLevel);
        }

        foreach (Line l in lines)
        {
            if (l.Image == null) continue;
            bool a = atlas.IsUnlocked(l.A), b = atlas.IsUnlocked(l.B);
            l.Image.color = a && b ? lineAllocated : a || b ? lineAvailable : lineLocked;
        }

        if (pointsText != null) pointsText.text = $"Atlas Points: {atlas.AvailablePoints} / {atlas.EarnedPoints}";
    }

    public void OnNodeClicked(string nodeId, bool refund)
    {
        if (atlas == null) return;
        string reason;
        bool ok = refund ? atlas.TryRefund(nodeId, out reason) : atlas.TryUnlock(nodeId, out reason);
        SetMessage(ok ? string.Empty : reason);
        OnNodeHover(nodeId);
    }

    public void OnNodeHover(string nodeId)
    {
        if (atlas == null || !atlas.Layout.TryGetNode(nodeId, out Atlas_Node node)) return;

        sb.Clear();
        sb.Append("<b>").Append(string.IsNullOrEmpty(node.displayName) ? node.id : node.displayName).Append("</b>\n");
        if (!string.IsNullOrWhiteSpace(node.description)) sb.Append("<color=#B8B8B8><i>").Append(node.description.Trim()).Append("</i></color>\n");

        int level = atlas.GetLevel(nodeId);
        if (node.maxLevel > 1) sb.Append("<color=#FFD27F>Level ").Append(level).Append(" / ").Append(node.maxLevel).Append("</color>\n");

        // Hiệu ứng cấp hiện tại (chưa mở thì cấp 1), rồi cấp kế tiếp nếu còn lên được.
        AppendEffects(node, Mathf.Max(1, level), null);
        if (level > 0 && level < node.maxLevel) AppendEffects(node, level + 1, "Next level:");

        Atlas_Region region = atlas.Layout.GetRegion(node.regionId);
        sb.Append("<color=#8FA3BF><size=85%>").Append(region != null ? "Region: " + region.displayName : "Affects all areas").Append("</size></color>\n");

        if (level < node.maxLevel)
            sb.Append("<color=#8FA3BF>Cost: ").Append(node.CostOfLevel(level + 1)).Append(" point(s). Left click: ")
              .Append(level == 0 ? "allocate" : "level up").Append("</color>\n");
        if (level > 0)
        {
            if (node.isStart && level == 1) sb.Append("<color=#8FA3BF>Start</color>");
            else sb.Append("<color=#8FA3BF>Right click: ").Append(level > 1 ? "level down" : "remove").Append(" (refund)</color>");
        }

        Item_Tooltip_UI.Instance.ShowText(sb.ToString());
    }

    /// <summary>Vẽ lại đường nối (gọi khi đã đổi vị trí nút hoặc Atlas_Layout lúc đang chạy).</summary>
    [ContextMenu("Vẽ lại đường nối")]
    public void RebuildLines()
    {
        linesBuilt = false;
        if (IsOpen) { BuildLines(); Refresh(); }
    }

    private void BuildLines()
    {
        foreach (Line l in lines) if (l.Image != null) Destroy(l.Image.gameObject);
        lines.Clear();
        linesBuilt = true;
        if (!autoLines || atlas == null || atlas.Layout == null) return;

        if (lineRoot == null) lineRoot = UI_Builder.CreateStretchedChild("Atlas_Lines", content);

        // Ngay dưới nút node đầu tiên: trên nền (nếu nền là con của Content), dưới mọi nút.
        int index = content.childCount - 1;
        var byId = new Dictionary<string, Atlas_Node_View>();
        foreach (Atlas_Node_View v in views)
        {
            if (v == null || string.IsNullOrEmpty(v.NodeId)) continue;
            byId[v.NodeId] = v;
            Transform t = v.transform;
            while (t.parent != null && t.parent != content) t = t.parent;
            if (t.parent == content && t != lineRoot) index = Mathf.Min(index, t.GetSiblingIndex());
        }
        lineRoot.SetSiblingIndex(Mathf.Max(0, index));

        Canvas.ForceUpdateCanvases();
        var done = new HashSet<string>();

        foreach (KeyValuePair<string, Atlas_Node_View> pair in byId)
        {
            foreach (string other in atlas.Layout.GetNeighbors(pair.Key))
            {
                if (!byId.TryGetValue(other, out Atlas_Node_View otherView)) continue;
                string key = string.CompareOrdinal(pair.Key, other) < 0 ? pair.Key + "|" + other : other + "|" + pair.Key;
                if (!done.Add(key)) continue;

                Vector2 a = lineRoot.InverseTransformPoint(pair.Value.transform.position);
                Vector2 b = lineRoot.InverseTransformPoint(otherView.transform.position);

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

    private readonly List<string> hardLines = new List<string>();
    private readonly List<string> rewardLines = new List<string>();

    private void AppendEffects(Atlas_Node node, int level, string header)
    {
        hardLines.Clear();
        rewardLines.Clear();
        float magnitude = node.MagnitudeAt(level);
        foreach (Scene_Rule_Modifier m in node.modifiers) if (m != null) m.GetEffectLines(hardLines, rewardLines, magnitude);
        if (hardLines.Count == 0 && rewardLines.Count == 0) return;

        if (header != null) sb.Append("<color=#8FA3BF><size=90%>").Append(header).Append("</size></color>\n");
        string open = header != null ? "<size=90%>" : string.Empty, close = header != null ? "</size>" : string.Empty;
        foreach (string l in hardLines) sb.Append(open).Append("<color=#FF7A6B>").Append(l).Append("</color>").Append(close).Append('\n');
        foreach (string l in rewardLines) sb.Append(open).Append("<color=#F2C94C>").Append(l).Append("</color>").Append(close).Append('\n');
    }

    private void SetMessage(string message)
    {
        if (messageText != null) messageText.text = message;
    }
}
