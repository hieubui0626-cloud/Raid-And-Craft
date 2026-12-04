using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// KHOẢNG TRỐNG cho map modifier. Mỗi modifier là một asset ScriptableObject chỉnh Scene_Rule_Values
/// (level, tier, hệ số EXP/Coin/rơi đồ, thêm họ nguyên liệu...). Scene_Info giữ danh sách modifier đang bật
/// (khai báo sẵn trong Inspector hoặc thêm lúc chạy: Scene_Info.Active.AddModifier(...)), ví dụ khi Player dùng "bản đồ" có modifier.
/// Muốn kiểu modifier mới: kế thừa lớp này, ghi đè Apply. Modifier nên chỉ NHÂN hệ số / CỘNG offset để thứ tự áp không quan trọng.
/// </summary>
public abstract class Scene_Rule_Modifier : ScriptableObject
{
    [Tooltip("Id ổn định để lưu/tra cứu. Để trống thì dùng tên asset (đổi tên asset sẽ đổi id).")]
    [SerializeField] private string modifierId;
    [SerializeField] private string displayName = "Modifier";
    [TextArea, SerializeField] private string description;

    [Header("Bốc ngẫu nhiên theo Rank (Farming)")]
    [SerializeField] private bool rollableByRank;
    [SerializeField, Min(0f)] private float weight = 1f;
    [SerializeField, Min(1)] private int minRank = 1;
    [Tooltip("Hai modifier cùng nhóm không cùng xuất hiện. Để trống = không có nhóm.")]
    [SerializeField] private string exclusionGroup;
    [Tooltip("Số lần tối đa được cộng dồn trong một lượt.")]
    [SerializeField, Min(1)] private int maxStacks = 1;

    public string ModifierId => string.IsNullOrEmpty(modifierId) ? name : modifierId;
    public string DisplayName => displayName;
    public string Description => description;
    public bool RollableByRank => rollableByRank;
    public float Weight => weight;
    public int MinRank => minRank;
    public string ExclusionGroup => exclusionGroup;
    public int MaxStacks => maxStacks;

    /// <summary>Có làm Scene khó hơn không (dùng để kiểm tra modifier bốc ngẫu nhiên).</summary>
    public virtual bool HasDifficulty => false;
    /// <summary>Có tăng thưởng không.</summary>
    public virtual bool HasReward => false;

    public abstract void Apply(Scene_Rule_Values values);

    /// <summary>Các dòng mô tả hiệu ứng để hiện trên UI. Lớp con ghi đè.</summary>
    public virtual void GetEffectLines(List<string> lines) { }

    protected static string Percent(float multiplier, string label)
    {
        float p = (multiplier - 1f) * 100f;
        return $"{(p >= 0 ? "+" : "")}{p:0.##}% {label}";
    }

    protected static string FormatStat(Stat_Modifier_Entry e)
    {
        string stat = System.Text.RegularExpressions.Regex.Replace(e.stat.ToString(), "(?<=[a-z])(?=[A-Z])", " ");
        switch (e.modifierType)
        {
            case Player_Stat_Modifier_Type.PercentAdd: return $"{(e.value >= 0 ? "+" : "")}{e.value * 100f:0.##}% {stat}";
            case Player_Stat_Modifier_Type.PercentMult: return $"x{1f + e.value:0.##} {stat}";
            default: return $"{(e.value >= 0 ? "+" : "")}{e.value:0.##} {stat}";
        }
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (rollableByRank && !(HasDifficulty && HasReward))
            Debug.LogWarning($"{name}: modifier bốc theo Rank phải có cả phần khó lẫn phần thưởng.", this);
    }
#endif
}
