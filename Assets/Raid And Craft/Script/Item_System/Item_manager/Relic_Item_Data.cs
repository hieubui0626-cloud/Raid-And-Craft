using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Relic (S6): vật phẩm tiêu hao đặt vào Relic Grid. Vào LƯỢT MỚI ở một node Instance thì mọi relic trong lưới bị dùng hết,
/// modifier của chúng được thêm vào Scene với nguồn Relic (stack N = áp N lần). Continue lượt cũ thì relic giữ nguyên.
/// Tạo asset: Create -> Raid And Craft -> Items -> Relic. Grid Size quyết định relic chiếm bao nhiêu ô trong lưới.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Items/Relic", fileName = "Relic_New")]
public class Relic_Item_Data : Item_Data
{
    [Header("Relic")]
    [Tooltip("Modifier thêm vào Scene khi vào lượt mới (Difficulty / Reward / Mixed).")]
    [SerializeField] private List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();

    public IReadOnlyList<Scene_Rule_Modifier> Modifiers => modifiers;

    public override Item_Usage SupportedUsage => Item_Usage.Relic;
}
