using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// Trang bị đang mang của MỘT nhân vật, theo từng ô (Equipment_Slot): mỗi ô một món (Item_Instance). Gắn cùng object với Character_Stats.
/// - Player mặc từ Inventory: TryEquip lấy món từ kho, món cũ ở ô đó về lại kho; TryUnequip trả món về kho.
/// - Enemy/thử nghiệm/load save mặc thẳng, không qua kho: EquipDirect / UnequipDirect.
/// - Món mặc vào cộng chỉ số Base và Affix của chính món đó (Source = instance) và áp hiệu ứng Influ của nó;
///   tháo ra gỡ sạch theo Source đó.
/// - Implement ISkill_Weapon_Source: Damage_Effect (bật Use Weapon Attack) lấy cách đánh/loại sát thương/hệ số từ vũ khí ở ô MainHand.
///   Ô MainHand trống = tay không.
/// - Mặc được hay không do Item_Usage.Equip quyết định (item.CanBeUsedFor).
/// - Đổi ô Weapon/Starting Equipment trong Inspector lúc đang Play KHÔNG cập nhật chỉ số, hãy dùng các hàm Equip/Unequip.
/// - Player_Save lưu từng món (cả roll Base/Affix/Influ) và nạp lại bằng UnequipAllDirect + EquipDirect.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
public class Character_Equipment : MonoBehaviour, ISkill_Weapon_Source
{
    /// <summary>Bắn khi MỘT ô đổi món: (ô, món cũ hoặc null, món mới hoặc null). UI trang bị vẽ lại ô đó.</summary>
    public event Action<Equipment_Slot, Item_Instance, Item_Instance> OnEquipmentChanged;

    /// <summary>Bắn khi ô MainHand đổi (tham số là vũ khí mới, null = tay không hoặc món MainHand không phải vũ khí).</summary>
    public event Action<Weapon_Data> OnWeaponChanged;

    [SerializeField] private Character_Stats stats;

    [Tooltip("Kho để lấy món mặc vào / trả món tháo ra. Bỏ trống thì tự tìm Inventory trên cùng object (Enemy không cần).")]
    [SerializeField] private Inventory inventory;

    [Header("Trang bị khởi đầu (mặc thẳng lúc Awake, không lấy từ kho; mỗi cái thành một món mặc định từ asset)")]
    [Tooltip("Vũ khí cầm lúc bắt đầu, mặc vào ô MainHand. Bỏ trống = tay không.")]
    [SerializeField] private Weapon_Data weapon;

    [Tooltip("Các trang bị khác mặc sẵn (giáp, mũ, nhẫn...). Mỗi món vào ô Equip Slot của nó.")]
    [SerializeField] private List<Equippable_Item_Data> startingEquipment = new List<Equippable_Item_Data>();

    [Header("Điều kiện mặc")]
    [Tooltip("Bảng điều kiện chung theo Tier (ví dụ Tier 3 cần Level 20). Bỏ trống = chỉ dùng điều kiện riêng của từng món.")]
    [SerializeField] private Equip_Tier_Requirement_Table tierRequirements;

    private readonly List<Requirement_Result> requirementBuffer = new List<Requirement_Result>();
    private bool requirementsDirty;
    private bool reevaluating;
    private const int MaxReevaluatePasses = 8;

    private readonly Dictionary<Equipment_Slot, Item_Instance> equipped = new Dictionary<Equipment_Slot, Item_Instance>();
    private bool initialized;
    private bool nextAlternateIsOffHand;

    [Header("Attack Source Debug")]
    [SerializeField] private bool showAttackSourceDebug = false;

    

    

    private int alternateAttackCount;
    private string lastAttackSource = "None";
    private string lastAttackWeapon = "None";
    private string lastAttackDamage = "None";

    /// <summary>Mọi món đang mặc (ô -> món). Ô trống không có trong danh sách.</summary>
    public IReadOnlyDictionary<Equipment_Slot, Item_Instance> Equipped => equipped;

    /// <summary>Vũ khí (loại) đang cầm ở ô MainHand (null nếu tay không).</summary>
    public Weapon_Data Weapon => IsSuppressed(Equipment_Slot.MainHand) ? null : GetEquipped(Equipment_Slot.MainHand)?.Base as Weapon_Data;

    public Item_Instance GetEquipped(Equipment_Slot slot)
    {
        EnsureInitialized();
        return equipped.TryGetValue(slot, out Item_Instance item) ? item : null;
    }

    private bool TryBuildWeaponAttack(
        Skill_Weapon_Source_Slot sourceSlot,
        out Skill_Weapon_Attack attack)
    {
        Weapon_Data w = null;

        switch (sourceSlot)
        {
            case Skill_Weapon_Source_Slot.MainHand:
                w = Weapon;
                break;

            case Skill_Weapon_Source_Slot.OffHand:
                w = GetEquipped(Equipment_Slot.OffHand)?.Base
                    as Weapon_Data;
                break;
        }

        if (IsSuppressed(sourceSlot == Skill_Weapon_Source_Slot.MainHand ? Equipment_Slot.MainHand : Equipment_Slot.OffHand)) w = null;

        if (w == null)
        {
            attack = default;
            return false;
        }

        Equipment_Slot equipmentSlot =
            sourceSlot == Skill_Weapon_Source_Slot.MainHand
                ? Equipment_Slot.MainHand
                : Equipment_Slot.OffHand;

        if (!w.CanAttackFromSlot(equipmentSlot))
        {
            attack = default;
            return false;
        }

        Equipment_Slot oppositeSlot =
            sourceSlot == Skill_Weapon_Source_Slot.MainHand
                ? Equipment_Slot.OffHand
                : Equipment_Slot.MainHand;

        Item_Instance oppositeWeapon = GetEquipped(oppositeSlot);

        attack = new Skill_Weapon_Attack(
            w.attackDelivery,
            w.damageTypes,
            w.damageMultiplier,
            w.attackAnimation,
            w.attackArchetype,
            w.weaponFamily,
            w.attackSources,
            oppositeWeapon,
            sourceSlot
);

        return true;
    }

    public bool TryGetWeaponAttack(out Skill_Weapon_Attack attack)
    {
        return TryBuildWeaponAttack(
            Skill_Weapon_Source_Slot.MainHand,
            out attack
        );
    }

    public bool TryGetWeaponAttack(
        Skill_Weapon_Source_Slot sourceSlot,
        out Skill_Weapon_Attack attack)
    {
        return TryBuildWeaponAttack(sourceSlot, out attack);
    }

    public bool TryGetAlternateWeaponAttack(
        out Skill_Weapon_Attack attack)
    {
        bool hasMain = TryBuildWeaponAttack(
            Skill_Weapon_Source_Slot.MainHand,
            out Skill_Weapon_Attack mainAttack
        );

        bool hasOff = TryBuildWeaponAttack(
            Skill_Weapon_Source_Slot.OffHand,
            out Skill_Weapon_Attack offAttack
        );

        if (!hasMain && !hasOff)
        {
            attack = default;
            nextAlternateIsOffHand = false;
            return false;
        }

        if (hasMain && !hasOff)
        {
            attack = mainAttack;
            lastAttackSource = "MAIN HAND";
            lastAttackWeapon = GetEquipped(Equipment_Slot.MainHand)
                ?.DisplayName ?? "Unknown";

            lastAttackDamage =
                attack.DamageTypes != null
                    ? string.Join(", ", attack.DamageTypes)
                    : "None";

            nextAlternateIsOffHand = false;
            alternateAttackCount++;
            return true;
        }

        if (!hasMain && hasOff)
        {
            attack = offAttack;
            lastAttackSource = "OFF HAND";
            lastAttackWeapon = GetEquipped(Equipment_Slot.OffHand)
                ?.DisplayName ?? "Unknown";

            lastAttackDamage =
                attack.DamageTypes != null
                    ? string.Join(", ", attack.DamageTypes)
                    : "None";

            nextAlternateIsOffHand = false;
            alternateAttackCount++;
            return true;
        }

        if (nextAlternateIsOffHand)
        {
            attack = offAttack;
            lastAttackSource = "OFF HAND";
            lastAttackWeapon = GetEquipped(Equipment_Slot.OffHand)
                ?.DisplayName ?? "Unknown";

            nextAlternateIsOffHand = false;
        }
        else
        {
            attack = mainAttack;
            lastAttackSource = "MAIN HAND";
            lastAttackWeapon = GetEquipped(Equipment_Slot.MainHand)
                ?.DisplayName ?? "Unknown";

            nextAlternateIsOffHand = true;
        }

        alternateAttackCount++;

        lastAttackDamage =
            attack.DamageTypes != null
                ? string.Join(", ", attack.DamageTypes)
                : "None";

        return true;
    }

    private void Awake()
    {
        EnsureInitialized();
        if (stats != null) stats.OnStatsChanged += MarkRequirementsDirty;
    }

    private void OnDestroy()
    {
        if (stats != null) stats.OnStatsChanged -= MarkRequirementsDirty;
    }

    private void LateUpdate()
    {
        if (!requirementsDirty) return;
        requirementsDirty = false;
        ReevaluateRequirements();
    }

    private void MarkRequirementsDirty()
    {
        if (!reevaluating) requirementsDirty = true;
    }

    // ------------------------------------------------------------------
    // ĐIỀU KIỆN MẶC
    // ------------------------------------------------------------------

    /// <summary>Món này (Tier hiện tại) đủ điều kiện mặc vào ô không. So bằng TỔNG chỉ số, bỏ phần cộng của món đang ở ô đó.</summary>
    public bool MeetsRequirements(Item_Instance item)
    {
        return item != null && MeetsRequirements(item, item.Base.EquipSlot);
    }

    public bool MeetsRequirements(Item_Instance item, Equipment_Slot slot)
    {
        GetRequirementResults(item, slot, requirementBuffer);
        foreach (Requirement_Result r in requirementBuffer)
        {
            if (!r.Met) return false;
        }
        return true;
    }

    /// <summary>Từng điều kiện của món (cần bao nhiêu, đang có bao nhiêu) cho tooltip/UI.</summary>
    public void GetRequirementResults(Item_Instance item, Equipment_Slot slot, List<Requirement_Result> results)
    {
        results.Clear();
        if (item == null || !(item.Base is Equippable_Item_Data equippable)) return;
        EnsureInitialized();

        object excluded = null;
        if (equipped.TryGetValue(slot, out Item_Instance current) && applied.TryGetValue(current, out Applied_Item record))
            excluded = record.Source;

        Equip_Requirement_Checker.Evaluate(equippable, item.Tier, tierRequirements, stats, excluded, results);
    }

    /// <summary>Món đang mặc nhưng bị khoá vì thiếu điều kiện (không có modifier/Influ). Chỉ Player (có Inventory).</summary>
    public bool IsSuppressed(Equipment_Slot slot)
    {
        return inventory != null && equipped.TryGetValue(slot, out Item_Instance item) && !applied.ContainsKey(item);
    }

    // Khoá/mở lại tác dụng của các món đang mặc theo điều kiện hiện tại. Lặp tới khi ổn định (món này khoá làm món khác thiếu theo).
    private void ReevaluateRequirements()
    {
        if (inventory == null) return; // chỉ Player

        reevaluating = true;
        for (int pass = 0; pass < MaxReevaluatePasses; pass++)
        {
            bool changed = false;

            foreach (KeyValuePair<Equipment_Slot, Item_Instance> pair in new List<KeyValuePair<Equipment_Slot, Item_Instance>>(equipped))
            {
                Item_Instance item = pair.Value;
                bool active = applied.ContainsKey(item);
                bool met = MeetsRequirements(item, pair.Key);
                if (met == active) continue;

                if (met) ApplyItem(item);
                else RemoveItem(item);

                changed = true;
                OnEquipmentChanged?.Invoke(pair.Key, item, item); // UI vẽ lại ô
            }

            if (!changed) break;
        }
        reevaluating = false;
    }

    // Khởi tạo lười: script khác gọi sớm hơn Awake của Character_Equipment vẫn an toàn.
    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        if (stats == null) stats = GetComponent<Character_Stats>();
        if (inventory == null) inventory = GetComponent<Inventory>();

        if (weapon != null) EquipDirect(weapon);

        foreach (Equippable_Item_Data item in startingEquipment)
        {
            if (item == null) continue;
            if (!EquipDirect(item)) Debug.LogWarning($"[{nameof(Character_Equipment)}] Không mặc được trang bị khởi đầu '{item.name}' (Equip Slot = None hoặc bị chặn Equip).", this);
        }
    }

    // ------------------------------------------------------------------
    // MẶC / THÁO QUA KHO (Player)
    // ------------------------------------------------------------------

    /// <summary>Gợi ý cho UI làm xám nút: món này mặc được không (chưa đảm bảo TryEquip thành công: còn phụ thuộc kho).</summary>
    public bool CanEquip(Item_Data item)
    {
        if (item == null)
            return false;

        if (!(item is Equippable_Item_Data equippable))
            return false;

        return CanEquip(item, equippable.EquipSlot);
    }

    /// <summary>Loại vật phẩm này mặc được không (ô trang bị hợp lệ và công dụng Equip không bị chặn).</summary>
    public bool CanEquip(Item_Data item, Equipment_Slot targetSlot)
    {
        if (!(item is Equippable_Item_Data equippable))
            return false;

        if (targetSlot == Equipment_Slot.None)
            return false;

        if (!equippable.CanBeUsedFor(Item_Usage.Equip))
            return false;

        // Mỗi loại trang bị tự quyết ô hợp lệ (Weapon: 2 tay/OffHand, Jewelry: nhẫn ở cả Ring_R và Ring_L).
        if (!equippable.CanEquipInSlot(targetSlot))
            return false;

        return Equipment_Validator.CanEquip(
            equippable,
            targetSlot,
            equipped,
            out _);
    }

    /// <summary>
    /// Lấy đúng món này từ kho mặc vào ô của nó; món cũ ở ô đó về kho. False và không đổi gì nếu:
    /// không mặc được, không có kho, kho không có món đó, món đó đang mặc rồi, hoặc kho hết chỗ nhận món cũ.
    /// </summary>
    public bool TryEquip(Item_Instance item)
    {
        EnsureInitialized();
        if (!CanEquip(item.Base) || inventory == null || !inventory.HasInstance(item)) return false;

        Equipment_Slot slot = PickEquipSlot(item.Base);
        equipped.TryGetValue(slot, out Item_Instance oldItem);
        if (oldItem == item) return false;
        if (!MeetsRequirements(item, slot)) return false;

        // Món mới ra khỏi kho trước, món cũ vào kho sau; đổi cùng lúc nên kho đầy vẫn đổi được nếu chỗ trống của món mới đủ cho món cũ.
        bool moved = oldItem == null
            ? inventory.TryRemoveInstance(item)
            : inventory.TryReplaceInstance(item, oldItem);
        if (!moved) return false;

        SetSlot(slot, item);
        return true;
    }

    // Nhẫn: ô mặc định đã có món mà ô nhẫn còn lại trống thì mặc vào ô trống.
    private Equipment_Slot PickEquipSlot(Item_Data item)
    {
        Equipment_Slot slot = item.EquipSlot;
        if (slot != Equipment_Slot.Ring_R && slot != Equipment_Slot.Ring_L) return slot;
        if (!(item is Equippable_Item_Data equippable)) return slot;

        Equipment_Slot other = slot == Equipment_Slot.Ring_R ? Equipment_Slot.Ring_L : Equipment_Slot.Ring_R;
        if (GetEquipped(slot) != null && GetEquipped(other) == null && equippable.CanEquipInSlot(other)) return other;
        return slot;
    }

    /// <summary>Tháo món ở ô về kho. False nếu ô trống, không có kho, hoặc kho hết chỗ.</summary>
    public bool TryUnequip(Equipment_Slot slot)
    {
        EnsureInitialized();
        if (inventory == null || !equipped.TryGetValue(slot, out Item_Instance item)) return false;
        if (!inventory.CanAddInstance(item)) return false;

        SetSlot(slot, null);
        inventory.AddInstance(item);
        return true;
    }

    // ------------------------------------------------------------------
    // KÉO THẢ TỪ/ĐẾN CON TRỎ (UI): món đang cầm đã rời khỏi kho
    // ------------------------------------------------------------------

    /// <summary>
    /// Tháo món ở ô thả vào đúng ô lưới của kho (góc trên-trái tại origin). False nếu ô trang bị trống, không có kho,
    /// hoặc vùng đó không trống/không nằm trọn trong lưới (không đổi gì). Đổi chỗ với món khác thì dùng TryTakeEquipped rồi Inventory.TryDrop.
    /// </summary>
    public bool TryUnequipTo(Equipment_Slot slot, Vector2Int origin)
    {
        EnsureInitialized();
        if (inventory == null || !equipped.TryGetValue(slot, out Item_Instance item)) return false;
        if (!inventory.CanFit(item.Base, origin)) return false;

        SetSlot(slot, null);
        if (inventory.TryPlace(new Grid_Placement(item.Base, item, 1, origin), origin)) return true;

        SetSlot(slot, item); // không xảy ra vì đã kiểm CanFit; giữ nguyên trạng thái nếu có lỗi bất ngờ
        return false;
    }

    /// <summary>
    /// Nhấc món ở ô lên con trỏ (UI kéo từ ô trang bị): tháo khỏi người, KHÔNG trả về kho. False nếu ô trống.
    /// Thả xuống lưới bằng Inventory.TryDrop(new Grid_Placement(taken.Base, taken, 1, default), origin, out ...).
    /// </summary>
    public bool TryTakeEquipped(Equipment_Slot slot, out Item_Instance taken)
    {
        EnsureInitialized();
        if (!equipped.TryGetValue(slot, out taken)) return false;

        SetSlot(slot, null);
        return true;
    }

    /// <summary>
    /// Thả món đang cầm trên con trỏ (đã rời khỏi kho) lên ô trang bị targetSlot. Món phải mặc được và thuộc đúng ô đó.
    /// Món cũ ở ô (nếu có) được trả về qua previous để con trỏ cầm tiếp (null = con trỏ trống).
    /// False (không đổi gì, previous = held) nếu sai ô, không mặc được, hoặc món đó vẫn còn trong kho.
    /// </summary>

    public bool TryEquipHeld(
        Equipment_Slot targetSlot,
        Item_Instance held,
        out Item_Instance previous)
    {
        previous = held;
        EnsureInitialized();

        if (held == null)
            return false;

        if (!(held.Base is Equippable_Item_Data equippable))
            return false;

        // Kiểm tra theo slot người chơi thực sự thả vào.
        if (!CanEquip(held.Base, targetSlot))
            return false;

        if (!MeetsRequirements(held, targetSlot))
            return false;

        if (inventory != null && inventory.HasInstance(held))
            return false;

        equipped.TryGetValue(
            targetSlot,
            out Item_Instance oldItem);

        // Chỉ thay đổi Equipment sau khi toàn bộ kiểm tra thành công.
        SetSlot(targetSlot, held);

        previous = oldItem;
        return true;
    }


    // ------------------------------------------------------------------
    // MẶC / THÁO THẲNG, KHÔNG QUA KHO (Enemy, thử nghiệm, load save)
    // ------------------------------------------------------------------

    /// <summary>Mặc thẳng một món vào ô của nó, món cũ ở ô bị bỏ (không về kho). False nếu không mặc được hoặc đang mặc món đó rồi.</summary>
    public bool EquipDirect(Item_Instance item)
    {
        return item != null && EquipDirect(item, item.Base.EquipSlot);
    }

    /// <summary>
    /// Mặc thẳng vào đúng ô chỉ định (load save: vũ khí một tay ở OffHand, Shield ở OffHand dù asset để MainHand...).
    /// Món cũ ở ô bị bỏ (không về kho). False nếu ô không hợp lệ cho món này hoặc đang mặc món đó rồi.
    /// </summary>
    public bool EquipDirect(Item_Instance item, Equipment_Slot slot)
    {
        EnsureInitialized();
        if (item == null || !CanEquip(item.Base, slot)) return false;
        if (GetEquipped(slot) == item) return false;

        SetSlot(slot, item);
        return true;
    }

    /// <summary>Mặc thẳng một món mặc định tạo từ asset (Base Modifier sao chép từ asset, không Affix/Influ).</summary>
    public bool EquipDirect(Equippable_Item_Data item)
    {
        return item != null && EquipDirect(Item_Instance.Create(item));
    }

    /// <summary>Tháo thẳng món ở ô, KHÔNG trả về kho. False nếu ô trống.</summary>
    public bool UnequipDirect(Equipment_Slot slot)
    {
        EnsureInitialized();
        if (!equipped.ContainsKey(slot)) return false;

        SetSlot(slot, null);
        return true;
    }

    /// <summary>Tháo thẳng MỌI món đang mặc, KHÔNG trả về kho (load save: mặc lại đúng bộ đã lưu).</summary>
    public void UnequipAllDirect()
    {
        EnsureInitialized();

        var slots = new List<Equipment_Slot>(equipped.Keys);
        foreach (Equipment_Slot slot in slots) SetSlot(slot, null);
    }

    // ------------------------------------------------------------------
    // NỘI BỘ
    // ------------------------------------------------------------------

    // Đổi món ở một ô (null = để trống). Cộng chỉ số món mới TRƯỚC khi gỡ món cũ: đổi giáp +50 máu sang giáp +60 máu
    // không làm tụt máu hiện tại.
    private void SetSlot(Equipment_Slot slot, Item_Instance newItem)
    {
        equipped.TryGetValue(slot, out Item_Instance oldItem);
        if (oldItem == newItem) return;

        if (newItem != null)
        {
            ApplyItem(newItem);
            newItem.OnChanged += HandleItemChanged;
        }

        if (oldItem != null)
        {
            oldItem.OnChanged -= HandleItemChanged;
            RemoveItem(oldItem);
        }

        if (newItem != null) equipped[slot] = newItem;
        else equipped.Remove(slot);

        OnEquipmentChanged?.Invoke(slot, oldItem, newItem);

        if (slot == Equipment_Slot.MainHand ||
            slot == Equipment_Slot.OffHand)
        {
            nextAlternateIsOffHand = false;
        }

        if (slot == Equipment_Slot.MainHand)
        {
            OnWeaponChanged?.Invoke(Weapon);
        }
    }

    // Mỗi lần áp dụng một món có một "bản ghi" riêng: Source cho modifier và Influ + roll TẠI LÚC ÁP,
    // để gỡ đúng thứ đã áp dù món đã đổi (craft sửa Affix/Influ khi đang mặc).
    private sealed class Applied_Item
    {
        public readonly object Source = new object();
        public Influ_Data Influ;
        public float InfluRoll;
        public int InfluVariantIndex;
    }

    private readonly Dictionary<Item_Instance, Applied_Item> applied = new Dictionary<Item_Instance, Applied_Item>();

    private void ApplyItem(Item_Instance item)
    {
        var record = new Applied_Item
        {
            Influ = item.Influ,
            InfluRoll = item.InfluRoll,
            InfluVariantIndex = item.InfluVariantIndex
        };

        foreach (Stat_Modifier_Entry m in item.AllModifiers)
        {
            stats.AddModifier(
                m.stat,
                new Player_Stat_Modifier(
                    m.value,
                    m.modifierType,
                    record.Source));
        }

        if (record.Influ != null)
        {
            record.Influ.Apply(
                new Influ_Context(stats, this),
                record.InfluRoll,
                record.InfluVariantIndex,
                record.Source);
        }

        applied[item] = record;
    }

    private void RemoveItem(Item_Instance item)
    {
        if (!applied.TryGetValue(item, out Applied_Item record)) return;

        applied.Remove(item);
        RemoveRecord(record);
    }

    private void RemoveRecord(Applied_Item record)
    {
        if (record.Influ != null)
        {
            record.Influ.Remove(
                new Influ_Context(stats, this),
                record.InfluRoll,
                record.InfluVariantIndex,
                record.Source);
        }

        stats.RemoveModifiersFromSource(record.Source);
    }

    // Món đang mặc đổi (Tier/Affix/Influ): áp bản mới TRƯỚC rồi gỡ bản cũ, để máu hiện tại không tụt khi max máu đổi.
    private void HandleItemChanged(Item_Instance item)
    {
        if (!applied.TryGetValue(item, out Applied_Item oldRecord)) { requirementsDirty = true; return; }

        ApplyItem(item); // ghi đè applied[item] bằng bản mới
        RemoveRecord(oldRecord);

        foreach (KeyValuePair<Equipment_Slot, Item_Instance> pair in equipped)
        {
            if (pair.Value == item) OnEquipmentChanged?.Invoke(pair.Key, item, item);
        }
    }

    /// <summary>Áp lại chỉ số/Influ của món đang ở ô (dùng khi sửa Base Modifiers trực tiếp mà không qua OnChanged). False nếu ô trống.</summary>
    public bool Refresh(Equipment_Slot slot)
    {
        EnsureInitialized();
        if (!equipped.TryGetValue(slot, out Item_Instance item)) return false;

        HandleItemChanged(item);
        return true;
    }

    // ------------------------------------------------------------------
    // THỬ NGHIỆM (chuột phải component khi đang Play)
    // ------------------------------------------------------------------

    [ContextMenu("Debug: Mặc món trang bị đầu tiên trong Inventory")]
    private void Debug_Equip_First_In_Inventory()
    {
        EnsureInitialized();
        if (inventory == null)
        {
            Debug.LogWarning($"[{nameof(Character_Equipment)}] Không có Inventory.", this);
            return;
        }

        for (int i = 0; i < inventory.PlacementCount; i++)
        {
            Item_Instance item = inventory.GetPlacement(i).Instance;
            if (item == null || !TryEquip(item)) continue;

            Debug.Log($"[{nameof(Character_Equipment)}] Đã mặc {item.DisplayName} vào ô {item.Base.EquipSlot}.", this);
            return;
        }

        Debug.Log($"[{nameof(Character_Equipment)}] Inventory không có trang bị nào mặc được.", this);
    }

    [ContextMenu("Debug: In trang bị đang mặc")]
    private void Debug_Print_Equipped()
    {
        EnsureInitialized();
        if (equipped.Count == 0)
        {
            Debug.Log($"[{nameof(Character_Equipment)}] Không mặc gì.", this);
            return;
        }

        foreach (KeyValuePair<Equipment_Slot, Item_Instance> pair in equipped)
        {
            Item_Instance item = pair.Value;
            string influ = item.Influ != null ? $", Influ {item.Influ.DisplayName} x{item.InfluRoll}" : string.Empty;
            Debug.Log(
    $"[{nameof(Character_Equipment)}] {pair.Key}: {item.DisplayName} " +
    $"(Tier {item.Tier}, {item.BaseModifiers.Count} base, " +
    $"{item.AffixLines.Count} affix{influ})",
    this);
        }
    }

    [ContextMenu("Debug: Tháo hết trang bị về Inventory")]
    private void Debug_Unequip_All()
    {
        EnsureInitialized();

        var slots = new List<Equipment_Slot>(equipped.Keys);
        foreach (Equipment_Slot slot in slots)
        {
            if (!TryUnequip(slot)) Debug.LogWarning($"[{nameof(Character_Equipment)}] Không tháo được ô {slot} (kho hết chỗ?).", this);
        }
    }

    

    

    
    /// <summary>
    /// Bật hoặc tắt bảng debug Dual Weapon Attack.
    /// </summary>
    public void SetAttackSourceDebugVisible(bool visible)
    {
        showAttackSourceDebug = visible;
    }

    /// <summary>
    /// Trả về trạng thái hiện tại của bảng debug Dual Weapon Attack.
    /// </summary>
    public bool IsAttackSourceDebugVisible()
    {
        return showAttackSourceDebug;
    }

    /// <summary>
    /// Đảo trạng thái hiển thị bảng debug Dual Weapon Attack.
    /// </summary>
    public void ToggleAttackSourceDebug()
    {
        showAttackSourceDebug = !showAttackSourceDebug;
    }

    /// <summary>
    /// Hiện trong menu chuột phải của Component để bật/tắt debug.
    /// </summary>
    [ContextMenu("Debug: Toggle Attack Source UI")]
    private void Debug_ToggleAttackSourceUI()
    {
        ToggleAttackSourceDebug();
    }
    private void OnGUI()
    {

        return;
         if (!showAttackSourceDebug)
            return;

        GUI.Box(
            new Rect(10, 10, 240, 115),
            "ATTACK SOURCE DEBUG"
        );

        GUI.Label(
            new Rect(20, 35, 220, 20),
            $"Attack Count: {alternateAttackCount}"
        );

        GUI.Label(
            new Rect(20, 55, 220, 20),
            $"Source: {lastAttackSource}"
        );

        GUI.Label(
            new Rect(20, 75, 220, 20),
            $"Weapon: {lastAttackWeapon}"
        );

        GUI.Label(
            new Rect(20, 95, 220, 20),
            $"Damage Types: {lastAttackDamage}"
        );
        

    }
    private static Affix_Data PickWeightedAffix(
    List<Affix_Data> affixes,
    System.Random rng)
    {
        if (affixes == null || affixes.Count == 0)
            return null;

        int totalWeight = 0;

        foreach (Affix_Data affix in affixes)
        {
            if (affix == null || affix.Weight <= 0)
                continue;

            totalWeight += affix.Weight;
        }

        if (totalWeight <= 0)
            return null;

        int roll = rng.Next(totalWeight);

        foreach (Affix_Data affix in affixes)
        {
            if (affix == null || affix.Weight <= 0)
                continue;

            if (roll < affix.Weight)
                return affix;

            roll -= affix.Weight;
        }

        return null;
    }

}
