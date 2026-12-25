using System;
using UnityEngine;

/// <summary>
/// Hiện model vũ khí / khiên đúng với món đang mặc ở từng tay (MainHand và OffHand). Đặt CÙNG GameObject với Animator.
/// Weapon_Animation_Switcher lo bộ animation (và cung, súng); script này lo model của các loại còn lại.
/// - Duyệt Entries từ trên xuống, dòng khớp đầu tiên được dùng. Dòng có Only For đặt TRÊN dòng chung cùng loại.
/// - Thay model thật: đổi Mesh / Material trên GameObject của dòng đó, hoặc xuất đè file FBX giữ nguyên tên mesh.
/// So trang bị mỗi frame (không dùng sự kiện: sự kiện không bắn khi món bị khoá / mở lại do điều kiện mặc).
/// </summary>
[DisallowMultipleComponent]
public class Weapon_Model_Visual : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Tên ghi chú, không ảnh hưởng game.")]
        public string label;
        public Weapon_Kind kind;
        [Tooltip("Unspecified = khớp cả một tay lẫn hai tay.")]
        public Weapon_Hand_Type handType;
        [Tooltip("Chỉ dùng cho đúng món này. Trống = mọi món cùng loại.")]
        public Weapon_Data onlyFor;
        [Tooltip("Model khi món ở ô MainHand.")]
        public GameObject mainHand;
        [Tooltip("Model khi món ở ô OffHand.")]
        public GameObject offHand;

        public bool Matches(Weapon_Data weapon) =>
            weapon != null && weapon.weaponKind == kind &&
            (handType == Weapon_Hand_Type.Unspecified || weapon.handType == handType) &&
            (onlyFor == null || onlyFor == weapon);
    }

    [SerializeField] private Entry[] entries = new Entry[0];

    private Character_Equipment equipment;
    private Weapon_Data currentMain, currentOff;

    private void Awake()
    {
        equipment = GetComponentInParent<Character_Equipment>();
        Apply(null, null);
    }

    private void Update()
    {
        if (equipment == null) return;
        Weapon_Data main = Get(Equipment_Slot.MainHand), off = Get(Equipment_Slot.OffHand);
        if (main != currentMain || off != currentOff) Apply(main, off);
    }

    private Weapon_Data Get(Equipment_Slot slot) =>
        equipment.IsSuppressed(slot) ? null : equipment.GetEquipped(slot)?.Base as Weapon_Data;

    private void Apply(Weapon_Data main, Weapon_Data off)
    {
        currentMain = main;
        currentOff = off;
        GameObject mainModel = Find(main)?.mainHand, offModel = Find(off)?.offHand;

        foreach (Entry entry in entries)
        {
            if (entry == null) continue;
            Set(entry.mainHand, mainModel, offModel);
            Set(entry.offHand, mainModel, offModel);
        }
    }

    private Entry Find(Weapon_Data weapon)
    {
        foreach (Entry entry in entries)
            if (entry != null && entry.Matches(weapon)) return entry;
        return null;
    }

    private static void Set(GameObject model, GameObject a, GameObject b)
    {
        if (model == null) return;
        bool show = model == a || model == b;
        if (model.activeSelf != show) model.SetActive(show);
    }
}
