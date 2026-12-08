using System.Collections.Generic;

/// <summary>
/// Nhớ boss đầu tiên đã hạ của mỗi family trong mỗi Scene (S5b: rơi chắc chắn 1 món đặc trưng ở lần hạ đầu).
/// Khoá = "Scene|FamilyId" (boss không thuộc family: "Scene|boss:Tên"). Thuộc về nhân vật: Player_Save lưu/nạp, Save_Manager xoá khi đổi slot.
/// </summary>
public static class Boss_First_Kill_Store
{
    private static readonly HashSet<string> keys = new HashSet<string>();

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => keys.Clear();

    public static string MakeKey(string sceneName, string familyId, string bossName)
        => string.IsNullOrEmpty(familyId) ? $"{sceneName}|boss:{bossName}" : $"{sceneName}|{familyId}";

    public static bool Has(string key) => keys.Contains(key);

    /// <summary>Số lần hạ đầu đã ghi (mỗi điểm Atlas, S7).</summary>
    public static int Count => keys.Count;

    /// <summary>Ghi nhận lần hạ. True nếu đây là lần ĐẦU (chưa có khoá).</summary>
    public static bool TryMarkFirstKill(string key) => !string.IsNullOrEmpty(key) && keys.Add(key);

    public static void Clear() => keys.Clear();

    public static void Restore(IEnumerable<string> saved)
    {
        keys.Clear();
        if (saved == null) return;
        foreach (string k in saved) if (!string.IsNullOrEmpty(k)) keys.Add(k);
    }

    public static void Capture(List<string> target) => target.AddRange(keys);
}
