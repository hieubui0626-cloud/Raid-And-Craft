using System.Collections.Generic;
using System.Text;

/// <summary>
/// Dựng chữ danh sách modifier (dùng chung cho Scene_Modifier_HUD và khung Preview của World Map).
/// Cùng một modifier từ nhiều nguồn (Starting / Relic / Rank / Atlas...) được GỘP thành một khối: cộng stack và hệ số.
/// </summary>
public static class Scene_Modifier_Text
{
    public struct Line_Entry
    {
        public Scene_Rule_Modifier modifier;
        public int stacks;
        public float magnitude;
    }

    private static readonly List<string> hard = new List<string>();
    private static readonly List<string> reward = new List<string>();

    /// <summary>Gộp theo modifier, giữ thứ tự xuất hiện đầu tiên.</summary>
    public static List<Line_Entry> Merge(IEnumerable<Line_Entry> source)
    {
        var result = new List<Line_Entry>();
        foreach (Line_Entry e in source)
        {
            if (e.modifier == null) continue;
            int i = result.FindIndex(r => r.modifier == e.modifier);
            if (i < 0) { result.Add(e); continue; }
            Line_Entry m = result[i];
            m.stacks += e.stacks;
            m.magnitude += e.magnitude;
            result[i] = m;
        }
        return result;
    }

    public static List<Line_Entry> FromScene(Scene_Info info)
    {
        var list = new List<Line_Entry>();
        if (info != null)
            foreach (Active_Scene_Modifier a in info.Entries)
                list.Add(new Line_Entry { modifier = a.Modifier, stacks = a.Stacks, magnitude = a.Magnitude });
        return Merge(list);
    }

    /// <summary>Cụm khó (đỏ) rồi cụm thưởng (vàng). Trả về false nếu không có dòng nào.</summary>
    public static bool AppendClusters(StringBuilder sb, List<Line_Entry> entries, Scene_Rule_Values current)
    {
        int before = sb.Length;
        AppendCluster(sb, entries, current, true, "#FF7A6B");
        AppendCluster(sb, entries, current, false, "#F2C94C");
        return sb.Length > before;
    }

    private static void AppendCluster(StringBuilder sb, List<Line_Entry> entries, Scene_Rule_Values current, bool hardCluster, string color)
    {
        foreach (Line_Entry e in entries)
        {
            hard.Clear();
            reward.Clear();
            e.modifier.GetEffectLines(hard, reward, e.magnitude, current);
            List<string> lines = hardCluster ? hard : reward;
            if (lines.Count == 0) continue;

            sb.Append("\n\n<b>").Append(e.modifier.DisplayName).Append("</b>");
            if (e.stacks > 1) sb.Append(" <color=#9A9A9A>x").Append(e.stacks).Append("</color>");
            foreach (string l in lines) sb.Append("\n  <color=").Append(color).Append('>').Append(l).Append("</color>");
        }
    }
}
