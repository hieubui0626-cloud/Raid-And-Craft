using System;
using UnityEngine;

/// <summary>
/// Điểm bắn của từng loại vũ khí tầm xa, gắn vào xương / model nên đi theo động tác. Đạn và hiệu ứng lúc bắn
/// (Weapon_Projectile_Visual) đều xuất phát từ đây. Đặt CÙNG GameObject với Animator của Player.
/// Chỉ áp dụng cho đạn bắn từ vũ khí đang cầm; đạn của skill riêng vẫn dùng Muzzle Offset của Skill_Caster.
/// </summary>
[DisallowMultipleComponent]
public class Weapon_Projectile_Origin : MonoBehaviour, IProjectile_Origin
{
    [Serializable]
    public class Point
    {
        [Tooltip("Tên ghi chú, không ảnh hưởng game.")]
        public string label;
        public Weapon_Kind[] kinds = new Weapon_Kind[0];
        [Tooltip("Xương hoặc điểm trên model mà đạn bay ra.")]
        public Transform origin;
        [Tooltip("Lệch thêm bao nhiêu mét theo trục của NHÂN VẬT (X phải, Y lên, Z ra trước).")]
        public Vector3 offset;
    }

    [SerializeField] private Point[] points = new Point[0];

    private Character_Equipment equipment;

    private void Awake() => equipment = GetComponentInParent<Character_Equipment>();

    public bool TryGetProjectileOrigin(Skill_Delivery delivery, out Vector3 position)
    {
        Point point = Match(Equipment_Slot.MainHand, delivery) ?? Match(Equipment_Slot.OffHand, delivery);
        if (point == null || point.origin == null)
        {
            position = default;
            return false;
        }
        position = point.origin.position + transform.rotation * point.offset;
        return true;
    }

    private Point Match(Equipment_Slot slot, Skill_Delivery delivery)
    {
        if (equipment == null || delivery == null) return null;
        var weapon = equipment.GetEquipped(slot)?.Base as Weapon_Data;
        if (weapon == null || !ReferenceEquals(weapon.attackDelivery, delivery)) return null;
        foreach (Point point in points)
            if (point != null && Array.IndexOf(point.kinds, weapon.weaponKind) >= 0) return point;
        return null;
    }
}
