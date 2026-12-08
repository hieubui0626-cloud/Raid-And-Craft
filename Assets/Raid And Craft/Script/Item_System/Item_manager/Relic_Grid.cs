using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Relic Grid (S6): lưới CHUNG cho mọi node, chỉ nhận vật phẩm có công dụng Relic. Gắn lên PlayerPrefab cạnh Inventory.
/// Kích thước chỉnh ở Columns / Rows (mặc định 4 x 3). Player_Save lưu như Inventory.
/// World_Map_UI gọi TakeAll khi vào lượt mới ở node Instance: lấy hết modifier rồi xoá lưới.
/// </summary>
[DisallowMultipleComponent]
public class Relic_Grid : Grid_Item_Container
{
    private static Relic_Grid active;

    /// <summary>Relic Grid của Player hiện tại (null nếu chưa có).</summary>
    public static Relic_Grid Active => active != null ? active : (active = FindFirstObjectByType<Relic_Grid>());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Reset() => SetDefaultSize(4, 3);

    private Vector2Int baseSize = new Vector2Int(-1, -1);

    protected override void Awake()
    {
        base.Awake();
        active = this;
        CaptureBaseSize();
    }

    private void CaptureBaseSize()
    {
        if (baseSize.x < 0) baseSize = new Vector2Int(Width, Height);
    }

    /// <summary>
    /// Đặt phần cộng thêm của Atlas (S7): kích thước = Inspector + bonus. Thu nhỏ mà còn relic nằm ngoài thì từ chối (false, giữ cỡ cũ).
    /// </summary>
    public bool SetBonusSize(Vector2Int bonus)
    {
        CaptureBaseSize();
        int w = baseSize.x + Mathf.Max(0, bonus.x);
        int h = baseSize.y + Mathf.Max(0, bonus.y);
        if (w == Width && h == Height) return true;
        return TryResize(w, h);
    }

    private void OnDestroy() { if (active == this) active = null; }

    public override bool Accepts(Item_Data item) => item != null && item.CanBeUsedFor(Item_Usage.Relic);

    /// <summary>Lưới có relic nào không.</summary>
    public bool IsEmpty => PlacementCount == 0;

    /// <summary>Chụp mọi chồng relic (để trả lại nếu chuyển Scene thất bại).</summary>
    public List<Grid_Placement> Snapshot()
    {
        var list = new List<Grid_Placement>();
        for (int i = 0; i < PlacementCount; i++) list.Add(GetPlacement(i));
        return list;
    }

    /// <summary>Lấy modifier của mọi relic (stack N = N lần) vào modifiers rồi XOÁ lưới. Trả về số relic đã dùng.</summary>
    public int TakeAll(List<Scene_Rule_Modifier> modifiers)
    {
        int used = 0;
        for (int i = 0; i < PlacementCount; i++)
        {
            Grid_Placement p = GetPlacement(i);
            if (!(p.Item is Relic_Item_Data relic)) continue;

            used += p.Count;
            for (int n = 0; n < p.Count; n++)
                foreach (Scene_Rule_Modifier m in relic.Modifiers) if (m != null) modifiers.Add(m);
        }

        ClearAll();
        return used;
    }

    /// <summary>Đặt lại các chồng đã chụp (chuyển Scene thất bại).</summary>
    public void RestoreSnapshot(List<Grid_Placement> snapshot)
    {
        foreach (Grid_Placement p in snapshot)
            if (!TryPlace(p, p.Origin)) Add(p.Item, p.Count);
    }
}
