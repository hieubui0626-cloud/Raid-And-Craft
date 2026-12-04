using UnityEngine;

/// <summary>
/// Một tính năng của NPC (Shop, Craft, Talk...). Gắn cùng GameObject với Npc_Manager; một NPC gắn được nhiều tính năng.
/// Viết tính năng mới:
///   [DisallowMultipleComponent]
///   public class Npc_Quest : Npc_Feature
///   {
///       public override void Open(World_Item_Picker interactor) { /* mở UI của bạn */ }
///   }
/// rồi Add Component vào NPC. Bảng tương tác tự hiện thêm nút theo Option Label.
/// </summary>
[RequireComponent(typeof(Npc_Manager))]
public abstract class Npc_Feature : MonoBehaviour
{
    [Header("Nút trên bảng tương tác")]
    [Tooltip("Chữ trên nút. Để trống thì dùng tên mặc định của tính năng.")]
    [SerializeField] private string optionLabel = string.Empty;

    [Tooltip("Thứ tự nút (nhỏ đứng trước).")]
    [SerializeField] private int order = 0;

    private Npc_Manager npc;

    /// <summary>NPC chứa tính năng này. Thiếu thì tự thêm (scene cũ chỉ có Npc_Shop/Npc_Craft).</summary>
    public Npc_Manager Npc
    {
        get
        {
            if (npc == null) npc = GetComponent<Npc_Manager>();
            if (npc == null) npc = gameObject.AddComponent<Npc_Manager>();
            return npc;
        }
    }

    public string OptionLabel => string.IsNullOrWhiteSpace(optionLabel) ? DefaultLabel : optionLabel;
    public int Order => order;

    // Các UI (Shop_UI, Craft_UI...) dùng để hiện tên và tự đóng khi Player đi xa.
    public string NpcName => Npc.NpcName;
    public Vector3 Position => Npc.Position;
    public float InteractRange => Npc.InteractRange;

    /// <summary>Tên nút mặc định khi Option Label để trống.</summary>
    protected abstract string DefaultLabel { get; }

    /// <summary>False thì nút không hiện (ví dụ: chưa đủ level, quest chưa mở...).</summary>
    public virtual bool IsAvailable(World_Item_Picker interactor) => true;

    /// <summary>Mở tính năng (bảng tương tác đã đóng trước khi gọi).</summary>
    public abstract void Open(World_Item_Picker interactor);

    protected virtual void Awake()
    {
        _ = Npc; // đảm bảo có Npc_Manager ngay từ đầu để NPC bấm được
    }
}
