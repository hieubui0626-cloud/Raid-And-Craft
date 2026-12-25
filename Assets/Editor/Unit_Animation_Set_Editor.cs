using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Inspector của Unit_Animation_Set: 3 nút
///   1. Create Upper Body Mask   tạo AvatarMask thân trên (để vừa chạy vừa đánh).
///   2. Build Animator Controller dựng lại controller từ clip trong Set (giữ nguyên GUID, build lại bao nhiêu lần cũng được).
///   3. Setup Selected Unit       chọn Player / quái trong Hierarchy hoặc Prefab Mode: gán controller, tắt Root Motion,
///                                thêm Unit_Locomotion_Animator + Skill_Animation_Driver lên GameObject có Animator.
/// </summary>
[CustomEditor(typeof(Unit_Animation_Set))]
public class Unit_Animation_Set_Editor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var set = (Unit_Animation_Set)target;
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Công cụ", EditorStyles.boldLabel);

        if (GUILayout.Button("1. Create Upper Body Mask")) CreateUpperBodyMask(set);
        if (GUILayout.Button("2. Build Animator Controller")) Build(set);

        using (new EditorGUI.DisabledScope(set.builtController == null || Selection.activeGameObject == null))
        {
            string label = Selection.activeGameObject != null
                ? $"3. Setup Selected Unit ({Selection.activeGameObject.name})"
                : "3. Setup Selected Unit (chọn unit trong Hierarchy trước)";
            if (GUILayout.Button(label)) SetupUnit(set, Selection.activeGameObject);
        }

        using (new EditorGUI.DisabledScope(set.referenceModel == null))
        {
            if (GUILayout.Button("4. Fix Clip Avatars (chép T-pose của Reference Model)")) FixClipAvatars(set);
            if (GUILayout.Button("5. Check Animation Set (báo cáo)")) Unit_Animation_Report_Window.Open(set);
        }
        if (set.referenceModel == null)
            EditorGUILayout.HelpBox("Gán Reference Model (FBX model nhân vật) để dùng nút 4, 5.", MessageType.Warning);

        EditorGUILayout.HelpBox(
            "Bộ animation mới (cùng rig): xuất FBX → Rig Humanoid → bấm 4 → bấm 5 xem cảnh báo → điền clip → bấm 2.\n" +
            "Clip Mixamo: tải bản In Place, Rig = Humanoid, bật Loop Time cho clip chạy/channel.\n" +
            "Skill: chọn Animation Type trong Skill_Data (đòn đánh mặc định bật Use Weapon Animation). " +
            "Muốn sát thương khớp khung hình: thêm Animation Event 'Skill_Fire' vào clip + bật Fire On Animation Event.",
            MessageType.Info);
    }

    // ------------------------------------------------------------------

    private static string DefaultPath(Unit_Animation_Set set, string suffix, string ext)
    {
        string path = AssetDatabase.GetAssetPath(set);
        string dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
        return $"{dir}/{set.name}_{suffix}.{ext}";
    }

    private static void FixClipAvatars(Unit_Animation_Set set)
    {
        string reference = AssetDatabase.GetAssetPath(set.referenceModel);
        var paths = Humanoid_TPose_Tool.ClipSourcePaths(set);
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog("Fix Clip Avatars", "Set chưa có clip nào nằm trong file FBX khác Reference Model.", "OK");
            return;
        }

        var check = paths.Select(p => (p, d: Humanoid_TPose_Tool.CompareAvatars(p, reference, out _))).ToList();
        var todo = check.Where(c => c.d > 1f || c.d < 0f).Select(c => c.p).ToList();
        if (todo.Count == 0)
        {
            EditorUtility.DisplayDialog("Fix Clip Avatars",
                "Avatar của mọi file animation đã khớp Reference Model:\n" + string.Join("\n", check.Select(c => $"{c.p}  ({c.d:F1}°)")), "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Fix Clip Avatars",
                $"Chép T-pose của\n{reference}\nvào avatar của (chỉ sửa Import Settings, reimport):\n" +
                string.Join("\n", check.Where(c => todo.Contains(c.p)).Select(c => $"{c.p}  (đang lệch {c.d:F1}°)")),
                "Chép", "Huỷ")) return;

        foreach (string p in todo) Debug.Log(Humanoid_TPose_Tool.CopyTPose(p, reference, false));
    }

    private static void CreateUpperBodyMask(Unit_Animation_Set set)
    {
        var mask = new AvatarMask();
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                         part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                         part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers ||
                         part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(part, upper);
        }

        string path = AssetDatabase.GenerateUniqueAssetPath(DefaultPath(set, "Upper_Body", "mask"));
        AssetDatabase.CreateAsset(mask, path);
        Undo.RecordObject(set, "Assign Upper Body Mask");
        set.actionMask = mask;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Unit_Animation_Set] Đã tạo {path} và gán vào Action Mask.", mask);
    }

    // ------------------------------------------------------------------
    // Build
    // ------------------------------------------------------------------

    public static void Build(Unit_Animation_Set set)
    {
        AnimatorController ctrl = set.builtController as AnimatorController;
        string path;
        if (ctrl == null)
        {
            path = DefaultPath(set, "Controller", "controller");
            ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        }
        path = AssetDatabase.GetAssetPath(ctrl);

        Clear(ctrl, path);
        AddParameters(ctrl);
        BuildBaseLayer(ctrl, set);
        BuildHitLayer(ctrl, set);
        BuildActionLayer(ctrl, set);

        // Foot IK (Humanoid): bàn chân bám đúng vị trí trong clip gốc.
        foreach (AnimatorControllerLayer layer in ctrl.layers)
            foreach (ChildAnimatorState child in layer.stateMachine.states)
                child.state.iKOnFeet = set.humanoidFootIK;

        set.builtController = ctrl;
        EditorUtility.SetDirty(set);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path);
        Debug.Log($"[Unit_Animation_Set] Đã build {path}.", ctrl);
    }

    // Xoá sạch layer, tham số và mọi sub-asset (state machine, state, blend tree) nhưng GIỮ file controller (GUID không đổi).
    private static void Clear(AnimatorController ctrl, string path)
    {
        ctrl.layers = new AnimatorControllerLayer[0];
        ctrl.parameters = new AnimatorControllerParameter[0];
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (sub != null && sub != ctrl) Object.DestroyImmediate(sub, true);
        }
    }

    private static void AddParameters(AnimatorController ctrl)
    {
        ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Move_Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "Move_Anim_Speed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        ctrl.AddParameter("Combat", AnimatorControllerParameterType.Float);

        ctrl.AddParameter("Skill_Anim_Type", AnimatorControllerParameterType.Int);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "Skill_Anim_Speed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        ctrl.AddParameter("Skill_Start", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Skill_Variant", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("Skill_Channeling", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Skill_Interrupt", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Skill_Chain_Hold", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter(Weapon_Animation_Switcher.SlideParameter, AnimatorControllerParameterType.Float); // curve trong clip vũ khí cán dài
        ctrl.AddParameter(Bow_Visual.HoldParameter, AnimatorControllerParameterType.Float);  // curve trong clip Bow
        ctrl.AddParameter(Bow_Visual.ArrowParameter, AnimatorControllerParameterType.Float);
        ctrl.AddParameter(Bow_Visual.AimParameter, AnimatorControllerParameterType.Float);
        ctrl.AddParameter(Arquebus_Visual.FireParameter, AnimatorControllerParameterType.Float); // curve trong clip Arquebus
        ctrl.AddParameter(Arquebus_Visual.BallParameter, AnimatorControllerParameterType.Float);
        ctrl.AddParameter(Arquebus_Visual.AimParameter, AnimatorControllerParameterType.Float);
        ctrl.AddParameter(Arquebus_Visual.PitchParameter, AnimatorControllerParameterType.Float);

        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Hit_React", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Stunned", AnimatorControllerParameterType.Bool);
    }

    private static AnimatorStateMachine NewStateMachine(AnimatorController ctrl, string name)
    {
        var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(sm, ctrl);
        return sm;
    }

    private static void BuildBaseLayer(AnimatorController ctrl, Unit_Animation_Set set)
    {
        AnimatorStateMachine sm = NewStateMachine(ctrl, "Base Layer");
        ctrl.AddLayer(new AnimatorControllerLayer { name = "Base Layer", defaultWeight = 1f, stateMachine = sm });

        AnimatorState state = sm.AddState("Locomotion", new Vector3(300, 100, 0));
        state.speedParameter = "Move_Anim_Speed";
        state.speedParameterActive = true;

        var tree = new BlendTree
        {
            name = "Locomotion_Tree",
            hideFlags = HideFlags.HideInHierarchy,
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveZ",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(tree, ctrl);

        if (set.idle != null && set.combatIdle != null)
        {
            // Đứng yên = trộn Idle (Combat 0) và thế thủ (Combat 1). Unit_Locomotion_Animator đặt Combat.
            var idleTree = new BlendTree
            {
                name = "Idle_Tree",
                hideFlags = HideFlags.HideInHierarchy,
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Combat",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(idleTree, ctrl);
            idleTree.AddChild(set.idle, 0f);
            idleTree.AddChild(set.combatIdle, 1f);
            tree.AddChild(idleTree, Vector2.zero);
        }
        else if (set.idle != null || set.combatIdle != null)
            tree.AddChild(set.idle != null ? set.idle : set.combatIdle, Vector2.zero);
        if (set.runForward != null) tree.AddChild(set.runForward, new Vector2(0f, 1f));

        AnimationClip back = set.runBackward != null ? set.runBackward : set.runForward;
        if (back != null)
        {
            tree.AddChild(back, new Vector2(0f, -1f));
            if (set.runBackward == null)
            {
                ChildMotion[] children = tree.children;
                children[children.Length - 1].timeScale = -1f;
                tree.children = children;
            }
        }
        if (set.strafeLeft != null) tree.AddChild(set.strafeLeft, new Vector2(-1f, 0f));
        if (set.strafeRight != null) tree.AddChild(set.strafeRight, new Vector2(1f, 0f));

        if (tree.children.Length == 0)
            Debug.LogWarning("[Unit_Animation_Set] Chưa có clip di chuyển nào (Idle / Run Forward): Locomotion trống.", set);

        state.motion = tree;
        sm.defaultState = state;

        // Stun: vào khi Stunned (và chưa chết), ra khi hết.
        AnimatorState stun = sm.AddState("Stun", new Vector3(600, 0, 0));
        stun.motion = set.stunLoop; // trống = giữ tư thế
        AnimatorStateTransition toStun = sm.AddAnyStateTransition(stun);
        toStun.AddCondition(AnimatorConditionMode.If, 0f, "Stunned");
        toStun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        Configure(toStun, 0.1f, false);
        AnimatorStateTransition fromStun = stun.AddTransition(state);
        fromStun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Stunned");
        Configure(fromStun, 0.15f, false);

        if (set.death == null) return;

        // Death: vào từ mọi state, nằm yên tới khi hồi sinh (Dead = false).
        AnimatorState death = sm.AddState("Death", new Vector3(600, 200, 0));
        death.motion = set.death;
        AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        Configure(toDeath, 0.1f, false);
        AnimatorStateTransition revive = death.AddTransition(state);
        revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        Configure(revive, 0.2f, false);
    }

    private static void BuildHitLayer(AnimatorController ctrl, Unit_Animation_Set set)
    {
        if (set.hitReact == null || !set.hitReactLayer) return;

        AnimatorStateMachine sm = NewStateMachine(ctrl, "Hit");
        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = "Hit",
            defaultWeight = set.hitReactWeight,
            blendingMode = AnimatorLayerBlendingMode.Override,
            avatarMask = set.useActionMask ? set.actionMask : null,
            stateMachine = sm
        });

        AnimatorState empty = sm.AddState("Empty", new Vector3(300, 0, 0));
        sm.defaultState = empty;

        AnimatorState hit = sm.AddState("Hit_React", new Vector3(600, 0, 0));
        hit.motion = set.hitReact;

        AnimatorStateTransition enter = sm.AddAnyStateTransition(hit);
        enter.AddCondition(AnimatorConditionMode.If, 0f, "Hit_React");
        enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        Configure(enter, 0.03f, true);

        AnimatorStateTransition exit = hit.AddTransition(empty);
        exit.hasExitTime = true;
        exit.exitTime = 0.8f;
        Configure(exit, 0.12f, false, keepExitTime: true);
    }

    /// <summary>Tên layer chân của đòn đánh (Unit_Locomotion_Animator chỉnh weight theo tốc độ di chuyển).</summary>
    public const string ActionLegsLayer = "Action_Legs";

    // Mask Humanoid lưu làm sub-asset của controller (Clear xoá, build lại tạo mới).
    private static AvatarMask NewMask(AnimatorController ctrl, string name, bool legs)
    {
        var mask = new AvatarMask { name = name, hideFlags = HideFlags.HideInHierarchy };
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            bool isLeg = part == AvatarMaskBodyPart.LeftLeg || part == AvatarMaskBodyPart.RightLeg ||
                         part == AvatarMaskBodyPart.LeftFootIK || part == AvatarMaskBodyPart.RightFootIK ||
                         part == AvatarMaskBodyPart.Root;
            mask.SetHumanoidBodyPartActive(part, legs ? isLeg : !isLeg);
        }
        AssetDatabase.AddObjectToAsset(mask, ctrl);
        return mask;
    }

    private static void BuildActionLayer(AnimatorController ctrl, Unit_Animation_Set set)
    {
        AnimatorStateMachine sm = NewStateMachine(ctrl, "Action");
        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = "Action",
            defaultWeight = 1f,
            blendingMode = AnimatorLayerBlendingMode.Override,
            avatarMask = set.splitLegsWhileMoving ? NewMask(ctrl, "Action_Upper_Mask", false)
                       : set.useActionMask ? set.actionMask : null,
            stateMachine = sm
        });

        AddActionStates(sm, set, true);

        if (!set.splitLegsWhileMoving) return;

        // Chân của đòn đánh: bản sao y hệt layer Action, chỉ mask chân. Weight 1 = đứng yên (chân theo clip đánh),
        // 0 = đang chạy (chân theo Locomotion). Unit_Locomotion_Animator chỉnh weight lúc chạy game.
        // Không dùng Synced Layer: layer synced bỏ qua Foot IK trong mask nên chân đứng im.
        AnimatorStateMachine legs = NewStateMachine(ctrl, ActionLegsLayer);
        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = ActionLegsLayer,
            defaultWeight = 1f,
            blendingMode = AnimatorLayerBlendingMode.Override,
            avatarMask = NewMask(ctrl, "Action_Legs_Mask", true),
            stateMachine = legs
        });
        AddActionStates(legs, set, false);
    }

    private static void AddActionStates(AnimatorStateMachine sm, Unit_Animation_Set set, bool warn)
    {
        // Empty (không motion) = layer không đè gì, Base chạy bình thường.
        AnimatorState empty = sm.AddState("Empty", new Vector3(300, 0, 0));
        sm.defaultState = empty;

        AnimatorStateTransition interrupt = sm.AddAnyStateTransition(empty);
        interrupt.AddCondition(AnimatorConditionMode.If, 0f, "Skill_Interrupt");
        Configure(interrupt, set.actionBlendOut, false);

        AnimatorStateTransition onDeath = sm.AddAnyStateTransition(empty);
        onDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        Configure(onDeath, 0.1f, false);

        var used = new HashSet<Skill_Animation_Type>();
        int row = 0;
        foreach (Unit_Action_Clip action in set.actions)
        {
            if (action == null || action.clip == null || action.type == Skill_Animation_Type.None) continue;
            action.Sanitize();
            if (!used.Add(action.type))
            {
                if (warn) Debug.LogWarning($"[Unit_Animation_Set] {action.type} bị khai báo hai lần, bỏ dòng sau.", set);
                continue;
            }

            row++;
            AnimatorState st = sm.AddState(action.type.ToString(), new Vector3(600, row * 70, 0));
            st.motion = action.clip;
            st.speed = action.baseSpeed;
            st.speedParameter = "Skill_Anim_Speed";
            st.speedParameterActive = true;

            // Vào: Skill_Start + đúng loại. Cho phép tự chuyển vào chính nó để đánh liên tục thì clip chạy lại từ đầu.
            AnimatorStateTransition enter = sm.AddAnyStateTransition(st);
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Skill_Start");
            enter.AddCondition(AnimatorConditionMode.Equals, (int)action.type, "Skill_Anim_Type");
            enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            if (action.alternate) enter.AddCondition(AnimatorConditionMode.Equals, 0f, "Skill_Variant");
            Configure(enter, set.actionBlendIn, true);

            // Ra: hết clip (Exit Time) và không còn Channeling. Không có clip lặp thì giữ khung cuối tới khi hết kênh.
            AddActionExit(st, empty, action, set);

            // Alternate: state biến thể B (clip B, hoặc clip A lật gương nếu không có clip B).
            AnimatorState stB = null;
            if (action.alternate)
            {
                stB = sm.AddState(action.type + "_B", new Vector3(600, row * 70 + 35, 0));
                stB.motion = action.alternateClip != null ? action.alternateClip : action.clip;
                stB.mirror = action.alternateClip == null;
                stB.speed = action.baseSpeed;
                stB.speedParameter = "Skill_Anim_Speed";
                stB.speedParameterActive = true;

                AnimatorStateTransition enterB = sm.AddAnyStateTransition(stB);
                enterB.AddCondition(AnimatorConditionMode.If, 0f, "Skill_Start");
                enterB.AddCondition(AnimatorConditionMode.Equals, (int)action.type, "Skill_Anim_Type");
                enterB.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enterB.AddCondition(AnimatorConditionMode.Equals, 1f, "Skill_Variant");
                Configure(enterB, set.actionBlendIn, true);
                AddActionExit(stB, empty, action, set);
            }

            if (action.channelLoop == null) continue;

            AnimatorState loop = sm.AddState(action.type + "_Channel", new Vector3(900, row * 70, 0));
            loop.motion = action.channelLoop;
            loop.speedParameter = "Skill_Anim_Speed";
            loop.speedParameterActive = true;

            // Chạy hết clip mở đầu rồi mới vào vòng lặp (skill Channel không có Windup vẫn thấy động tác mở đầu).
            // Biến thể B (Alternate) cũng vào cùng vòng lặp.
            AddChannelEntry(st, loop);
            if (stB != null) AddChannelEntry(stB, loop);

            AnimatorStateTransition endLoop = loop.AddTransition(empty);
            endLoop.AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill_Channeling");
            Configure(endLoop, set.actionBlendOut, false);
            endLoop.interruptionSource = TransitionInterruptionSource.Source; // ra đòn ngay sau khi hết kênh: không chờ
        }

        if (row == 0 && warn)
            Debug.LogWarning("[Unit_Animation_Set] Chưa có clip đòn đánh nào: layer Action chỉ có Empty.", set);
    }

    private static void AddChannelEntry(AnimatorState from, AnimatorState loop)
    {
        AnimatorStateTransition toLoop = from.AddTransition(loop);
        toLoop.AddCondition(AnimatorConditionMode.If, 0f, "Skill_Channeling");
        toLoop.hasExitTime = true;
        toLoop.exitTime = 0.9f;
        Configure(toLoop, 0.1f, false, keepExitTime: true);
    }

    private static void AddActionExit(AnimatorState from, AnimatorState empty, Unit_Action_Clip action, Unit_Animation_Set set)
    {
        AnimatorStateTransition exit = from.AddTransition(empty);
        if (action.chainHold)
        {
            // Nối đòn: giữ khung cuối tới khi Skill_Animation_Driver tắt Skill_Chain_Hold (không dùng Exit Time).
            exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill_Chain_Hold");
            exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill_Channeling");
            Configure(exit, action.chainBlendOut, false);
            // Đang thả về thế thủ mà ra đòn tiếp: vào đòn ngay, không chờ hết đoạn chuyển (AnyState được chen ngang).
            exit.interruptionSource = TransitionInterruptionSource.Source;
            return;
        }
        exit.hasExitTime = true;
        exit.exitTime = action.exitTime;
        exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill_Channeling");
        Configure(exit, set.actionBlendOut, false, keepExitTime: true);
        // Như trên: ra đòn tiếp đúng lúc đang chuyển ra thì vào đòn ngay, không bị trễ hoặc mất động tác.
        exit.interruptionSource = TransitionInterruptionSource.Source;
    }

    private static void Configure(AnimatorStateTransition t, float duration, bool toSelf, bool keepExitTime = false)
    {
        if (!keepExitTime) t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        t.canTransitionToSelf = toSelf;
        t.interruptionSource = TransitionInterruptionSource.None;
    }

    // ------------------------------------------------------------------
    // Setup
    // ------------------------------------------------------------------

    private static void SetupUnit(Unit_Animation_Set set, GameObject unit)
    {
        Animator animator = unit.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Debug.LogError($"[Unit_Animation_Set] {unit.name} không có Animator (model) nào bên trong.", unit);
            return;
        }

        GameObject host = animator.gameObject;
        Undo.RecordObject(animator, "Setup Unit Animation");
        animator.runtimeAnimatorController = set.builtController;
        animator.applyRootMotion = false; // NavMeshAgent lo di chuyển

        var locomotion = host.GetComponent<Unit_Locomotion_Animator>();
        if (locomotion == null) locomotion = Undo.AddComponent<Unit_Locomotion_Animator>(host);
        var so = new SerializedObject(locomotion);
        so.FindProperty("animator").objectReferenceValue = animator;
        so.FindProperty("animationSet").objectReferenceValue = set;
        so.FindProperty("referenceRunSpeed").floatValue = set.referenceRunSpeed;
        so.ApplyModifiedProperties();

        var reaction = host.GetComponent<Unit_Reaction_Animator>();
        if (reaction == null) reaction = Undo.AddComponent<Unit_Reaction_Animator>(host);
        var reactionSo = new SerializedObject(reaction);
        reactionSo.FindProperty("animator").objectReferenceValue = animator;
        reactionSo.ApplyModifiedProperties();

        var driver = host.GetComponent<Skill_Animation_Driver>();
        if (driver == null) driver = Undo.AddComponent<Skill_Animation_Driver>(host);
        var driverSo = new SerializedObject(driver);
        driverSo.FindProperty("animator").objectReferenceValue = animator;
        driverSo.FindProperty("animationSet").objectReferenceValue = set;
        Skill_Caster caster = host.GetComponentInParent<Skill_Caster>();
        if (caster != null) driverSo.FindProperty("caster").objectReferenceValue = caster;
        driverSo.ApplyModifiedProperties();

        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorUtility.SetDirty(host);
        Debug.Log($"[Unit_Animation_Set] Đã setup {host.name}: controller {set.builtController.name}, " +
                  $"Locomotion + Reaction + Skill_Animation_Driver{(caster == null ? " (CHƯA thấy Skill_Caster ở cha)" : "")}.", host);
    }
}
