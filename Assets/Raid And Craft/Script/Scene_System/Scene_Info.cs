using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Loại Scene, dùng để quyết định có lưu vị trí Player hay không.</summary>
public enum Scene_Kind
{
    /// <summary>Scene "base" (thị trấn/căn cứ): lưu vị trí Player, mở game lại sẽ vào đúng Scene này, đúng chỗ đã đứng.</summary>
    Base = 0,

    /// <summary>Scene tạm (Arena, map phiêu lưu, World Map...): KHÔNG lưu vị trí. Thoát game ở đây thì lần sau vào lại Scene base gần nhất.</summary>
    Instance = 1,
}

/// <summary>
/// Đặt MỘT object trong mỗi Scene có thể có Player (không bắt buộc, Scene không có component này được coi là Base).
/// Chỉ khai báo "Scene này là loại gì"; việc lưu/nạp nằm ở Player_Save và Save_Manager.
/// Mọi Scene dùng cho save (cả Base lẫn Instance) cần nằm trong Build Settings để nạp được bằng tên.
/// </summary>
[DisallowMultipleComponent]
public class Scene_Info : MonoBehaviour
{
    [SerializeField] private Scene_Kind kind = Scene_Kind.Base;

    [Tooltip("Quy chế của Scene cho quái: level, hệ số EXP, họ nguyên liệu rơi và tier. Trống = quái giữ level prefab, EXP gốc, không rơi nguyên liệu theo quy chế.")]
    [SerializeField] private Scene_Rules rules;

    [Tooltip("Modifier đang bật ngay khi vào Scene (map modifier). Thêm/bớt lúc chạy bằng AddModifier/RemoveModifier. Không lưu vào save: Scene dựng lại quy chế mỗi lần nạp.")]
    [SerializeField] private List<Scene_Rule_Modifier> startingModifiers = new List<Scene_Rule_Modifier>();

    [Tooltip("Database để bốc modifier theo Rank (Farming) và tra id khi load lượt. Trống = Scene không bốc modifier theo Rank.")]
    [SerializeField] private Scene_Modifier_Database modifierDatabase;

    private static Scene_Info active;
    private readonly List<Active_Scene_Modifier> entries = new List<Active_Scene_Modifier>();
    private readonly List<Scene_Rule_Modifier> modifierView = new List<Scene_Rule_Modifier>();
    private Scene_Rule_Values values;
    private bool modifiersInitialized;

    /// <summary>Bắn khi danh sách modifier đổi. Quái ĐÃ xuất hiện giữ chỉ số cũ; thưởng tính lúc chết nên dùng giá trị mới.</summary>
    public event Action OnRulesChanged;

    public static Scene_Info Active
    {
        get
        {
            if (active == null) active = FindFirstObjectByType<Scene_Info>();
            return active;
        }
    }

    public Scene_Kind Kind => kind;
    public Scene_Rules Rules => rules;
    public Scene_Modifier_Database ModifierDatabase => modifierDatabase;

    /// <summary>Level Scene cộng thêm theo Rank Farming (Director đặt khi lên Rank). Không lưu ở đây: S4 lưu Rank của lượt.</summary>
    public int RankLevelOffset { get; private set; }

    public void SetRankLevelOffset(int offset)
    {
        if (RankLevelOffset == offset) return;
        RankLevelOffset = offset;
        Changed();
    }

    public Scene_Rule_Values Values
    {
        get
        {
            EnsureModifiers();
            if (values == null && rules != null)
            {
                values = new Scene_Rule_Values(rules);
                values.levelOffset += RankLevelOffset;
                foreach (Active_Scene_Modifier e in entries) if (e.Modifier != null) e.Modifier.Apply(values, e.Magnitude);
            }

            return values;
        }
    }

    /// <summary>Mọi modifier đang bật, mỗi dòng kèm nguồn, số stack và tổng hệ số.</summary>
    public IReadOnlyList<Active_Scene_Modifier> Entries
    {
        get { EnsureModifiers(); return entries; }
    }

    /// <summary>Các modifier đang bật (mỗi dòng một lần, không lặp theo stack).</summary>
    public IReadOnlyList<Scene_Rule_Modifier> Modifiers
    {
        get { EnsureModifiers(); return modifierView; }
    }

    /// <summary>Dòng modifier đang bật của một nguồn.</summary>
    public List<Active_Scene_Modifier> GetEntries(Scene_Modifier_Source source)
    {
        EnsureModifiers();
        return entries.FindAll(e => e.Source == source);
    }

    /// <summary>Tổng số stack của một modifier (mọi nguồn).</summary>
    public int GetStacks(Scene_Rule_Modifier modifier)
    {
        EnsureModifiers();
        int stacks = 0;
        foreach (Active_Scene_Modifier e in entries) if (e.Modifier == modifier) stacks += e.Stacks;
        return stacks;
    }

    /// <summary>Thêm 1 stack (cùng modifier + cùng nguồn thì cộng dồn vào dòng đã có). Scale = hệ số chốt của stack này.</summary>
    public void AddModifier(Scene_Rule_Modifier modifier, Scene_Modifier_Source source = Scene_Modifier_Source.Other, float scale = 1f)
    {
        if (modifier == null) return;
        EnsureModifiers();
        AddStackInternal(modifier, source, scale);
        Changed();
    }

    /// <summary>Gỡ cả dòng modifier này (mọi stack, mọi nguồn).</summary>
    public bool RemoveModifier(Scene_Rule_Modifier modifier)
    {
        EnsureModifiers();
        if (entries.RemoveAll(e => e.Modifier == modifier) == 0) return false;
        Changed();
        return true;
    }

    /// <summary>Xoá mọi modifier của một nguồn (ví dụ Reset lượt: xoá Rank và Relic, giữ Starting). Trả về số dòng đã xoá.</summary>
    public int ClearSource(Scene_Modifier_Source source)
    {
        EnsureModifiers();
        int removed = entries.RemoveAll(e => e.Source == source);
        if (removed > 0) Changed();
        return removed;
    }

    /// <summary>Như SetModifiers nhưng mỗi phần tử mang hệ số riêng (Atlas: giá trị theo cấp node).</summary>
    public void SetModifiers(IEnumerable<KeyValuePair<Scene_Rule_Modifier, float>> list, Scene_Modifier_Source source)
    {
        EnsureModifiers();
        entries.RemoveAll(e => e.Source == source);
        if (list != null)
            foreach (KeyValuePair<Scene_Rule_Modifier, float> p in list)
                if (p.Key != null && p.Value > 0f) AddStackInternal(p.Key, source, p.Value);
        Changed();
    }

    /// <summary>Thay toàn bộ modifier của MỘT nguồn bằng danh sách mới (mỗi phần tử 1 stack hệ số 1; lặp lại = nhiều stack).</summary>
    public void SetModifiers(IEnumerable<Scene_Rule_Modifier> list, Scene_Modifier_Source source)
    {
        EnsureModifiers();
        entries.RemoveAll(e => e.Source == source);
        if (list != null)
            foreach (Scene_Rule_Modifier m in list) if (m != null) AddStackInternal(m, source, 1f);
        Changed();
    }

    /// <summary>Khôi phục một dòng đã lưu (S4: load lượt). Thay dòng cùng modifier + nguồn nếu có.</summary>
    public void RestoreEntry(Scene_Rule_Modifier modifier, Scene_Modifier_Source source, int stacks, float magnitude)
    {
        if (modifier == null || stacks <= 0) return;
        EnsureModifiers();
        entries.RemoveAll(e => e.Modifier == modifier && e.Source == source);
        entries.Add(new Active_Scene_Modifier(modifier, source, stacks, magnitude));
        Changed();
    }

    /// <summary>
    /// Bốc 1 modifier loại <paramref name="kind"/> theo Rank, chốt hệ số theo bậc Rank và cộng vào nguồn Rank.
    /// Trả về modifier đã thêm; null nếu không có database hoặc không còn món hợp lệ.
    /// </summary>
    public Scene_Rule_Modifier RollRankModifier(int rank, Scene_Modifier_Kind kind)
    {
        if (modifierDatabase == null)
        {
            Debug.LogWarning($"[{nameof(Scene_Info)}] Chưa gán Modifier Database, không bốc được modifier theo Rank.", this);
            return null;
        }

        EnsureModifiers();
        Scene_Rule_Modifier picked = modifierDatabase.RollForRank(rank, kind, entries, Values);
        if (picked != null) AddModifier(picked, Scene_Modifier_Source.Rank, modifierDatabase.ScaleForRank(rank));
        return picked;
    }

    /// <summary>Lên Rank: bốc 1 dòng khó + 1 dòng thưởng. Phần tử null = không còn món hợp lệ của loại đó.</summary>
    public (Scene_Rule_Modifier difficulty, Scene_Rule_Modifier reward) RollRankUp(int rank)
    {
        return (RollRankModifier(rank, Scene_Modifier_Kind.Difficulty), RollRankModifier(rank, Scene_Modifier_Kind.Reward));
    }

    private void AddStackInternal(Scene_Rule_Modifier modifier, Scene_Modifier_Source source, float scale)
    {
        Active_Scene_Modifier entry = entries.Find(e => e.Modifier == modifier && e.Source == source);
        if (entry != null) entry.AddStack(scale);
        else entries.Add(new Active_Scene_Modifier(modifier, source, 1, scale));
    }

    private void EnsureModifiers()
    {
        if (modifiersInitialized) return;
        modifiersInitialized = true;
        foreach (Scene_Rule_Modifier m in startingModifiers)
            if (m != null) AddStackInternal(m, Scene_Modifier_Source.Starting, 1f);
        RebuildView();
    }

    private void RebuildView()
    {
        modifierView.Clear();
        foreach (Active_Scene_Modifier e in entries) if (e.Modifier != null) modifierView.Add(e.Modifier);
    }

    private void Changed()
    {
        RebuildView();
        values = null;
        OnRulesChanged?.Invoke();
    }

#if UNITY_EDITOR
    [Header("Test (chỉ Editor)")]
    [SerializeField, Min(1)] private int debugRank = 1;

    [ContextMenu("Test: lên Rank (bốc 1 khó + 1 thưởng)")]
    private void DebugRankUp()
    {
        var (difficulty, reward) = RollRankUp(debugRank);
        Debug.Log($"Rank {debugRank}: khó = {(difficulty != null ? difficulty.DisplayName : "null")}, thưởng = {(reward != null ? reward.DisplayName : "null")}", this);
        debugRank++;
        DebugList();
    }

    [ContextMenu("Test: lên Rank 10 lần")]
    private void DebugRankUp10()
    {
        for (int i = 0; i < 10; i++) { RollRankUp(debugRank); debugRank++; }
        DebugList();
    }

    [ContextMenu("Test: xoá modifier nguồn Rank")]
    private void DebugClearRank()
    {
        Debug.Log($"Đã xoá {ClearSource(Scene_Modifier_Source.Rank)} dòng modifier Rank.", this);
        debugRank = 1;
        DebugList();
    }

    [ContextMenu("Test: liệt kê modifier đang bật")]
    private void DebugList()
    {
        EnsureModifiers();
        var sb = new System.Text.StringBuilder($"{entries.Count} dòng modifier đang bật:");
        foreach (Active_Scene_Modifier e in entries)
            sb.Append($"\n- [{e.Source}] {(e.Modifier != null ? e.Modifier.DisplayName : "null")} x{e.Stacks} (hệ số {e.Magnitude:0.##})");
        Scene_Rule_Values v = Values;
        if (v != null)
            sb.Append($"\nEXP x{v.ExpMultiplier:0.##}  Coin x{v.CoinMultiplier:0.##}  Rơi x{v.DropChanceMultiplier:0.##}/x{v.DropCountMultiplier:0.##}  Tier +{v.TierOffset}  Level {v.Level}");
        Debug.Log(sb.ToString(), this);
    }
#endif

    

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active = null;
    }

    private void OnEnable()
    {
        Scene_State_Store.NotifySceneEntered();
        active = this;

        // Relic (S6): vào lượt mới từ World Map với relic trong lưới -> thêm modifier nguồn Relic.
        var relicMods = new List<Scene_Rule_Modifier>();
        if (Relic_Run_Carrier.TryTake(gameObject.scene.name, relicMods))
            foreach (Scene_Rule_Modifier m in relicMods) AddModifier(m, Scene_Modifier_Source.Relic);
    }

    private void OnDisable()
    {
        if (active == this) active = null;
    }
}
