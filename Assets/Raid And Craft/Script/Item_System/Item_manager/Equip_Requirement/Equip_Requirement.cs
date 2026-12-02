using System;
using UnityEngine;

/// <summary>
/// Một điều kiện mặc: TỔNG chỉ số của nhân vật (gồm cả trang bị khác) phải đạt mức yêu cầu.
/// Chọn bất kỳ Player_Stat_Type. Điều kiện cấp độ = stat CharacterLevel.
/// Yêu cầu = Value + (Tier của món - 1) * Per Tier, nên Tier cao tự đòi nhiều hơn.
/// </summary>
[Serializable]
public struct Equip_Requirement
{
    [Tooltip("Chỉ số cần đạt. Cấp độ: CharacterLevel.")]
    public Player_Stat_Type stat;

    [Tooltip("Mức yêu cầu ở Tier 1.")]
    public float value;

    [Tooltip("Cộng thêm cho mỗi Tier (từ Tier 2 trở đi). Bảng điều kiện theo Tier bỏ qua ô này.")]
    public float perTier;

    public float Required(int tier)
    {
        return value + perTier * Mathf.Max(0, tier - 1);
    }
}
