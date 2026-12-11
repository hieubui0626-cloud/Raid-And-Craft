using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vật phẩm tiêu hao linh hoạt: gán một danh sách Consumable_Effect (hồi tức thời, buff chỉ số, hồi dần...).
/// Tạo asset: Create -> RAC -> Item -> Consumable -> Effect Consumable, rồi kéo các Effect vào danh sách.
/// Dùng được khi có ÍT NHẤT một Effect dùng được (ví dụ máu đầy vẫn uống được nếu có buff).
/// Nên đặt Stack Type = Stackable, Max Stack > 1, và (tuỳ chọn) Family để có hồi chiêu.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Item/Consumable/Effect Consumable", fileName = "Consumable_New")]
public class Effect_Consumable_Data : Consumable_Item_Data
{
    [SerializeField] private List<Consumable_Effect> effects = new List<Consumable_Effect>();

    public IReadOnlyList<Consumable_Effect> Effects => effects;

    public override bool TryUse(Character_Stats user)
    {
        if (user == null || user.IsDead) return false;

        bool any = false;
        foreach (Consumable_Effect effect in effects)
        {
            if (effect != null && effect.CanApply(user)) { any = true; break; }
        }
        if (!any) return false;

        foreach (Consumable_Effect effect in effects)
        {
            if (effect != null && effect.CanApply(user)) effect.Apply(user);
        }
        return true;
    }
}
