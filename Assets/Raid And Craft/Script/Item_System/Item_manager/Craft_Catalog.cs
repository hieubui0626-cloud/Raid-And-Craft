using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Bảng thiết kế Material_Family (6 họ Base + Elemental Dust + Saint Soul) và mọi món craft (đồ phòng thủ, Khiên, vũ khí, trang sức).
/// Chỉ là DỮ LIỆU THIẾT KẾ cho Editor: chọn asset -> nút "Sinh / cập nhật asset" (Craft_Catalog_Editor) tạo hoặc cập nhật
/// Material, Material_Family, Item, Blueprint, Recipe rồi thêm vào Item_Database / Recipe_Database. Game chạy không đọc asset này.
/// Sửa số liệu ở đây rồi bấm lại nút: asset cũ được cập nhật theo itemId (không tạo trùng), các chỉnh tay khác trên món
/// (icon, model, cấu hình đòn đánh của vũ khí...) được giữ.
/// Tạo asset: Create -> RAC -> Craft -> Craft Catalog, rồi chuột phải component -> "Điền mặc định theo thiết kế".
/// </summary>
[CreateAssetMenu(menuName = "RAC/Craft/Craft Catalog", fileName = "Craft_Catalog")]
public class Craft_Catalog : ScriptableObject
{
    public const int TierCount = 5;

    // ------------------------------------------------------------------
    // Kiểu dữ liệu
    // ------------------------------------------------------------------

    [Serializable]
    public class Family_Row
    {
        [Tooltip("Khoá dùng trong các dòng recipe: Metal, Wood, Crystal, Cloth, Leather, Gem.")]
        public string key;
        [Tooltip("Tên hiển thị trong game (tiếng Anh). Món theo Tier: '<Tên> T1'...")]
        public string displayName;
        [Tooltip("Họ đã có (ví dụ Iron_Material_Family cho Metal): giữ asset và itemId, chỉ đổi tên hiển thị và vai trò. " +
                 "Trống = tool tạo họ mới và tự gán vào đây.")]
        public Material_Family family;
        [Tooltip("Affix mà nguyên liệu họ này mở khi Forge Roll Affix (họ có Affix thì vai trò = Base + Affix). Trống = chỉ Base.")]
        public List<Affix_Data> affixPool = new List<Affix_Data>();
    }

    [Serializable]
    public struct Material_Count
    {
        public string familyKey;
        [Min(1)] public int count;

        public Material_Count(string familyKey, int count)
        {
            this.familyKey = familyKey;
            this.count = count;
        }
    }

    /// <summary>Một dòng chỉ số Base: giá trị ở T1; Tier sau nhân theo bảng hệ số (Base chính hoặc Base đặc trưng).</summary>
    [Serializable]
    public struct Stat_Row
    {
        public Player_Stat_Type stat;
        public Player_Stat_Modifier_Type modifierType;
        [Tooltip("Giá trị giữa khoảng roll ở T1.")]
        public float t1Value;
        [Tooltip("Bật: dùng hệ số Tier của Base đặc trưng (tăng chậm hơn).")]
        public bool signature;
        public bool wholeNumber;

        public Stat_Row(Player_Stat_Type stat, float t1Value, bool signature = false, bool wholeNumber = false,
            Player_Stat_Modifier_Type modifierType = Player_Stat_Modifier_Type.Flat)
        {
            this.stat = stat;
            this.modifierType = modifierType;
            this.t1Value = t1Value;
            this.signature = signature;
            this.wholeNumber = wholeNumber;
        }
    }

    [Serializable]
    public class Armor_Slot_Row
    {
        public Equipment_Slot slot = Equipment_Slot.Body;
        [Tooltip("Tên ô trong tên món: Helm, Armor, Gloves, Boots.")]
        public string nameSuffix;
        [Tooltip("Giá trị Base so với Áo (1 = 100%).")]
        [Min(0f)] public float valuePercent = 1f;
        [Min(1)] public int pureCount = 10;
        [Tooltip("Base lai: số lượng họ đứng đầu tên.")]
        [Min(1)] public int hybridMajor = 5;
        [Tooltip("Base lai: số lượng họ đứng sau.")]
        [Min(1)] public int hybridMinor = 5;
        [Min(0)] public int coin = 100;
        public Vector2Int gridSize = new Vector2Int(2, 2);
    }

    [Serializable]
    public class Weapon_Row
    {
        public string key;
        public string displayName;
        public Weapon_Kind kind;
        public Weapon_Hand_Type hand = Weapon_Hand_Type.OneHand;
        [FormerlySerializedAs("family")]
        public Weapon_Class weaponClass = Weapon_Class.Melee_One_Hand;
        [Tooltip("Bật: sát thương Base là Magic Damage (Wand, Staff), tắt: Physic Damage.")]
        public bool magic;
        [Tooltip("Sát thương nhỏ nhất / lớn nhất ở T1 (giữa khoảng roll).")]
        public float damageMinT1 = 5f;
        public float damageMaxT1 = 10f;
        [Tooltip("Vũ khí lai: sát thương loại CÒN LẠI (Physic nếu 'magic' bật, Magic nếu tắt) ở T1. 0 = không có.")]
        public float secondaryDamageMinT1;
        public float secondaryDamageMaxT1;
        [Tooltip("Hệ số tốc độ đánh cố định của loại (không roll). 1 = không đổi; 1.25 = nhanh hơn 25% (ActionSpeed Percent Mult).")]
        [Min(0.1f)] public float attackSpeed = 1f;
        [Tooltip("Kiểu đánh theo Weight Map. Unspecified = giữ Attack Delivery của mẫu.")]
        public Weapon_Attack_Mode attackMode = Weapon_Attack_Mode.Unspecified;
        [Tooltip("Tầm đòn chính (m): Melee/Hybrid = tầm với, Ranged = tầm bắn. 0 = giữ của mẫu.")]
        [Min(0f)] public float range;
        [Tooltip("Hybrid: tầm đòn xa ngắn (m). 0 = không có.")]
        [Min(0f)] public float rangedRange;
        public List<Stat_Row> signatureStats = new List<Stat_Row>();
        public List<Material_Count> materials = new List<Material_Count>();
        [Min(0)] public int coin = 80;
        [Tooltip("Vũ khí mẫu: món MỚI được sao chép từ đây (cấu hình đòn đánh, animation, model, icon...). Trống = tool tự tìm theo tên.")]
        public Weapon_Data template;
        public Vector2Int gridSize = new Vector2Int(1, 3);
    }

    [Serializable]
    public class Shield_Row
    {
        public string key;
        public string displayName;
        [Tooltip("Họ đi cùng Wood, quyết định Base chính: Metal = Armor, Leather = Evade, Cloth = Max Health.")]
        public string familyKey;
        public Player_Stat_Type mainStat = Player_Stat_Type.Armor;
        [Min(1)] public int woodCount = 6;
        [Min(1)] public int otherCount = 6;
        [Min(0)] public int coin = 90;
    }

    [Serializable]
    public class Jewelry_Row
    {
        public string key;
        public string displayName;
        public Jewelry_Kind kind;
        public Equipment_Slot slot = Equipment_Slot.Ring_R;
        public List<Stat_Row> stats = new List<Stat_Row>();
        public List<Material_Count> materials = new List<Material_Count>();
        [Min(0)] public int coin = 70;
        public Vector2Int gridSize = Vector2Int.one;
    }

    // ------------------------------------------------------------------
    // Dữ liệu
    // ------------------------------------------------------------------

    [Header("Thư mục sinh asset")]
    [Tooltip("Thư mục gốc Domain Item. Asset sinh vào Equipment/Weapon|Armor|Jewelry, Material/{Họ}, Blueprint, Recipe (quy chuẩn tên).")]
    public string outputFolder = "Assets/Raid And Craft/in-game Activities/Item";

    [Header("Tier")]
    [Tooltip("Hệ số Base chính theo Tier (T1..T5) so với giá trị T1.")]
    public float[] tierMultipliers = { 1f, 1.6f, 2.4f, 3.4f, 4.6f };
    [Tooltip("Hệ số Base đặc trưng theo Tier (khoảng nhỏ hơn).")]
    public float[] signatureMultipliers = { 1f, 1.25f, 1.5f, 1.75f, 2f };
    [Tooltip("Độ rộng khoảng roll quanh giá trị giữa (0.15 = ±15%).")]
    [Range(0f, 0.9f)] public float rollSpread = 0.15f;
    [Tooltip("Max Tier của mọi Recipe sinh ra.")]
    [Min(1)] public int recipeMaxTier = 5;

    [Header("Họ Material Base")]
    public List<Family_Row> families = new List<Family_Row>();

    [Header("Họ Affix / Influ (đã có sẵn)")]
    public Material_Family elementalDust;
    [Tooltip("Affix của Elemental Dust (sát thương nguyên tố). Nút 'Sinh / cập nhật asset' ghi pool này vào Dust T1-T5.")]
    public List<Affix_Data> dustAffixPool = new List<Affix_Data>();

    [Header("Đồ phòng thủ: giá trị T1 của Áo thuần (100%)")]
    public float armorT1 = 20f;
    public float evadeT1 = 15f;
    public float healthT1 = 25f;
    public float magicResistT1 = 6f;
    [Tooltip("Base lai: mỗi chỉ số bằng tỉ lệ này của Base thuần (0.5 = tổng 100%).")]
    [Range(0f, 1f)] public float hybridShare = 0.5f;
    public List<Armor_Slot_Row> armorSlots = new List<Armor_Slot_Row>();

    [Header("Khiên")]
    [Tooltip("Base chính của Khiên so với Áo thuần.")]
    [Min(0f)] public float shieldValuePercent = 0.6f;
    [Tooltip("Block Chance (%) ở T1 (Base đặc trưng).")]
    public float shieldBlockT1 = 8f;
    public Vector2Int shieldGridSize = new Vector2Int(2, 2);
    public List<Shield_Row> shields = new List<Shield_Row>();

    [Header("Vũ khí")]
    public List<Weapon_Row> weapons = new List<Weapon_Row>();

    [Header("Trang sức")]
    public List<Jewelry_Row> jewelry = new List<Jewelry_Row>();

    // ------------------------------------------------------------------
    // Tiện ích
    // ------------------------------------------------------------------

    public Family_Row FindFamily(string key)
    {
        foreach (Family_Row f in families)
        {
            if (f != null && string.Equals(f.key, key, StringComparison.OrdinalIgnoreCase)) return f;
        }

        return null;
    }

    public float TierMultiplier(int tier, bool signature)
    {
        float[] table = signature ? signatureMultipliers : tierMultipliers;
        if (table == null || table.Length == 0) return 1f;
        return table[Mathf.Clamp(tier - 1, 0, table.Length - 1)];
    }

    /// <summary>Stat của 4 loại Base thuần đồ phòng thủ.</summary>
    public static Player_Stat_Type ArmorStat(Armor_Base_Type pure)
    {
        switch (pure)
        {
            case Armor_Base_Type.Evade: return Player_Stat_Type.Evade;
            case Armor_Base_Type.Ward: return Player_Stat_Type.MaxHealth;
            case Armor_Base_Type.Arcane: return Player_Stat_Type.MagicResistance;
            default: return Player_Stat_Type.Armor;
        }
    }

    /// <summary>Họ Material của 4 loại Base thuần.</summary>
    public static string ArmorFamilyKey(Armor_Base_Type pure)
    {
        switch (pure)
        {
            case Armor_Base_Type.Evade: return "Leather";
            case Armor_Base_Type.Ward: return "Cloth";
            case Armor_Base_Type.Arcane: return "Crystal";
            default: return "Metal";
        }
    }

    /// <summary>Base lai -> 2 Base thuần (họ đầu, họ sau). Base thuần -> (chính nó, chính nó).</summary>
    public static void SplitArmorBase(Armor_Base_Type type, out Armor_Base_Type first, out Armor_Base_Type second)
    {
        switch (type)
        {
            case Armor_Base_Type.Armor_Evade: first = Armor_Base_Type.Armor; second = Armor_Base_Type.Evade; break;
            case Armor_Base_Type.Armor_Ward: first = Armor_Base_Type.Armor; second = Armor_Base_Type.Ward; break;
            case Armor_Base_Type.Armor_Arcane: first = Armor_Base_Type.Armor; second = Armor_Base_Type.Arcane; break;
            case Armor_Base_Type.Evade_Ward: first = Armor_Base_Type.Evade; second = Armor_Base_Type.Ward; break;
            case Armor_Base_Type.Evade_Arcane: first = Armor_Base_Type.Evade; second = Armor_Base_Type.Arcane; break;
            case Armor_Base_Type.Ward_Arcane: first = Armor_Base_Type.Ward; second = Armor_Base_Type.Arcane; break;
            default: first = second = type; break;
        }
    }

    public float ArmorT1(Armor_Base_Type pure)
    {
        switch (pure)
        {
            case Armor_Base_Type.Evade: return evadeT1;
            case Armor_Base_Type.Ward: return healthT1;
            case Armor_Base_Type.Arcane: return magicResistT1;
            default: return armorT1;
        }
    }

    // ------------------------------------------------------------------
    // Mặc định theo bản thiết kế (07-12-2026)
    // ------------------------------------------------------------------

    private void Reset()
    {
        FillDefaults();
    }

    [ContextMenu("Điền mặc định theo thiết kế")]
    public void FillDefaults()
    {
        // Giữ họ đã gán (ví dụ Iron cho Metal) khi điền lại.
        var keep = new Dictionary<string, Material_Family>(StringComparer.OrdinalIgnoreCase);
        foreach (Family_Row f in families)
        {
            if (f != null && !string.IsNullOrEmpty(f.key) && f.family != null) keep[f.key] = f.family;
        }

        List<Family_Row> oldRows = families;
        families = new List<Family_Row>();
        foreach (string key in new[] { "Metal", "Wood", "Crystal", "Cloth", "Leather", "Gem" })
        {
            keep.TryGetValue(key, out Material_Family existing);
            Family_Row old = oldRows.Find(f => f != null && string.Equals(f.key, key, StringComparison.OrdinalIgnoreCase));
            families.Add(new Family_Row { key = key, displayName = key, family = existing, affixPool = old != null ? old.affixPool : new List<Affix_Data>() });
        }

        armorSlots = new List<Armor_Slot_Row>
        {
            new Armor_Slot_Row { slot = Equipment_Slot.Body,   nameSuffix = "Armor",  valuePercent = 1f,   pureCount = 10, hybridMajor = 5, hybridMinor = 5, coin = 100, gridSize = new Vector2Int(2, 3) },
            new Armor_Slot_Row { slot = Equipment_Slot.Head,   nameSuffix = "Helm",   valuePercent = 0.5f, pureCount = 6,  hybridMajor = 3, hybridMinor = 3, coin = 60,  gridSize = new Vector2Int(2, 2) },
            new Armor_Slot_Row { slot = Equipment_Slot.Gloves, nameSuffix = "Gloves", valuePercent = 0.4f, pureCount = 5,  hybridMajor = 3, hybridMinor = 2, coin = 50,  gridSize = new Vector2Int(2, 2) },
            new Armor_Slot_Row { slot = Equipment_Slot.Boots,  nameSuffix = "Boots",  valuePercent = 0.4f, pureCount = 5,  hybridMajor = 3, hybridMinor = 2, coin = 50,  gridSize = new Vector2Int(2, 2) },
        };

        shields = new List<Shield_Row>
        {
            new Shield_Row { key = "metal",   displayName = "Metal Shield",   familyKey = "Metal",   mainStat = Player_Stat_Type.Armor },
            new Shield_Row { key = "leather", displayName = "Leather Shield", familyKey = "Leather", mainStat = Player_Stat_Type.Evade },
            new Shield_Row { key = "cloth",   displayName = "Cloth Shield",   familyKey = "Cloth",   mainStat = Player_Stat_Type.MaxHealth },
        };

        weapons = new List<Weapon_Row>
        {
            Weapon("dagger", "Dagger", Weapon_Kind.Dagger, Weapon_Hand_Type.OneHand, Weapon_Class.Melee_One_Hand, false, 3f, 7f, 1.25f, 70,
                new[] { new Stat_Row(Player_Stat_Type.CriticalChance, 3f, true) },
                new Material_Count("Metal", 5), new Material_Count("Leather", 3)),
            Weapon("sword", "Sword", Weapon_Kind.Sword, Weapon_Hand_Type.OneHand, Weapon_Class.Melee_One_Hand, false, 5f, 10f, 1f, 80,
                new[] { new Stat_Row(Player_Stat_Type.Accuracy, 10f, true, true) },
                new Material_Count("Metal", 7), new Material_Count("Wood", 1), new Material_Count("Leather", 2)),
            Weapon("saber", "Saber", Weapon_Kind.Saber, Weapon_Hand_Type.OneHand, Weapon_Class.Melee_One_Hand, false, 6f, 11f, 0.95f, 80,
                new[] { new Stat_Row(Player_Stat_Type.CriticalDamage, 10f, true) },
                new Material_Count("Metal", 8), new Material_Count("Wood", 2)),
            Weapon("mace", "Mace", Weapon_Kind.Mace, Weapon_Hand_Type.OneHand, Weapon_Class.Melee_One_Hand, false, 7f, 13f, 0.85f, 90,
                new[] { new Stat_Row(Player_Stat_Type.AreaModifier, 8f, true) },
                new Material_Count("Metal", 8), new Material_Count("Wood", 3)),
            Weapon("axe", "Axe", Weapon_Kind.Axe, Weapon_Hand_Type.TwoHand, Weapon_Class.Melee_Two_Hand, false, 10f, 18f, 0.8f, 120,
                new[] { new Stat_Row(Player_Stat_Type.CriticalDamage, 15f, true) },
                new Material_Count("Metal", 8), new Material_Count("Wood", 4), new Material_Count("Leather", 3)),
            Weapon("spear", "Spear", Weapon_Kind.Spear, Weapon_Hand_Type.TwoHand, Weapon_Class.Melee_Two_Hand, false, 8f, 15f, 0.9f, 110,
                new[] { new Stat_Row(Player_Stat_Type.Accuracy, 8f, true, true), new Stat_Row(Player_Stat_Type.CriticalChance, 2f, true) },
                new Material_Count("Wood", 7), new Material_Count("Metal", 4), new Material_Count("Leather", 2)),
            Weapon("bow", "Bow", Weapon_Kind.Bow, Weapon_Hand_Type.TwoHand, Weapon_Class.Ranged_Two_Hand, false, 6f, 12f, 1f, 110,
                new[] { new Stat_Row(Player_Stat_Type.Accuracy, 12f, true, true) },
                new Material_Count("Wood", 7), new Material_Count("Leather", 4), new Material_Count("Cloth", 2)),
            Weapon("wand", "Wand", Weapon_Kind.Wand, Weapon_Hand_Type.OneHand, Weapon_Class.Magic_One_Hand, true, 5f, 10f, 1.1f, 80,
                new[] { new Stat_Row(Player_Stat_Type.CriticalChance, 3f, true) },
                new Material_Count("Crystal", 6), new Material_Count("Wood", 3)),
            Weapon("staff", "Staff", Weapon_Kind.Staff, Weapon_Hand_Type.TwoHand, Weapon_Class.Magic_Two_Hand, true, 9f, 17f, 0.85f, 120,
                new[] { new Stat_Row(Player_Stat_Type.MaxMana, 15f, true, true), new Stat_Row(Player_Stat_Type.AreaModifier, 8f, true) },
                new Material_Count("Crystal", 7), new Material_Count("Wood", 6), new Material_Count("Cloth", 2)),
        };
        foreach (Weapon_Row w in weapons) w.gridSize = w.hand == Weapon_Hand_Type.TwoHand ? new Vector2Int(2, 4) : new Vector2Int(1, 3);

        jewelry = new List<Jewelry_Row>
        {
            Jewel("ring_fire", "Fire Ring", Jewelry_Kind.Ring, Equipment_Slot.Ring_R, 70, new[] { new Stat_Row(Player_Stat_Type.FireResistance, 8f) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("ring_cold", "Cold Ring", Jewelry_Kind.Ring, Equipment_Slot.Ring_R, 70, new[] { new Stat_Row(Player_Stat_Type.ColdResistance, 8f) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("ring_lightning", "Lightning Ring", Jewelry_Kind.Ring, Equipment_Slot.Ring_R, 70, new[] { new Stat_Row(Player_Stat_Type.LightningResistance, 8f) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("ring_chaos", "Chaos Ring", Jewelry_Kind.Ring, Equipment_Slot.Ring_R, 70, new[] { new Stat_Row(Player_Stat_Type.ChaosResistance, 8f) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("belt", "Belt", Jewelry_Kind.Belt, Equipment_Slot.Belt, 80, new[]
            {
                new Stat_Row(Player_Stat_Type.FireResistance, 2.4f), new Stat_Row(Player_Stat_Type.ColdResistance, 2.4f),
                new Stat_Row(Player_Stat_Type.LightningResistance, 2.4f), new Stat_Row(Player_Stat_Type.ChaosResistance, 2.4f),
            }, new Material_Count("Leather", 4), new Material_Count("Gem", 3)),
            Jewel("amulet_strength", "Strength Amulet", Jewelry_Kind.Amulet, Equipment_Slot.Amulet, 90, new[] { new Stat_Row(Player_Stat_Type.Strength, 5f, false, true) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("amulet_agility", "Agility Amulet", Jewelry_Kind.Amulet, Equipment_Slot.Amulet, 90, new[] { new Stat_Row(Player_Stat_Type.Agility, 5f, false, true) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
            Jewel("amulet_intelligence", "Intelligence Amulet", Jewelry_Kind.Amulet, Equipment_Slot.Amulet, 90, new[] { new Stat_Row(Player_Stat_Type.Intelligence, 5f, false, true) }, new Material_Count("Gem", 4), new Material_Count("Metal", 2)),
        };
        foreach (Jewelry_Row j in jewelry) j.gridSize = j.kind == Jewelry_Kind.Belt ? new Vector2Int(2, 1) : Vector2Int.one;
    }

    private static Weapon_Row Weapon(string key, string name, Weapon_Kind kind, Weapon_Hand_Type hand, Weapon_Class weaponClass, bool magic,
        float min, float max, float speed, int coin, Stat_Row[] signature, params Material_Count[] materials)
    {
        return new Weapon_Row
        {
            key = key, displayName = name, kind = kind, hand = hand, weaponClass = weaponClass, magic = magic,
            damageMinT1 = min, damageMaxT1 = max, attackSpeed = speed, coin = coin,
            signatureStats = new List<Stat_Row>(signature), materials = new List<Material_Count>(materials),
        };
    }

    private static Jewelry_Row Jewel(string key, string name, Jewelry_Kind kind, Equipment_Slot slot, int coin, Stat_Row[] stats, params Material_Count[] materials)
    {
        return new Jewelry_Row
        {
            key = key, displayName = name, kind = kind, slot = slot, coin = coin,
            stats = new List<Stat_Row>(stats), materials = new List<Material_Count>(materials),
        };
    }
}
