using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>Một phase của boss: bật khi máu tụt xuống dưới Health Threshold (một lần mỗi phase).</summary>
[Serializable]
public class Boss_Phase
{
    [Tooltip("Bật khi máu <= tỉ lệ này (0.7 = 70%).")]
    [Range(0.01f, 0.99f)] public float healthThreshold = 0.5f;
    [Tooltip("Dòng chữ báo trên màn hình khi vào phase (trống = không báo). Tiếng Anh.")]
    public string announce;

    [Header("Enrage")]
    [Tooltip("Chỉ số cộng thêm khi vào phase (ví dụ ActionSpeed PercentAdd 0.3).")]
    public List<Stat_Modifier_Entry> enrageModifiers = new List<Stat_Modifier_Entry>();

    [Header("Gọi lính")]
    [Min(0)] public int summonCount;
    [Min(0.5f)] public float summonRadius = 4f;
    [Tooltip("Prefab lính. Trống = lấy creep của family hiện tại (Scene_Spawn_Director).")]
    public List<GameObject> summonPrefabs = new List<GameObject>();

    [Header("Skill")]
    [Tooltip("Skill thêm vào Enemy_AI khi vào phase.")]
    public List<Skill_Data> addSkills = new List<Skill_Data>();

    [Tooltip("Gắn VFX / âm thanh / animation.")]
    public UnityEvent onEnter = new UnityEvent();
}

/// <summary>
/// Boss đặc trưng (S5a). Gắn lên prefab boss cùng Character_Stats. Boss không có component này vẫn chạy như cũ.
/// - Tên + danh hiệu cho thanh máu boss.
/// - Chỉ số theo Rank: mỗi Rank của Scene (Farming) cộng thêm Per Rank Modifiers x (Rank - 1). Boss Rush = Rank 1 (không cộng).
/// - Phase theo % máu: Enrage (chỉ số), gọi lính, thêm skill, UnityEvent.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
public class Boss_Signature : MonoBehaviour
{
    [SerializeField] private string bossName;
    [Tooltip("Danh hiệu, ví dụ \"the Stone Warden\". Trống = không có.")]
    [SerializeField] private string title;

    [Header("Chỉ số theo Rank")]
    [Tooltip("Cộng thêm MỖI Rank trên Rank 1 (value x (Rank - 1)).")]
    [SerializeField] private List<Stat_Modifier_Entry> perRankModifiers = new List<Stat_Modifier_Entry>
    {
        new Stat_Modifier_Entry { stat = Player_Stat_Type.MaxHealth, modifierType = Player_Stat_Modifier_Type.PercentAdd, value = 0.15f },
        new Stat_Modifier_Entry { stat = Player_Stat_Type.PhysicDamageMin, modifierType = Player_Stat_Modifier_Type.PercentAdd, value = 0.08f },
        new Stat_Modifier_Entry { stat = Player_Stat_Type.PhysicDamageMax, modifierType = Player_Stat_Modifier_Type.PercentAdd, value = 0.08f },
        new Stat_Modifier_Entry { stat = Player_Stat_Type.MagicDamageMin, modifierType = Player_Stat_Modifier_Type.PercentAdd, value = 0.08f },
        new Stat_Modifier_Entry { stat = Player_Stat_Type.MagicDamageMax, modifierType = Player_Stat_Modifier_Type.PercentAdd, value = 0.08f },
    };

    [Header("Phase (sắp xếp tự động theo % máu giảm dần)")]
    [SerializeField] private List<Boss_Phase> phases = new List<Boss_Phase>();

    private Character_Stats stats;
    private int nextPhase;
    private readonly object rankSource = new object();
    private readonly object phaseSource = new object();

    /// <summary>Vào phase (chỉ số phase, bắt đầu từ 0).</summary>
    public event Action<int> OnPhaseEntered;
    /// <summary>Dòng Announce của phase. Có người nghe (Boss_Health_Bar_UI có Announce Text) thì không báo qua Scene_Transition nữa.</summary>
    public event Action<string> OnAnnounce;

    public string DisplayName => string.IsNullOrEmpty(bossName) ? name.Replace("(Clone)", "").Trim() : bossName;
    public string Title => title;
    public int Rank { get; private set; } = 1;
    /// <summary>Số phase đã vào.</summary>
    public int PhasesEntered => nextPhase;
    public IReadOnlyList<Boss_Phase> Phases => phases;

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
        phases.Sort((a, b) => b.healthThreshold.CompareTo(a.healthThreshold));
    }

    private void OnEnable() { if (stats != null) stats.OnVitalsChanged += CheckPhase; }
    private void OnDisable() { if (stats != null) stats.OnVitalsChanged -= CheckPhase; }

    // Start: sau khi Director đặt Rank và cùng lúc Enemy_Scene_Level đặt level; mỗi bên chỉ gỡ modifier của chính mình rồi hồi đầy máu.
    private void Start()
    {
        Scene_Spawn_Director director = Scene_Spawn_Director.Active;
        Rank = Scene_Spawn_Director.IsFarming && director != null ? director.CurrentRank : 1;

        stats.RemoveModifiersFromSource(rankSource);
        int steps = Rank - 1;
        if (steps > 0)
            foreach (Stat_Modifier_Entry e in perRankModifiers)
                stats.AddModifier(e.stat, new Player_Stat_Modifier(e.value * steps, e.modifierType, rankSource));

        if (!stats.IsDead) stats.RestoreFull();
    }

    private void CheckPhase()
    {
        if (stats.IsDead || nextPhase >= phases.Count || stats.MaxHealth <= 0f) return;

        float ratio = stats.CurrentHealth / stats.MaxHealth;
        // Một cú đánh lớn có thể vượt nhiều mốc: vào lần lượt từng phase.
        while (nextPhase < phases.Count && ratio <= phases[nextPhase].healthThreshold)
        {
            int index = nextPhase++;
            EnterPhase(index);
        }
    }

    private void EnterPhase(int index)
    {
        Boss_Phase phase = phases[index];

        foreach (Stat_Modifier_Entry e in phase.enrageModifiers)
            stats.AddModifier(e.stat, new Player_Stat_Modifier(e.value, e.modifierType, phaseSource));

        if (phase.addSkills.Count > 0 && TryGetComponent(out Enemy_AI ai))
            foreach (Skill_Data skill in phase.addSkills) ai.AddSkill(skill);

        for (int i = 0; i < phase.summonCount; i++) Summon(phase);

        if (!string.IsNullOrEmpty(phase.announce))
        {
            if (OnAnnounce != null) OnAnnounce.Invoke(phase.announce);
            else Scene_Transition.ReportMessage(phase.announce);
        }
        phase.onEnter?.Invoke();
        OnPhaseEntered?.Invoke(index);
    }

    private void Summon(Boss_Phase phase)
    {
        GameObject prefab = null;
        if (phase.summonPrefabs.Count > 0) prefab = phase.summonPrefabs[UnityEngine.Random.Range(0, phase.summonPrefabs.Count)];
        else if (Scene_Spawn_Director.Active != null && Scene_Spawn_Director.Active.HasFamilies) prefab = Scene_Spawn_Director.Active.CurrentPool.PickCreep();

        if (prefab == null)
        {
            Debug.LogWarning($"[{nameof(Boss_Signature)}] '{DisplayName}': không có lính để gọi (điền Summon Prefabs hoặc family cho Director).", this);
            return;
        }

        Vector2 o = UnityEngine.Random.insideUnitCircle * phase.summonRadius;
        Vector3 pos = transform.position + new Vector3(o.x, 0f, o.y);
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, phase.summonRadius, NavMesh.AllAreas)) pos = hit.position;

        GameObject minion = Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        if (minion.TryGetComponent(out NavMeshAgent agent) && agent.isOnNavMesh) agent.Warp(pos);
        if (minion.TryGetComponent(out Enemy_AI minionAi)) minionAi.AlwaysHunt = true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (GetComponent<Enemy_Reward>() is Enemy_Reward reward && reward.Rank != Enemy_Rank.Boss)
            Debug.LogWarning($"[{nameof(Boss_Signature)}] '{name}': Enemy_Reward.Rank nên là Boss (thanh máu boss tìm theo Rank).", this);
    }

    [ContextMenu("Test: vào phase kế tiếp")]
    private void DebugNextPhase()
    {
        if (!Application.isPlaying || nextPhase >= phases.Count) return;
        stats.TakeDamage(Mathf.Max(0f, stats.CurrentHealth - phases[nextPhase].healthThreshold * stats.MaxHealth + 1f));
    }
#endif
}
