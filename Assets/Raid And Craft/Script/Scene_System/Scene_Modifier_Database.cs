using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Danh sách MỌI Scene_Rule_Modifier: tra theo ModifierId (khi load save) và bốc ngẫu nhiên theo Rank (Farming).
/// Tạo asset: Create -> Raid And Craft -> Scene Modifier Database, rồi chuột phải -> "Thu thập mọi modifier".
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Scene Modifier Database", fileName = "Scene_Modifier_Database")]
public class Scene_Modifier_Database : ScriptableObject
{
    [SerializeField] private List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();

    private Dictionary<string, Scene_Rule_Modifier> byId;
    private readonly List<Scene_Rule_Modifier> candidates = new List<Scene_Rule_Modifier>();

    public IReadOnlyList<Scene_Rule_Modifier> Modifiers => modifiers;

    public Scene_Rule_Modifier Find(string modifierId)
    {
        if (string.IsNullOrEmpty(modifierId)) return null;
        EnsureBuilt();
        return byId.TryGetValue(modifierId, out Scene_Rule_Modifier m) ? m : null;
    }

    /// <summary>
    /// Bốc 1 modifier cho Rank này, bỏ qua món: không Rollable, chưa đủ MinRank, Weight = 0,
    /// đã đủ MaxStacks, hoặc trùng ExclusionGroup với một modifier KHÁC đang có. Null nếu không còn món hợp lệ.
    /// </summary>
    public Scene_Rule_Modifier RollForRank(int rank, IReadOnlyList<Scene_Rule_Modifier> current)
    {
        candidates.Clear();
        float total = 0f;

        foreach (Scene_Rule_Modifier m in modifiers)
        {
            if (m == null || !m.RollableByRank || m.Weight <= 0f || rank < m.MinRank) continue;
            if (!IsAllowed(m, current)) continue;
            candidates.Add(m);
            total += m.Weight;
        }

        if (total <= 0f) return null;

        float pick = Random.value * total;
        foreach (Scene_Rule_Modifier m in candidates)
        {
            pick -= m.Weight;
            if (pick < 0f) return m;
        }

        return candidates[candidates.Count - 1];
    }

    private static bool IsAllowed(Scene_Rule_Modifier m, IReadOnlyList<Scene_Rule_Modifier> current)
    {
        if (current == null) return true;

        int stacks = 0;
        foreach (Scene_Rule_Modifier c in current)
        {
            if (c == null) continue;
            if (c == m) { if (++stacks >= m.MaxStacks) return false; continue; }
            if (!string.IsNullOrEmpty(m.ExclusionGroup) && c.ExclusionGroup == m.ExclusionGroup) return false;
        }

        return true;
    }

    private void OnEnable() => byId = null;

    private void EnsureBuilt()
    {
        if (byId != null) return;
        byId = new Dictionary<string, Scene_Rule_Modifier>(modifiers.Count);
        foreach (Scene_Rule_Modifier m in modifiers)
        {
            if (m == null) continue;
            if (!byId.TryAdd(m.ModifierId, m))
                Debug.LogWarning($"[{nameof(Scene_Modifier_Database)}] Trùng ModifierId '{m.ModifierId}' ({m.name}).", this);
        }
    }

#if UNITY_EDITOR
    private void OnValidate() => byId = null;

    [ContextMenu("Thu thập mọi modifier trong project")]
    private void CollectAll()
    {
        modifiers.Clear();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Scene_Rule_Modifier"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Scene_Rule_Modifier>(path);
            if (m != null) modifiers.Add(m);
        }

        byId = null;
        EnsureBuilt(); // báo trùng id ngay
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[{nameof(Scene_Modifier_Database)}] Đã thu thập {modifiers.Count} modifier.", this);
    }
#endif
}