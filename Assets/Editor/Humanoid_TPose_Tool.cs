using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sửa avatar Humanoid của file FBX animation cho khớp model nhân vật (cùng rig).
///
/// Vì sao cần: Unity dựng avatar của mỗi FBX từ tư thế nghỉ (rest pose) trong file đó. Nếu rest pose của file
/// animation không phải T-pose chuẩn, avatar animation và avatar model "hiểu" tư thế khác nhau, mọi clip chuyển
/// sang model bị lệch (người xoay, đùi giật, tay / vũ khí lệch). Tool chép T-pose của model chuẩn sang file animation
/// (chỉ sửa Import Settings, không đụng file FBX), sau đó clip phát trên model đúng như trong Blender.
///
/// Dùng: nút "4. Fix Clip Avatars" ở Inspector của Unit_Animation_Set, hoặc menu Assets > RAC > Animation.
/// </summary>
public static class Humanoid_TPose_Tool
{
    // Đoạn xương dùng để so tư thế (đầu -> cuối).
    private static readonly (HumanBodyBones, HumanBodyBones, string)[] Segments =
    {
        (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, "đùi trái"),
        (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, "đùi phải"),
        (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, "cẳng chân trái"),
        (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, "cẳng chân phải"),
        (HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, "hông"),
        (HumanBodyBones.Hips, HumanBodyBones.Head, "thân"),
        (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, "cánh tay trái"),
        (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, "cánh tay phải"),
        (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "cẳng tay trái"),
        (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "cẳng tay phải"),
    };

    [MenuItem("Assets/RAC/Animation/Copy T-Pose From First Selected Model", true)]
    private static bool ValidateMenu() => Selection.objects.Length >= 2;

    /// <summary>Chọn model chuẩn TRƯỚC, rồi Ctrl+chọn các FBX animation.</summary>
    [MenuItem("Assets/RAC/Animation/Copy T-Pose From First Selected Model")]
    private static void CopyFromMenu()
    {
        string reference = AssetDatabase.GetAssetPath(Selection.activeObject);
        var targets = Selection.objects.Select(AssetDatabase.GetAssetPath).Where(p => p != reference).Distinct().ToList();
        if (!EditorUtility.DisplayDialog("Copy T-Pose",
                $"Chép T-pose của\n{reference}\nsang {targets.Count} file:\n{string.Join("\n", targets)}", "Chép", "Huỷ")) return;
        foreach (string t in targets) Debug.Log(CopyTPose(t, reference, false));
    }

    // ------------------------------------------------------------------

    /// <summary>Chép T-pose của <paramref name="referencePath"/> vào avatar của <paramref name="targetPath"/> rồi reimport.</summary>
    public static string CopyTPose(string targetPath, string referencePath, bool force)
    {
        var ti = AssetImporter.GetAtPath(targetPath) as ModelImporter;
        var ri = AssetImporter.GetAtPath(referencePath) as ModelImporter;
        if (ti == null || ri == null) return $"[T-Pose] Bỏ qua {targetPath}: không phải model FBX.";
        if (ti.animationType != ModelImporterAnimationType.Human || ri.animationType != ModelImporterAnimationType.Human)
            return $"[T-Pose] Bỏ qua {targetPath}: cả hai file phải là Rig Humanoid.";
        if (ti.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            return $"[T-Pose] Bỏ qua {targetPath}: Avatar Definition không phải Create From This Model.";

        HumanDescription thd = ti.humanDescription, rhd = ri.humanDescription;
        var tGo = AssetDatabase.LoadAssetAtPath<GameObject>(targetPath);
        var rGo = AssetDatabase.LoadAssetAtPath<GameObject>(referencePath);
        if (tGo == null || rGo == null) return $"[T-Pose] Không đọc được {targetPath}.";

        SkeletonBone[] tSk = thd.skeleton;
        var tIndex = new Dictionary<string, int>();
        for (int i = 0; i < tSk.Length; i++) tIndex[tSk[i].name] = i;
        var rSk = new Dictionary<string, SkeletonBone>();
        foreach (SkeletonBone s in rhd.skeleton) rSk[s.name] = s;

        var rMap = rhd.human.ToDictionary(h => h.humanName, h => h.boneName);
        var tMap = thd.human.ToDictionary(h => h.humanName, h => h.boneName);
        var tHumanToRef = new Dictionary<string, string>(); // tên xương target -> tên xương reference
        foreach (var kv in tMap)
            if (rMap.TryGetValue(kv.Key, out string rb)) tHumanToRef[kv.Value] = rb;
        if (tHumanToRef.Count < 15) return $"[T-Pose] {targetPath}: chỉ khớp {tHumanToRef.Count} xương Humanoid, không phải cùng rig.";

        // Kiểm tra cùng rig: độ dài xương (offset so với xương cha) phải gần bằng nhau.
        var lengthIssues = new List<string>();
        foreach (var kv in tHumanToRef)
        {
            if (!tIndex.TryGetValue(kv.Key, out int ti2) || !rSk.TryGetValue(kv.Value, out SkeletonBone rb)) continue;
            float a = tSk[ti2].position.magnitude, b = rb.position.magnitude;
            if (Mathf.Abs(a - b) > 0.02f && Mathf.Abs(a - b) > 0.1f * Mathf.Max(a, b)) lengthIssues.Add($"{kv.Key} {a:F3}/{b:F3}");
        }
        if (lengthIssues.Count > 3 && !force)
            return $"[T-Pose] {targetPath}: {lengthIssues.Count} xương dài khác model chuẩn ({string.Join(", ", lengthIssues.Take(5))}...) - có thể không cùng rig, KHÔNG chép.";

        // Xoay thế giới của từng xương trong T-pose (ghép xoay local theo cây xương).
        Dictionary<Transform, Quaternion> rWorld = SkeletonWorld(rGo, rSk);
        var rWorldByName = new Dictionary<string, Quaternion>();
        foreach (var kv in rWorld) rWorldByName[kv.Key.name] = kv.Value;

        var tNew = new Dictionary<Transform, Quaternion>();
        int copied = 0;
        foreach (Transform t in tGo.GetComponentsInChildren<Transform>(true)) // cha luôn đứng trước con
        {
            Quaternion parent = t.parent != null && tNew.TryGetValue(t.parent, out Quaternion p) ? p : Quaternion.identity;
            int idx = FindIndex(tIndex, t, tGo);
            Quaternion local = idx >= 0 ? tSk[idx].rotation : t.localRotation;

            if (idx >= 0 && tHumanToRef.TryGetValue(t.name, out string refName) && rWorldByName.TryGetValue(refName, out Quaternion want))
            {
                local = Quaternion.Inverse(parent) * want;
                tSk[idx].rotation = local;
                copied++;
            }
            tNew[t] = parent * local;
        }

        thd.skeleton = tSk;
        ti.humanDescription = thd;
        ti.SaveAndReimport();

        float diff = CompareAvatars(targetPath, referencePath, out string detail);
        return $"[T-Pose] {targetPath}: đã chép {copied} xương. Lệch tư thế chuẩn còn {diff:F1}° ({detail})." +
               (lengthIssues.Count > 0 ? $" Lưu ý độ dài xương khác: {string.Join(", ", lengthIssues)}" : "");
    }

    private static int FindIndex(Dictionary<string, int> index, Transform t, GameObject root)
    {
        if (index.TryGetValue(t.name, out int i)) return i;
        if (t == root.transform && index.TryGetValue(t.name + "(Clone)", out i)) return i;
        return -1;
    }

    private static Dictionary<Transform, Quaternion> SkeletonWorld(GameObject go, Dictionary<string, SkeletonBone> sk)
    {
        var world = new Dictionary<Transform, Quaternion>();
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            Quaternion parent = t.parent != null && world.TryGetValue(t.parent, out Quaternion p) ? p : Quaternion.identity;
            Quaternion local = t.localRotation;
            if (sk.TryGetValue(t.name, out SkeletonBone b) || (t == go.transform && sk.TryGetValue(t.name + "(Clone)", out b)))
                local = b.rotation;
            world[t] = parent * local;
        }
        return world;
    }

    // ------------------------------------------------------------------

    /// <summary>
    /// So tư thế "mọi cơ = 0" của hai avatar. Cùng rig + T-pose khớp thì gần 0°.
    /// Trả về góc lệch lớn nhất (độ); detail = đoạn xương lệch nhiều nhất.
    /// </summary>
    public static float CompareAvatars(string pathA, string pathB, out string detail)
    {
        detail = "";
        Dictionary<string, Vector3> a = ZeroMusclePose(pathA), b = ZeroMusclePose(pathB);
        if (a == null || b == null) { detail = "không đọc được avatar"; return -1f; }

        float max = 0f;
        foreach (string k in a.Keys)
        {
            if (!b.ContainsKey(k)) continue;
            float d = Vector3.Angle(a[k], b[k]);
            if (d > max) { max = d; detail = k; }
        }
        return max;
    }

    private static Dictionary<string, Vector3> ZeroMusclePose(string path)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (asset == null || avatar == null || !avatar.isHuman) return null;

        var go = Object.Instantiate(asset);
        go.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = avatar;

            var handler = new HumanPoseHandler(avatar, go.transform);
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = 0f;
            pose.bodyPosition = Vector3.up;
            pose.bodyRotation = Quaternion.identity;
            handler.SetHumanPose(ref pose);
            handler.Dispose();

            var result = new Dictionary<string, Vector3>();
            foreach (var (from, to, name) in Segments)
            {
                Transform x = animator.GetBoneTransform(from), y = animator.GetBoneTransform(to);
                if (x != null && y != null) result[name] = (y.position - x.position).normalized;
            }
            return result;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>Đường dẫn các file FBX chứa clip của Set (trừ model chuẩn).</summary>
    public static List<string> ClipSourcePaths(Unit_Animation_Set set)
    {
        string reference = set.referenceModel != null ? AssetDatabase.GetAssetPath(set.referenceModel) : null;
        return AllClips(set).Select(c => AssetDatabase.GetAssetPath(c.clip))
            .Where(p => !string.IsNullOrEmpty(p) && p != reference && AssetImporter.GetAtPath(p) is ModelImporter)
            .Distinct().ToList();
    }

    public enum ClipRole { Idle, CombatIdle, Locomotion, Action, ActionLoop, Hit, Stun, Death }

    public static List<(AnimationClip clip, ClipRole role, string label)> AllClips(Unit_Animation_Set set)
    {
        var list = new List<(AnimationClip, ClipRole, string)>();
        void Add(AnimationClip c, ClipRole r, string l) { if (c != null) list.Add((c, r, l)); }
        Add(set.idle, ClipRole.Idle, "Idle");
        Add(set.combatIdle, ClipRole.CombatIdle, "Combat Idle");
        Add(set.runForward, ClipRole.Locomotion, "Run Forward");
        Add(set.runBackward, ClipRole.Locomotion, "Run Backward");
        Add(set.strafeLeft, ClipRole.Locomotion, "Strafe Left");
        Add(set.strafeRight, ClipRole.Locomotion, "Strafe Right");
        Add(set.hitReact, ClipRole.Hit, "Hit React");
        Add(set.stunLoop, ClipRole.Stun, "Stun Loop");
        Add(set.death, ClipRole.Death, "Death");
        foreach (Unit_Action_Clip a in set.actions)
        {
            if (a == null) continue;
            Add(a.clip, ClipRole.Action, a.type.ToString());
            Add(a.channelLoop, ClipRole.ActionLoop, a.type + " (Channel)");
        }
        return list;
    }
}
