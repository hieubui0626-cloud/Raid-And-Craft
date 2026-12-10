/// <summary>Tra stat riêng của từng Ailment: Chance (%), Duration (% tăng), Effect (% tăng hiệu lực).</summary>
public static class Ailment_Stats
{
    private const int ChanceStart = 49;   // BleedChance
    private const int DurationStart = 56; // BleedDuration
    private const int EffectStart = 63;   // BleedEffect
    private const int Count = 7;

    public static Player_Stat_Type Chance(Ailment_Type type) => (Player_Stat_Type)(ChanceStart + (int)type);
    public static Player_Stat_Type Duration(Ailment_Type type) => (Player_Stat_Type)(DurationStart + (int)type);
    public static Player_Stat_Type Effect(Ailment_Type type) => (Player_Stat_Type)(EffectStart + (int)type);

    /// <summary>Stat Ailment (hiển thị dạng %).</summary>
    public static bool IsAilmentStat(Player_Stat_Type stat)
    {
        int v = (int)stat;
        return (v >= ChanceStart && v < EffectStart + Count)
               || stat == Player_Stat_Type.DamageTakenIncrease
               || stat == Player_Stat_Type.DamageDealtReduction;
    }
}
