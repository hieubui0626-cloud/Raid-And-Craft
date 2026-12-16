using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// RAC/Audio/Sound Library: nghe thử và gán âm cho Combat_Feedback_Config.
/// - Lọc theo nhóm, cao độ, từ khoá; sắp xếp theo độ "tối", độ dài, tên.
/// - ▶ phát thử (không cần Play). Nút H/C/K/B/M/P = thêm/bớt âm vào ô Hit / Crit / Kill / Block / Miss / Player hurt.
/// - Khung trên cùng liệt kê âm đang gán từng ô (bấm ▶ để nghe, x để bỏ).
/// Gán có Undo. Đang Play thì gán xong nghe ngay trong trận (F9 debug panel).
/// </summary>
public class Sound_Library_Window : EditorWindow
{
    private const string ConfigPath = "Assets/Raid And Craft/in-game Activities/Unit/Resources/Combat_Feedback_Config.asset";

    private static readonly (string field, string label, string key)[] Slots =
    {
        ("hitClips", "Hit", "H"),
        ("criticalClips", "Crit", "C"),
        ("killClips", "Kill", "K"),
        ("blockClips", "Block", "B"),
        ("missClips", "Miss", "M"),
        ("playerHurtClips", "Player hurt", "P"),
    };

    private enum SortMode { Darkness, Length, Name }

    private Sound_Library library;
    private Combat_Feedback_Config config;
    private string[] groups = { "Tất cả" };
    private int groupIndex;
    private int pitchIndex;
    private static readonly string[] PitchLabels = { "Mọi cao độ", "-12", "-7", "-4", "Gốc (0)", "+3" };
    private static readonly int?[] PitchValues = { null, -12, -7, -4, 0, 3 };
    private string search = "";
    private SortMode sort = SortMode.Darkness;
    private bool autoPlay = true;
    private bool showAssigned = true;
    private Vector2 scroll, assignedScroll;
    private AudioClip lastPlayed;

    [MenuItem("RAC/Audio/Sound Library")]
    public static void Open() => GetWindow<Sound_Library_Window>("Sound Library");

    private void OnEnable() => Reload();

    private void Reload()
    {
        library = AssetDatabase.LoadAssetAtPath<Sound_Library>(Sound_Library_Builder.LibraryPath);
        config = AssetDatabase.LoadAssetAtPath<Combat_Feedback_Config>(ConfigPath);
        if (library != null)
            groups = new[] { "Tất cả" }.Concat(library.entries.Select(e => e.group).Distinct().OrderBy(g => g)).ToArray();
        groupIndex = Mathf.Clamp(groupIndex, 0, groups.Length - 1);
    }

    private void OnGUI()
    {
        if (library == null || config == null)
        {
            EditorGUILayout.HelpBox(library == null
                ? "Chưa có Sound_Library.asset. Bấm Build để dựng thư viện (nướng bản đổi cao độ + phân tích)."
                : "Không tìm thấy Combat_Feedback_Config tại " + ConfigPath, MessageType.Info);
            if (GUILayout.Button("Build Sound Library")) { Sound_Library_Builder.Build(); Reload(); }
            return;
        }

        DrawAssigned();
        EditorGUILayout.Space(4);
        DrawFilters();
        DrawList();
    }

    // ------------------------------------------------------------------

    private void DrawAssigned()
    {
        showAssigned = EditorGUILayout.Foldout(showAssigned, "Đang gán trong Combat_Feedback_Config", true);
        if (!showAssigned) return;

        var so = new SerializedObject(config);
        assignedScroll = EditorGUILayout.BeginScrollView(assignedScroll, GUILayout.MaxHeight(150));
        foreach (var slot in Slots)
        {
            SerializedProperty arr = so.FindProperty(slot.field);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(slot.label, EditorStyles.boldLabel, GUILayout.Width(80));
            if (arr.arraySize == 0) GUILayout.Label("(trống)", EditorStyles.miniLabel);
            for (int i = 0; i < arr.arraySize; i++)
            {
                var clip = arr.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
                if (clip == null) continue;
                if (GUILayout.Button("▶", EditorStyles.miniButtonLeft, GUILayout.Width(22))) Play(clip);
                GUILayout.Label(Short(clip.name), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                if (GUILayout.Button("x", EditorStyles.miniButtonRight, GUILayout.Width(18))) { Toggle(slot.field, clip); GUIUtility.ExitGUI(); }
            }
            GUILayout.FlexibleSpace();
            if (arr.arraySize > 0 && GUILayout.Button("Nghe ngẫu nhiên", EditorStyles.miniButton, GUILayout.Width(100)))
                Play(arr.GetArrayElementAtIndex(UnityEngine.Random.Range(0, arr.arraySize)).objectReferenceValue as AudioClip);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawFilters()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        groupIndex = EditorGUILayout.Popup(groupIndex, groups, EditorStyles.toolbarPopup, GUILayout.Width(140));
        pitchIndex = EditorGUILayout.Popup(pitchIndex, PitchLabels, EditorStyles.toolbarPopup, GUILayout.Width(100));
        sort = (SortMode)EditorGUILayout.EnumPopup(sort, EditorStyles.toolbarPopup, GUILayout.Width(80));
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
        autoPlay = GUILayout.Toggle(autoPlay, "Bấm tên = nghe", EditorStyles.toolbarButton, GUILayout.Width(100));
        if (GUILayout.Button(new GUIContent("Forge", "Rèn lại bộ combat (Combat_SFX_Forge) rồi dựng lại thư viện"), EditorStyles.toolbarButton, GUILayout.Width(50))) { Combat_SFX_Forge.Forge(); Reload(); }
        if (GUILayout.Button("Rebuild", EditorStyles.toolbarButton, GUILayout.Width(60))) { Sound_Library_Builder.Build(); Reload(); }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawList()
    {
        IEnumerable<Sound_Library.Entry> rows = library.entries.Where(e => e.clip != null);
        if (groupIndex > 0) rows = rows.Where(e => e.group == groups[groupIndex]);
        if (PitchValues[pitchIndex].HasValue) rows = rows.Where(e => e.semitones == PitchValues[pitchIndex].Value);
        if (!string.IsNullOrEmpty(search)) rows = rows.Where(e => e.clip.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || e.group.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
        rows = sort == SortMode.Darkness ? rows.OrderByDescending(e => e.Darkness)
             : sort == SortMode.Length ? rows.OrderBy(e => e.length)
             : rows.OrderBy(e => e.clip.name);
        List<Sound_Library.Entry> list = rows.ToList();

        var so = new SerializedObject(config);
        var assigned = Slots.Select(s => new HashSet<UnityEngine.Object>(Enumerable.Range(0, so.FindProperty(s.field).arraySize)
            .Select(i => so.FindProperty(s.field).GetArrayElementAtIndex(i).objectReferenceValue))).ToArray();

        EditorGUILayout.LabelField($"{list.Count} âm   (Tối = nhiều âm trầm, ít tần số cao; cao độ âm = trầm & dài hơn)", EditorStyles.miniLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (Sound_Library.Entry e in list)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("▶", GUILayout.Width(24))) Play(e.clip);

            var nameStyle = e.clip == lastPlayed ? EditorStyles.boldLabel : EditorStyles.label;
            if (GUILayout.Button(e.clip.name, nameStyle, GUILayout.Width(220)))
            {
                if (autoPlay) Play(e.clip);
                EditorGUIUtility.PingObject(e.clip);
            }

            GUILayout.Label(e.semitones == 0 ? "gốc" : (e.semitones > 0 ? "+" : "") + e.semitones, GUILayout.Width(30));
            GUILayout.Label($"{e.length:0.00}s", GUILayout.Width(40));
            Rect bar = GUILayoutUtility.GetRect(60, 14, GUILayout.Width(60));
            EditorGUI.DrawRect(bar, new Color(0.15f, 0.15f, 0.15f));
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * e.Darkness, bar.height), Color.Lerp(new Color(0.9f, 0.8f, 0.4f), new Color(0.45f, 0.1f, 0.15f), e.Darkness));
            GUI.Label(bar, $" tối {e.Darkness:0.00}", EditorStyles.miniLabel);

            GUILayout.Space(6);
            for (int s = 0; s < Slots.Length; s++)
            {
                bool on = assigned[s].Contains(e.clip);
                Color prev = GUI.backgroundColor;
                if (on) GUI.backgroundColor = new Color(0.4f, 0.9f, 0.5f);
                if (GUILayout.Button(new GUIContent(Slots[s].key, (on ? "Bỏ khỏi " : "Thêm vào ") + Slots[s].label), EditorStyles.miniButton, GUILayout.Width(22)))
                {
                    Toggle(Slots[s].field, e.clip);
                    GUI.backgroundColor = prev;
                    GUIUtility.ExitGUI();
                }
                GUI.backgroundColor = prev;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------------

    private void Toggle(string field, AudioClip clip)
    {
        var so = new SerializedObject(config);
        SerializedProperty arr = so.FindProperty(field);
        for (int i = 0; i < arr.arraySize; i++)
        {
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue != clip) continue;
            arr.GetArrayElementAtIndex(i).objectReferenceValue = null;
            arr.DeleteArrayElementAtIndex(i);
            so.ApplyModifiedProperties();
            return;
        }
        arr.arraySize++;
        arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = clip;
        so.ApplyModifiedProperties();
    }

    private static string Short(string n) => n.StartsWith("impact") ? n.Substring(6) : n;

    // Phát thử trong Editor (không cần Play) qua UnityEditor.AudioUtil (API nội bộ, ổn định nhiều phiên bản).
    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        lastPlayed = clip;
        Type util = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        if (util == null) return;
        util.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
        MethodInfo play = util.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        if (play != null) play.Invoke(null, new object[] { clip, 0, false });
        else Debug.LogWarning("[Sound_Library] Không phát thử được trong bản Unity này; dùng Inspector của clip để nghe.");
        Repaint();
    }
}
