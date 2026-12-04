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
    // Hai list song song: modifiers[i] đến từ sources[i].
    private readonly List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();
    private readonly List<Scene_Modifier_Source> sources = new List<Scene_Modifier_Source>();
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

    public Scene_Rule_Values Values
    {
        get
        {
            EnsureModifiers();
            if (values == null && rules != null)
            {
                values = new Scene_Rule_Values(rules);
                foreach (Scene_Rule_Modifier m in modifiers) if (m != null) m.Apply(values);
            }

            return values;
        }
    }

    /// <summary>Mọi modifier đang bật (mọi nguồn).</summary>
    public IReadOnlyList<Scene_Rule_Modifier> Modifiers
    {
        get { EnsureModifiers(); return modifiers; }
    }

    /// <summary>Modifier đang bật của một nguồn.</summary>
    public List<Scene_Rule_Modifier> GetModifiers(Scene_Modifier_Source source)
    {
        EnsureModifiers();
        var result = new List<Scene_Rule_Modifier>();
        for (int i = 0; i < modifiers.Count; i++) if (sources[i] == source) result.Add(modifiers[i]);
        return result;
    }

    public void AddModifier(Scene_Rule_Modifier modifier, Scene_Modifier_Source source = Scene_Modifier_Source.Other)
    {
        if (modifier == null) return;
        EnsureModifiers();
        modifiers.Add(modifier);
        sources.Add(source);
        Changed();
    }

    /// <summary>Gỡ một bản (bản thêm sau cùng) của modifier này.</summary>
    public bool RemoveModifier(Scene_Rule_Modifier modifier)
    {
        EnsureModifiers();
        int index = modifiers.LastIndexOf(modifier);
        if (index < 0) return false;
        modifiers.RemoveAt(index);
        sources.RemoveAt(index);
        Changed();
        return true;
    }

    /// <summary>Xoá mọi modifier của một nguồn (ví dụ Reset lượt: xoá Rank và Relic, giữ Starting).</summary>
    public int ClearSource(Scene_Modifier_Source source)
    {
        EnsureModifiers();
        int removed = 0;
        for (int i = modifiers.Count - 1; i >= 0; i--)
        {
            if (sources[i] != source) continue;
            modifiers.RemoveAt(i);
            sources.RemoveAt(i);
            removed++;
        }

        if (removed > 0) Changed();
        return removed;
    }

    /// <summary>Thay toàn bộ modifier của MỘT nguồn, nguồn khác giữ nguyên (ví dụ dùng relic mới khi mở lượt).</summary>
    public void SetModifiers(IEnumerable<Scene_Rule_Modifier> list, Scene_Modifier_Source source)
    {
        EnsureModifiers();
        for (int i = modifiers.Count - 1; i >= 0; i--)
        {
            if (sources[i] != source) continue;
            modifiers.RemoveAt(i);
            sources.RemoveAt(i);
        }

        if (list != null)
        {
            foreach (Scene_Rule_Modifier m in list)
            {
                if (m == null) continue;
                modifiers.Add(m);
                sources.Add(source);
            }
        }

        Changed();
    }

    /// <summary>
    /// Bốc 1 modifier theo Rank từ database (xét mọi modifier đang bật cho MaxStacks/ExclusionGroup) và bật nó với nguồn Rank.
    /// Trả về modifier đã thêm, null nếu không có database hoặc không còn món hợp lệ.
    /// </summary>
    public Scene_Rule_Modifier RollRankModifier(int rank)
    {
        if (modifierDatabase == null)
        {
            Debug.LogWarning($"[{nameof(Scene_Info)}] Chưa gán Modifier Database, không bốc được modifier theo Rank.", this);
            return null;
        }

        EnsureModifiers();
        Scene_Rule_Modifier picked = modifierDatabase.RollForRank(rank, modifiers);
        if (picked != null) AddModifier(picked, Scene_Modifier_Source.Rank);
        return picked;
    }

    private void EnsureModifiers()
    {
        if (modifiersInitialized) return;
        modifiersInitialized = true;
        foreach (Scene_Rule_Modifier m in startingModifiers)
        {
            if (m == null) continue;
            modifiers.Add(m);
            sources.Add(Scene_Modifier_Source.Starting);
        }
    }

    private void Changed()
    {
        values = null;
        OnRulesChanged?.Invoke();
    }

#if UNITY_EDITOR
    [Header("Test (chỉ Editor)")]
    [SerializeField, Min(1)] private int debugRank = 1;

    [ContextMenu("Test: bốc modifier theo Debug Rank")]
    private void DebugRoll()
    {
        Scene_Rule_Modifier m = RollRankModifier(debugRank);
        Debug.Log($"Rank {debugRank}: {(m != null ? m.DisplayName : "null")}", this);
        DebugList();
    }

    [ContextMenu("Test: xoá modifier nguồn Rank")]
    private void DebugClearRank()
    {
        Debug.Log($"Đã xoá {ClearSource(Scene_Modifier_Source.Rank)} modifier Rank.", this);
        DebugList();
    }

    [ContextMenu("Test: liệt kê modifier đang bật")]
    private void DebugList()
    {
        EnsureModifiers();
        var sb = new System.Text.StringBuilder($"{modifiers.Count} modifier đang bật:");
        for (int i = 0; i < modifiers.Count; i++)
            sb.Append($"\n- [{sources[i]}] {(modifiers[i] != null ? modifiers[i].DisplayName : "null")}");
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
    }

    private void OnDisable()
    {
        if (active == this) active = null;
    }
}
