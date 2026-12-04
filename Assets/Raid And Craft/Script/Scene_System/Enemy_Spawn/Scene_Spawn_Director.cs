using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Điều phối quái của Scene (đặt MỘT cái). Giữ Enemy_Pool của Rank hiện tại, dùng cho cả Boss Rush (spawn point Role Creep/Boss) lẫn Farming.
/// Farming: spawn creep dần tới giới hạn sống cùng lúc và đếm kill. Boss Rush: spawn point tự spawn như cũ.
/// </summary>
[DisallowMultipleComponent]
public class Scene_Spawn_Director : MonoBehaviour
{
    [SerializeField] private Scene_Spawn_Mode mode = Scene_Spawn_Mode.BossRush;

    [Header("Family")]
    [SerializeField] private List<Enemy_Family_Entry> families = new List<Enemy_Family_Entry>();
    [Tooltip("Số family trộn mỗi Rank (1 = không trộn). Modifier có thể cộng thêm.")]
    [SerializeField, Min(1)] private int familiesPerRank = 1;
    [Tooltip("Không lặp lại family của Rank trước nếu còn family khác.")]
    [SerializeField] private bool avoidRepeat = true;

    [Header("Farming")]
    [SerializeField] private Encounter_Profile profile;
    [Tooltip("Điểm neo. Trống = vị trí mọi Enemy_Spawn_Point.")]
    [SerializeField] private List<Transform> anchors = new List<Transform>();
    [SerializeField] private bool creepsAlwaysHunt = true;

    private static Scene_Spawn_Director active;
    private readonly List<Character_Stats> alive = new List<Character_Stats>();
    private readonly List<Enemy_Family> previousFamilies = new List<Enemy_Family>();
    private Enemy_Pool pool;
    private Transform player;
    private float nextSpawnTime;

    public static Scene_Spawn_Director Active => active;
    public static bool IsFarming => active != null && active.mode == Scene_Spawn_Mode.Farming && active.profile != null;

    public Scene_Spawn_Mode Mode => mode;
    public int CurrentRank { get; private set; } = 1;
    public int Kills { get; private set; }
    public bool Paused { get; set; }
    public int AliveCount { get { alive.RemoveAll(s => s == null || s.IsDead); return alive.Count; } }
    public int MaxAlive => profile != null ? profile.MaxAlive(Values) : 0;
    public int KillQuota => profile != null ? profile.KillQuota(Values) : 0;

    /// <summary>Pool của Rank hiện tại (tự bốc lần đầu).</summary>
    public Enemy_Pool CurrentPool => pool ?? RollPool(CurrentRank);

    private static Scene_Rule_Values Values => Scene_Info.Active != null ? Scene_Info.Active.Values : null;

    public event Action<int, int> OnKillCountChanged;
    public event Action OnKillQuotaReached;
    public event Action<Enemy_Pool> OnPoolChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Awake()
    {
        if (active != null && active != this) Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Scene có hơn 1 Director.", this);
        active = this;
    }

    private void OnDestroy() { if (active == this) active = null; }

    private void Start()
    {
        Scene_Info info = Scene_Info.Active;
        if (info != null && info.Rules == null && info.Modifiers.Count > 0)
            Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Scene có modifier nhưng chưa gán Rules: modifier KHÔNG có tác dụng.", info);

        if (mode == Scene_Spawn_Mode.Farming && profile == null)
            Debug.LogError($"[{nameof(Scene_Spawn_Director)}] Farming cần Encounter Profile; tạm chạy như Boss Rush.", this);
        if (!IsFarming) return;

        if (anchors.Count == 0)
            foreach (Enemy_Spawn_Point p in FindObjectsByType<Enemy_Spawn_Point>(FindObjectsSortMode.None)) anchors.Add(p.transform);
        if (anchors.Count == 0) Debug.LogError($"[{nameof(Scene_Spawn_Director)}] Farming cần ít nhất 1 điểm neo.", this);

        GameObject p0 = GameObject.FindGameObjectWithTag("Player");
        if (p0 != null) player = p0.transform;
    }

    /// <summary>Bốc family cho một Rank (S3 gọi khi lên Rank). Gồm family của Scene + family do modifier thêm.</summary>
    public Enemy_Pool RollPool(int rank)
    {
        CurrentRank = Mathf.Max(1, rank);
        Scene_Rule_Values v = Values;

        var candidates = new List<Enemy_Family_Entry>();
        void AddAll(IEnumerable<Enemy_Family_Entry> list)
        {
            foreach (var e in list)
                if (e.family != null && e.weight > 0f && !candidates.Exists(c => c.family == e.family)) candidates.Add(e);
        }
        AddAll(families);
        if (v != null) AddAll(v.extraEnemyFamilies);

        int count = Mathf.Max(1, familiesPerRank + (v != null ? v.extraMixedFamilies : 0));

        if (avoidRepeat)
            for (int i = candidates.Count - 1; i >= 0 && candidates.Count > count; i--)
                if (previousFamilies.Contains(candidates[i].family)) candidates.RemoveAt(i);

        var picked = new List<Enemy_Family_Entry>();
        while (picked.Count < count && candidates.Count > 0)
        {
            float total = 0f;
            foreach (var c in candidates) total += c.weight;
            float pick = UnityEngine.Random.value * total;
            int index = candidates.Count - 1;
            for (int i = 0; i < candidates.Count; i++) if ((pick -= candidates[i].weight) < 0f) { index = i; break; }
            picked.Add(candidates[index]);
            candidates.RemoveAt(index);
        }

        if (picked.Count == 0) Debug.LogError($"[{nameof(Scene_Spawn_Director)}] Không có family nào để bốc (kiểm tra danh sách và Weight).", this);

        previousFamilies.Clear();
        foreach (var e in picked) previousFamilies.Add(e.family);
        pool = new Enemy_Pool(picked);
        OnPoolChanged?.Invoke(pool);
        return pool;
    }

    private void Update()
    {
        if (!IsFarming || Paused || anchors.Count == 0 || Time.time < nextSpawnTime) return;
        if (AliveCount >= MaxAlive) return;

        nextSpawnTime = Time.time + profile.SpawnInterval(Values);
        SpawnCreep();
    }

    private void SpawnCreep()
    {
        GameObject prefab = CurrentPool.PickCreep();
        if (prefab == null || !TryPickPosition(out Vector3 pos)) return;

        GameObject enemy = Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        if (enemy.TryGetComponent(out NavMeshAgent agent) && agent.isOnNavMesh) agent.Warp(pos);
        if (creepsAlwaysHunt && enemy.TryGetComponent(out Enemy_AI ai)) ai.AlwaysHunt = true;

        if (enemy.TryGetComponent(out Character_Stats stats))
        {
            alive.Add(stats);
            stats.OnDeath += () => HandleCreepDeath(stats);
        }
    }

    private void HandleCreepDeath(Character_Stats stats)
    {
        alive.Remove(stats);
        Kills++;
        OnKillCountChanged?.Invoke(Kills, KillQuota);
        if (Kills == KillQuota) OnKillQuotaReached?.Invoke();
    }

    public void ResetKills()
    {
        Kills = 0;
        OnKillCountChanged?.Invoke(Kills, KillQuota);
    }

    private bool TryPickPosition(out Vector3 position)
    {
        for (int i = 0; i < 12; i++)
        {
            Transform a = anchors[UnityEngine.Random.Range(0, anchors.Count)];
            if (a == null) continue;
            Vector2 o = UnityEngine.Random.insideUnitCircle * profile.AnchorRadius;
            if (!NavMesh.SamplePosition(a.position + new Vector3(o.x, 0f, o.y), out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (player != null && Vector3.Distance(hit.position, player.position) < profile.MinPlayerDistance) continue;
            position = hit.position;
            return true;
        }
        position = default;
        return false;
    }

#if UNITY_EDITOR
    [ContextMenu("Test: bốc lại family (Rank hiện tại + 1)")]
    private void DebugReroll() => Debug.Log($"Rank {RollPool(CurrentRank + 1) != null}: {pool.DisplayName}", this);

    private void OnGUI()
    {
        GUI.Label(new Rect(10, 10, 500, 22), $"[{mode}] Rank {CurrentRank}  Family: {CurrentPool.DisplayName}" +
            (IsFarming ? $"  Kills {Kills}/{KillQuota}  Alive {AliveCount}/{MaxAlive}" : ""));
    }
#endif
}