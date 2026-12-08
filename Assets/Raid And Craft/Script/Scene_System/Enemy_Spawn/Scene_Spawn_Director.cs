using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Pha của vòng Farming.</summary>
public enum Farming_Phase
{
    Hunting = 0, // spawn creep, đếm kill tới Kill Quota
    Boss = 1,    // boss đã gọi (hoặc đang chờ xuất hiện); kill creep không tính
}

/// <summary>
/// Điều phối quái của Scene (đặt MỘT cái). Giữ Enemy_Pool của Rank hiện tại, dùng cho cả Boss Rush (spawn point Role Creep/Boss) lẫn Farming.
/// Boss Rush: spawn point tự spawn như cũ.
/// Farming: Hunting (spawn creep dần, đếm kill) -> đủ Kill Quota thì gọi boss của family hiện tại -> hạ boss thì lên Rank
/// (level Scene tăng, bốc 1 modifier khó + 1 thưởng, bốc family mới, kill về 0) -> Hunting. Hạ boss đầu tiên = node Complete.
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
    [Tooltip("Tra family theo Id khi Continue lượt Farming đã lưu (cần cho family do modifier thêm).")]
    [SerializeField] private Enemy_Family_Database familyDatabase;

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
    private Character_Stats boss;
    private float bossSpawnTime = -1f;
    private bool firstBossReported;

    public static Scene_Spawn_Director Active => active;
    public static bool IsFarming => active != null && active.mode == Scene_Spawn_Mode.Farming && active.profile != null;

    public Scene_Spawn_Mode Mode => mode;
    public int CurrentRank { get; private set; } = 1;
    public int Kills { get; private set; }
    /// <summary>Dừng spawn creep (tự bật khi đánh boss nếu Profile cho phép; S4 dùng khi Player chết).</summary>
    public bool Paused { get; set; }
    public Farming_Phase Phase { get; private set; } = Farming_Phase.Hunting;
    /// <summary>Boss đang sống (null nếu chưa gọi hoặc đã chết).</summary>
    public Character_Stats Boss => boss != null && !boss.IsDead ? boss : null;
    public int AliveCount { get { alive.RemoveAll(s => s == null || s.IsDead); return alive.Count; } }
    public int MaxAlive => profile != null ? profile.MaxAlive(Values) : 0;
    public int KillQuota => profile != null ? profile.KillQuota(Values) : 0;

    /// <summary>Director có family nào để bốc không (Boss Rush có thể để trống).</summary>
    public bool HasFamilies => families.Exists(e => e.family != null && e.weight > 0f);

    /// <summary>Pool của Rank hiện tại (tự bốc lần đầu).</summary>
    public Enemy_Pool CurrentPool => pool ?? RollPool(CurrentRank);

    private static Scene_Rule_Values Values => Scene_Info.Active != null ? Scene_Info.Active.Values : null;

    public event Action<int, int> OnKillCountChanged;
    public event Action OnKillQuotaReached;
    public event Action<Enemy_Pool> OnPoolChanged;
    /// <summary>Boss xuất hiện (boss, Rank).</summary>
    public event Action<Character_Stats, int> OnBossSpawned;
    /// <summary>Lên Rank: (Rank mới, modifier khó, modifier thưởng). Modifier có thể null nếu không còn món hợp lệ.</summary>
    public event Action<int, Scene_Rule_Modifier, Scene_Rule_Modifier> OnRankUp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Awake()
    {
        if (active != null && active != this) Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Scene có hơn 1 Director.", this);
        active = this;
        if (IsFarming) Run_Loot_Bag.Begin();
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

        // Lượt mới có relic: ghi lượt ngay từ Rank 1 (vào save ở lần lưu kế tiếp: rời Scene, chết, thoát game, lên Rank)
        // để chết / thoát vẫn Continue được với modifier relic.
        if (!TryRestoreRun() && Scene_Info.Active != null && Scene_Info.Active.GetEntries(Scene_Modifier_Source.Relic).Count > 0)
            SaveRunState();
    }

    // ------------------------------------------------------------------
    // LƯU / CONTINUE LƯỢT FARMING
    // ------------------------------------------------------------------

    /// <summary>Có lượt đã lưu thì nối tiếp: Rank, level Scene, modifier, family. Kill và Phase luôn về đầu Rank (Hunting, kill 0).</summary>
    private bool TryRestoreRun()
    {
        Scene_State_Entry run = Scene_State_Store.GetRun();
        if (run == null) return false;

        CurrentRank = Mathf.Max(1, run.runRank);
        firstBossReported = CurrentRank > 1; // node đã Complete từ lần hạ boss đầu

        Scene_Info info = Scene_Info.Active;
        if (info != null)
        {
            info.SetRankLevelOffset((CurrentRank - 1) * profile.LevelsPerRank);
            Scene_Modifier_Database db = info.ModifierDatabase;
            if (db == null && run.runModifiers.Count > 0)
                Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Scene_Info chưa gán Modifier Database: không khôi phục được modifier của lượt.", info);

            foreach (Run_Modifier_Save m in run.runModifiers)
            {
                Scene_Rule_Modifier mod = db != null ? db.Find(m.modifierId) : null;
                if (mod == null) { Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Không tìm thấy modifier '{m.modifierId}' trong database.", this); continue; }
                info.RestoreEntry(mod, (Scene_Modifier_Source)m.source, m.stacks, m.magnitude);
            }
        }

        var picked = new List<Enemy_Family_Entry>();
        foreach (string id in run.runFamilyIds)
        {
            Enemy_Family family = FindFamily(id);
            if (family == null) continue;
            int index = families.FindIndex(e => e.family == family);
            picked.Add(new Enemy_Family_Entry { family = family, weight = index >= 0 && families[index].weight > 0f ? families[index].weight : 1f });
        }

        if (picked.Count > 0)
        {
            previousFamilies.Clear();
            foreach (var e in picked) previousFamilies.Add(e.family);
            pool = new Enemy_Pool(picked);
            OnPoolChanged?.Invoke(pool);
        }
        else RollPool(CurrentRank);

        Phase = Farming_Phase.Hunting;
        ResetKills();
        Scene_Transition.ReportMessage($"Continue run: Rank {CurrentRank}");
        return true;
    }

    private Enemy_Family FindFamily(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var e in families) if (e.family != null && e.family.FamilyId == id) return e.family;
        Enemy_Family found = familyDatabase != null ? familyDatabase.Find(id) : null;
        if (found == null) Debug.LogWarning($"[{nameof(Scene_Spawn_Director)}] Không tìm thấy family '{id}' (gán Family Database?). Bốc family mới.", this);
        return found;
    }

    /// <summary>Ghi lượt hiện tại vào Scene_State_Store (vào save ở lần lưu kế tiếp). Modifier Starting không lưu (Scene tự có).</summary>
    private void SaveRunState()
    {
        var familyIds = new List<string>();
        foreach (var e in CurrentPool.Entries) if (e.family != null) familyIds.Add(e.family.FamilyId);

        var mods = new List<Run_Modifier_Save>();
        Scene_Info info = Scene_Info.Active;
        if (info != null)
            foreach (Active_Scene_Modifier a in info.Entries)
            {
                if (a.Modifier == null || a.Source == Scene_Modifier_Source.Starting || a.Source == Scene_Modifier_Source.Atlas) continue;
                mods.Add(new Run_Modifier_Save { modifierId = a.Modifier.ModifierId, source = (int)a.Source, stacks = a.Stacks, magnitude = a.Magnitude });
            }

        Scene_State_Store.SetRun(CurrentRank, familyIds, mods);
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
        if (!IsFarming || anchors.Count == 0) return;

        if (bossSpawnTime >= 0f && Time.time >= bossSpawnTime) SpawnBoss();

        if (Paused || Time.time < nextSpawnTime) return;
        if (Phase == Farming_Phase.Boss && profile.PauseCreepsDuringBoss) return;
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
        if (Phase != Farming_Phase.Hunting) return; // kill trong lúc đánh boss không tính

        Kills++;
        OnKillCountChanged?.Invoke(Kills, KillQuota);
        if (Kills >= KillQuota) BeginBossPhase();
    }

    // ------------------------------------------------------------------
    // Boss và lên Rank
    // ------------------------------------------------------------------

    private void BeginBossPhase()
    {
        if (Phase == Farming_Phase.Boss) return;
        Phase = Farming_Phase.Boss;
        bossSpawnTime = Time.time + profile.BossSpawnDelay;
        OnKillQuotaReached?.Invoke();
    }

    private void SpawnBoss()
    {
        GameObject prefab = CurrentPool.PickBoss(CurrentRank);
        if (prefab == null)
        {
            Debug.LogError($"[{nameof(Scene_Spawn_Director)}] Family '{CurrentPool.DisplayName}' không có boss: bỏ qua boss, lên Rank luôn.", this);
            bossSpawnTime = -1f;
            RankUp();
            return;
        }

        if (!TryPickPosition(out Vector3 pos)) return; // thử lại frame sau
        bossSpawnTime = -1f;

        GameObject enemy = Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        if (enemy.TryGetComponent(out NavMeshAgent agent) && agent.isOnNavMesh) agent.Warp(pos);
        if (enemy.TryGetComponent(out Enemy_AI ai)) ai.AlwaysHunt = true;
        if (enemy.TryGetComponent(out Boss_Signature signature)) signature.FamilyId = CurrentPool.FindBossFamily(prefab)?.FamilyId;

        if (!enemy.TryGetComponent(out boss))
        {
            Debug.LogError($"[{nameof(Scene_Spawn_Director)}] Boss '{prefab.name}' không có Character_Stats: lên Rank luôn.", enemy);
            RankUp();
            return;
        }

        Character_Stats spawned = boss;
        spawned.OnDeath += () => HandleBossDeath(spawned);
        OnBossSpawned?.Invoke(spawned, CurrentRank);
    }

    private void HandleBossDeath(Character_Stats stats)
    {
        if (stats != boss) return;
        boss = null;

        // Hạ boss đầu tiên = node Complete (Map_Boss_Objective trên prefab cũng gọi được, hàm này bỏ qua nếu đã Complete).
        if (!firstBossReported)
        {
            firstBossReported = true;
            Player_Map_Progress progress = FindFirstObjectByType<Player_Map_Progress>();
            if (progress != null) progress.ReportBossDefeated();
        }

        RankUp();
    }

    /// <summary>Lên Rank: level Scene tăng, bốc 1 modifier khó + 1 thưởng, bốc family mới, kill về 0, quay lại Hunting.</summary>
    private void RankUp()
    {
        int newRank = CurrentRank + 1;

        Scene_Info info = Scene_Info.Active;
        Scene_Rule_Modifier difficulty = null, reward = null;
        if (info != null)
        {
            info.SetRankLevelOffset((newRank - 1) * profile.LevelsPerRank);
            (difficulty, reward) = info.RollRankUp(newRank);
        }

        // Chốt túi lượt của Rank vừa xong (gồm Coin của boss). Inventory đầy thì phần dư ở lại túi.
        int left = Run_Loot_Bag.Commit(null);
        if (left > 0) Scene_Transition.ReportMessage($"Inventory full: {left} item(s) stay in the run bag.");

        RollPool(newRank); // modifier vừa bốc có thể thêm family đặc biệt
        Phase = Farming_Phase.Hunting;
        ResetKills();
        SaveRunState();
        if (Save_Manager.Instance != null) Save_Manager.Instance.SaveNow();
        OnRankUp?.Invoke(newRank, difficulty, reward);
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
    [Header("Test (chỉ Editor)")]
    [SerializeField] private bool showDebugLabel;

    [ContextMenu("Test: bốc lại family (Rank hiện tại + 1)")]
    private void DebugReroll() { RollPool(CurrentRank + 1); Debug.Log($"Rank {CurrentRank}: {pool.DisplayName}", this); }

    [ContextMenu("Test: đủ kill (gọi boss)")]
    private void DebugQuota()
    {
        if (!IsFarming || Phase != Farming_Phase.Hunting) return;
        Kills = KillQuota;
        OnKillCountChanged?.Invoke(Kills, KillQuota);
        BeginBossPhase();
    }

    [ContextMenu("Test: hạ boss ngay")]
    private void DebugKillBoss()
    {
        if (Boss != null) Boss.ModifyHealth(-Boss.MaxHealth * 10f);
    }

    private void OnGUI()
    {
        if (!showDebugLabel) return;
        GUI.Label(new Rect(10, 10, 600, 22), $"Rank {CurrentRank}  Phase {Phase}  Family: {CurrentPool.DisplayName}" +
            (IsFarming ? $"  Kills {Kills}/{KillQuota}  Alive {AliveCount}/{MaxAlive}" : ""));
    }
#endif
}