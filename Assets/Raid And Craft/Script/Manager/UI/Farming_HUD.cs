using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD vòng Farming: Rank, family đang chơi, kill / Kill Quota (hoặc tên boss khi đánh boss), và thông báo ngắn khi boss xuất hiện / lên Rank.
/// Gắn lên Panel HUD (cần CanvasGroup). Scene không phải Farming thì tự ẩn.
/// - Status Text: 2 dòng trạng thái. Kill Fill (tuỳ chọn): Image kiểu Filled để làm thanh kill.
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

    private CanvasGroup group;
    private Scene_Spawn_Director bound;
    private float announceUntil;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        if (announceGroup != null) announceGroup.alpha = 0f;
    }

    private void OnDisable() => Bind(null);

    private void Update()
    {
        if (bound != Scene_Spawn_Director.Active) Bind(Scene_Spawn_Director.Active);

        bool farming = Scene_Spawn_Director.IsFarming && bound != null;
        group.alpha = farming ? 1f : 0f;
        if (farming) Refresh();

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

    private void Refresh()
    {
        if (statusText != null)
        {
            string line2;
            if (bound.Phase == Farming_Phase.Boss)
            {
                Character_Stats boss = bound.Boss;
                line2 = boss != null
                    ? $"<color=#FF5A4A>BOSS</color> {CleanName(boss.name)}  {boss.CurrentHealth:0}/{boss.MaxHealth:0}"
                    : "<color=#FF5A4A>BOSS incoming...</color>";
            }
            else
            {
                line2 = $"Kills {bound.Kills} / {bound.KillQuota}";
            }

            statusText.text = $"<b>RANK {bound.CurrentRank}</b>  <color=#9A9A9A>{bound.CurrentPool.DisplayName}</color>\n{line2}";
        }

        if (killFill != null)
        {
            if (bound.Phase == Farming_Phase.Boss)
            {
                Character_Stats boss = bound.Boss;
                killFill.fillAmount = boss != null && boss.MaxHealth > 0f ? boss.CurrentHealth / boss.MaxHealth : 1f;
            }
            else
            {
                killFill.fillAmount = bound.KillQuota > 0 ? Mathf.Clamp01((float)bound.Kills / bound.KillQuota) : 0f;
            }
        }
    }

    private void HandleBossSpawned(Character_Stats boss, int rank)
    {
        Announce($"<color=#FF5A4A>BOSS</color>\n<size=60%>{CleanName(boss.name)}</size>");
    }

    private void HandleRankUp(int rank, Scene_Rule_Modifier difficulty, Scene_Rule_Modifier reward)
    {
        string mods = "";
        if (difficulty != null) mods += $"<color=#FF7A6B>{difficulty.DisplayName}</color>";
        if (reward != null) mods += (mods.Length > 0 ? "\n" : "") + $"<color=#F2C94C>{reward.DisplayName}</color>";
        Announce($"RANK {rank}" + (mods.Length > 0 ? $"\n<size=50%>{mods}</size>" : ""));
    }

    private void Announce(string message)
    {
        if (announceText == null) return;
        announceText.text = message;
        announceUntil = Time.unscaledTime + announceDuration;
    }

    private static string CleanName(string objectName) => objectName.Replace("(Clone)", "").Trim();
}
