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

    [Header("Xem nhanh modifier")]
    [Tooltip("Chữ liệt kê modifier sẽ nhận. Trống = không hiện.")]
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

    private string BuildPreview()
    {
        sb.Clear();

        // Relic: modifier của mọi relic trong lưới (stack N = N lần).
        var relicMods = new Dictionary<Scene_Rule_Modifier, int>();
        if (grid != null)
            for (int i = 0; i < grid.PlacementCount; i++)
                if (grid.GetPlacement(i).Item is Relic_Item_Data relic)
                    foreach (Scene_Rule_Modifier m in relic.Modifiers) Count(relicMods, m, grid.GetPlacement(i).Count);
        AppendSection("Relic (next new run)", relicMods);

        // Atlas: node đã mở, gom theo vùng.
        if (atlas != null && atlas.Layout != null)
        {
            var byRegion = new Dictionary<string, Dictionary<Scene_Rule_Modifier, int>>();
            foreach (string id in atlas.UnlockedIds)
            {
                if (!atlas.Layout.TryGetNode(id, out Atlas_Node node)) continue;
                Atlas_Region region = atlas.Layout.GetRegion(node.regionId);
                string key = region != null ? "Atlas - " + region.displayName : "Atlas - All areas";
                if (!byRegion.TryGetValue(key, out var mods)) byRegion[key] = mods = new Dictionary<Scene_Rule_Modifier, int>();
                foreach (Scene_Rule_Modifier m in node.modifiers) Count(mods, m, 1);
            }
            foreach (var pair in byRegion) AppendSection(pair.Key, pair.Value);

            Vector2Int bonus = atlas.RelicGridBonus;
            if (bonus != Vector2Int.zero) sb.Append("Relic Grid +").Append(bonus.x).Append(" col / +").Append(bonus.y).Append(" row\n");
        }

        return sb.Length > 0 ? sb.ToString().TrimEnd() : "No modifiers.";
    }

    private static void Count(Dictionary<Scene_Rule_Modifier, int> into, Scene_Rule_Modifier m, int n)
    {
        if (m == null || n <= 0) return;
        into.TryGetValue(m, out int c);
        into[m] = c + n;
    }

    private void AppendSection(string title, Dictionary<Scene_Rule_Modifier, int> mods)
    {
        if (mods.Count == 0) return;
        sb.Append("<b>").Append(title).Append("</b>\n");

        var hard = new List<string>();
        var reward = new List<string>();
        foreach (var pair in mods) pair.Key.GetEffectLines(hard, reward, pair.Value); // cộng dồn: N lần = hệ số N
        foreach (string l in hard) sb.Append("<color=#FF7A6B>").Append(l).Append("</color>\n");
        foreach (string l in reward) sb.Append("<color=#F2C94C>").Append(l).Append("</color>\n");
        sb.Append('\n');
    }
}
