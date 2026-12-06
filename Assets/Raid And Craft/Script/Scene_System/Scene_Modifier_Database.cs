using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Hệ số giá trị của stack bốc từ Rank này trở lên (bậc Rank).</summary>
[Serializable]
public struct Modifier_Rank_Tier
{
    [Min(1)] public int fromRank;
    [Tooltip("Nhân vào giá trị một stack. 1.5 = +10% thành +15%.")]
    [Min(0f)] public float scale;
}

/// <summary>
/// Danh sách MỌI Scene_Rule_Modifier: tra theo ModifierId (khi load save) và bốc ngẫu nhiên theo Rank (Farming).
/// Tạo asset: Create -> Raid And Craft -> Scene Modifier Database, rồi chuột phải -> "Thu thập mọi modifier".
/// Lên Rank: bốc 1 Difficulty + 1 Reward. Giá trị stack chốt theo bậc Rank lúc bốc. Trọng số giảm dần theo số stack đã có.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Scene Modifier Database", fileName = "Scene_Modifier_Database")]
public class Scene_Modifier_Database : ScriptableObject
{
    [SerializeField] private List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();

    [Header("Cộng dồn")]
    [Tooltip("Giá trị một stack theo bậc Rank lúc bốc. Lấy bậc có From Rank lớn nhất mà <= Rank.")]
    [SerializeField] private List<Modifier_Rank_Tier> rankTiers = new List<Modifier_Rank_Tier>
    {
        new Modifier_Rank_Tier { fromRank = 1, scale = 1f },
        new Modifier_Rank_Tier { fromRank = 5, scale = 1.5f },
        new Modifier_Rank_Tier { fromRank = 10, scale = 2f },
    };

    [Tooltip("Mỗi stack đã có nhân trọng số với hệ số này (0.8: stack thứ 2 còn 80%, thứ 3 còn 64%...). 1 = không giảm.")]
    [SerializeField, Range(0.05f, 1f)] private float stackWeightDecay = 0.8f;

    private Dictionary<string, Scene_Rule_Modifier> byId;
    private readonly List<Scene_Rule_Modifier> candidates = new List<Scene_Rule_Modifier>();
    private readonly List<float> candidateWeights = new List<float>();

    public IReadOnlyList<Scene_Rule_Modifier> Modifiers => modifiers;

    public Scene_Rule_Modifier Find(string modifierId)
    {
        if (string.IsNullOrEmpty(modifierId)) return null;
        EnsureBuilt();
        return byId.TryGetValue(modifierId, out Scene_Rule_Modifier m) ? m : null;
    }

    /// <summary>Hệ số giá trị cho một stack bốc ở Rank này.</summary>
    public float ScaleForRank(int rank)
    {
        float scale = 1f;
        int best = int.MinValue;
        foreach (Modifier_Rank_Tier t in rankTiers)
        {
            if (t.fromRank <= rank && t.fromRank > best) { best = t.fromRank; scale = t.scale; }
        }
        return scale;
    }

    /// <summary>
    /// Bốc 1 modifier loại <paramref name="kind"/> cho Rank này. Bỏ qua: không Rollable, khác loại, chưa đủ MinRank, Weight = 0,
    /// đã đủ MaxStacks (0 = không giới hạn), một modifier KHÁC cùng ExclusionGroup đang bật, hoặc modifier Reward đã chạm trần của Scene. Null nếu không còn món hợp lệ.
    /// </summary>
    public Scene_Rule_Modifier RollForRank(int rank, Scene_Modifier_Kind kind, IReadOnlyList<Active_Scene_Modifier> current, Scene_Rule_Values values = null)
    {
        candidates.Clear();
        candidateWeights.Clear();
        float total = 0f;

        foreach (Scene_Rule_Modifier m in modifiers)
        {
            if (m == null || !m.RollableByRank || m.Kind != kind || m.Weight <= 0f || rank < m.MinRank) continue;
            if (!IsAllowed(m, current, out int stacks)) continue;
            if (m.Kind == Scene_Modifier_Kind.Reward && m.IsRewardCapped(values)) continue; // thưởng đã chạm trần: không bốc thêm

            float w = m.Weight * Mathf.Pow(stackWeightDecay, stacks);
            candidates.Add(m);
            candidateWeights.Add(w);
            total += w;
        }

        if (total <= 0f) return null;

        float pick = UnityEngine.Random.value * total;
        for (int i = 0; i < candidates.Count; i++)
        {
            pick -= candidateWeights[i];
            if (pick < 0f) return candidates[i];
        }

        return candidates[candidates.Count - 1];
    }

    private static bool IsAllowed(Scene_Rule_Modifier m, IReadOnlyList<Active_Scene_Modifier> current, out int stacks)
    {
        stacks = 0;
        if (current == null) return true;

        foreach (Active_Scene_Modifier c in current)
        {
            if (c == null || c.Modifier == null) continue;
            if (c.Modifier == m) { stacks += c.Stacks; continue; }
            if (!string.IsNullOrEmpty(m.ExclusionGroup) && c.Modifier.ExclusionGroup == m.ExclusionGroup) return false;
        }

        return m.MaxStacks <= 0 || stacks < m.MaxStacks;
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
