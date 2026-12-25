using System;
using UnityEngine;

/// <summary>
/// Hiệu ứng lúc bắn và lúc trúng của vũ khí tầm xa (vòng gió cho vật lý, chớp phép cho phép thuật).
/// Đặt CÙNG GameObject với Animator của Player. Chỉ phản ứng với đạn bắn ra TỪ VŨ KHÍ đang cầm
/// (so Skill_Delivery của viên đạn với Weapon_Data), nên đạn của skill riêng không bị thêm hiệu ứng.
/// Vũ khí không có trong Effects (Arquebus: đã có lửa đầu nòng) thì không làm gì.
/// </summary>
[DisallowMultipleComponent]
public class Weapon_Projectile_Visual : MonoBehaviour
{
    [Serializable]
    public class Effect
    {
        [Tooltip("Tên ghi chú, không ảnh hưởng game.")]
        public string label;
        public Weapon_Kind[] kinds = new Weapon_Kind[0];
        [Tooltip("Prefab lúc đạn rời tay. Trục Z = hướng bắn. Trống = không có.")]
        public GameObject launch;
        [Tooltip("Prefab lúc đạn trúng mục tiêu hoặc vật cản. Trục Z = hướng bay. Trống = không có.")]
        public GameObject impact;
    }

    [SerializeField] private Effect[] effects = new Effect[0];
    [Tooltip("Giây tự xoá prefab sau khi hiện.")]
    [Min(0.1f)] [SerializeField] private float lifetime = 1.5f;

    private Character_Equipment equipment;
    private Character_Stats stats;

    private void Awake()
    {
        equipment = GetComponentInParent<Character_Equipment>();
        stats = GetComponentInParent<Character_Stats>();
    }

    private void OnEnable()
    {
        Combat_Events.OnProjectileLaunched += HandleLaunch;
        Combat_Events.OnProjectileImpact += HandleImpact;
    }

    private void OnDisable()
    {
        Combat_Events.OnProjectileLaunched -= HandleLaunch;
        Combat_Events.OnProjectileImpact -= HandleImpact;
    }

    private void HandleLaunch(Character_Stats owner, Skill_Delivery delivery, Vector3 position, Vector3 direction)
    {
        Effect effect = Find(owner, delivery);
        if (effect != null) Spawn(effect.launch, position, direction);
    }

    private void HandleImpact(Character_Stats owner, Skill_Delivery delivery, Vector3 position, Vector3 direction)
    {
        Effect effect = Find(owner, delivery);
        if (effect != null) Spawn(effect.impact, position, direction);
    }

    private Effect Find(Character_Stats owner, Skill_Delivery delivery)
    {
        if (owner == null || owner != stats || equipment == null || delivery == null) return null;
        return Match(Equipment_Slot.MainHand, delivery) ?? Match(Equipment_Slot.OffHand, delivery);
    }

    private Effect Match(Equipment_Slot slot, Skill_Delivery delivery)
    {
        var weapon = equipment.GetEquipped(slot)?.Base as Weapon_Data;
        if (weapon == null || !ReferenceEquals(weapon.attackDelivery, delivery)) return null;
        foreach (Effect effect in effects)
            if (effect != null && Array.IndexOf(effect.kinds, weapon.weaponKind) >= 0) return effect;
        return null;
    }

    private void Spawn(GameObject prefab, Vector3 position, Vector3 direction)
    {
        if (prefab == null) return;
        Quaternion rotation = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        Destroy(Instantiate(prefab, position, rotation), lifetime);
    }
}
