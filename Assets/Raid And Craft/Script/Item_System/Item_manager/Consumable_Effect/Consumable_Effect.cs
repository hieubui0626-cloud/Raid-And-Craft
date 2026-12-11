using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Một tác dụng gán được lên vật phẩm tiêu hao (Effect_Consumable_Data), giống cách Influ_Data gắn lên trang bị.
/// Thêm loại mới: kế thừa lớp này (hoặc Buff_Effect nếu có thời hạn), ghi đè CanApply / Apply / Describe,
/// đặt [CreateAssetMenu(menuName = "RAC/Item/Consumable/Effect/&lt;Tên&gt;")]. Asset dùng chung được cho nhiều vật phẩm.
/// </summary>
public abstract class Consumable_Effect : ScriptableObject
{
    /// <summary>Có tác dụng được lúc này không (ví dụ máu đã đầy thì bình hồi máu không dùng). Mặc định: còn sống.</summary>
    public virtual bool CanApply(Character_Stats user)
    {
        return user != null && !user.IsDead;
    }

    /// <summary>Gây tác dụng lên người dùng. Chỉ gọi khi CanApply = true.</summary>
    public abstract void Apply(Character_Stats user);

    /// <summary>Mô tả cho tooltip (rich text, có thể nhiều dòng).</summary>
    public abstract string Describe();

    protected static string Humanize(string name)
    {
        return Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
    }
}
