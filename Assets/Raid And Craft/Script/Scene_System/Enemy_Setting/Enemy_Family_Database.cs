using System.Collections.Generic;
using UnityEngine;

/// <summary>Mọi Enemy_Family của game, tra theo FamilyId (S4 lưu family của lượt).</summary>
[CreateAssetMenu(menuName = "Raid And Craft/Enemy Family Database", fileName = "Enemy_Family_Database")]
public class Enemy_Family_Database : ScriptableObject
{
    [SerializeField] private List<Enemy_Family> families = new List<Enemy_Family>();
    private Dictionary<string, Enemy_Family> byId;

    public IReadOnlyList<Enemy_Family> Families => families;

    public Enemy_Family Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        EnsureBuilt();
        return byId.TryGetValue(id, out Enemy_Family f) ? f : null;
    }

    private void OnEnable() => byId = null;

    private void EnsureBuilt()
    {
        if (byId != null) return;
        byId = new Dictionary<string, Enemy_Family>();
        foreach (Enemy_Family f in families)
            if (f != null && !byId.TryAdd(f.FamilyId, f))
                Debug.LogWarning($"[{nameof(Enemy_Family_Database)}] Trùng FamilyId '{f.FamilyId}' ({f.name}).", this);
    }

#if UNITY_EDITOR
    private void OnValidate() => byId = null;

    [ContextMenu("Thu thập mọi Enemy Family trong project")]
    private void CollectAll()
    {
        families.Clear();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Enemy_Family"))
        {
            var f = UnityEditor.AssetDatabase.LoadAssetAtPath<Enemy_Family>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (f != null) families.Add(f);
        }
        byId = null;
        EnsureBuilt();
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[{nameof(Enemy_Family_Database)}] Đã thu thập {families.Count} family.", this);
    }
#endif
}