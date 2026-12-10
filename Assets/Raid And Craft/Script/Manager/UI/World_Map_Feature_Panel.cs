using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Nút bật/tắt Relic và Atlas trên World Map + khung xem nhanh modifier sẽ nhận (relic trong lưới + node Atlas đã mở).
/// Gắn lên một object trong canvas World Map. Mọi ô đều không bắt buộc.
/// </summary>
public class World_Map_Feature_Panel : MonoBehaviour
{
    [Header("Relic")]
    [SerializeField] private Button relicButton;
    [Tooltip("Panel Relic (cùng object kéo vào World_Map_UI.Relic Panel).")]
    [SerializeField] private GameObject relicPanel;

    [Header("Atlas")]
    [SerializeField] private Button atlasButton;
    [SerializeField] private Atlas_UI atlasUI;

    [Header("Xem nhanh modifier (luôn hiện, cùng kiểu bảng Tab trong Scene)")]
    [Tooltip("Chữ liệt kê modifier sẽ nhận (relic trong lưới + Atlas). Trống = không hiện.")]
    [SerializeField] private TMP_Text previewText;
    [Tooltip("Object khung (bật/tắt cùng nút Preview). Trống = luôn hiện theo previewText.")]
    [SerializeField] private GameObject previewPanel;
    [SerializeField] private Button previewButton;

    private Relic_Grid grid;
    private Player_Atlas atlas;
    private bool dirty = true;
    private readonly StringBuilder sb = new StringBuilder();

    private void Awake()
    {
        if (relicButton != null) relicButton.onClick.AddListener(ToggleRelic);
        if (atlasButton != null) atlasButton.onClick.AddListener(ToggleAtlas);
        if (previewButton != null) previewButton.onClick.AddListener(TogglePreview);
    }

    private void OnEnable() => dirty = true;

    private void OnDestroy()
    {
        if (grid != null) grid.OnContainerChanged -= MarkDirty;
        if (atlas != null) atlas.OnChanged -= MarkDirty;
    }

    public void ToggleRelic() { if (relicPanel != null) relicPanel.SetActive(!relicPanel.activeSelf); }
    public void ToggleAtlas() { if (atlasUI != null) atlasUI.Toggle(); }
    public void TogglePreview() { if (previewPanel != null) { previewPanel.SetActive(!previewPanel.activeSelf); dirty = true; } }

    private void MarkDirty() => dirty = true;

    private void Update()
    {
        // Player có thể sinh sau canvas: tìm lại tới khi có.
        if (grid == null && (grid = Relic_Grid.Active) != null) { grid.OnContainerChanged += MarkDirty; dirty = true; }
        if (atlas == null && (atlas = Player_Atlas.Active) != null) { atlas.OnChanged += MarkDirty; dirty = true; }

        if (!dirty || previewText == null) return;
        dirty = false;
        previewText.text = BuildPreview();
    }

    // Cùng cách hiển thị với bảng Tab trong Scene (Scene_Modifier_Text): gộp modifier trùng, cụm khó (đỏ) rồi thưởng (vàng).
    private string BuildPreview()
    {
        sb.Clear();
        sb.Append("<b>MODIFIER (NEXT RUN)</b>");

        // Relic trong lưới + node Atlas toàn bản đồ: áp cho mọi Instance.
        var common = new List<Scene_Modifier_Text.Line_Entry>();
        if (grid != null)
            for (int i = 0; i < grid.PlacementCount; i++)
            {
                Grid_Placement p = grid.GetPlacement(i);
                if (!(p.Item is Relic_Item_Data relic)) continue;
                foreach (Scene_Rule_Modifier m in relic.Modifiers) Add(common, m, p.Count);
            }

        var regions = new Dictionary<string, List<Scene_Modifier_Text.Line_Entry>>();
        if (atlas != null && atlas.Layout != null)
            foreach (string id in atlas.UnlockedIds)
            {
                if (!atlas.Layout.TryGetNode(id, out Atlas_Node node)) continue;
                Atlas_Region region = atlas.Layout.GetRegion(node.regionId);
                List<Scene_Modifier_Text.Line_Entry> target = common;
                if (region != null && !regions.TryGetValue(region.displayName, out target))
                    regions[region.displayName] = target = new List<Scene_Modifier_Text.Line_Entry>();
                float magnitude = node.MagnitudeAt(atlas.GetLevel(id));
                foreach (Scene_Rule_Modifier m in node.modifiers) Add(target, m, 1, magnitude);
            }

        bool any = Scene_Modifier_Text.AppendClusters(sb, Scene_Modifier_Text.Merge(common), null);
        foreach (var pair in regions)
        {
            sb.Append("\n\n<b>REGION: ").Append(pair.Key.ToUpperInvariant()).Append("</b>");
            any |= Scene_Modifier_Text.AppendClusters(sb, Scene_Modifier_Text.Merge(pair.Value), null);
        }

        if (!any) sb.Append("\n<color=#9A9A9A>No modifiers</color>");
        return sb.ToString();
    }

    private static void Add(List<Scene_Modifier_Text.Line_Entry> list, Scene_Rule_Modifier m, int count, float magnitude = -1f)
    {
        if (m == null || count <= 0) return;
        list.Add(new Scene_Modifier_Text.Line_Entry { modifier = m, stacks = count, magnitude = magnitude >= 0f ? magnitude : count });
    }
}
