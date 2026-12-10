using UnityEngine;

/// <summary>
/// Tính năng Craft/Forge của NPC (gắn cùng Npc_Manager): mở Craft_UI (hai tab).
/// Gán Recipe Database (bắt buộc) và Affix Database (để Forge Roll Affix tôn trọng nhóm loại trừ).
/// Tên NPC, tầm tương tác, thẻ tên, collider nằm ở Npc_Manager.
/// </summary>
[DisallowMultipleComponent]
public class Npc_Craft : Npc_Feature, ICraft_Station
{
    private const float CloseExtraDistance = 1.5f;

    [Header("Dữ liệu")]
    [SerializeField] private Recipe_Database recipes;
    [SerializeField] private Affix_Database affixDatabase;

    [Header("Bàn Craft/Forge")]
    [Tooltip("Số cột / hàng của bàn (mỗi tab một bàn riêng).")]
    [SerializeField, Min(1)] private int tableColumns = 6;
    [SerializeField, Min(1)] private int tableRows = 4;

    [Tooltip("Cạnh một ô (đơn vị Canvas). 0 = theo Cell Size của Inventory_UI.")]
    [SerializeField, Min(0f)] private float cellSize = 0f;

    public Recipe_Database Recipes => recipes;
    public Affix_Database AffixDatabase => affixDatabase;
    public int TableColumns => tableColumns;
    public int TableRows => tableRows;
    public float CellSize => cellSize;

    public string StationName => NpcName;

    /// <summary>Còn trong tầm NPC (cộng thêm một chút) thì bảng còn mở.</summary>
    public bool IsUsableBy(Transform player)
    {
        if (player == null) return false;
        Vector3 delta = Position - player.position;
        delta.y = 0f;
        float limit = InteractRange + CloseExtraDistance;
        return delta.sqrMagnitude <= limit * limit;
    }

    protected override string DefaultLabel => "Chế tạo / Rèn";

    public override void Open(World_Item_Picker interactor)
    {
        if (interactor == null) return;
        if (recipes == null)
        {
            Debug.LogWarning($"[{nameof(Npc_Craft)}] '{name}' chưa gán Recipe Database.", this);
            return;
        }

        Craft_UI.Instance.Open(this, interactor);
    }
}
