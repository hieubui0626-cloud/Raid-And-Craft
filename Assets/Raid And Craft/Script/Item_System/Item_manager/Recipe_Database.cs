using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Danh sách mọi công thức Craft và thao tác Forge của game. Npc_Craft đọc từ đây để lọc kết quả.
/// Tạo asset: Create -> Raid And Craft -> Craft -> Recipe Database, rồi chuột phải component -> "Thu thập mọi công thức".
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Craft/Recipe Database", fileName = "Recipe_Database")]
public class Recipe_Database : ScriptableObject
{
    [SerializeField] private List<Craft_Recipe> craftRecipes = new List<Craft_Recipe>();
    [SerializeField] private List<Forge_Operation> forgeOperations = new List<Forge_Operation>();

    private Dictionary<string, Craft_Recipe> craftById;
    private Dictionary<string, Forge_Operation> forgeById;

    public IReadOnlyList<Craft_Recipe> CraftRecipes => craftRecipes;
    public IReadOnlyList<Forge_Operation> ForgeOperations => forgeOperations;

    public Craft_Recipe FindCraft(string recipeId)
    {
        if (string.IsNullOrEmpty(recipeId)) return null;

        EnsureBuilt();
        return craftById.TryGetValue(recipeId, out Craft_Recipe r) ? r : null;
    }

    public Forge_Operation FindForge(string operationId)
    {
        if (string.IsNullOrEmpty(operationId)) return null;

        EnsureBuilt();
        return forgeById.TryGetValue(operationId, out Forge_Operation o) ? o : null;
    }

    private void OnEnable()
    {
        craftById = null;
        forgeById = null;
    }

    private void EnsureBuilt()
    {
        if (craftById != null && forgeById != null) return;

        craftById = new Dictionary<string, Craft_Recipe>(craftRecipes.Count);
        foreach (Craft_Recipe r in craftRecipes)
        {
            if (r == null) continue;
            if (!craftById.TryAdd(r.RecipeId, r)) Debug.LogWarning($"[{nameof(Recipe_Database)}] Trùng RecipeId '{r.RecipeId}' ({r.name}).", this);
        }

        forgeById = new Dictionary<string, Forge_Operation>(forgeOperations.Count);
        foreach (Forge_Operation o in forgeOperations)
        {
            if (o == null) continue;
            if (!forgeById.TryAdd(o.OperationId, o)) Debug.LogWarning($"[{nameof(Recipe_Database)}] Trùng OperationId '{o.OperationId}' ({o.name}).", this);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        craftById = null;
        forgeById = null;
    }

    [ContextMenu("Thu thập mọi công thức")]
    private void CollectAll()
    {
        craftRecipes.Clear();
        forgeOperations.Clear();

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Craft_Recipe"))
        {
            var r = UnityEditor.AssetDatabase.LoadAssetAtPath<Craft_Recipe>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (r != null) craftRecipes.Add(r);
        }

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Forge_Operation"))
        {
            var o = UnityEditor.AssetDatabase.LoadAssetAtPath<Forge_Operation>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (o != null) forgeOperations.Add(o);
        }

        craftById = null;
        forgeById = null;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[{nameof(Recipe_Database)}] Đã thu thập {craftRecipes.Count} công thức Craft, {forgeOperations.Count} thao tác Forge.", this);
    }
#endif
}
