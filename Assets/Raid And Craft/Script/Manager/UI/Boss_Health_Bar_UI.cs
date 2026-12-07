using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh máu boss trên màn hình: tên ở trên, thanh máu và số HP. Chỉ hiện khi có boss đang sống.
/// Farming: boss của Scene_Spawn_Director. Boss Rush / Scene khác: boss gần Player nhất trong số quái có Enemy_Reward.Rank = Boss.
/// Gắn lên object gốc của thanh (cần CanvasGroup). Fill: Image kiểu Filled (Horizontal) hoặc để trống và dùng Slider.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class Boss_Health_Bar_UI : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Danh hiệu boss (Boss_Signature.Title). Trống = không hiện; boss không có danh hiệu thì ẩn.")]
    [SerializeField] private TMP_Text titleText;
    [Tooltip("Vạch mốc phase: một object con của thanh (đang tắt), Pivot X 0.5. Mỗi phase của Boss_Signature nhân bản một vạch tại % máu. Trống = không vẽ.")]
    [SerializeField] private RectTransform phaseMarkerTemplate;
    [Tooltip("Chữ Announce của phase (Boss_Signature). Trống = báo qua dòng thông báo chung.")]
    [SerializeField] private TMP_Text announceText;
    [Tooltip("Thời gian hiện Announce (giây), mờ dần ở 0.5 giây cuối.")]
    [SerializeField, Min(0.5f)] private float announceDuration = 2.5f;
    [Tooltip("Vạch phase đã qua đổi sang màu này.")]
    [SerializeField] private Color passedMarkerColor = new Color(1f, 1f, 1f, 0.25f);
    [Tooltip("Image Type = Filled, Fill Method = Horizontal.")]
    [SerializeField] private Image fill;
    [Tooltip("Dùng Slider thay cho Image Filled (để trống nếu dùng Image).")]
    [SerializeField] private Slider slider;
    [Tooltip("Số HP (ví dụ 1200 / 3000). Trống = không hiện số.")]
    [SerializeField] private TMP_Text hpText;
    [Tooltip("Thanh tụt mượt về giá trị mới (giây). 0 = tức thì.")]
    [SerializeField, Min(0f)] private float smoothTime = 0.15f;

    private CanvasGroup group;
    private Character_Stats current;
    private Transform player;
    private float shown = 1f;
    private float velocity;
    private Boss_Signature signature;
    private float announceUntil;
    private readonly System.Collections.Generic.List<RectTransform> markers = new System.Collections.Generic.List<RectTransform>();

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = 0f;
        if (announceText != null) announceText.gameObject.SetActive(false);
    }

    private void OnDisable() => SetSignature(null);

    private void SetSignature(Boss_Signature value)
    {
        if (signature == value) return;
        if (signature != null && announceText != null) signature.OnAnnounce -= ShowAnnounce;
        signature = value;
        if (signature != null && announceText != null) signature.OnAnnounce += ShowAnnounce;
    }

    private void ShowAnnounce(string text)
    {
        announceText.text = text;
        announceText.alpha = 1f;
        announceText.gameObject.SetActive(true);
        announceUntil = Time.time + announceDuration;
    }

    private void UpdateAnnounce()
    {
        if (announceText == null || !announceText.gameObject.activeSelf) return;
        float left = announceUntil - Time.time;
        if (left <= 0f) announceText.gameObject.SetActive(false);
        else announceText.alpha = Mathf.Clamp01(left / 0.5f);
    }

    private void Update()
    {
        Character_Stats boss = FindBoss();
        if (boss != current)
        {
            current = boss;
            shown = boss != null && boss.MaxHealth > 0f ? boss.CurrentHealth / boss.MaxHealth : 1f;
            SetSignature(current != null ? current.GetComponent<Boss_Signature>() : null);
            if (current != null && nameText != null)
                nameText.text = signature != null ? signature.DisplayName : current.name.Replace("(Clone)", "").Trim();
            if (titleText != null)
            {
                bool hasTitle = signature != null && !string.IsNullOrEmpty(signature.Title);
                titleText.gameObject.SetActive(hasTitle);
                if (hasTitle) titleText.text = signature.Title;
            }
            BuildMarkers();
        }
        UpdateMarkers();
        UpdateAnnounce();

        group.alpha = current != null ? 1f : 0f;
        if (current == null) return;

        float target = current.MaxHealth > 0f ? Mathf.Clamp01(current.CurrentHealth / current.MaxHealth) : 0f;
        shown = smoothTime > 0f ? Mathf.SmoothDamp(shown, target, ref velocity, smoothTime) : target;

        if (fill != null) fill.fillAmount = shown;
        if (slider != null) slider.normalizedValue = shown;
        if (hpText != null) hpText.text = $"{current.CurrentHealth:0} / {current.MaxHealth:0}";
    }

    // Vạch phase đặt theo anchor X = % máu trong thanh (cha của template).
    private void BuildMarkers()
    {
        foreach (RectTransform m in markers) if (m != null) Destroy(m.gameObject);
        markers.Clear();
        if (phaseMarkerTemplate == null || signature == null) return;

        foreach (Boss_Phase phase in signature.Phases)
        {
            RectTransform m = Instantiate(phaseMarkerTemplate, phaseMarkerTemplate.parent);
            m.anchorMin = new Vector2(phase.healthThreshold, m.anchorMin.y);
            m.anchorMax = new Vector2(phase.healthThreshold, m.anchorMax.y);
            m.anchoredPosition = new Vector2(0f, m.anchoredPosition.y);
            m.gameObject.SetActive(true);
            markers.Add(m);
        }
    }

    private void UpdateMarkers()
    {
        if (signature == null) return;
        for (int i = 0; i < markers.Count; i++)
        {
            if (i >= signature.PhasesEntered || markers[i] == null) continue;
            if (markers[i].TryGetComponent(out Graphic g)) g.color = passedMarkerColor;
        }
    }

    private Character_Stats FindBoss()
    {
        Scene_Spawn_Director director = Scene_Spawn_Director.Active;
        if (Scene_Spawn_Director.IsFarming && director != null) return director.Boss;

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        Character_Stats best = null;
        float bestDistance = float.MaxValue;
        foreach (Enemy_Reward reward in Enemy_Reward.ActiveBosses)
        {
            Character_Stats stats = reward != null ? reward.Stats : null;
            if (stats == null || stats.IsDead) continue;

            float distance = player != null ? (stats.transform.position - player.position).sqrMagnitude : 0f;
            if (distance < bestDistance) { bestDistance = distance; best = stats; }
        }
        return best;
    }
}
