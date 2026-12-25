using UnityEngine;

/// <summary>
/// Đặt level cho quái theo quy chế của Scene (Scene_Rule_Values.Level: sàn + Rank + modifier, không vượt trần). Gắn lên Enemy cùng Character_Level.
/// Chạy ở Start (sau mọi Awake, kể cả Scene_Info) rồi hồi đầy máu/mana theo chỉ số mới. Scene không có Rules thì giữ level đã đặt ở prefab.
/// Chỉ số tăng theo cấp lấy từ Level_Config của chính Enemy (ô Config của Character_Level).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Level))]
public class Enemy_Scene_Level : MonoBehaviour
{
    private static readonly Player_Stat_Type[] OffenceStats =
    {
        Player_Stat_Type.PhysicDamageMin, Player_Stat_Type.PhysicDamageMax,
        Player_Stat_Type.MagicDamageMin, Player_Stat_Type.MagicDamageMax,
        Player_Stat_Type.FireDamage, Player_Stat_Type.ColdDamage,
        Player_Stat_Type.LightningDamage, Player_Stat_Type.ChaosDamage,
    };

    private void ApplyPercent(Character_Stats stats, Player_Stat_Type stat, float percent)
    {
        if (Mathf.Approximately(percent, 100f)) return;
        stats.AddModifier(stat, new Player_Stat_Modifier(percent / 100f - 1f, Player_Stat_Modifier_Type.PercentMult, this));
    }

    private void Start()
    {
        Scene_Info info = Scene_Info.Active;
        Scene_Rule_Values rules = info != null ? info.Values : null;
        if (rules == null) return;

        var level = GetComponent<Character_Level>();
        level.SetLevel(rules.Level);

        var stats = GetComponent<Character_Stats>();
        if (stats != null)
        {
            stats.RemoveModifiersFromSource(this); // phòng khi dùng lại quái (pool)
            foreach (Stat_Modifier_Entry e in rules.enemyStatModifiers)
                stats.AddModifier(e.stat, new Player_Stat_Modifier(e.value, e.modifierType, this));

            // Cân bằng theo Scene (Scene_Rules: Enemy Health % / Enemy Damage %), nhân riêng (PercentMult).
            // + Đường cong theo level trong Level_Config của Enemy. Hai hệ số nhân với nhau.
            Level_Config config = level.Config;
            int lv = rules.Level;
            float healthPercent = rules.Base.EnemyHealthPercent * (config != null ? config.GetHealthPercent(lv) : 100f) / 100f;
            float damagePercent = rules.Base.EnemyDamagePercent * (config != null ? config.GetDamagePercent(lv) : 100f) / 100f;
            ApplyPercent(stats, Player_Stat_Type.MaxHealth, healthPercent);
            foreach (Player_Stat_Type offence in OffenceStats)
                ApplyPercent(stats, offence, damagePercent);

            if (!stats.IsDead) stats.RestoreFull();
        }


    }
}
