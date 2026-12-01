using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Công cụ thử Craft/Forge trong Play (chuột phải component). Tách riêng khỏi Character_Equipment để dễ phát triển hệ craft.
/// Cách dùng: gắn lên một object, kéo Table (Craft_Table hoặc cả Inventory để thử nhanh), Destination (kho nhận thành phẩm, để trống = chính Table),
/// Wallet, Recipe Database, Affix Database. Bỏ Blueprint/nguyên liệu/món vào Table (Starting Items hoặc kéo thả) rồi chạy các hàm Debug.
/// Chosen Recipe / Chosen Operation: dòng "người chơi click chọn" khi còn nhiều kết quả.
/// </summary>
public class Craft_Debug_Tester : MonoBehaviour
{
    [SerializeField] private Grid_Item_Container table;
    [SerializeField] private Grid_Item_Container destination;
    [SerializeField] private Player_Wallet wallet;
    [SerializeField] private Recipe_Database recipes;
    [SerializeField] private Affix_Database affixDatabase;
    [SerializeField] private Craft_Recipe chosenRecipe;
    [SerializeField] private Forge_Operation chosenOperation;
    [Tooltip("-1 = ngẫu nhiên mỗi lần; số khác = seed cố định để lặp lại kết quả.")]
    [SerializeField] private int seed = -1;

    private System.Random MakeRng() => seed < 0 ? new System.Random() : new System.Random(seed);
    private int Coins => wallet != null ? wallet.Coins : 0;

    [ContextMenu("Debug: Craft - xem trạng thái")]
    private void Debug_Craft_Status()
    {
        if (!Ready()) return;

        Craft_Status status = EvaluateCraft(out Craft_Recipe selected, out Craft_Plan plan, out List<Craft_Recipe> matches);
        Debug.Log($"[Craft] {matches.Count} kết quả: {Names(matches)} | chốt: {(selected != null ? selected.name : "(chưa)")} | {status}" +
                  (plan != null ? $" | Tier {plan.Tier}, Coin {plan.CoinCost}" : string.Empty), this);
    }

    [ContextMenu("Debug: Craft - thực hiện")]
    private void Debug_Craft_Execute()
    {
        if (!Ready()) return;

        Craft_Status status = EvaluateCraft(out _, out Craft_Plan plan, out _);
        if (status != Craft_Status.Ready)
        {
            Debug.LogWarning($"[Craft] Chưa bấm được: {status}.", this);
            return;
        }

        Craft_Result result = Craft_Service.TryCraft(plan, table, destination != null ? destination : table, wallet, MakeRng());
        Debug.Log(result.Success
            ? $"[Craft] Thành công: {result.Item.DisplayName} Tier {result.Item.Tier}. Coin còn {Coins}."
            : $"[Craft] Thất bại: {result.Error}. Không có gì thay đổi.", this);
    }

    [ContextMenu("Debug: Forge - xem trạng thái")]
    private void Debug_Forge_Status()
    {
        if (!Ready()) return;

        Craft_Status status = EvaluateForge(out Forge_Operation selected, out Craft_Plan plan, out List<Forge_Operation> matches, out _);
        Debug.Log($"[Forge] {matches.Count} thao tác: {Names(matches)} | chốt: {(selected != null ? selected.name : "(chưa)")} | {status}" +
                  (plan != null ? $" | Coin {plan.CoinCost}, Tier -> {plan.Tier}" : string.Empty), this);
    }

    [ContextMenu("Debug: Forge - thực hiện")]
    private void Debug_Forge_Execute()
    {
        if (!Ready()) return;

        Craft_Status status = EvaluateForge(out _, out Craft_Plan plan, out _, out Craft_Inputs inputs);
        if (status != Craft_Status.Ready)
        {
            Debug.LogWarning($"[Forge] Chưa bấm được: {status}.", this);
            return;
        }

        Craft_Result result = Craft_Service.TryForge(plan, inputs.Equipment, table, wallet, affixDatabase, MakeRng());
        if (!result.Success)
        {
            Debug.Log($"[Forge] Thất bại: {result.Error}. Không có gì thay đổi.", this);
            return;
        }

        Item_Instance item = result.Item;
        Debug.Log($"[Forge] Thành công ({plan.Operation.Type}): {item.DisplayName} Tier {item.Tier}, {item.BaseModifiers.Count} base, " +
                  $"{item.AffixLines.Count} affix, Influ {(item.Influ != null ? item.Influ.DisplayName : "(không)")}. Coin còn {Coins}.", this);
    }

    [ContextMenu("Debug: Cộng 1000 Coin")]
    private void Debug_Give_Coins()
    {
        if (wallet != null) wallet.Add(1000);
    }

    // ------------------------------------------------------------------

    private Craft_Status EvaluateCraft(out Craft_Recipe selected, out Craft_Plan plan, out List<Craft_Recipe> matches)
    {
        matches = new List<Craft_Recipe>();
        Craft_Inputs inputs = Craft_Inputs.From(table);
        Craft_Filter.FilterCraft(inputs, recipes.CraftRecipes, matches);
        return Craft_Filter.EvaluateCraft(matches, inputs, Coins, chosenRecipe, out selected, out plan);
    }

    private Craft_Status EvaluateForge(out Forge_Operation selected, out Craft_Plan plan, out List<Forge_Operation> matches, out Craft_Inputs inputs)
    {
        matches = new List<Forge_Operation>();
        inputs = Craft_Inputs.From(table);
        Craft_Filter.FilterForge(inputs, recipes.ForgeOperations, affixDatabase, recipes.CraftRecipes, matches);
        return Craft_Filter.EvaluateForge(matches, inputs, affixDatabase, recipes.CraftRecipes, Coins, chosenOperation, out selected, out plan);
    }

    private bool Ready()
    {
        if (table == null || recipes == null)
        {
            Debug.LogWarning($"[{nameof(Craft_Debug_Tester)}] Chưa gán Table và Recipe Database.", this);
            return false;
        }

        return true;
    }

    private static string Names<T>(List<T> list) where T : Object
    {
        if (list.Count == 0) return "(không)";

        var names = new List<string>(list.Count);
        foreach (T o in list) names.Add(o.name);
        return string.Join(", ", names);
    }
}
