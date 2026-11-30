using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Công thức Craft: Blueprint + nguyên liệu (theo họ và số lượng) cho ra một món trang bị.
/// - Blueprint: bản thiết kế bắt buộc phải có trong bàn Craft (bị trừ 1 khi craft). Kết quả craft = Result.
/// - Requirements: mỗi dòng là một họ nguyên liệu (Material_Family) và số lượng cần. Nguyên liệu phải có vai trò Base.
///   Trong cùng một họ được trộn các bậc; trừ từ Tier thấp lên cao (Tier_Rules.CraftTier tính Tier món từ phần đã tiêu thụ).
/// - Max Tier: Tier món craft ra bị kẹp bởi giá trị này.
/// - Coin Cost: cố định, không tăng theo Tier.
/// Bỏ dư nguyên liệu được, chỉ trừ phần cần.
/// Tạo asset: Create -> Raid And Craft -> Craft -> Recipe, rồi thêm vào Recipe_Database.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Craft/Recipe", fileName = "Recipe_New")]
public class Craft_Recipe : ScriptableObject
{
    [Serializable]
    public struct Material_Requirement
    {
        public Material_Family family;
        [Min(1)] public int count;
    }

    [Header("Thông tin")]
    [SerializeField] private string recipeId;

    [Header("Đầu vào")]
    [SerializeField] private Blueprint_Item_Data blueprint;
    [SerializeField] private List<Material_Requirement> requirements = new List<Material_Requirement>();

    [Header("Kết quả")]
    [SerializeField] private Equippable_Item_Data result;
    [Min(1)] [SerializeField] private int maxTier = 1;

    [Header("Chi phí")]
    [Min(0)] [SerializeField] private int coinCost;

    public string RecipeId => string.IsNullOrEmpty(recipeId) ? name : recipeId;
    public Blueprint_Item_Data Blueprint => blueprint;
    public IReadOnlyList<Material_Requirement> Requirements => requirements;
    public Equippable_Item_Data Result => result;
    public int MaxTier => Mathf.Max(1, maxTier);
    public int CoinCost => Mathf.Max(0, coinCost);

    /// <summary>Nguyên liệu này đặt vào bàn có phù hợp công thức không (vai trò Base và thuộc một họ trong Requirements).</summary>
    public bool AcceptsMaterial(Material_Item_Data material)
    {
        if (material == null || !material.HasRole(Material_Item_Data.Craft_Role.Base)) return false;

        foreach (Material_Requirement r in requirements)
        {
            if (r.family != null && r.family.Contains(material)) return true;
        }

        return false;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (blueprint != null && result != null && blueprint.CraftedBase != null && blueprint.CraftedBase != result)
        {
            Debug.LogWarning($"[{nameof(Craft_Recipe)}] '{name}': Blueprint '{blueprint.name}' thiết kế '{blueprint.CraftedBase.name}' nhưng Result là '{result.name}'.", this);
        }
    }
#endif
}
