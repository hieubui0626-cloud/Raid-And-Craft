using System.Collections.Generic;

/// <summary>
/// Mang modifier của relic từ World Map sang Scene đích (S6). World_Map_UI đặt trước khi chuyển Scene; Scene_Info của Scene đích lấy ra
/// (chỉ khi đúng tên Scene) và thêm với nguồn Relic.
/// </summary>
public static class Relic_Run_Carrier
{
    private static string sceneName;
    private static readonly List<Scene_Rule_Modifier> modifiers = new List<Scene_Rule_Modifier>();

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { sceneName = null; modifiers.Clear(); }

    public static void Set(string targetScene, List<Scene_Rule_Modifier> list)
    {
        sceneName = targetScene;
        modifiers.Clear();
        if (list != null) modifiers.AddRange(list);
    }

    public static void Clear() { sceneName = null; modifiers.Clear(); }

    /// <summary>Lấy modifier đang mang nếu đúng Scene (rồi xoá). False nếu không có.</summary>
    public static bool TryTake(string scene, List<Scene_Rule_Modifier> into)
    {
        if (string.IsNullOrEmpty(sceneName) || sceneName != scene || modifiers.Count == 0) return false;
        into.AddRange(modifiers);
        Clear();
        return true;
    }
}
