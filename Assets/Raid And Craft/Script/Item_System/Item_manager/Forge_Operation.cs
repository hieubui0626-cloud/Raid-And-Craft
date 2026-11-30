using UnityEngine;

/// <summary>Các thao tác Forge (đã chốt trong "Thiết kế Craft và Forge").</summary>
public enum Forge_Operation_Type
{
    /// <summary>Roll lại giá trị Base trong khoảng theo Tier của Material. Tier món giữ nguyên. Cần Material vai trò Base.</summary>
    RollBase = 0,
    /// <summary>Roll Affix (thêm / ghi đè / thay ngẫu nhiên theo luật P0). Cần Material vai trò Affix.</summary>
    RollAffix = 1,
    /// <summary>Nâng Tier: trung bình theo trọng số Tier món và Tier phần Material tiêu thụ, chỉ hiện khi lớn hơn Tier hiện tại. Cần Material vai trò Base.</summary>
    RaiseTier = 2,
    /// <summary>Đổi Influ: gán Influ và roll trong khoảng của Material. Cần Material vai trò Influ.</summary>
    ChangeInflu = 3,
    /// <summary>Gỡ Influ về trống. Chỉ món, không cần Material, chỉ tốn Coin. Chỉ hiện khi món có Influ.</summary>
    RemoveInflu = 4,
}

/// <summary>
/// Một thao tác Forge: loại, số đơn vị Material cần tiêu thụ và Coin (cố định, không tăng theo Tier).
/// Tạo asset: Create -> Raid And Craft -> Craft -> Forge Operation, rồi thêm vào Recipe_Database.
/// Bỏ dư nguyên liệu được, chỉ trừ phần cần (từ Tier thấp lên cao); Material "hiệu lực" của thao tác là món bậc cao nhất trong phần tiêu thụ.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Craft/Forge Operation", fileName = "Forge_New")]
public class Forge_Operation : ScriptableObject
{
    [SerializeField] private string operationId;
    [SerializeField] private string displayName;
    [SerializeField] private Forge_Operation_Type type = Forge_Operation_Type.RollBase;

    [Tooltip("Số đơn vị Material cần tiêu thụ (bỏ qua với Remove Influ).")]
    [Min(1)] [SerializeField] private int materialCount = 1;

    [Min(0)] [SerializeField] private int coinCost;

    public string OperationId => string.IsNullOrEmpty(operationId) ? name : operationId;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public Forge_Operation_Type Type => type;
    public int CoinCost => Mathf.Max(0, coinCost);

    public bool NeedsMaterial => type != Forge_Operation_Type.RemoveInflu;
    public int MaterialCount => NeedsMaterial ? Mathf.Max(1, materialCount) : 0;

    /// <summary>Vai trò Material cần có cho thao tác này (None = không cần Material).</summary>
    public Material_Item_Data.Craft_Role RequiredRole
    {
        get
        {
            switch (type)
            {
                case Forge_Operation_Type.RollBase:
                case Forge_Operation_Type.RaiseTier:
                    return Material_Item_Data.Craft_Role.Base;
                case Forge_Operation_Type.RollAffix:
                    return Material_Item_Data.Craft_Role.Affix;
                case Forge_Operation_Type.ChangeInflu:
                    return Material_Item_Data.Craft_Role.Influ;
                default:
                    return Material_Item_Data.Craft_Role.None;
            }
        }
    }
}
