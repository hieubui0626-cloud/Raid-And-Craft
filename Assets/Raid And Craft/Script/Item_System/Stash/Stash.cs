using UnityEngine;

/// <summary>
/// Stash (Q6a): kho lưới CHUNG cho cả tài khoản (mọi nhân vật thấy cùng một Stash).
/// Gắn lên PlayerPrefab cạnh Inventory; thiếu thì Player_Save tự thêm lúc chạy (kích thước Default Columns x Default Rows).
/// Lưu ở file riêng "account.json" (Save_Manager), KHÔNG nằm trong save của nhân vật, xoá nhân vật không mất Stash.
/// Mở bằng Stash_Object (rương trong Town) -> Stash_Panel. Ctrl + chuột trái chuyển nhanh món giữa Inventory và Stash.
/// </summary>
[DisallowMultipleComponent]
public class Stash : Grid_Item_Container
{
    // 10 x 14 khớp khung tab "Stash" (ô vuông lấp đầy panel). Save cũ 12 x 10 được nắn lại khi nạp nếu đồ vẫn nằm vừa.
    public const int DefaultColumns = 10;
    public const int DefaultRows = 14;

    private static Stash active;

    /// <summary>Stash của Player hiện tại (null nếu chưa có).</summary>
    public static Stash Active => active != null ? active : (active = FindFirstObjectByType<Stash>());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Reset() => SetDefaultSize(DefaultColumns, DefaultRows);

    protected override void Awake()
    {
        base.Awake();
        active = this;
    }

    private void OnDestroy() { if (active == this) active = null; }
}
