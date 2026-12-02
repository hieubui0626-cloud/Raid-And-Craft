using UnityEngine;

/// <summary>
/// Tác dụng CÓ THỜI HẠN (buff). Dùng lại cùng một buff khi đang chạy thì đếm lại từ đầu (không cộng dồn).
/// Buff tự mất khi hết giờ hoặc khi nhân vật chết, không lưu vào save.
/// Thêm loại mới: kế thừa lớp này, ghi đè OnStart / OnEnd (và OnTick nếu cần), DescribeEffect.
/// </summary>
public abstract class Buff_Effect : Consumable_Effect
{
    [Header("Buff")]
    [SerializeField] private string displayName = "Buff";
    [SerializeField] private Sprite icon;
    [Min(0.1f)] [SerializeField] private float duration = 30f;

    [TextArea(1, 3)]
    [SerializeField] private string description;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public Sprite Icon => icon;
    public float Duration => Mathf.Max(0.1f, duration);
    public string Description => description;

    public sealed override void Apply(Character_Stats user)
    {
        Buff_Tracker.GetOrAdd(user).Apply(this);
    }

    /// <summary>Buff bắt đầu (lần đầu, không gọi lại khi chỉ đếm lại giờ). source dùng làm nguồn modifier.</summary>
    public abstract void OnStart(Character_Stats user, object source);

    /// <summary>Buff kết thúc (hết giờ, chết, hoặc nhân vật bị huỷ).</summary>
    public abstract void OnEnd(Character_Stats user, object source);

    /// <summary>Gọi mỗi frame khi buff đang chạy. dt = giây.</summary>
    public virtual void OnTick(Character_Stats user, object source, float dt) { }

    protected abstract string DescribeEffect();

    public sealed override string Describe()
    {
        return DescribeEffect() + " <color=#B8B8B8>(" + Duration.ToString("0.#") + "s)</color>";
    }
}
