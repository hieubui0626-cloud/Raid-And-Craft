#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// RAC -> Balance -> Balance Standard Preview.
/// Xem trước số do Tiêu chuẩn cân bằng sinh ra, so với số hiện tại. Bước 2a: tab Vũ khí ghi được vào Craft_Catalog; tab khác chỉ xem.
/// Nút "Copy Markdown" chép bảng đang xem để gửi lại cho Claude.
/// </summary>
public class Balance_Standard_Window : EditorWindow
{
    private const string DefaultAssetPath = "Assets/Raid And Craft/in-game Activities/Balance/Balance_Standard.asset";

    private enum Tab { Affix, Weapons, EnemyCurve }

    private Balance_Standard standard;
    private Craft_Catalog catalog;
    private Tab tab;
    private Vector2 scroll;
    private bool onlyWarnings;
    private int weaponTier = 1;
    private bool removeMissingWeapons;

    [MenuItem("RAC/Balance/Balance Standard Preview")]
    public static void Open()
    {
        GetWindow<Balance_Standard_Window>("Balance Standard");
    }

    private void OnEnable()
    {
        if (standard == null) standard = FindFirst<Balance_Standard>();
        if (catalog == null) catalog = FindFirst<Craft_Catalog>();
    }

    // Vẽ lại ~10 lần/giây để thấy ngay số vừa sửa trong Inspector.
    private void OnInspectorUpdate() => Repaint();

    private static T FindFirst<T>() where T : Object
    {
        foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (a != null) return a;
        }
        return null;
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Tab Vũ khí có nút ghi vào Craft_Catalog (bước 2a). Affix và Level_Config vẫn chỉ xem trước.", MessageType.Info);

        standard = (Balance_Standard)EditorGUILayout.ObjectField("Balance Standard", standard, typeof(Balance_Standard), false);
        catalog = (Craft_Catalog)EditorGUILayout.ObjectField("Craft Catalog (so sánh)", catalog, typeof(Craft_Catalog), false);

        if (standard == null)
        {
            if (GUILayout.Button("Tạo Balance_Standard mặc định", GUILayout.Height(26))) CreateDefaultAsset();
            return;
        }

        tab = (Tab)GUILayout.Toolbar((int)tab, new[] { "Affix", "Vũ khí (Weight Map)", "Đường cong quái" });

        var md = new StringBuilder();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        switch (tab)
        {
            case Tab.Affix: DrawAffix(md); break;
            case Tab.Weapons: DrawWeapons(md); break;
            case Tab.EnemyCurve: DrawEnemyCurve(md); break;
        }
        EditorGUILayout.EndScrollView();

        if (GUILayout.Button("Copy Markdown (bảng đang xem)"))
        {
            EditorGUIUtility.systemCopyBuffer = md.ToString();
            ShowNotification(new GUIContent("Đã chép"));
        }
    }

    private void CreateDefaultAsset()
    {
        string folder = System.IO.Path.GetDirectoryName(DefaultAssetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
        {
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        standard = CreateInstance<Balance_Standard>();
        AssetDatabase.CreateAsset(standard, DefaultAssetPath);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(standard);
    }

    // ------------------------------------------------------------------
    // AFFIX
    // ------------------------------------------------------------------

    private void DrawAffix(StringBuilder md)
    {
        onlyWarnings = EditorGUILayout.ToggleLeft("Chỉ hiện affix lệch > 30% hoặc có cảnh báo", onlyWarnings);
        EditorGUILayout.LabelField("Giá trị giữa khoảng roll. Tỉ lệ = hiện tại / chuẩn (1.0 = đúng chuẩn).", EditorStyles.miniLabel);

        string[] head = { "Vũ khí", "Tay", "x, y", "Kiểu", "Đòn/giây", "Đòn TB", "Phys / Magic", "Tầm (m)", "Đặc trưng", "Hiện tại (Catalog)", "Ghi chú" };
        float[] widths = { 90, 40, 90, 60, 60, 60, 90, 60, 360, 200, 400 };
        Row(head, widths, true);
        md.AppendLine("| " + string.Join(" | ", head) + " |");
        md.AppendLine("|" + new string('-', 3) + string.Concat(System.Linq.Enumerable.Repeat("|---", head.Length - 1)) + "|");

        var affixes = new List<Affix_Data>();
        foreach (string guid in AssetDatabase.FindAssets("t:Affix_Data"))
        {
            var a = AssetDatabase.LoadAssetAtPath<Affix_Data>(AssetDatabase.GUIDToAssetPath(guid));
            if (a != null) affixes.Add(a);
        }
        affixes.Sort((p, q) => string.CompareOrdinal(p.name, q.name));

        foreach (var a in affixes)
        {
            var proposals = Balance_Math.ProposeAffix(standard, a);
            for (int i = 0; i < proposals.Count && i < a.Components.Count; i++)
            {
                var p = proposals[i];
                var c = a.Components[i];
                float cur1 = Balance_Math.CurrentMid(c, 1), cur5 = Balance_Math.CurrentMid(c, 5);
                float std1 = p.mid[0], std5 = p.mid[4];
                float r1 = std1 > 0 ? cur1 / std1 : 0f, r5 = std5 > 0 ? cur5 / std5 : 0f;

                string note = "";
                if (p.suggestTypeChange) note = $"Nên đổi kiểu sang {p.suggestedType} (đang không có tác dụng đúng)";
                else if (!p.hasUnit) note = "Chưa có quy đổi PP cho chỉ số này";
                else if (HasBadTier(c)) note = "Có dòng tier ngoài 1-5";

                bool off = Mathf.Abs(r1 - 1f) > 0.3f || Mathf.Abs(r5 - 1f) > 0.3f;
                if (onlyWarnings && !off && note.Length == 0) continue;

                string[] cells =
                {
                    i == 0 ? a.name : "", c.stat.ToString(), c.modifierType.ToString(),
                    $"{F(cur1)} / {F(std1)}", $"{F(cur5)} / {F(std5)}", F(r1, 2), F(r5, 2), note
                };
                Row(cells, widths, false, off || note.Length > 0);
                md.AppendLine("| " + string.Join(" | ", cells) + " |");
            }
        }
    }

    private static bool HasBadTier(Affix_Data.Affix_Component c)
    {
        if (c.ranges == null) return false;
        foreach (var r in c.ranges)
            if (r.tier < 1 || r.tier > Balance_Standard.TierCount) return true;
        return false;
    }

    // ------------------------------------------------------------------
    // VŨ KHÍ
    // ------------------------------------------------------------------

    private void DrawWeapons(StringBuilder md)
    {
        weaponTier = EditorGUILayout.IntSlider("Tier", weaponTier, 1, Balance_Standard.TierCount);

        using (new EditorGUI.DisabledScope(catalog == null))
        {
            removeMissingWeapons = EditorGUILayout.ToggleLeft("Khi ghi: xoá dòng Craft_Catalog không có trên map (ví dụ saber, spear)", removeMissingWeapons);
            if (GUILayout.Button("Ghi vũ khí vào Craft_Catalog", GUILayout.Height(26)))
                Balance_Weapon_Writer.Write(standard, catalog, removeMissingWeapons);
        }

        string[] head = { "Vũ khí", "Tay", "x, y", "Kiểu", "Đòn/giây", "Đòn TB", "Phys / Magic", "Tầm (m)", "Đặc trưng", "Hiện tại (Catalog)", "Ghi chú" };
        float[] widths = { 90, 40, 90, 60, 60, 60, 90, 60, 360, 200, 400 };
        Row(head, widths, true);
        md.AppendLine($"Tier {weaponTier}\n");
        md.AppendLine("| " + string.Join(" | ", head) + " |");
        md.AppendLine("|" + new string('-', 3) + string.Concat(System.Linq.Enumerable.Repeat("|---", head.Length - 1)) + "|");

        foreach (var e in standard.weapons)
        {
            if (e == null) continue;
            foreach (bool twoHand in Variants(e.hands))
            {
                var r = Balance_Math.Weapon(standard, e, weaponTier, twoHand);
                var sig = new StringBuilder();
                foreach (var s in r.signature)
                {
                    if (sig.Length > 0) sig.Append(", ");
                    sig.Append(s.stat).Append(' ').Append(FormatStat(s.type, s.value));
                }

                string[] cells =
                {
                    e.displayName, twoHand ? "2" : "1", $"{F(e.x, 2)}, {F(e.y, 2)}", ModeName(r.mode),
                    F(r.attacksPerSecond, 2), F(r.avgHit, 1), $"{F(r.physicalHit, 1)} / {F(r.magicHit, 1)}",
                    F(r.range, 1), sig.ToString(), CatalogInfo(Balance_Weapon_Writer.FindRowKey(catalog, e, twoHand)),
                    string.IsNullOrEmpty(e.note) ? "" : e.note.Replace("\n", " ")
                };
                Row(cells, widths, false);
                md.AppendLine("| " + string.Join(" | ", cells) + " |");
            }
        }
    }

    private static IEnumerable<bool> Variants(Balance_Standard.Hand_Options h)
    {
        if (h == Balance_Standard.Hand_Options.OneHand || h == Balance_Standard.Hand_Options.Both) yield return false;
        if (h == Balance_Standard.Hand_Options.TwoHand || h == Balance_Standard.Hand_Options.Both) yield return true;
    }

    private static string ModeName(Balance_Standard.Attack_Mode m)
    {
        switch (m)
        {
            case Balance_Standard.Attack_Mode.Melee: return "Cận";
            case Balance_Standard.Attack_Mode.Hybrid: return "Lai";
            case Balance_Standard.Attack_Mode.Ranged: return "Xa";
            default: return "Auto";
        }
    }

    private string CatalogInfo(string key)
    {
        if (catalog == null || catalog.weapons == null || string.IsNullOrEmpty(key)) return "";
        foreach (var w in catalog.weapons)
        {
            if (w == null || w.key != key) continue;
            string dmg = $"{(w.magic ? "M" : "P")} {F(w.damageMinT1)}-{F(w.damageMaxT1)}";
            if (w.secondaryDamageMinT1 > 0f || w.secondaryDamageMaxT1 > 0f)
                dmg += $" + {(w.magic ? "P" : "M")} {F(w.secondaryDamageMinT1)}-{F(w.secondaryDamageMaxT1)}";
            return $"{w.key}: T1 {dmg}, x{F(w.attackSpeed, 2)} tốc, {w.hand}";
        }
        return "(chưa có trong Catalog)";
    }

    // ------------------------------------------------------------------
    // ĐƯỜNG CONG QUÁI
    // ------------------------------------------------------------------

    private void DrawEnemyCurve(StringBuilder md)
    {
        EditorGUILayout.LabelField("Bước 2 sẽ ghi cột '% quái' vào Level_Config của quái (bỏ +1 thuộc tính/level).", EditorStyles.miniLabel);

        string[] head = { "Level", "Tier đồ", "S quái", "S đồ", "Q", "% quái (x100)" };
        float[] widths = { 60, 60, 80, 80, 60, 100 };
        Row(head, widths, true);
        md.AppendLine("| " + string.Join(" | ", head) + " |");
        md.AppendLine("|---|---|---|---|---|---|");

        int[] levels = { 1, 5, 10, 15, 20, 25, 30, 40, 50, 60, 70, 80, 90, 100 };
        foreach (int L in levels)
        {
            int t = Balance_Math.TierOfLevel(standard, L);
            float s = Balance_Math.EnemyScale(standard, L);
            string[] cells =
            {
                L.ToString(), "T" + t, F(s, 2), F(Balance_Math.S(standard, t), 2), F(Balance_Math.Q(standard, t), 2), F(s * 100f, 0)
            };
            Row(cells, widths, false);
            md.AppendLine("| " + string.Join(" | ", cells) + " |");
        }
    }

    // ------------------------------------------------------------------
    // TIỆN ÍCH
    // ------------------------------------------------------------------

    private static string FormatStat(Player_Stat_Modifier_Type type, float value)
    {
        return type == Player_Stat_Modifier_Type.PercentAdd ? "+" + F(value * 100f, 1) + "%" : "+" + F(value, 1);
    }

    private static string F(float v, int digits = 1)
    {
        return v.ToString("0." + new string('#', Mathf.Max(0, digits)), CultureInfo.InvariantCulture);
    }

    private static void Row(string[] cells, float[] widths, bool header, bool highlight = false)
    {
        Color old = GUI.color;
        if (highlight) GUI.color = new Color(1f, 0.85f, 0.6f);
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < cells.Length; i++)
        {
            GUIStyle style = header ? EditorStyles.boldLabel : EditorStyles.label;
            EditorGUILayout.LabelField(cells[i], style, GUILayout.Width(i < widths.Length ? widths[i] : 100));
        }
        EditorGUILayout.EndHorizontal();
        GUI.color = old;
    }
}
#endif
