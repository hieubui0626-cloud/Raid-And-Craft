using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu "RAC/Tools/Find Missing Scripts": quét mọi Prefab trong Assets, các Scene đang mở và mọi ScriptableObject asset,
/// liệt kê chỗ còn component / asset mất script (Missing Script) vào Console. Click dòng log để chọn object.
/// Chỉ đọc, không sửa gì.
/// </summary>
public static class Missing_Script_Finder
{
    [MenuItem("RAC/Tools/Find Missing Scripts")]
    public static void FindAll()
    {
        int total = 0;
        var report = new StringBuilder();

        // 1) Prefab
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null) continue;

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (count <= 0) continue;

                total += count;
                report.AppendLine($"Prefab {path} -> {GetPath(t)} ({count})");
                Debug.LogWarning($"[Missing Script] Prefab {path} -> {GetPath(t)} ({count})", root);
            }
        }

        // 2) Scene đang mở
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                {
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (count <= 0) continue;

                    total += count;
                    report.AppendLine($"Scene {scene.name} -> {GetPath(t)} ({count})");
                    Debug.LogWarning($"[Missing Script] Scene {scene.name} -> {GetPath(t)} ({count})", t.gameObject);
                }
            }
        }

        // 3) ScriptableObject asset (.asset có script bị mất thì load ra null)
        foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".asset")) continue;
            if (AssetDatabase.GetMainAssetTypeAtPath(path) != null && AssetDatabase.LoadMainAssetAtPath(path) != null) continue;

            total++;
            report.AppendLine($"Asset {path} (không đọc được script)");
            Debug.LogWarning($"[Missing Script] Asset {path} (không đọc được script)");
        }

        string summary = total == 0
            ? "Không có Missing Script (Prefab, Scene đang mở, ScriptableObject)."
            : $"Có {total} chỗ Missing Script. Xem Console.";
        Debug.Log($"[Missing Script] {summary}\n{report}");
        EditorUtility.DisplayDialog("Find Missing Scripts", summary + "\nScene chưa mở không được quét: mở Scene rồi chạy lại.", "OK");
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }
}
