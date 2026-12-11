using UnityEngine;

/// <summary>
/// Vùng an toàn: nơi dùng được Craft/Forge từ Player (phím N) và Stash mở từ Player.
/// An toàn khi Scene hiện tại là Base (Town, Scene_Info Kind = Base; Scene không có Scene_Info cũng tính là Base)
/// hoặc Player đang đứng trong một Safe_Zone.
/// </summary>
public static class Safe_Area
{
    private static int zonesInside;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => zonesInside = 0;

    public static bool IsSafe
    {
        get
        {
            if (zonesInside > 0) return true;
            Scene_Info info = Scene_Info.Active;
            return info == null || info.Kind == Scene_Kind.Base;
        }
    }

    internal static void Enter() => zonesInside++;
    internal static void Exit() => zonesInside = Mathf.Max(0, zonesInside - 1);
}
