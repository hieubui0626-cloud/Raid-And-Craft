using System.Collections.Generic;

/// <summary>Một phần nguyên liệu: count đơn vị của một loại.</summary>
public readonly struct Material_Stack
{
    public readonly Material_Item_Data material;
    public readonly int count;

    public Material_Stack(Material_Item_Data material, int count)
    {
        this.material = material;
        this.count = count;
    }
}

/// <summary>
/// Kế hoạch thực thi một Craft hoặc Forge đã đủ điều kiện (Craft_Filter dựng, Craft_Service thực thi ở P5b).
/// Chỉ là dữ liệu: chưa trừ gì, chưa roll gì.
/// </summary>
public sealed class Craft_Plan
{
    /// <summary>Craft: công thức. Null khi là Forge.</summary>
    public Craft_Recipe Recipe;

    /// <summary>Forge: thao tác. Null khi là Craft.</summary>
    public Forge_Operation Operation;

    /// <summary>Craft: Blueprint bị trừ 1. Forge: null.</summary>
    public Blueprint_Item_Data Blueprint;

    /// <summary>Nguyên liệu sẽ bị trừ (từ Tier thấp lên cao). Phần dư trong bàn không bị trừ.</summary>
    public readonly List<Material_Stack> ConsumedMaterials = new List<Material_Stack>();

    /// <summary>Craft: Tier món ra. Forge Nâng Tier: Tier mới. Forge khác: Tier hiện tại của món.</summary>
    public int Tier = 1;

    /// <summary>Forge: Material "hiệu lực" (bậc cao nhất trong phần tiêu thụ) dùng để roll Base/Affix/Influ. Null nếu không cần Material.</summary>
    public Material_Item_Data EffectMaterial;

    public int CoinCost;
}
