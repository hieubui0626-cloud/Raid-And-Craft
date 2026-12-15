using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static Humanoid_TPose_Tool;

/// <summary>
/// Báo cáo kiểm tra một Unit_Animation_Set (nút "5. Check Animation Set"): phát từng clip trên Reference Model
/// (không cần Play mode) rồi báo những thứ làm animation trong game khác Blender hoặc bị trượt / giật chân:
///   - Avatar của file animation lệch T-pose so với model (nút 4 sửa).
///   - Clip đòn đánh / trúng đòn / bị khống chế bắt đầu hoặc kết thúc với tư thế chân khác Combat Idle
///     (vào / ra đòn chân bị kéo lê trên sàn).
///   - Bàn chân trượt trong lúc đang chạm đất ngay trong clip (sửa trong Blender).
///   - Clip lặp nối không khớp (giật mỗi vòng), cờ Loop Time sai.
/// Số đo theo cm, tính ở mũi chân (Toes) của Reference Model.
/// </summary>
public class Unit_Animation_Report_Window : EditorWindow
{
    private const float StanceWarn = 0.04f;   // 4 cm
    private const float SlideWarn = 0.05f;    // 5 cm
    private const float SeamWarn = 0.02f;     // 2 cm
    private const float AvatarWarn = 3f;      // độ
    private const float GroundBand = 0.015f;  // mũi chân thấp hơn mức này so với sàn = đang chạm đất

    private Unit_Animation_Set set;
    private string report = "";
    private Vector2 scroll;
    private int warnings;

    public static void Open(Unit_Animation_Set set)
    {
        var w = GetWindow<Unit_Animation_Report_Window>("Animation Check");
        w.set = set;
        w.Run();
    }

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            set = (Unit_Animation_Set)EditorGUILayout.ObjectField(set, typeof(Unit_Animation_Set), false, GUILayout.Width(260));
            if (GUILayout.Button("Kiểm tra lại", EditorStyles.toolbarButton)) Run();
            if (GUILayout.Button("Copy", EditorStyles.toolbarButton)) EditorGUIUtility.systemCopyBuffer = report;
            GUILayout.FlexibleSpace();
            GUILayout.Label(warnings == 0 ? "Không có cảnh báo" : $"{warnings} cảnh báo", EditorStyles.boldLabel);
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var style = new GUIStyle(EditorStyles.textArea) { wordWrap = true, richText = false, font = EditorStyles.standardFont };
        EditorGUILayout.TextArea(report, style, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------------

    private void Run()
    {
        warnings = 0;
        if (set == null) { report = "Chọn một Unit_Animation_Set."; return; }
        report = Build(set, out warnings);
        Repaint();
    }

    private struct Sample
    {
        public Vector3 l, r; // mũi chân trái / phải, toạ độ local của model (m)
    }

    public static string Build(Unit_Animation_Set set, out int warnCount)
    {
        var sb = new StringBuilder();
        int warn = 0;
        void Warn(string s) { sb.AppendLine("  ⚠ " + s); warn++; }
        void Ok(string s) => sb.AppendLine("  ✓ " + s);
        void Info(string s) => sb.AppendLine("  · " + s);

        sb.AppendLine($"KIỂM TRA {set.name}  ({System.DateTime.Now:HH:mm:ss})");
        if (set.referenceModel == null)
        {
            warnCount = 1;
            return sb.AppendLine("⚠ Chưa gán Reference Model trong Set (FBX model nhân vật).").ToString();
        }
        string refPath = AssetDatabase.GetAssetPath(set.referenceModel);
        Avatar refAvatar = AssetDatabase.LoadAllAssetsAtPath(refPath).OfType<Avatar>().FirstOrDefault();
        if (refAvatar == null || !refAvatar.isHuman)
        {
            warnCount = 1;
            return sb.AppendLine($"⚠ {refPath} không có avatar Humanoid.").ToString();
        }
        sb.AppendLine($"Model chuẩn: {refPath}");
        sb.AppendLine();

        // 1. Avatar của từng file animation.
        sb.AppendLine("1. AVATAR (T-pose) của file animation so với model chuẩn");
        foreach (string path in ClipSourcePaths(set))
        {
            float d = CompareAvatars(path, refPath, out string detail);
            if (d < 0) Warn($"{path}: không đọc được avatar Humanoid.");
            else if (d > AvatarWarn) Warn($"{path}: lệch {d:F1}° ({detail}) → bấm \"4. Fix Clip Avatars\" (người xoay / đùi giật / tay lệch nếu không sửa).");
            else Ok($"{path}: khớp ({d:F1}°).");
        }
        sb.AppendLine();

        // 2. Từng clip.
        List<(AnimationClip clip, ClipRole role, string label)> clips = AllClips(set);
        var dupes = set.actions.Where(a => a != null && a.clip != null).GroupBy(a => a.type).Where(g => g.Count() > 1).Select(g => g.Key.ToString()).ToList();

        var go = Object.Instantiate(set.referenceModel);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = refAvatar;
            animator.applyRootMotion = false;
            Transform lt = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            if (lt == null) lt = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rt = animator.GetBoneTransform(HumanBodyBones.RightToes);
            if (rt == null) rt = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            List<Sample> SampleClip(AnimationClip c)
            {
                var list = new List<Sample>();
                int frames = Mathf.Max(1, Mathf.RoundToInt(c.length * c.frameRate));
                for (int f = 0; f <= frames; f++)
                {
                    c.SampleAnimation(go, Mathf.Min(f / c.frameRate, c.length));
                    list.Add(new Sample { l = go.transform.InverseTransformPoint(lt.position), r = go.transform.InverseTransformPoint(rt.position) });
                }
                return list;
            }

            AnimationClip stanceClip = set.combatIdle != null ? set.combatIdle : set.idle;
            if (stanceClip == null)
            {
                warnCount = warn + 1;
                return sb.AppendLine("⚠ Set chưa có Idle / Combat Idle.").ToString();
            }
            Sample stance = SampleClip(stanceClip)[0];
            float ground = Mathf.Min(stance.l.y, stance.r.y);
            string stanceName = set.combatIdle != null ? "Combat Idle" : "Idle";

            sb.AppendLine($"2. TỪNG CLIP (so tư thế chân với {stanceName}: {stanceClip.name})");
            if (dupes.Count > 0) Warn($"Loại đòn khai báo hai lần trong Actions: {string.Join(", ", dupes)} (dòng sau bị bỏ).");

            foreach (var (clip, role, label) in clips)
            {
                sb.AppendLine($"- {label}: {clip.name}  ({clip.length:F2}s, loop={(clip.isLooping ? "có" : "không")})");
                List<Sample> s = SampleClip(clip);

                float Stance(Sample a) => Mathf.Max(Flat(a.l - stance.l), Flat(a.r - stance.r));
                float startD = Stance(s[0]), endD = Stance(s[s.Count - 1]);
                float liftL = s.Max(x => x.l.y) - ground, liftR = s.Max(x => x.r.y) - ground;
                float slideL = 0f, slideR = 0f;
                for (int i = 1; i < s.Count; i++)
                {
                    if (s[i].l.y - ground < GroundBand && s[i - 1].l.y - ground < GroundBand) slideL += Flat(s[i].l - s[i - 1].l);
                    if (s[i].r.y - ground < GroundBand && s[i - 1].r.y - ground < GroundBand) slideR += Flat(s[i].r - s[i - 1].r);
                }
                float seam = Mathf.Max((s[0].l - s[s.Count - 1].l).magnitude, (s[0].r - s[s.Count - 1].r).magnitude);

                bool shouldLoop = role == ClipRole.Idle || role == ClipRole.CombatIdle || role == ClipRole.Locomotion ||
                                  role == ClipRole.ActionLoop || role == ClipRole.Stun;
                bool stanceMatters = role == ClipRole.Action || role == ClipRole.ActionLoop || role == ClipRole.Hit || role == ClipRole.Stun;

                if (role == ClipRole.Death || role == ClipRole.Hit || role == ClipRole.Action)
                {
                    if (clip.isLooping && role != ClipRole.Action) Warn("đang bật Loop Time, clip này không nên lặp.");
                }
                else if (shouldLoop && !clip.isLooping) Warn("chưa bật Loop Time (clip lặp).");

                if (stanceMatters)
                {
                    if (startD > StanceWarn || endD > StanceWarn)
                        Warn($"chân đầu / cuối lệch {stanceName} {startD * 100:F1} / {endD * 100:F1} cm → chân bị kéo lê khi vào / ra. Sửa trong Blender: frame đầu và cuối đặt chân giống {stanceName}.");
                    else Ok($"chân đầu / cuối khớp {stanceName} ({startD * 100:F1} / {endD * 100:F1} cm).");
                }
                else if (role == ClipRole.Death)
                {
                    if (startD > StanceWarn) Warn($"frame đầu lệch {stanceName} {startD * 100:F1} cm → chân trượt khi bắt đầu chết.");
                }
                else if (role == ClipRole.Idle && set.combatIdle != null)
                    Info($"khác {stanceName} {startD * 100:F1} cm: lúc thả lỏng / vào thế, chân dịch chậm (bình thường).");

                if (role != ClipRole.Locomotion)
                {
                    if (slideL > SlideWarn || slideR > SlideWarn)
                        Warn($"bàn chân trượt khi đang chạm đất: trái {slideL * 100:F1} cm, phải {slideR * 100:F1} cm (xoay trên mũi chân thì có thể cố ý).");
                    Info($"nhấc chân cao nhất: trái {liftL * 100:F1} cm, phải {liftR * 100:F1} cm.");
                }

                if (clip.isLooping && seam > SeamWarn)
                    Warn($"nối vòng lặp lệch {seam * 100:F1} cm (frame cuối khác frame đầu) → giật mỗi vòng.");
            }
        }
        finally
        {
            Object.DestroyImmediate(go);
        }

        sb.AppendLine();
        sb.AppendLine(warn == 0 ? "KẾT QUẢ: không có cảnh báo." : $"KẾT QUẢ: {warn} cảnh báo (⚠).");
        warnCount = warn;
        return sb.ToString();
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
