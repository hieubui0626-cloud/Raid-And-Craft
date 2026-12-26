using UnityEngine;

/// <summary>
/// Vật cầm trong tay rồi ném đi (đá của Lâm Hầu): hiện trong tay từ lúc bốc lên, tới khung buông tay thì ẩn và
/// viên đạn thật bay ra đúng chỗ đó. Đặt CÙNG GameObject với Animator; prop là con của xương bàn tay.
/// Viên đạn là Projectile Prefab trong Delivery của skill. Khung buông tay = Sweep Delay của dòng Action.
/// </summary>
[DisallowMultipleComponent]
public class Thrown_Prop : MonoBehaviour, IProjectile_Origin
{
    [Tooltip("Vật trong tay (tắt sẵn).")]
    [SerializeField] private GameObject prop;
    [Tooltip("Chỉ hiện khi unit dùng loại animation này.")]
    [SerializeField] private Skill_Animation_Type type = Skill_Animation_Type.Cast_Spell;
    [Tooltip("Hiện từ giây này của clip (lúc tay chạm đất).")]
    [Min(0f)] [SerializeField] private float showAt = 0.4f;

    private Skill_Caster caster;
    private bool holding;
    private float startTime, speed = 1f;

    private void Awake()
    {
        caster = GetComponentInParent<Skill_Caster>();
        Show(false);
    }

    private void OnEnable()
    {
        if (caster == null) return;
        caster.OnStateChanged += HandleState;
        caster.OnSkillInterrupted += HandleInterrupted;
    }

    private void OnDisable()
    {
        if (caster != null)
        {
            caster.OnStateChanged -= HandleState;
            caster.OnSkillInterrupted -= HandleInterrupted;
        }
        Drop();
    }

    private void HandleState(Skill_State state, Skill_Data skill)
    {
        if (state == Skill_State.Windup && skill != null && caster.ResolveAnimation(skill) == type)
        {
            holding = true;
            startTime = Time.time;
            speed = Skill_Plan.ClipSpeed(caster, skill);
        }
        else if (state == Skill_State.Windup || state == Skill_State.Idle)
        {
            Drop();
        }
    }

    private void HandleInterrupted(Skill_Data skill) => Drop();

    private void Update()
    {
        if (holding && prop != null && !prop.activeSelf && (Time.time - startTime) * speed >= showAt) Show(true);
    }

    /// <summary>Damage_Effect hỏi đúng lúc buông tay: trả chỗ viên đá rồi ẩn nó, đạn thay vào.</summary>
    public bool TryGetProjectileOrigin(Skill_Delivery delivery, out Vector3 position)
    {
        if (!holding || prop == null)
        {
            position = default;
            return false;
        }
        position = prop.transform.position;
        Drop();
        return true;
    }

    private void Drop()
    {
        holding = false;
        Show(false);
    }

    private void Show(bool on)
    {
        if (prop != null && prop.activeSelf != on) prop.SetActive(on);
    }
}
