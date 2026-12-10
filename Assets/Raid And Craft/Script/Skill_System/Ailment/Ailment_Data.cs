using UnityEngine;

/// <summary>
/// Cấu hình MỘT Ailment (Create -> Raid And Craft -> Ailment). Không tạo asset nào thì dùng giá trị mặc định trong code (CreateDefault).
/// Độ mạnh luôn tính theo sát thương ĐÃ TRỪ kháng/Armor của loại tương ứng trong đòn gây ra nó.
/// - DamageOverTime (Bleed, Burn): Power = % sát thương của đòn gây ra mỗi giây.
/// - DelayedBurst (Poison): Power = % sát thương Chaos của đòn, nổ một lần khi hết Duration.
/// - StatDebuff (Chill, Shock, Arcane): hiệu lực % = (sát thương 1 hit / MaxHealth mục tiêu, tính %) x Power, kẹp [Min Effect, Max Effect].
///   Mặc định Power = 1: 50 sát thương / 1000 máu = 5%; 50 / 100 = 50% (rồi kẹp trần).
/// - Control (Freeze): đòn phải gây ít nhất Min Hit Percent % MaxHealth mục tiêu; sau khi hết có Immunity Time giây miễn nhiễm.
/// Cơ hội gây = Base Chance + stat <Loại>Chance của bên đánh. Thời gian x (1 + <Loại>Duration%). Hiệu lực x (1 + <Loại>Effect%).
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Ailment", fileName = "Ailment_")]
public class Ailment_Data : ScriptableObject
{
    public Ailment_Type type;
    public Ailment_Kind kind;
    public string displayName = "Ailment";
    public Sprite icon;
    [Tooltip("Màu chữ nổi khi gây Ailment / số DoT.")]
    public Color color = Color.white;

    [Header("Kích hoạt")]
    [Tooltip("Loại sát thương trong đòn đánh có thể gây Ailment này.")]
    public Damage_Type triggerDamage;
    [Tooltip("Cơ hội gốc (%), cộng với stat <Loại>Chance của bên đánh.")]
    [Min(0f)] public float baseChance;

    [Header("Thời gian & cộng dồn")]
    [Min(0.1f)] public float baseDuration = 4f;
    public Ailment_Stack_Mode stackMode = Ailment_Stack_Mode.Strongest;
    [Min(1)] public int maxStacks = 1;
    [Tooltip("Boss (có Boss_Signature) nhân thời gian với hệ số này.")]
    [Range(0f, 1f)] public float bossDurationMultiplier = 1f;

    [Header("Độ mạnh")]
    [Tooltip("Xem mô tả lớp: ý nghĩa tuỳ Kind.")]
    [Min(0f)] public float power = 20f;
    [Tooltip("StatDebuff: hiệu lực tối thiểu (%).")]
    [Min(0f)] public float minEffect;
    [Tooltip("StatDebuff: trần hiệu lực (%).")]
    [Min(0f)] public float maxEffect = 30f;
    [Tooltip("DamageOverTime: giây giữa hai lần trừ máu.")]
    [Min(0.1f)] public float tickInterval = 0.5f;

    [Header("Control (Freeze)")]
    [Tooltip("Đòn phải gây ít nhất bấy nhiêu % MaxHealth mục tiêu mới đóng băng được.")]
    [Min(0f)] public float minHitPercent = 5f;
    [Tooltip("Giây miễn nhiễm sau khi hết Freeze.")]
    [Min(0f)] public float immunityTime = 2f;

    public static Ailment_Data CreateDefault(Ailment_Type type)
    {
        var d = CreateInstance<Ailment_Data>();
        d.name = "Ailment_" + type + "_Default";
        d.hideFlags = HideFlags.DontSave;
        d.type = type;
        d.displayName = type.ToString();

        switch (type)
        {
            case Ailment_Type.Bleed:
                d.kind = Ailment_Kind.DamageOverTime; d.triggerDamage = Damage_Type.Physic;
                d.baseDuration = 4f; d.stackMode = Ailment_Stack_Mode.Stack; d.maxStacks = 8; d.power = 15f;
                d.color = new Color(0.75f, 0.1f, 0.1f);
                break;
            case Ailment_Type.Burn:
                d.kind = Ailment_Kind.DamageOverTime; d.triggerDamage = Damage_Type.Fire;
                d.baseDuration = 4f; d.stackMode = Ailment_Stack_Mode.Strongest; d.power = 40f;
                d.color = new Color(1f, 0.5f, 0.1f);
                break;
            case Ailment_Type.Poison:
                d.kind = Ailment_Kind.DelayedBurst; d.triggerDamage = Damage_Type.Chaos;
                d.baseDuration = 3f; d.stackMode = Ailment_Stack_Mode.Stack; d.maxStacks = 10; d.power = 60f;
                d.color = new Color(0.4f, 0.85f, 0.2f);
                break;
            case Ailment_Type.Chill:
                d.kind = Ailment_Kind.StatDebuff; d.triggerDamage = Damage_Type.Cold;
                d.baseDuration = 2f; d.power = 1f; d.minEffect = 0f; d.maxEffect = 30f;
                d.color = new Color(0.55f, 0.85f, 1f);
                break;
            case Ailment_Type.Freeze:
                d.kind = Ailment_Kind.Control; d.triggerDamage = Damage_Type.Cold;
                d.baseDuration = 1f; d.bossDurationMultiplier = 0.5f; d.minHitPercent = 5f; d.immunityTime = 2f;
                d.color = new Color(0.3f, 0.6f, 1f);
                break;
            case Ailment_Type.Shock:
                d.kind = Ailment_Kind.StatDebuff; d.triggerDamage = Damage_Type.Lightning;
                d.baseDuration = 2f; d.power = 1f; d.minEffect = 0f; d.maxEffect = 50f;
                d.color = new Color(1f, 0.95f, 0.3f);
                break;
            case Ailment_Type.Arcane:
                d.kind = Ailment_Kind.StatDebuff; d.triggerDamage = Damage_Type.Magic;
                d.baseDuration = 3f; d.power = 1f; d.minEffect = 0f; d.maxEffect = 30f;
                d.color = new Color(0.75f, 0.45f, 1f);
                break;
        }
        return d;
    }
}
