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
/// </summary>
[DisallowMultipleComponent]
public class Atlas_UI : MonoBehaviour
{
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
        bool hotkey = input != null && input.IsPanelHotkeyPressed(Panel_Hotkey.Atlas);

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
        Refresh();
        panZoom.ResetView(openZoom);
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

            Atlas_Node_View.State state = atlas.IsUnlocked(v.NodeId) ? Atlas_Node_View.State.Allocated
                : atlas.CanUnlock(v.NodeId, out _) ? Atlas_Node_View.State.Available
                : Atlas_Node_View.State.Locked;
            v.Apply(state);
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

        var hard = new List<string>();
        var reward = new List<string>();
        foreach (Scene_Rule_Modifier m in node.modifiers) if (m != null) m.GetEffectLines(hard, reward, 1f);
        foreach (string l in hard) sb.Append("<color=#FF7A6B>").Append(l).Append("</color>\n");
        foreach (string l in reward) sb.Append("<color=#F2C94C>").Append(l).Append("</color>\n");
        if (node.relicGridColumns > 0) sb.Append("+").Append(node.relicGridColumns).Append(" Relic Grid column(s)\n");
        if (node.relicGridRows > 0) sb.Append("+").Append(node.relicGridRows).Append(" Relic Grid row(s)\n");

        Atlas_Region region = atlas.Layout.GetRegion(node.regionId);
        sb.Append("<color=#8FA3BF><size=85%>").Append(region != null ? "Region: " + region.displayName : "Affects all areas").Append("</size></color>\n");

        if (atlas.IsUnlocked(nodeId)) sb.Append(node.isStart ? "<color=#8FA3BF>Start</color>" : "<color=#8FA3BF>Right click: remove (refund)</color>");
        else sb.Append("<color=#8FA3BF>Cost: ").Append(node.unlockCost).Append(" point(s). Left click: allocate</color>");

        Item_Tooltip_UI.Instance.ShowText(sb.ToString());
    }

    private void SetMessage(string message)
    {
        if (messageText != null) messageText.text = message;
    }
}
