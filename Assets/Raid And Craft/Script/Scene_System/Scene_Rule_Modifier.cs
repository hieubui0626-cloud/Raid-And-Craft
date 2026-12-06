using System.Collections.Generic;
using UnityEngine;

/// <summary>Loại modifier: lên Rank bốc 1 Difficulty + 1 Reward. Mixed (vừa khó vừa thưởng) không bốc theo Rank: dùng cho Starting, relic, modifier đặc biệt.</summary>
public enum Scene_Modifier_Kind
{
    Difficulty = 0,
    Reward = 1,
    Mixed = 2,
}

/// <summary>
/// Map modifier: asset ScriptableObject chỉnh Scene_Rule_Values. Scene_Info giữ danh sách modifier đang bật kèm số stack.
/// CỘNG DỒN: mọi hệ số đều CỘNG (+10% mỗi stack), không nhân. Magnitude = tổng hệ số các stack (mỗi stack chốt hệ số theo bậc Rank lúc bốc;
/// stack không theo Rank = 1). Muốn kiểu modifier mới: kế thừa lớp này, ghi đè Apply(values, magnitude).
/// </summary>
public abstract class Scene_Rule_Modifier : ScriptableObject
{
    [Tooltip("Id ổn định để lưu/tra cứu. Để trống thì dùng tên asset (đổi tên asset sẽ đổi id).")]
    [SerializeField] private string modifierId;
    [SerializeField] private string displayName = "Modifier";
    [TextArea, SerializeField] private string description;

    [Tooltip("Difficulty / Reward: được bốc khi lên Rank (mỗi Rank 1 dòng mỗi loại). Mixed: không bốc theo Rank.")]
    [SerializeField] private Scene_Modifier_Kind kind = Scene_Modifier_Kind.Mixed;

    [Header("Bốc ngẫu nhiên theo Rank (Farming)")]
    [SerializeField] private bool rollableByRank;
    [SerializeField, Min(0f)] private float weight = 1f;
    [SerializeField, Min(1)] private int minRank = 1;
    [Tooltip("Hai modifier KHÁC nhau cùng nhóm không cùng xuất hiện (mỗi cái vẫn tự cộng dồn). Để trống = không có nhóm.")]
    [SerializeField] private string exclusionGroup;
    [Tooltip("Số stack tối đa trong một lượt. 0 = không giới hạn.")]
    [SerializeField, Min(0)] private int maxStacks = 0;

    public string ModifierId => string.IsNullOrEmpty(modifierId) ? name : modifierId;
    public string DisplayName => displayName;
    public string Description => description;
    public Scene_Modifier_Kind Kind => kind;
    public bool RollableByRank => rollableByRank && kind != Scene_Modifier_Kind.Mixed;
    public float Weight => weight;
    public int MinRank => minRank;
    public string ExclusionGroup => exclusionGroup;
    public int MaxStacks => maxStacks;

    /// <summary>Có làm Scene khó hơn không.</summary>
    public virtual bool HasDifficulty => false;
    /// <summary>Có tăng thưởng không.</summary>
    public virtual bool HasReward => false;

    /// <summary>Áp modifier với tổng hệ số các stack (1 stack thường = 1).</summary>
    public abstract void Apply(Scene_Rule_Values values, float magnitude);

    /// <summary>Áp đúng 1 stack hệ số 1 (tooltip World Map, code cũ).</summary>
    public void Apply(Scene_Rule_Values values) => Apply(values, 1f);

    /// <summary>
    /// Các dòng mô tả hiệu ứng (đã nhân magnitude), tách phần khó và phần thưởng để UI xếp thành cụm.
    /// values (có thể null): quy chế hiện tại, để ghi chú dòng thưởng đã chạm trần của Scene.
    /// </summary>
    public virtual void GetEffectLines(List<string> hard, List<string> reward, float magnitude, Scene_Rule_Values values = null) { }

    /// <summary>
    /// Mọi phần thưởng của modifier này đã chạm trần của Scene chưa. Modifier Reward đã chạm trần thì không được bốc thêm stack.
    /// Mặc định false (lớp con ghi đè).
    /// </summary>
    public virtual bool IsRewardCapped(Scene_Rule_Values values) => false;

    /// <summary>Bonus hiển thị: kẹp ở trần thưởng của Scene và gắn " MAX" khi chạm trần.</summary>
    protected static string CappedBonus(float lineBonus, float totalBonus, string label, Scene_Rule_Values values)
    {
        if (values == null || !values.IsRewardCapped(totalBonus)) return Bonus(lineBonus, label);
        float capBonus = values.Base.MaxRewardMultiplier - 1f;
        return Bonus(Mathf.Min(lineBonus, capBonus), label) + " <b>MAX</b>";
    }

    /// <summary>"+10% EXP" từ một bonus dạng 0.1.</summary>
    protected static string Bonus(float bonus, string label)
    {
        float p = bonus * 100f;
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
        if (rollableByRank && kind == Scene_Modifier_Kind.Mixed)
            Debug.LogWarning($"{name}: modifier Mixed không bốc theo Rank. Đổi Kind sang Difficulty hoặc Reward, hoặc bỏ tích Rollable By Rank.", this);
        if (kind == Scene_Modifier_Kind.Difficulty && HasReward)
            Debug.LogWarning($"{name}: Kind = Difficulty nhưng có phần thưởng (phần thưởng sẽ vẫn được áp).", this);
        if (kind == Scene_Modifier_Kind.Reward && HasDifficulty)
            Debug.LogWarning($"{name}: Kind = Reward nhưng có phần khó (phần khó sẽ vẫn được áp).", this);
    }
#endif
}
