#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tự cấu hình import cho bộ animation One_Hand xuất từ Blender (Player_One_Hand_Animations.fbx):
/// - Rig Humanoid, avatar tạo từ chính file (bone mixamorig tự map).
/// - Tách clip theo take, bỏ tiền tố "Player_Source|".
/// - Loop Time cho các clip lặp, Loop Pose cho đi/chạy.
/// - Root: Bake Into Pose (xoay, Y, XZ) theo Original, vì mọi clip đều tại chỗ.
/// Chỉ áp dụng lần import đầu (chưa có cấu hình clip) để không ghi đè chỉnh tay.
/// Muốn áp lại từ đầu: RAC -> Animation -> Reapply One_Hand Import Settings.
/// </summary>
public class Player_Animation_Import : AssetPostprocessor
{
    private static readonly string[] TargetPaths =
    {
        "Assets/Raid And Craft/in-game Activities/Unit/Player/Model/Animation/Player_One_Hand_Animations.fbx",
        "Assets/Raid And Craft/in-game Activities/Unit/Player/Model/DarkFantasy/Player_DarkFantasy_One_Hand_Animations.fbx",
    };

    private static readonly string[] LoopClips =
    {
        "One_Hand_Idle", "One_Hand_Ready",
        "One_Hand_Walking", "One_Hand_Walking_Back", "One_Hand_Walking_Left_Side", "One_Hand_Walking_Right_Side",
        "One_Hand_Run", "One_Hand_Run_Back", "One_Hand_Run_Left_Side", "One_Hand_Run_Right_Side",
        "One_Hand_Channel_Loop", "One_Hand_Stun_Loop", "One_Hand_Attack_Spin",
    };

    private static readonly string[] LoopPoseClips =
    {
        "One_Hand_Walking", "One_Hand_Walking_Back", "One_Hand_Walking_Left_Side", "One_Hand_Walking_Right_Side",
        "One_Hand_Run", "One_Hand_Run_Back", "One_Hand_Run_Left_Side", "One_Hand_Run_Right_Side",
    };

    private static bool forceReapply;

    private void OnPreprocessModel()
    {
        if (!TargetPaths.Contains(assetPath)) return;
        var mi = (ModelImporter)assetImporter;
        if (!mi.importSettingsMissing && !forceReapply) return;

        mi.animationType = ModelImporterAnimationType.Human;
        if (mi.sourceAvatar == null) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.resampleCurves = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
    }

    private void OnPreprocessAnimation()
    {
        if (!TargetPaths.Contains(assetPath)) return;
        var mi = (ModelImporter)assetImporter;
        if (mi.clipAnimations != null && mi.clipAnimations.Length > 0 && !forceReapply) return;

        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            string name = c.takeName;
            int bar = name.LastIndexOf('|');
            if (bar >= 0) name = name.Substring(bar + 1);
            c.name = name;

            c.loopTime = LoopClips.Contains(name);
            c.loopPose = LoopPoseClips.Contains(name);

            // Clip tại chỗ: giữ root đứng yên, chuyển động nằm trong pose.
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }

    [MenuItem("RAC/Animation/Reapply One_Hand Import Settings")]
    private static void Reapply()
    {
        foreach (string path in TargetPaths) Reapply(path);
    }

    private static void Reapply(string TargetPath)
    {
        var mi = AssetImporter.GetAtPath(TargetPath) as ModelImporter;
        if (mi == null)
        {
            Debug.LogWarning($"[Player_Animation_Import] Không tìm thấy {TargetPath}");
            return;
        }
        mi.clipAnimations = Array.Empty<ModelImporterClipAnimation>();
        forceReapply = true;
        try
        {
            mi.SaveAndReimport();
        }
        finally
        {
            forceReapply = false;
        }
        Debug.Log($"[Player_Animation_Import] Đã áp lại cấu hình: {mi.clipAnimations.Length} clip.");
    }
}
#endif
