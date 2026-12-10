// Chi tiết từng chỉ số. Layer của mỗi chỉ số được khai báo trong Player_Stat_Layer_Map.
// QUY TẮC: không đổi số của mục đã có, chỉ thêm mục mới ở CUỐI enum.
public enum Player_Stat_Type
{

    // Layer: Complex
    Strength = 0,
    Agility = 1,
    Intelligence = 2,
    MaxHealth = 3,
    MaxMana = 4,
    LifeRegen = 14,
    ManaRegen = 15,
    MovementSpeed = 25,
    CharacterLevel = 26,
    MaxCharacterLevel = 27,

    // Layer: Offence
    PhysicDamageMin = 5,
    PhysicDamageMax = 28,
    MagicDamageMin = 6,
    MagicDamageMax = 29,
    FireDamage = 21,
    ColdDamage = 22,
    LightningDamage = 23,
    ChaosDamage = 24,
    ActionSpeed = 7,
    Accuracy = 11,
    CriticalChance = 12,
    CriticalDamage = 13,

    // Layer: Defence
    Armor = 8,
    Evade = 9,
    MagicResistance = 16,
    FireResistance = 17,
    ColdResistance = 18,
    LightningResistance = 19,
    ChaosResistance = 20,
    BlockChance = 10,
    BlockDamageReduction = 48, // % giảm sát thương CỘNG THÊM khi đỡ được đòn (gốc 30%, trần 75%: xem Combat_Formulas)

    // Layer: Misc (chỉ số gia tăng thêm, nguồn từ trang bị / Magic Circuit / modifier)
    ChainProjectile = 30, // Số lần đạn nảy sang mục tiêu khác
    AreaModifier = 31,    // % tăng vùng tác động (đơn vị %: 10 = +10%)

    // Damage Conversion / Extra Damage
    PhysicalConvertToFire = 32,
    PhysicalExtraAsFire = 33,
    PhysicalConvertToCold = 34,
    PhysicalExtraAsCold = 35,
    PhysicalConvertToLightning = 36,
    PhysicalExtraAsLightning = 37,
    PhysicalConvertToChaos = 38,
    PhysicalExtraAsChaos = 39,

    MagicConvertToFire = 40,
    MagicExtraAsFire = 41,
    MagicConvertToCold = 42,
    MagicExtraAsCold = 43,
    MagicConvertToLightning = 44,
    MagicExtraAsLightning = 45,
    MagicConvertToChaos = 46,
    MagicExtraAsChaos = 47,

    // Ailment (Q4): % cơ hội gây / % tăng thời gian / % tăng hiệu lực, mỗi loại một bộ. Xem Ailment_Stats.
    BleedChance = 49,
    BurnChance = 50,
    PoisonChance = 51,
    ChillChance = 52,
    FreezeChance = 53,
    ShockChance = 54,
    ArcaneChance = 55,
    BleedDuration = 56,
    BurnDuration = 57,
    PoisonDuration = 58,
    ChillDuration = 59,
    FreezeDuration = 60,
    ShockDuration = 61,
    ArcaneDuration = 62,
    BleedEffect = 63,
    BurnEffect = 64,
    PoisonEffect = 65,
    ChillEffect = 66,
    FreezeEffect = 67,
    ShockEffect = 68,
    ArcaneEffect = 69,
    DamageTakenIncrease = 70,   // % sát thương nhận thêm (Shock)
    DamageDealtReduction = 71,  // % sát thương gây ra bị giảm (Arcane)

}
