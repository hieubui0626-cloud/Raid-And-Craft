using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bộ clip animation của một loại unit (Player, một loại quái...). Điền clip vào đây rồi bấm
/// "Build Animator Controller" ở Inspector: tool tự dựng Animator Controller đúng tham số mà
/// Unit_Locomotion_Animator và Skill_Animation_Driver cần, không phải nối state bằng tay.
///
/// Layer Base: Blend Tree 2D di chuyển (Idle + 4 hướng chạy) theo MoveX / MoveZ, tính theo hướng NHÌN của unit,
///             nên đi lùi / đi ngang khi mặt nhìn cursor (Cursor Anchor) ra đúng clip.
/// Layer Base còn có Death / Stun. Layer Hit: giật người khi trúng đòn.
/// Layer Action: mỗi Skill_Animation_Type một state; Empty = không đè gì lên Base.
///
/// Clip Mixamo: tải bản "In Place", Rig = Humanoid, bật Loop Time cho clip di chuyển / channel.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Animation/Unit Animation Set", fileName = "Unit_Animation_Set_New")]
public class Unit_Animation_Set : ScriptableObject
{
    [Header("Di chuyển (Layer Base)")]
    public AnimationClip idle;
    public AnimationClip runForward;
    [Tooltip("Trống = dùng Run Forward chạy ngược (tốc độ -1).")]
    public AnimationClip runBackward;
    [Tooltip("Trống = bỏ hướng này (Blend Tree tự trộn Forward/Backward).")]
    public AnimationClip strafeLeft;
    public AnimationClip strafeRight;

    [Tooltip("Tốc độ (m/s) mà clip chạy được quay. Unit chạy nhanh hơn thì clip tua nhanh theo để chân không trượt.")]
    [Min(0.1f)] public float referenceRunSpeed = 4f;

    [Header("Trộn procedural (tắt nếu pose bị vỡ)")]
    [Tooltip("Bật: trộn các clip chạy theo hướng (đi chéo = trộn Forward + Strafe).\n" +
             "Tắt: chỉ phát ĐÚNG MỘT clip của hướng gần nhất, giữ nguyên pose như trong Blender.")]
    public bool blendDirections = true;

    [Tooltip("Bật: Hit React là một layer trộn lên động tác đang làm (theo Hit React Weight).\n" +
             "Tắt: không có layer Hit (không giật người). Cần Build lại Controller.")]
    public bool hitReactLayer = true;

    [Tooltip("Bật: layer Action dùng Action Mask (thân trên, chân vẫn chạy).\n" +
             "Tắt: đòn đánh phát cả người, đúng pose gốc. Cần Build lại Controller.")]
    public bool useActionMask = true;

    [Tooltip("Chỉ Rig Humanoid: bật Foot IK cho mọi state, bàn chân đặt ĐÚNG vị trí như trong clip gốc " +
             "(sửa chân xoè / duỗi thẳng do retarget). Rig Generic không cần. Cần Build lại Controller.")]
    public bool humanoidFootIK = true;

    [Header("Phản ứng (Death / Hit / Stun)")]
    [Tooltip("Clip chết (không Loop). Trống = không có state Death.")]
    public AnimationClip death;
    [Tooltip("Clip giật người khi trúng đòn (ngắn, 0.2–0.4 s). Trống = không có layer Hit.")]
    public AnimationClip hitReact;
    [Tooltip("Độ mạnh layer Hit (0.5 = trộn một nửa với động tác đang làm).")]
    [Range(0f, 1f)] public float hitReactWeight = 0.6f;
    [Tooltip("Clip lặp khi bị khống chế (Freeze / Stun). Trống = đứng yên tư thế hiện tại.")]
    public AnimationClip stunLoop;

    [Header("Đòn đánh / phép (Layer Action)")]
    [Tooltip("Trống = Action đè cả người. Gán mask thân trên để vừa chạy vừa đánh (skill bật Allow Movement).")]
    public AvatarMask actionMask;

    [Tooltip("Thời gian chuyển (giây) vào / ra state đòn đánh.")]
    [Min(0f)] public float actionBlendIn = 0.05f;
    [Min(0f)] public float actionBlendOut = 0.15f;

    public List<Unit_Action_Clip> actions = new List<Unit_Action_Clip>();

    [Header("Đường dẫn")]
    [Tooltip("Controller được Build ra (trống = tạo cạnh asset này, tên <Set>_Controller).")]
    public RuntimeAnimatorController builtController;

    // Bấm "+" trên list rỗng, Unity tạo phần tử toàn số 0 (không dùng giá trị mặc định của field):
    // baseSpeed = 0 làm đòn đánh đứng hình, exitTime = 0 làm thoát state ngay. Sửa về mặc định.
    private void OnValidate()
    {
        if (actions == null) return;
        foreach (Unit_Action_Clip a in actions)
            a?.Sanitize();
    }

    public Unit_Action_Clip FindAction(Skill_Animation_Type type)
    {
        foreach (Unit_Action_Clip a in actions)
            if (a != null && a.type == type) return a;
        return null;
    }
}

[Serializable]
public class Unit_Action_Clip
{
    public Skill_Animation_Type type = Skill_Animation_Type.Attack_Slash;

    [Tooltip("Clip ra đòn (gồm cả gồng + vung). Thêm Animation Event 'Skill_Fire' đúng khung chạm, rồi bật " +
             "'Fire On Animation Event' trong Skill_Timing của skill để sát thương khớp khung hình.")]
    public AnimationClip clip;

    [Tooltip("Clip lặp khi Channeling (Blade Storm, Arc Lightning...). Trống = giữ khung cuối của Clip.")]
    public AnimationClip channelLoop;

    [Tooltip("Nhân thêm tốc độ clip (ngoài Action Speed). Dùng khi clip gốc quá chậm / nhanh so với Windup Time.")]
    [Min(0.05f)] public float baseSpeed = 1f;

    [Tooltip("Rời state khi clip chạy tới tỉ lệ này (0.85 = 85%), để chuyển mượt về di chuyển.")]
    [Range(0.3f, 1f)] public float exitTime = 0.85f;

    /// <summary>Đưa giá trị 0 / ngoài khoảng (phần tử list mới tạo) về mặc định.</summary>
    public void Sanitize()
    {
        if (baseSpeed < 0.05f) baseSpeed = 1f;
        if (exitTime < 0.3f || exitTime > 1f) exitTime = 0.85f;
    }
}
