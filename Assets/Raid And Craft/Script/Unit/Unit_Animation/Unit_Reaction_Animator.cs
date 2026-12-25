using UnityEngine;

/// <summary>
/// Gửi trạng thái Chết / Trúng đòn / Bị khống chế sang Animator. Đặt CÙNG GameObject với Animator
/// (tool "Setup Selected Unit" tự thêm).
///
/// Tham số Animator (thiếu cái nào bỏ qua cái đó):
///   Bool    Dead        Character_Stats.OnDeath / OnRevive
///   Trigger Hit_React   máu tụt ít nhất Hit Threshold % Max Health trong một lần (có Cooldown)
///   Bool    Stunned     Skill_Caster.IsControlled (Freeze, Stun...)
/// </summary>
[DisallowMultipleComponent]
public class Unit_Reaction_Animator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Tooltip("Trống = tự tìm ở cha.")]
    [SerializeField] private Character_Stats stats;
    [Tooltip("Trống = tự tìm ở cha.")]
    [SerializeField] private Skill_Caster caster;

    [Tooltip("Mất ít nhất % Max Health này trong một lần mới giật người (tránh giật vì DoT nhỏ).")]
    [Range(0f, 50f)] [SerializeField] private float hitThresholdPercent = 3f;
    [Tooltip("Khoảng nghỉ tối thiểu (giây) giữa hai lần giật.")]
    [Min(0f)] [SerializeField] private float hitCooldown = 0.35f;

    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int HitHash = Animator.StringToHash("Hit_React");
    private static readonly int StunnedHash = Animator.StringToHash("Stunned");

    private bool hasDead, hasHit, hasStunned;
    private float lastHealth;
    private float lastMaxHealth;
    private float nextHitTime;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (stats == null) stats = GetComponentInParent<Character_Stats>();
        if (caster == null) caster = GetComponentInParent<Skill_Caster>();
        Refresh();
    }

    private void OnEnable()
    {
        if (stats == null) return;
        lastHealth = stats.CurrentHealth;
        lastMaxHealth = stats.MaxHealth;
        stats.OnDeath += HandleDeath;
        stats.OnRevive += HandleRevive;
        stats.OnVitalsChanged += HandleVitals;
    }

    private void OnDisable()
    {
        if (stats == null) return;
        stats.OnDeath -= HandleDeath;
        stats.OnRevive -= HandleRevive;
        stats.OnVitalsChanged -= HandleVitals;
    }

    /// <summary>Gọi khi đổi Animator Controller lúc chạy.</summary>
    public void Refresh()
    {
        hasDead = hasHit = hasStunned = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.nameHash == DeadHash) hasDead = true;
            else if (p.nameHash == HitHash) hasHit = true;
            else if (p.nameHash == StunnedHash) hasStunned = true;
        }
        if (hasDead && stats != null && stats.IsDead) animator.SetBool(DeadHash, true);
    }

    private void HandleDeath()
    {
        if (hasHit) animator.ResetTrigger(HitHash);
        if (hasDead) animator.SetBool(DeadHash, true);
    }

    private void HandleRevive()
    {
        if (stats != null) lastHealth = stats.CurrentHealth;
        if (hasDead) animator.SetBool(DeadHash, false);
    }

    private void HandleVitals()
    {
        float health = stats.CurrentHealth;
        float lost = lastHealth - health;
        lastHealth = health;

        // Max Health vừa đổi (level Scene, modifier, trang bị): máu tụt theo tỉ lệ, không phải trúng đòn.
        float max = stats.MaxHealth;
        bool maxChanged = !Mathf.Approximately(max, lastMaxHealth);
        lastMaxHealth = max;

        if (!hasHit || stats.IsDead || lost <= 0f || maxChanged) return;
        if (Time.time < nextHitTime) return;
        if (max > 0f && lost < max * hitThresholdPercent * 0.01f) return;

        nextHitTime = Time.time + hitCooldown;
        animator.SetTrigger(HitHash);
    }

    private void Update()
    {
        if (hasStunned && caster != null) animator.SetBool(StunnedHash, caster.IsControlled && (stats == null || !stats.IsDead));
    }
}
