using System.Collections.Generic;

/// <summary>Kết quả một điều kiện: cần bao nhiêu, đang có bao nhiêu.</summary>
public struct Requirement_Result
{
    public Player_Stat_Type stat;
    public float required;
    public float current;

    public bool Met => current + 0.0001f >= required;
}

/// <summary>
/// Tính điều kiện mặc của một món: điều kiện riêng của món (theo Tier) + bảng chung theo Tier, cùng stat thì lấy mức cao nhất.
/// So sánh bằng TỔNG chỉ số hiện có; excludedSource (nguồn modifier của món đang nằm ở ô sẽ bị thay) được bỏ ra khỏi tổng.
/// Thuần tính toán, không đổi gì.
/// </summary>
public static class Equip_Requirement_Checker
{
    public static void Evaluate(
        Equippable_Item_Data item,
        int tier,
        Equip_Tier_Requirement_Table table,
        Character_Stats stats,
        object excludedSource,
        List<Requirement_Result> results)
    {
        results.Clear();
        if (item == null || stats == null) return;

        foreach (Equip_Requirement r in item.Requirements) Add(results, r.stat, r.Required(tier));

        if (table != null)
        {
            foreach (Equip_Requirement r in table.GetRequirements(tier)) Add(results, r.stat, r.value);
        }

        for (int i = 0; i < results.Count; i++)
        {
            Requirement_Result result = results[i];
            result.current = excludedSource == null
                ? stats.GetValue(result.stat)
                : stats.GetValueExcludingSource(result.stat, excludedSource);
            results[i] = result;
        }
    }

    private static void Add(List<Requirement_Result> results, Player_Stat_Type stat, float required)
    {
        if (required <= 0f) return;

        for (int i = 0; i < results.Count; i++)
        {
            if (results[i].stat != stat) continue;

            Requirement_Result existing = results[i];
            if (required > existing.required) existing.required = required;
            results[i] = existing;
            return;
        }

        results.Add(new Requirement_Result { stat = stat, required = required });
    }
}
