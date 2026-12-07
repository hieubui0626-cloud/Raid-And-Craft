using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// HUD mục tiêu của Scene, mỗi thông tin một dòng (dọc).
/// Farming: Rank, family, kill / Kill Quota (hoặc boss + máu boss), thông báo khi boss xuất hiện / lên Rank.
/// Boss Rush: "Boss 0 / N" (N = số điểm spawn boss). Scene không có mục tiêu thì tự ẩn. Gắn lên Panel HUD (cần CanvasGroup).
/// - Status Text: các dòng trạng thái (căn lề tuỳ chỉnh trong TMP). Kill Fill (tuỳ chọn): Image kiểu Filled để làm thanh kill.
/// - Announce Text + Announce Group (tuỳ chọn): chữ lớn giữa màn hình, tự mờ dần.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class Farming_HUD : MonoBehaviour
{
    [SerializeField] private TMP_Text statusText;
    [Tooltip("Image Type = Filled, Fill Method = Horizontal. Trống = không dùng thanh.")]
    [SerializeField] private Image killFill;

    [Header("Thông báo")]
    [SerializeField] private TMP_Text announceText;
    [SerializeField] private CanvasGroup announceGroup;
    [SerializeField, Min(0.1f)] private float announceDuration = 2.5f;
    [SerializeField, Min(0.01f)] private float announceFade = 0.5f;

    [Header("Hook cho VFX / âm thanh (kéo thả trong Inspector, không cần code)")]
    [Tooltip("Gọi khi lên Rank (tham số: Rank mới). Ví dụ: ParticleSystem.Play, Animator.SetTrigger, AudioSource.Play.")]
    [SerializeField] private UnityEvent<int> onRankUp = new UnityEvent<int>();
    [Tooltip("Gọi khi boss Farming xuất hiện.")]
    [SerializeField] private UnityEvent onBossSpawned = new UnityEvent();

    private CanvasGroup group;
    private Scene_Spawn_Director bound;
    private float announceUntil;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        if (announceGroup == group)
        {
            Debug.LogWarning($"[{nameof(Farming_HUD)}] Announce Group đang trỏ vào Canvas Group của chính HUD nên HUD bị ẩn khi không có thông báo. " +
                             "Hãy gắn Canvas Group riêng lên object chứa Announce Text. Tạm bỏ hiệu ứng mờ.", this);
            announceGroup = null;
        }
        if (announceGroup != null) announceGroup.alpha = 0f;
    }

    private void OnDisable() => Bind(null);

    private void Update()
    {
        if (bound != Scene_Spawn_Director.Active) Bind(Scene_Spawn_Director.Active);

        bool visible = Scene_Spawn_Director.IsFarming && bound != null ? RefreshFarming() : RefreshBossRush();
        group.alpha = visible ? 1f : 0f;

        if (announceGroup != null)
        {
            float left = announceUntil - Time.unscaledTime;
            announceGroup.alpha = left <= 0f ? 0f : Mathf.Clamp01(left / announceFade);
        }
    }

    private void Bind(Scene_Spawn_Director director)
    {
        if (bound != null)
        {
            bound.OnBossSpawned -= HandleBossSpawned;
            bound.OnRankUp -= HandleRankUp;
        }

        bound = director;

        if (bound != null)
        {
            bound.OnBossSpawned += HandleBossSpawned;
            bound.OnRankUp += HandleRankUp;
        }
    }

    /// <summary>Farming, mỗi thông tin một dòng: Rank / family / kill (hoặc boss + máu boss).</summary>
    private bool RefreshFarming()
    {
        Character_Stats boss = bound.Phase == Farming_Phase.Boss ? bound.Boss : null;

        if (statusText != null)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>RANK ").Append(bound.CurrentRank).Append("</b>");
            sb.Append("\n<color=#9A9A9A>").Append(bound.CurrentPool.DisplayName).Append("</color>");

            if (bound.Phase == Farming_Phase.Hunting)
                sb.Append("\nKills ").Append(bound.Kills).Append(" / ").Append(bound.KillQuota);
            else
                sb.Append(boss != null ? "\n<color=#FF5A4A>BOSS</color>" : "\n<color=#FF5A4A>BOSS incoming...</color>");

            if (!Run_Loot_Bag.IsEmpty)
                sb.Append("\n<color=#F2C94C>Bag ").Append(Run_Loot_Bag.ItemCount).Append(" items · ").Append(Run_Loot_Bag.Coins).Append(" coin</color>");

            statusText.text = sb.ToString();
        }

        if (killFill != null)
        {
            // Máu boss nằm ở Boss_Health_Bar_UI; thanh kill giữ đầy trong lúc đánh boss.
            killFill.fillAmount = bound.Phase == Farming_Phase.Boss
                ? 1f
                : (bound.KillQuota > 0 ? Mathf.Clamp01((float)bound.Kills / bound.KillQuota) : 0f);
        }

        return true;
    }

    /// <summary>Boss Rush: số boss đã hạ / tổng boss của Scene. Scene không có boss thì ẩn.</summary>
    private bool RefreshBossRush()
    {
        Enemy_Spawn_Point.CountBosses(out int killed, out int total);
        if (total == 0) return false;

        if (statusText != null)
        {
            string color = killed >= total ? "#7CD67C" : "#FFFFFF";
            statusText.text = $"<color={color}>Boss {killed} / {total}</color>";
        }

        if (killFill != null) killFill.fillAmount = Mathf.Clamp01((float)killed / total);
        return true;
    }

    private void HandleBossSpawned(Character_Stats boss, int rank)
    {
        Announce($"<color=#FF5A4A>BOSS</color>\n<size=60%>{CleanName(boss.name)}</size>");
        onBossSpawned.Invoke();
    }

    private void HandleRankUp(int rank, Scene_Rule_Modifier difficulty, Scene_Rule_Modifier reward)
    {
        string mods = "";
        if (difficulty != null) mods += $"<color=#FF7A6B>{difficulty.DisplayName}</color>";
        if (reward != null) mods += (mods.Length > 0 ? "\n" : "") + $"<color=#F2C94C>{reward.DisplayName}</color>";
        Announce($"RANK {rank}" + (mods.Length > 0 ? $"\n<size=50%>{mods}</size>" : ""));
        onRankUp.Invoke(rank);
    }

    private void Announce(string message)
    {
        if (announceText == null) return;
        announceText.text = message;
        announceUntil = Time.unscaledTime + announceDuration;
    }

    private static string CleanName(string objectName) => objectName.Replace("(Clone)", "").Trim();
}
