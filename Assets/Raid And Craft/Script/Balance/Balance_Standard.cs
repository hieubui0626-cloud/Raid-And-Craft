using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TIÊU CHUẨN CÂN BẰNG toàn game (doc "Tiêu chuẩn cân bằng toàn game – Raid And Craft").
/// Mọi con số cân bằng (affix, base đồ, vũ khí theo Weight Map, Rune, đường cong quái) được SINH từ asset này,
/// không chỉnh tay. Đổi số ở đây -> mở RAC/Balance/Balance Standard Preview để xem bảng cũ -> mới.
/// Bước 1: chỉ xem trước, CHƯA ghi vào asset khác.
///
/// Quy tắc gốc:
/// - S(t) nhân mọi chỉ số PHẲNG (máu, sát thương, Armor, Evade, Accuracy...). Chỉ số % KHÔNG nhân S.
/// - Q(t) = chất lượng: nhân affix và chỉ số %.
/// - Power Point (PP): mọi chỉ số quy về một đơn vị (bảng Stat Units).
/// Tạo asset: Create -> RAC -> Config -> Balance Standard.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Config/Balance Standard", fileName = "Balance_Standard")]
public class Balance_Standard : ScriptableObject
{
    public const int TierCount = 5;

    // ------------------------------------------------------------------
    // KIỂU DỮ LIỆU
    // ------------------------------------------------------------------

    /// <summary>1 PP bằng bao nhiêu đơn vị của chỉ số này (theo đúng kiểu modifier).</summary>
    [Serializable]
    public struct Stat_Unit
    {
        public Player_Stat_Type stat;
        public Player_Stat_Modifier_Type modifierType;
        [Tooltip("1 PP = bấy nhiêu đơn vị. PercentAdd dùng số thập phân (0.04 = 4%). Flat % (Crit, Block, kháng) ghi theo % (3 = 3%).")]
        public float perPP;
        [Tooltip("Bật: chỉ số phẳng, nhân S(t) theo Tier. Tắt: chỉ số %, không nhân S.")]
        public bool scalesWithTier;

        public Stat_Unit(Player_Stat_Type stat, Player_Stat_Modifier_Type type, float perPP, bool scales)
        {
            this.stat = stat;
            modifierType = type;
            this.perPP = perPP;
            scalesWithTier = scales;
        }
    }

    public enum Hand_Options { OneHand = 1, TwoHand = 2, Both = 3 }

    public enum Attack_Mode { Auto = 0, Melee = 1, Hybrid = 2, Ranged = 3 }

    [Serializable]
    public struct Signature_Stat
    {
        public Player_Stat_Type stat;
        public Player_Stat_Modifier_Type modifierType;
        [Tooltip("Phần ngân sách đặc trưng dành cho chỉ số này (các dòng của một vũ khí nên cộng = 1).")]
        [Range(0f, 1f)] public float share;

        public Signature_Stat(Player_Stat_Type stat, Player_Stat_Modifier_Type type, float share)
        {
            this.stat = stat;
            modifierType = type;
            this.share = share;
        }
    }

    /// <summary>Một vũ khí trên Weight Map. x: -1 Physical .. +1 Magic. y: -1 Melee/Attack .. +1 Range/Casting.</summary>
    [Serializable]
    public class Weapon_Map_Entry
    {
        [Tooltip("Trùng key của Craft_Catalog.weapons (dagger, sword...) để so sánh với số hiện tại.")]
        public string key;
        public string displayName;
        [Range(-1f, 1f)] public float x;
        [Range(-1f, 1f)] public float y;
        public Hand_Options hands = Hand_Options.OneHand;
        [Tooltip("Auto = theo y. Ghi đè khi muốn cố định (ví dụ Dagger = Melee).")]
        public Attack_Mode modeOverride = Attack_Mode.Auto;
        [Tooltip("Tầm đánh cố định (m). 0 = tự tính theo y.")]
        [Min(0f)] public float rangeOverride;
        [Tooltip("Loại vũ khí ghi vào Craft_Catalog. Unclassified = tự đoán theo key.")]
        public Weapon_Kind kind = Weapon_Kind.Unclassified;
        [Tooltip("Vũ khí MỚI (chưa có dòng trong Craft_Catalog) mượn nguyên liệu, Coin, kích thước, mẫu từ dòng có key này. Trống = tự đoán.")]
        public string templateKey;
        [Tooltip("Trống = chỉ số đặc trưng theo trọng số 4 góc (Corner Signatures).")]
        public List<Signature_Stat> signature = new List<Signature_Stat>();
        [TextArea] public string note;

        public Weapon_Map_Entry() { }

        public Weapon_Map_Entry(string key, string displayName, float x, float y, Hand_Options hands,
            Attack_Mode mode = Attack_Mode.Auto, float rangeOverride = 0f, string note = null, params Signature_Stat[] signature)
        {
            this.rangeOverride = rangeOverride;
            this.key = key;
            this.displayName = displayName;
            this.x = x;
            this.y = y;
            this.hands = hands;
            modeOverride = mode;
            this.note = note;
            this.signature = new List<Signature_Stat>(signature);
        }
    }

    // ------------------------------------------------------------------
    // ĐƯỜNG CONG
    // ------------------------------------------------------------------

    [Header("Đường cong theo Tier")]
    [Tooltip("S(t): hệ số chỉ số PHẲNG theo Tier T1..T5 (nên trùng Craft_Catalog.tierMultipliers).")]
    public float[] sTier = { 1f, 1.6f, 2.4f, 3.4f, 4.6f };
    [Tooltip("Q(t): hệ số chất lượng affix / chỉ số % theo Tier (nên trùng Craft_Catalog.signatureMultipliers).")]
    public float[] qTier = { 1f, 1.25f, 1.5f, 1.75f, 2f };
    [Tooltip("Bao nhiêu level Scene thì lên 1 Tier.")]
    [Min(1)] public int levelsPerTier = 10;
    [Tooltip("Quái ở lv1 = S(T1) x hệ số này.")]
    public float enemyLevel1Factor = 0.85f;
    [Tooltip("Sau trung điểm T5, quái tăng thêm bấy nhiêu mỗi level (0.006 = 0.6%).")]
    public float postCapGrowthPerLevel = 0.006f;

    // ------------------------------------------------------------------
    // QUY ĐỔI PP
    // ------------------------------------------------------------------

    [Header("Quy đổi: 1 PP = ?")]
    public List<Stat_Unit> statUnits = DefaultStatUnits();

    // ------------------------------------------------------------------
    // NGÂN SÁCH
    // ------------------------------------------------------------------

    [Header("Affix")]
    [Tooltip("PP của 1 dòng affix ở T1 (trước Q, S).")]
    public float affixLinePP = 1.5f;
    [Tooltip("Affix có chỉ số trong danh sách này nhân hệ số dưới (affix sát thương cộng thêm, chủ yếu ra ở vũ khí).")]
    public List<Player_Stat_Type> weaponAffixStats = new List<Player_Stat_Type>
    {
        Player_Stat_Type.PhysicDamageMin, Player_Stat_Type.PhysicDamageMax,
        Player_Stat_Type.MagicDamageMin, Player_Stat_Type.MagicDamageMax,
        Player_Stat_Type.FireDamage, Player_Stat_Type.ColdDamage,
        Player_Stat_Type.LightningDamage, Player_Stat_Type.ChaosDamage,
    };
    public float weaponAffixMultiplier = 2f;
    [Tooltip("Độ rộng khoảng roll quanh giá trị giữa (0.2 = ±20%).")]
    [Range(0f, 0.9f)] public float affixRollSpread = 0.2f;
    [Tooltip("Adds X-Y: thành phần Min = giữa x hệ số này, Max = giữa x (2 - hệ số).")]
    [Range(0.1f, 1f)] public float minMaxPairLowFactor = 0.6f;

    [Header("Base đồ (PP ở T1)")]
    public float bodyPP = 4f;
    public float helmPP = 2f;
    public float glovesPP = 1.6f;
    public float bootsPP = 1.6f;
    public float shieldPP = 3f;
    public float ringPP = 2f;
    public float beltPP = 2f;
    public float amuletPP = 3f;

    [Header("Rune")]
    [Tooltip("PP của 1 Rune (không nhân S: Rune nên là chỉ số %).")]
    public float runePP = 2f;

    // ------------------------------------------------------------------
    // WEIGHT MAP VŨ KHÍ
    // ------------------------------------------------------------------

    [Header("Weight Map vũ khí: ngân sách")]
    [Tooltip("DPS (đòn TB x đòn/giây) của vũ khí 1 tay ở T1, trước khi chia.")]
    public float weaponDpsOneHand = 7.5f;
    [Tooltip("Vũ khí 2 tay: nhân toàn bộ ngân sách (1.7 = +70% PP).")]
    public float twoHandMultiplier = 1.7f;
    [Tooltip("Phần ngân sách dành cho chỉ số đặc trưng (0.2 = 20%; 80% còn lại là sát thương).")]
    [Range(0f, 0.9f)] public float signatureShare = 0.2f;
    [Tooltip("PP của phần đặc trưng ở T1 cho vũ khí 1 tay (20% ngân sách ≈ 8 PP).")]
    public float signaturePP = 8f;

    [Header("Weight Map vũ khí: tốc độ, kiểu đánh, tầm")]
    [Tooltip("Số đòn/giây gốc ở góc / ở tâm. Tốc độ = tâm - (tâm - góc) x max(|x|,|y|).")]
    public float speedAtCorner = 1.2f;
    public float speedAtCenter = 1.8f;
    [Tooltip("y >= ngưỡng này: đánh xa. y <= ngưỡng cận: cận chiến. Ở giữa: lai.")]
    public float rangedFromY = 0.3f;
    public float meleeBelowY = -0.3f;
    [Tooltip("Cận chiến: tầm với từ y=-1 đến ngưỡng cận (m).")]
    public Vector2 meleeReach = new Vector2(1.5f, 2.5f);
    [Tooltip("Đánh xa: tầm từ ngưỡng xa đến y=+1 (m).")]
    public Vector2 rangedRange = new Vector2(8f, 15f);
    [Tooltip("Lai: tầm của đòn xa (m) và % DPS bị giảm.")]
    public float hybridRange = 6f;
    [Range(0f, 0.5f)] public float hybridTax = 0.05f;
    [Tooltip("Thuế tầm xa tối đa (ở y = +1).")]
    [Range(0f, 0.5f)] public float rangedTax = 0.1f;
    [Tooltip("Bản 2 tay: + tầm với cận chiến (m), không tốn ngân sách.")]
    public float twoHandReachBonus = 0.5f;

    [Tooltip("Chỉ số đặc trưng mặc định của 4 góc: Phys Range, Magic Cast, Phys Melee, Magic Melee.")]
    public Signature_Stat[] cornerSignatures =
    {
        new Signature_Stat(Player_Stat_Type.Accuracy, Player_Stat_Modifier_Type.Flat, 1f),
        new Signature_Stat(Player_Stat_Type.MaxMana, Player_Stat_Modifier_Type.Flat, 1f),
        new Signature_Stat(Player_Stat_Type.CriticalDamage, Player_Stat_Modifier_Type.Flat, 1f),
        new Signature_Stat(Player_Stat_Type.CriticalChance, Player_Stat_Modifier_Type.Flat, 1f),
    };

    [Header("Weight Map vũ khí: toạ độ (bản 4 của người dùng, 13/12)")]
    public List<Weapon_Map_Entry> weapons = DefaultWeapons();

    // ------------------------------------------------------------------
    // MỤC TIÊU & CAP (dữ liệu, bước 2 mới dùng)
    // ------------------------------------------------------------------

    [Header("Mục tiêu (giây)")]
    public float ttkCreep = 2f;
    public float ttdPack = 20f;
    [Min(1)] public int packSize = 3;
    public float ttkBoss = 40f;
    public float ttdBoss = 15f;

    [Header("Rank (mỗi Rank)")]
    public float rankHealthPercent = 10f;
    public float rankDamagePercent = 6f;
    public float rankBlockPenetrationPercent = 5f;

    [Header("Cap đề xuất")]
    public float capResistance = 75f;
    public float capBlockChance = 75f;
    public float capCritChance = 75f;
    public float capActionSpeedMultiplier = 2.5f;
    public float capMovementSpeedPercent = 60f;

    // ------------------------------------------------------------------
    // MẶC ĐỊNH
    // ------------------------------------------------------------------

    public static List<Stat_Unit> DefaultStatUnits()
    {
        const Player_Stat_Modifier_Type F = Player_Stat_Modifier_Type.Flat;
        const Player_Stat_Modifier_Type P = Player_Stat_Modifier_Type.PercentAdd;
        return new List<Stat_Unit>
        {
            // Phẳng, nhân S
            new Stat_Unit(Player_Stat_Type.MaxHealth, F, 10f, true),
            new Stat_Unit(Player_Stat_Type.MaxMana, F, 10f, true),
            new Stat_Unit(Player_Stat_Type.Armor, F, 10f, true),
            new Stat_Unit(Player_Stat_Type.Evade, F, 10f, true),
            new Stat_Unit(Player_Stat_Type.Accuracy, F, 10f, true),
            new Stat_Unit(Player_Stat_Type.LifeRegen, F, 0.25f, true),
            new Stat_Unit(Player_Stat_Type.ManaRegen, F, 0.25f, true),
            new Stat_Unit(Player_Stat_Type.Strength, F, 2f, true),
            new Stat_Unit(Player_Stat_Type.Agility, F, 2f, true),
            new Stat_Unit(Player_Stat_Type.Intelligence, F, 2f, true),
            new Stat_Unit(Player_Stat_Type.PhysicDamageMin, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.PhysicDamageMax, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.MagicDamageMin, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.MagicDamageMax, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.FireDamage, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.ColdDamage, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.LightningDamage, F, 0.5f, true),
            new Stat_Unit(Player_Stat_Type.ChaosDamage, F, 0.5f, true),

            // Phẳng nhưng là % (đơn vị %), không nhân S
            new Stat_Unit(Player_Stat_Type.CriticalChance, F, 3f, false),
            new Stat_Unit(Player_Stat_Type.CriticalDamage, F, 12f, false),
            new Stat_Unit(Player_Stat_Type.BlockChance, F, 3f, false),
            new Stat_Unit(Player_Stat_Type.BlockDamageReduction, F, 4f, false),
            new Stat_Unit(Player_Stat_Type.FireResistance, F, 4f, false),
            new Stat_Unit(Player_Stat_Type.ColdResistance, F, 4f, false),
            new Stat_Unit(Player_Stat_Type.LightningResistance, F, 4f, false),
            new Stat_Unit(Player_Stat_Type.ChaosResistance, F, 3f, false),
            new Stat_Unit(Player_Stat_Type.MagicResistance, F, 3f, false),
            new Stat_Unit(Player_Stat_Type.AreaModifier, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.ChainProjectile, F, 0.25f, false),
            new Stat_Unit(Player_Stat_Type.BleedChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.BurnChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.PoisonChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.ChillChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.FreezeChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.ShockChance, F, 5f, false),
            new Stat_Unit(Player_Stat_Type.ArcaneChance, F, 5f, false),

            // PercentAdd (0.04 = 4%), không nhân S
            new Stat_Unit(Player_Stat_Type.PhysicDamageMin, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.PhysicDamageMax, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.MagicDamageMin, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.MagicDamageMax, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.FireDamage, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.ColdDamage, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.LightningDamage, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.ChaosDamage, P, 0.04f, false),
            new Stat_Unit(Player_Stat_Type.ActionSpeed, P, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.MovementSpeed, P, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.MaxHealth, P, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.MaxMana, P, 0.03f, false),

            // PercentMult (more, nhân riêng): đắt hơn PercentAdd vì không bị loãng. Chỉ dùng cho đặc trưng vũ khí / nguồn hiếm.
            new Stat_Unit(Player_Stat_Type.PhysicDamageMin, Player_Stat_Modifier_Type.PercentMult, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.PhysicDamageMax, Player_Stat_Modifier_Type.PercentMult, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.MagicDamageMin, Player_Stat_Modifier_Type.PercentMult, 0.03f, false),
            new Stat_Unit(Player_Stat_Type.MagicDamageMax, Player_Stat_Modifier_Type.PercentMult, 0.03f, false),
        };
    }

    public static List<Weapon_Map_Entry> DefaultWeapons()
    {
        const Player_Stat_Modifier_Type F = Player_Stat_Modifier_Type.Flat;
        const Player_Stat_Modifier_Type P = Player_Stat_Modifier_Type.PercentAdd;
        const Player_Stat_Modifier_Type M = Player_Stat_Modifier_Type.PercentMult;
        const Attack_Mode Auto = Attack_Mode.Auto;
        // Bản 4 của người dùng (13/12). % sát thương chỉ cần khai báo dòng Min: dòng Max tự đi kèm.
        return new List<Weapon_Map_Entry>
        {
            new Weapon_Map_Entry("crossbow", "Crossbow", -1f, 1f, Hand_Options.TwoHand, Auto, 0f,
                "Đòn đơn mạnh nhất nhánh Range Physical, hướng build 'shotgun'. Cân nhắc xuyên giáp.",
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, M, 0.5f)),
            new Weapon_Map_Entry("bow", "Bow", -0.7f, 0.7f, Hand_Options.TwoHand, Auto, 0f,
                "Sát thương trung bình nhánh Range Physical.",
                new Signature_Stat(Player_Stat_Type.ActionSpeed, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.CriticalDamage, F, 0.5f)),
            new Weapon_Map_Entry("wrist_bow", "Wrist Bow", -0.2f, 0.4f, Hand_Options.OneHand, Auto, 0f,
                "Sát thương thấp nhánh Range Physical, tốc độ cao, Accuracy cộng thẳng.",
                new Signature_Stat(Player_Stat_Type.ActionSpeed, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.Accuracy, F, 0.5f)),
            new Weapon_Map_Entry("wand", "Wand", 0.5f, 0.4f, Hand_Options.OneHand, Auto, 0f,
                "Cân bằng nhất nhánh Magic Cast, hợp build self cast.",
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.ManaRegen, F, 0.5f)),
            new Weapon_Map_Entry("staff", "Staff", 1f, 0.91f, Hand_Options.TwoHand, Auto, 0f,
                "Sát thương cao nhánh Magic Cast, chậm; build cast Ailment/Shock. Cân nhắc xuyên kháng phép.",
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, M, 0.5f)),
            new Weapon_Map_Entry("gauntlet", "Gauntlet", 0f, 0f, Hand_Options.OneHand, Auto, 0f,
                "Lai: đòn xa dạng chưởng (tạm giữ). Nhanh nhất, hướng build trigger.",
                new Signature_Stat(Player_Stat_Type.Accuracy, F, 0.5f),
                new Signature_Stat(Player_Stat_Type.ActionSpeed, P, 0.5f)),
            new Weapon_Map_Entry("darts", "Darts", 0f, 0f, Hand_Options.OneHand, Auto, 0f,
                "Lai: ném (kunai, chakram). Build stack Ailment.",
                new Signature_Stat(Player_Stat_Type.BleedChance, F, 1f)),
            new Weapon_Map_Entry("sword", "Sword", 0f, -0.4f, Hand_Options.Both, Attack_Mode.Hybrid, 0f,
                "Lai: kiếm khí (phần phép). Vũ khí cân bằng nhất.",
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, P, 0.4f),
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, P, 0.4f),
                new Signature_Stat(Player_Stat_Type.ActionSpeed, P, 0.2f)),
            new Weapon_Map_Entry("dagger", "Dagger", 0f, -0.2f, Hand_Options.OneHand, Attack_Mode.Melee, 1.6f,
                "Cố định Cận chiến, build Critical.",
                new Signature_Stat(Player_Stat_Type.CriticalChance, F, 1f)),
            new Weapon_Map_Entry("blade", "Blade", -0.5f, -0.38f, Hand_Options.OneHand, Auto, 0f,
                "Thay Saber. Cân bằng nhánh Physical melee.",
                new Signature_Stat(Player_Stat_Type.Accuracy, F, 0.5f),
                new Signature_Stat(Player_Stat_Type.CriticalDamage, F, 0.5f)),
            new Weapon_Map_Entry("mace", "Mace", 0f, -0.65f, Hand_Options.Both, Auto, 0f,
                "Cân bằng nhất Melee hybrid, chậm hơn Sword.",
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, P, 0.5f)),
            new Weapon_Map_Entry("axe", "Axe", -1f, -0.65f, Hand_Options.Both, Auto, 0f,
                "Physical cao nhất nhánh Melee Physical, chậm.",
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.PhysicDamageMin, M, 0.5f)),
            new Weapon_Map_Entry("scepter", "Scepter", 1f, -0.65f, Hand_Options.Both, Auto, 0f,
                "Magic cao nhất nhánh Attack Magic, chậm.",
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, P, 0.5f),
                new Signature_Stat(Player_Stat_Type.MagicDamageMin, M, 0.5f)),
        };
    }

    [ContextMenu("Điền lại mặc định (quy đổi PP + toạ độ vũ khí)")]
    private void ResetDefaults()
    {
        statUnits = DefaultStatUnits();
        weapons = DefaultWeapons();
    }
}
