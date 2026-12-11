using UnityEngine;

/// <summary>Hồi tức thời máu/mana. Chỉ dùng được khi phần được hồi chưa đầy.</summary>
[CreateAssetMenu(menuName = "RAC/Item/Consumable/Effect/Restore", fileName = "Effect_Restore")]
public class Restore_Effect : Consumable_Effect
{
    [Min(0f)] [SerializeField] private float health = 50f;
    [Min(0f)] [SerializeField] private float mana = 0f;

    public override bool CanApply(Character_Stats user)
    {
        if (!base.CanApply(user)) return false;
        return (health > 0f && user.CurrentHealth < user.MaxHealth) || (mana > 0f && user.CurrentMana < user.MaxMana);
    }

    public override void Apply(Character_Stats user)
    {
        if (health > 0f && user.CurrentHealth < user.MaxHealth) user.Heal(health);
        if (mana > 0f && user.CurrentMana < user.MaxMana) user.ModifyMana(mana);
    }

    public override string Describe()
    {
        string s = string.Empty;
        if (health > 0f) s += "Restore <color=#7FE08A>" + health.ToString("0.#") + "</color> Health\n";
        if (mana > 0f) s += "Restore <color=#7FB2FF>" + mana.ToString("0.#") + "</color> Mana\n";
        return s.TrimEnd('\n');
    }
}
