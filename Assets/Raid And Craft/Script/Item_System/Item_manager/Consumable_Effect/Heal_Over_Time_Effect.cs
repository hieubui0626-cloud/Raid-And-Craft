using UnityEngine;

/// <summary>Hồi máu/mana đều theo giây trong suốt thời hạn buff.</summary>
[CreateAssetMenu(menuName = "RAC/Item/Consumable/Effect/Heal Over Time", fileName = "Buff_HealOverTime")]
public class Heal_Over_Time_Effect : Buff_Effect
{
    [Min(0f)] [SerializeField] private float healthPerSecond = 5f;
    [Min(0f)] [SerializeField] private float manaPerSecond = 0f;

    public override void OnStart(Character_Stats user, object source) { }

    public override void OnEnd(Character_Stats user, object source) { }

    public override void OnTick(Character_Stats user, object source, float dt)
    {
        if (user == null || user.IsDead) return;

        if (healthPerSecond > 0f && user.CurrentHealth < user.MaxHealth) user.Heal(healthPerSecond * dt);
        if (manaPerSecond > 0f && user.CurrentMana < user.MaxMana) user.ModifyMana(manaPerSecond * dt);
    }

    protected override string DescribeEffect()
    {
        string s = string.Empty;
        if (healthPerSecond > 0f) s += "Restore <color=#7FE08A>" + healthPerSecond.ToString("0.#") + "</color> Health per second\n";
        if (manaPerSecond > 0f) s += "Restore <color=#7FB2FF>" + manaPerSecond.ToString("0.#") + "</color> Mana per second\n";
        return s.TrimEnd('\n');
    }
}
