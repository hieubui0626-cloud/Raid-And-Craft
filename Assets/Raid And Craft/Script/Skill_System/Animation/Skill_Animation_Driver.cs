using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cầu nối TUỲ CHỌN giữa Skill_Caster và Animator. Chỉ chạy animation cho skill có loại animation khác None
/// (loại do skill hoặc vũ khí quyết định, xem Skill_Caster.ResolveAnimation). Không có Driver, hoặc loại = None,
/// hoặc Animator không có transition cho loại đó thì skill vẫn chạy bình thường, chỉ không có animation.
///
/// Animator Controller cần (tên đổi được ở Inspector; tham số nào không có thì Driver tự bỏ qua, không báo lỗi):
///   Int     Skill_Anim_Type      số của Skill_Animation_Type (dùng làm điều kiện chuyển trạng thái)
///   Float   Skill_Anim_Speed     tốc độ animation (tích "Multiplier -> Parameter" ở state)
///   Trigger Skill_Start          MỘT lần ở đầu mỗi lần thi triển (Windup, hoặc Casting nếu không có Windup).
///                                Controller do Unit_Animation_Set build ra chỉ dùng trigger này để vào state đòn đánh.
///   Trigger Skill_Windup         bắt đầu gồng
///   Trigger Skill_Cast           ra đòn
///   Bool    Skill_Channeling     true suốt giai đoạn kéo dài
///   Trigger Skill_Recovery       hậu cast
///   Trigger Skill_Interrupt      bị ngắt giữa chừng
///   Bool    Skill_Chain_Hold     true = đang đánh / giữ khung cuối chờ đòn kế (Chain Hold trong dòng Action)
///
/// Animation Event: thêm event tên "Skill_Fire" vào đúng khung hình ra đòn của clip, và skill bật
/// "Fire On Animation Event" thì hiệu ứng chạy đúng khung đó. Driver PHẢI nằm cùng GameObject với Animator
/// thì Unity mới gọi được event này.
///
/// Muốn đổi cách làm animation (Timeline, Animancer...) sau này: viết Driver khác nghe cùng các sự kiện của
/// Skill_Caster, skill và effect không phải sửa.
/// </summary>
[DisallowMultipleComponent]
public class Skill_Animation_Driver : MonoBehaviour
{
    [SerializeField] private Skill_Caster caster;
    [SerializeField] private Animator animator;

    [Header("Tên tham số Animator")]
    [SerializeField] private string animationTypeParam = "Skill_Anim_Type";
    [SerializeField] private string speedParam = "Skill_Anim_Speed";
    [SerializeField] private string startTrigger = "Skill_Start";
    [SerializeField] private string windupTrigger = "Skill_Windup";
    [SerializeField] private string castTrigger = "Skill_Cast";
    [SerializeField] private string channelingBool = "Skill_Channeling";
    [SerializeField] private string recoveryTrigger = "Skill_Recovery";
    [SerializeField] private string interruptTrigger = "Skill_Interrupt";
    [SerializeField] private string variantParam = "Skill_Variant";
    [SerializeField] private string chainHoldParam = "Skill_Chain_Hold";

    [Tooltip("Bộ animation (Alternate, hướng quét XY). Trống = lấy từ Unit_Locomotion_Animator cùng GameObject.")]
    [SerializeField] private Unit_Animation_Set animationSet;

    public Unit_Animation_Set AnimationSet
    {
        get
        {
            if (animationSet == null)
            {
                var loco = GetComponent<Unit_Locomotion_Animator>();
                if (loco != null) animationSet = loco.AnimationSet;
            }
            return animationSet;
        }
    }

    /// <summary>Đổi bộ animation lúc chạy (Weapon_Animation_Switcher gọi SAU khi đã đổi Animator Controller).</summary>
    public void SetAnimationSet(Unit_Animation_Set set)
    {
        animationSet = set;
        available = null; // Controller mới: đọc lại danh sách tham số
        lastVariantSkill = null;
        CurrentVariant = 0;
        ReleaseChain();
    }

    /// <summary>Biến thể của lần thi triển hiện tại: 0 = A, 1 = B (Alternate trong dòng Action).</summary>
    public int CurrentVariant { get; private set; }

    /// <summary>Time.time lúc clip của phiên cast hiện tại bắt đầu (Windup, hoặc Casting nếu không có Windup). -1 = chưa có.</summary>
    public float SessionStartTime { get; private set; } = -1f;

    private Skill_Data lastVariantSkill;
    private float variantChainUntil = -999f;
    private int variantHash;

    // Chain Hold: giữ khung cuối của đòn vừa đánh tới chainHoldUntil; di chuyển sau khi clip xong thì thả sớm.
    private const float ChainReleaseSpeed = 0.5f;
    private bool chainHolding;
    private float chainClipEnd, chainHoldUntil;
    private int chainHoldHash;

    // Clip ngắn hơn hồi chiêu: sau đoạn vung, phần thu đòn được kéo chậm cho vừa tới đòn kế (không đứng khựng ở khung cuối).
    // Đoạn vung giữ nguyên tốc độ nên thời điểm gây sát thương không đổi.
    private const float ChainMinTailRate = 0.25f;
    private float chainTailStart, chainTailSpeed; // chainTailSpeed = 0: không cần kéo
    private Unit_Locomotion_Animator locomotion;

    private int typeHash, speedHash, startHash, windupHash, castHash, channelingHash, recoveryHash, interruptHash;
    private HashSet<int> available;
    private Skill_State lastState = Skill_State.Idle;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (caster == null) caster = GetComponentInParent<Skill_Caster>();

        typeHash = Animator.StringToHash(animationTypeParam);
        speedHash = Animator.StringToHash(speedParam);
        startHash = Animator.StringToHash(startTrigger);
        windupHash = Animator.StringToHash(windupTrigger);
        castHash = Animator.StringToHash(castTrigger);
        channelingHash = Animator.StringToHash(channelingBool);
        recoveryHash = Animator.StringToHash(recoveryTrigger);
        interruptHash = Animator.StringToHash(interruptTrigger);
        variantHash = Animator.StringToHash(variantParam);
        chainHoldHash = Animator.StringToHash(chainHoldParam);
        locomotion = GetComponent<Unit_Locomotion_Animator>();
    }

    private void OnEnable()
    {
        if (caster == null) return;

        caster.OnStateChanged += HandleStateChanged;
        caster.OnSkillInterrupted += HandleInterrupted;
    }

    private void OnDisable()
    {
        if (caster == null) return;

        caster.OnStateChanged -= HandleStateChanged;
        caster.OnSkillInterrupted -= HandleInterrupted;
        chainHolding = false;
    }

    private void Update()
    {
        ReleaseWhenMoving();
        if (!chainHolding) return;

        if (chainTailSpeed > 0f && Time.time >= chainTailStart)
        {
            SetFloat(speedHash, chainTailSpeed);
            chainTailSpeed = 0f;
        }

        if (Time.time < chainClipEnd) return;

        bool moving = locomotion != null && locomotion.Velocity.magnitude > ChainReleaseSpeed;
        if (moving || Time.time >= chainHoldUntil) ReleaseChain();
    }

    // Bộ không tách chân (thú bốn chân): đánh xong mà bắt đầu chạy hoặc xoay người thì clip đánh nhường ngay cho clip chạy.
    // Không thì cả thân còn diễn nốt phần thu đòn trong lúc bị kéo đi, chân trượt trên đất.
    private const float MoveOutBlend = 0.15f, MoveOutSpeed = 0.35f, MoveOutTurn = 35f;
    private static readonly int EmptyStateHash = Animator.StringToHash("Empty");

    private void ReleaseWhenMoving()
    {
        if (caster == null || caster.IsBusy || locomotion == null || animator == null) return;
        if (locomotion.Velocity.sqrMagnitude < MoveOutSpeed * MoveOutSpeed && Mathf.Abs(locomotion.TurnSpeed) < MoveOutTurn) return;
        Unit_Animation_Set set = AnimationSet;
        if (set == null || set.splitLegsWhileMoving) return;

        int layer = animator.GetLayerIndex("Action");
        if (layer < 0 || animator.IsInTransition(layer)) return;
        if (animator.GetCurrentAnimatorStateInfo(layer).shortNameHash == EmptyStateHash || !animator.HasState(layer, EmptyStateHash)) return;
        ReleaseChain();
        animator.CrossFadeInFixedTime(EmptyStateHash, MoveOutBlend, layer);
    }

    // Gắn vào Animation Event tên "Skill_Fire" (xem mô tả class).
    public void Skill_Fire()
    {
        if (caster != null) caster.NotifyAnimationFire();
    }

    // ------------------------------------------------------------------

    private void HandleStateChanged(Skill_State state, Skill_Data skill)
    {
        Skill_State previous = lastState;
        lastState = state;

        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (state == Skill_State.Idle)
        {
            SetBool(channelingHash, false);
            return;
        }

        Skill_Animation_Type type = caster.ResolveAnimation(skill);
        if (type == Skill_Animation_Type.None) return;

        // Đầu một phiên cast mới (Windup, hoặc Casting không đi qua Windup): xoá trigger còn treo của phiên trước.
        bool sessionStart = state == Skill_State.Windup || (state == Skill_State.Casting && previous != Skill_State.Windup);
        if (sessionStart)
        {
            ResetTriggers();
            UpdateVariant(skill, type);
            UpdateChainHold(skill, type);
            SessionStartTime = Time.time;
        }

        switch (state)
        {
            case Skill_State.Windup:
                Prepare(skill, type);
                SetTrigger(startHash);
                SetTrigger(windupHash);
                break;

            case Skill_State.Casting:
                Prepare(skill, type);
                if (sessionStart) SetTrigger(startHash);
                SetTrigger(castHash);
                break;

            case Skill_State.Channeling:
                SetBool(channelingHash, true);
                break;

            case Skill_State.Recovery:
                SetBool(channelingHash, false);
                SetTrigger(recoveryHash);
                break;
        }
    }

    private void HandleInterrupted(Skill_Data skill)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (caster.ResolveAnimation(skill) == Skill_Animation_Type.None) return;

        ResetTriggers();
        ReleaseChain();
        SetBool(channelingHash, false);
        SetTrigger(interruptHash);
    }

    // Đặt loại + tốc độ cho skill sắp chạy.
    // Trigger còn treo (unit không có transition cho loại đó) được xoá ở đầu phiên mới, KHÔNG xoá khi về Idle:
    // skill tức thời về Idle ngay trong cùng frame, xoá lúc đó sẽ mất trigger trước khi Animator kịp dùng.
    private void Prepare(Skill_Data skill, Skill_Animation_Type type)
    {
        SetInt(typeHash, (int)type);
        SetFloat(speedHash, skill.animationConfig.scaleSpeedWithActionSpeed ? caster.ActionSpeedMultiplier : 1f);
    }

    // Alternate: cùng skill, đánh lại kịp -> đổi A/B; khác skill hoặc nghỉ quá lâu -> về A.
    // "Kịp" = trước khi hết hồi chiêu (nhịp đánh theo Action Speed) + Reset Time, nên vũ khí chậm / bị giảm tốc vẫn xen kẽ được.
    private void UpdateVariant(Skill_Data skill, Skill_Animation_Type type)
    {
        Unit_Animation_Set set = AnimationSet;
        Unit_Action_Clip action = set != null ? set.FindAction(type) : null;

        if (action == null || !action.alternate)
        {
            CurrentVariant = 0;
            variantChainUntil = -999f;
        }
        else
        {
            bool chain = skill == lastVariantSkill && Time.time <= variantChainUntil;
            CurrentVariant = chain ? 1 - CurrentVariant : 0;
            // Chuỗi bắt đầu lại từ đòn A (tay phải): sát thương luân phiên cũng bắt đầu lại từ vũ khí tay phải.
            if (!chain && caster != null && caster.WeaponSource != null) caster.WeaponSource.ResetAlternateWeaponAttack();
            float interval = caster != null ? caster.GetCooldownDuration(skill) : 0f;
            variantChainUntil = Time.time + Mathf.Max(0f, interval) + action.alternateResetTime;
        }

        lastVariantSkill = skill;
        SetInt(variantHash, CurrentVariant);
    }

    // Chain Hold: giữ khung cuối tới khi hết hồi chiêu + Alternate Reset Time (cùng mốc với lúc biến thể quay về A).
    private void UpdateChainHold(Skill_Data skill, Skill_Animation_Type type)
    {
        Unit_Animation_Set set = AnimationSet;
        Unit_Action_Clip action = set != null ? set.FindAction(type) : null;
        if (action == null || !action.chainHold)
        {
            ReleaseChain();
            return;
        }

        AnimationClip clip = CurrentVariant == 1 && action.alternateClip != null ? action.alternateClip : action.clip;
        float speed = action.baseSpeed * (skill.animationConfig.scaleSpeedWithActionSpeed ? caster.ActionSpeedMultiplier : 1f);
        float length = clip != null ? clip.length / Mathf.Max(0.05f, speed) : 0f;
        float interval = caster.GetCooldownDuration(skill);
        if (float.IsInfinity(interval)) interval = 0f;

        chainClipEnd = Time.time + length;
        chainHoldUntil = Mathf.Max(chainClipEnd, Time.time + interval + action.alternateResetTime);

        // Kéo phần thu đòn: từ lúc quét xong (Sweep Delay + Duration) tới hết clip phải lấp vừa thời gian còn lại của hồi chiêu.
        chainTailSpeed = 0f;
        float sweepDuration = action.GetSweepDuration(CurrentVariant);
        float swingEnd = (action.GetSweepDelay(CurrentVariant) + sweepDuration) / Mathf.Max(0.05f, speed);
        if (sweepDuration > 0f && swingEnd < length && interval > length)
        {
            float rate = Mathf.Max(ChainMinTailRate, (length - swingEnd) / (interval - swingEnd));
            chainTailStart = Time.time + swingEnd;
            chainTailSpeed = speed / action.baseSpeed * rate;
        }

        chainHolding = true;
        SetBool(chainHoldHash, true);
    }

    private void ReleaseChain()
    {
        chainHolding = false;
        chainTailSpeed = 0f;
        if (animator != null && animator.runtimeAnimatorController != null) SetBool(chainHoldHash, false);
    }

    private void ResetTriggers()
    {
        ResetTrigger(startHash);
        ResetTrigger(windupHash);
        ResetTrigger(castHash);
        ResetTrigger(recoveryHash);
        ResetTrigger(interruptHash);
    }

    // ------------------------------------------------------------------
    // Chỉ chạm tham số có thật trong Animator Controller.
    // ------------------------------------------------------------------

    private bool Has(int hash)
    {
        if (available == null)
        {
            available = new HashSet<int>();
            foreach (AnimatorControllerParameter p in animator.parameters) available.Add(p.nameHash);
        }
        return available.Contains(hash);
    }

    private void SetTrigger(int hash) { if (Has(hash)) animator.SetTrigger(hash); }
    private void ResetTrigger(int hash) { if (Has(hash)) animator.ResetTrigger(hash); }
    private void SetBool(int hash, bool value) { if (Has(hash)) animator.SetBool(hash, value); }
    private void SetInt(int hash, int value) { if (Has(hash)) animator.SetInteger(hash, value); }
    private void SetFloat(int hash, float value) { if (Has(hash)) animator.SetFloat(hash, value); }
}
