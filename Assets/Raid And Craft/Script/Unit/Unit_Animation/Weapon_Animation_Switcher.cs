using System;
using UnityEngine;

/// <summary>
/// Đổi bộ animation (Unit_Animation_Set) và model vũ khí trên tay theo vũ khí ở ô MainHand và số vũ khí đang cầm
/// (một món, một món + khiên, hay hai món: xem Off_Hand).
/// Đặt CÙNG GameObject với Animator. So trang bị mỗi frame (không dùng OnWeaponChanged:
/// sự kiện đó không bắn khi vũ khí bị khoá / mở lại do điều kiện mặc, ví dụ Level hoặc chỉ số đổi).
/// - Duyệt Rules từ trên xuống, luật khớp đầu tiên được dùng; không luật nào khớp thì dùng bộ mặc định.
/// - Vũ khí cán dài (giáo): clip có curve Weapon_Slide, script này trượt model dọc cán theo curve đó.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class Weapon_Animation_Switcher : MonoBehaviour
{
    /// <summary>Tham số Float do curve trong clip điều khiển (tool Build Controller tự thêm).</summary>
    public const string SlideParameter = "Weapon_Slide";

    /// <summary>Điều kiện của tay trái (ô OffHand).</summary>
    public enum Off_Hand
    {
        [Tooltip("Tay trái cầm gì cũng được.")]
        Any = 0,
        [Tooltip("Cầm hai món: tay trái cũng có vũ khí đánh gần (không tính khiên, nỏ, đồ phép).")]
        Dual_Wield = 1,
        [Tooltip("Tay trái trống, hoặc cầm khiên / nỏ / đồ phép: chỉ tay phải đánh.")]
        Not_Dual_Wield = 2
    }

    [Serializable]
    public class Rule
    {
        [Tooltip("Tên ghi chú, không ảnh hưởng game.")]
        public string label;
        public Weapon_Hand_Type handType = Weapon_Hand_Type.TwoHand;
        [Tooltip("Điều kiện tay trái: phân biệt cầm một món và cầm hai món.")]
        public Off_Hand offHand = Off_Hand.Any;
        [Tooltip("Các loại vũ khí (tay phải) dùng bộ này. Trống = mọi loại.")]
        public Weapon_Kind[] kinds = new Weapon_Kind[0];
        [Tooltip("Bộ animation (phải Build Controller trước).")]
        public Unit_Animation_Set set;
        [Tooltip("Model vũ khí hiện khi dùng bộ này.")]
        public GameObject[] visuals = new GameObject[0];

        public bool Matches(Weapon_Data main, Weapon_Data off) =>
            main != null && set != null && set.builtController != null &&
            main.handType == handType &&
            (kinds == null || kinds.Length == 0 || Array.IndexOf(kinds, main.weaponKind) >= 0) &&
            (offHand == Off_Hand.Any || (offHand == Off_Hand.Dual_Wield) == IsMeleeWeapon(off));
    }

    [Header("Mặc định (tay không / vũ khí không khớp luật nào)")]
    [SerializeField] private Unit_Animation_Set defaultSet;
    [SerializeField] private GameObject[] defaultVisuals = new GameObject[0];

    [Header("Luật theo vũ khí")]
    [SerializeField] private Rule[] rules = new Rule[0];

    [Header("Trượt vũ khí trong tay (Weapon_Slide)")]
    [Tooltip("Model vũ khí cán dài.")]
    [SerializeField] private Transform slideWeapon;
    [Tooltip("Vị trí cục bộ khi Weapon_Slide = 0.")]
    [SerializeField] private Vector3 slideOrigin;
    [Tooltip("Độ dời cục bộ cho mỗi 1 đơn vị Weapon_Slide.")]
    [SerializeField] private Vector3 slideAxis;

    private static readonly int SlideHash = Animator.StringToHash(SlideParameter);

    private Animator animator;
    private Character_Equipment equipment;
    private Unit_Locomotion_Animator locomotion;
    private Skill_Animation_Driver driver;
    private Unit_Reaction_Animator reaction;
    private bool hasSlide;
    private Weapon_Data currentMain, currentOff;

    /// <summary>Bộ đang dùng.</summary>
    public Unit_Animation_Set CurrentSet { get; private set; }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        equipment = GetComponentInParent<Character_Equipment>();
        locomotion = GetComponent<Unit_Locomotion_Animator>();
        driver = GetComponent<Skill_Animation_Driver>();
        reaction = GetComponent<Unit_Reaction_Animator>();
    }

    // Start: mọi component đã Awake xong, trang bị khởi đầu đã mặc.
    private void Start() => Apply(Get(Equipment_Slot.MainHand), Get(Equipment_Slot.OffHand));

    private void Update()
    {
        if (equipment == null) return;
        Weapon_Data main = Get(Equipment_Slot.MainHand), off = Get(Equipment_Slot.OffHand);
        if (main != currentMain || off != currentOff) Apply(main, off);
    }

    private Weapon_Data Get(Equipment_Slot slot) =>
        equipment == null || equipment.IsSuppressed(slot) ? null : equipment.GetEquipped(slot)?.Base as Weapon_Data;

    // Vũ khí vung được bằng tay trái trong bộ hai món.
    private static bool IsMeleeWeapon(Weapon_Data weapon)
    {
        if (weapon == null || !weapon.CanAttackFromSlot(Equipment_Slot.OffHand)) return false;
        Skill_Animation_Type type = weapon.attackAnimation;
        return type == Skill_Animation_Type.Attack_Slash || type == Skill_Animation_Type.Attack_Stab || type == Skill_Animation_Type.Slam;
    }

    private void Apply(Weapon_Data main, Weapon_Data off)
    {
        currentMain = main;
        currentOff = off;
        Rule match = null;
        foreach (Rule rule in rules)
        {
            if (rule == null || !rule.Matches(main, off)) continue;
            match = rule;
            break;
        }

        // Tắt hết trước, bật sau: một model có thể dùng chung cho nhiều luật.
        SetActive(defaultVisuals, false);
        foreach (Rule rule in rules) if (rule != null) SetActive(rule.visuals, false);
        SetActive(match != null ? match.visuals : defaultVisuals, true);

        UseSet(match != null ? match.set : defaultSet);
    }

    private void UseSet(Unit_Animation_Set set)
    {
        if (set == null || set.builtController == null || set == CurrentSet) return;

        CurrentSet = set;
        if (animator.runtimeAnimatorController != set.builtController) animator.runtimeAnimatorController = set.builtController;

        if (locomotion != null) locomotion.SetAnimationSet(set);
        if (driver != null) driver.SetAnimationSet(set);
        if (reaction != null) reaction.Refresh();

        hasSlide = false;
        foreach (AnimatorControllerParameter p in animator.parameters) if (p.nameHash == SlideHash) hasSlide = true;
    }

    private void LateUpdate()
    {
        if (!hasSlide || slideWeapon == null || !slideWeapon.gameObject.activeInHierarchy) return;
        slideWeapon.localPosition = slideOrigin + slideAxis * animator.GetFloat(SlideHash);
    }

    private static void SetActive(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (GameObject o in objects) if (o != null && o.activeSelf != active) o.SetActive(active);
    }
}
