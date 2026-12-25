using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bảng modifier của Scene: giữ Tab (Game_Keys.ShowSceneModifiers) để hiện, thả ra thì ẩn. Gắn lên Panel (cần CanvasGroup).
/// Chiều ngang co giãn theo dòng dài nhất (Content Size Fitter trên Panel, Text tắt Wrapping).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class Scene_Modifier_HUD : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [Tooltip("Hiện phần tổng (Level, EXP, Coin, rơi đồ sau khi cộng mọi modifier).")]
    [SerializeField] private bool showTotals = true;

    private CanvasGroup group;
    private Scene_Info bound;
    private bool dirty = true;
    private readonly StringBuilder sb = new StringBuilder();

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        SetVisible(false);
    }

    private void OnDisable() => Bind(null);

    private void Update()
    {
        if (bound != Scene_Info.Active) Bind(Scene_Info.Active);

        bool held = Keyboard.current != null && Keyboard.current[Game_Keys.ShowSceneModifiers].isPressed;
        if (held && dirty) Rebuild();
        SetVisible(held);
    }

    private void Bind(Scene_Info info)
    {
        if (bound != null) bound.OnRulesChanged -= MarkDirty;
        bound = info;
        if (bound != null) bound.OnRulesChanged += MarkDirty;
        dirty = true;
    }

    private void MarkDirty() => dirty = true;

    private void SetVisible(bool visible)
    {
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = false; // chỉ để xem, không chặn chuột
    }

    private void Rebuild()
    {
        dirty = false;
        sb.Clear();
        sb.Append("<b>MODIFIER CỦA SCENE</b>");

        if (bound == null || bound.Entries.Count == 0)
        {
            sb.Append("\n<color=#9A9A9A>Không có modifier</color>");
        }
        else
        {
            Scene_Rule_Values current = bound.Values;
            // Cùng modifier từ nhiều nguồn (Relic, Atlas, Rank...) gộp thành một khối.
            Scene_Modifier_Text.AppendClusters(sb, Scene_Modifier_Text.FromScene(bound), current);

            if (bound.Rules == null)
                sb.Append("\n\n<color=#FF4D4D>Scene chưa gán Rules: modifier KHÔNG có tác dụng.</color>");
        }

        Scene_Rule_Values v = bound != null ? bound.Values : null;
        if (showTotals && v != null)
        {
            sb.Append("\n\n<b>TỔNG</b>");
            sb.Append($"\n  Level quái: {v.Level}{Cap(v.IsLevelCapped)}   Tier đồ: {v.MainTier}{Cap(v.IsTierCapped)}");
            sb.Append($"\n  EXP x{v.ExpMultiplier:0.##}{Cap(v.IsRewardCapped(v.expBonus))}   Coin x{v.CoinMultiplier:0.##}{Cap(v.IsRewardCapped(v.coinBonus))}");
            sb.Append($"\n  Tỉ lệ rơi x{v.DropChanceMultiplier:0.##}{Cap(v.IsRewardCapped(v.dropChanceBonus))}   Số lượng rơi x{v.DropCountMultiplier:0.##}{Cap(v.IsRewardCapped(v.dropCountBonus))}");
        }

        text.text = sb.ToString();
    }

    private static string Cap(bool capped) => capped ? " <b>MAX</b>" : "";
}
