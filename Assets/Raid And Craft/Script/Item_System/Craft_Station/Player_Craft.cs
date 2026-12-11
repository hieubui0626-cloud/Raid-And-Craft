using UnityEngine;

/// <summary>
/// Craft/Forge mở từ Player bằng phím N (Panel_Hotkey.Craft), CHỈ ở Town hoặc trong Safe_Zone (Safe_Area).
/// Gắn lên PlayerPrefab, gán Recipe Database (bắt buộc) và Affix Database. Rời vùng an toàn thì bảng tự đóng.
/// Open Stash With Craft: mở kèm Stash (nếu Scene có Stash_Panel) để Ctrl + chuột trái đưa nguyên liệu từ Stash lên bàn.
/// Npc_Craft vẫn dùng như cũ.
/// </summary>
[DisallowMultipleComponent]
public class Player_Craft : MonoBehaviour, ICraft_Station
{
    [Header("Dữ liệu")]
    [SerializeField] private Recipe_Database recipes;
    [SerializeField] private Affix_Database affixDatabase;

    [Header("Bàn Craft/Forge")]
    [SerializeField] private string title = "Crafting";
    [SerializeField, Min(1)] private int tableColumns = 6;
    [SerializeField, Min(1)] private int tableRows = 4;
    [Tooltip("Cạnh một ô (đơn vị Canvas). 0 = theo Cell Size của Inventory_UI.")]
    [SerializeField, Min(0f)] private float cellSize = 0f;

    [Tooltip("Mở Craft thì mở kèm Stash (đóng Craft bằng phím N thì đóng luôn Stash đã mở kèm).")]
    [SerializeField] private bool openStashWithCraft = true;

    private World_Item_Picker picker;
    private bool openedStash;

    public string StationName => title;
    public Recipe_Database Recipes => recipes;
    public Affix_Database AffixDatabase => affixDatabase;
    public int TableColumns => tableColumns;
    public int TableRows => tableRows;
    public float CellSize => cellSize;

    public bool IsUsableBy(Transform player) => Safe_Area.IsSafe;

    private void Awake() => picker = GetComponent<World_Item_Picker>();

    private void Update()
    {
        Input_Manager input = Input_Manager.Instance;
        if (input == null || !input.IsPanelHotkeyPressed(Panel_Hotkey.Craft)) return;
        Toggle();
    }

    public void Toggle()
    {
        Craft_UI ui = Craft_UI.Instance;
        if (ui.IsOpen && ui.Station == (ICraft_Station)this)
        {
            ui.Close();
            if (openedStash && Stash_Panel.Instance != null) Stash_Panel.Instance.Close();
            openedStash = false;
            return;
        }
        Open();
    }

    public void Open()
    {
        if (!Safe_Area.IsSafe)
        {
            Scene_Transition.ReportMessage("Crafting is only available in Town or a safe zone.");
            return;
        }
        if (recipes == null)
        {
            Debug.LogWarning($"[{nameof(Player_Craft)}] Chưa gán Recipe Database.", this);
            return;
        }
        if (picker == null) picker = GetComponent<World_Item_Picker>();
        if (picker == null)
        {
            Debug.LogWarning($"[{nameof(Player_Craft)}] Player thiếu World_Item_Picker.", this);
            return;
        }

        Craft_UI.Instance.Open(this, picker);

        openedStash = false;
        Stash_Panel stash = Stash_Panel.Instance;
        if (openStashWithCraft && stash != null && !stash.IsOpen)
        {
            stash.OpenHere(transform);
            openedStash = stash.IsOpen;
        }
    }
}
