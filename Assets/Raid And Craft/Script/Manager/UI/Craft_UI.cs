using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Giao diện Craft/Forge của Npc_Craft hoặc Player_Craft (ICraft_Station; hai tab, mỗi tab một bàn Craft_Table riêng). Tự dựng bằng code, không cần đặt vào Scene.
/// - Bàn lưới: click trái nhấc / thả (dùng Item_Drag_Controller như Inventory). Chỉ nhận vật phẩm có công dụng Crafting. Ctrl + chuột trái: chuyển nhanh món giữa Inventory và bàn.
/// - Danh sách kết quả lọc dần theo nội dung bàn (Craft_Filter). Còn nhiều dòng thì click một dòng để chốt.
/// - Nút Craft/Forge chỉ sáng khi trạng thái Ready (đủ nguyên liệu và Coin). Craft: thành phẩm vào Inventory. Forge: sửa món ngay trong bàn.
/// - Đóng (X, Esc, đi xa NPC): đồ trên bàn và trên con trỏ trả về Inventory.
/// </summary>
public class Craft_UI : MonoBehaviour
{
    private const float Padding = 12f;
    private const float CellGap = 1f;
    private const float MinPanelWidth = 440f;
    private const float PreviewMinWidth = 260f;
    private const float PreviewMaxWidth = 560f;
    private const int MaxResultRows = 5;
    private const float RowHeight = 26f;
    private const float ResultColumnWidth = 150f;

    private static readonly Color CellColor = new Color(1f, 1f, 1f, 0.07f);
    private static readonly Color ItemBackColor = new Color(0.12f, 0.15f, 0.22f, 0.9f);
    private static readonly Color HoverColor = new Color(1f, 1f, 1f, 0.2f);
    private static readonly Color DropOkColor = new Color(0.3f, 0.9f, 0.4f, 0.35f);
    private static readonly Color DropBadColor = new Color(0.95f, 0.2f, 0.2f, 0.35f);
    private static readonly Color TabOnColor = new Color(0.25f, 0.4f, 0.65f, 1f);
    private static readonly Color TabOffColor = new Color(0.14f, 0.17f, 0.24f, 1f);
    private static readonly Color RowColor = new Color(0.14f, 0.17f, 0.24f, 1f);
    private static readonly Color RowChosenColor = new Color(0.3f, 0.5f, 0.35f, 1f);
    private static readonly Color ButtonColor = new Color(0.2f, 0.55f, 0.3f, 1f);
    private static readonly Color ButtonOffColor = new Color(0.25f, 0.25f, 0.28f, 1f);

    private static Craft_UI instance;

    public static Craft_UI Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<Craft_UI>();
            if (instance == null) instance = new GameObject("Craft_UI").AddComponent<Craft_UI>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private Canvas canvas;
    private RectTransform panel;
    private TextMeshProUGUI titleText, coinText, infoText, messageText, actionLabel;
    private Image craftTabImage, forgeTabImage, actionImage, hoverImage, dropImage;
    private Button actionButton;
    private RectTransform gridRect, cellsRoot, itemsRoot, resultsRoot;

    private Craft_Table craftTable, forgeTable;
    private bool forgeTab;
    private bool pointerInside;
    private float cellStep = Item_UI_Metrics.DefaultCellSize;
    private bool hoverShown;
    private Vector2Int hoverOrigin;

    private ICraft_Station npc; // Npc_Craft hoặc Player_Craft

    /// <summary>Nguồn đang mở bảng (null nếu đóng).</summary>
    public ICraft_Station Station => IsOpen ? npc : null;
    private Inventory inventory;
    private Player_Wallet wallet;
    private Transform player;

    private Craft_Recipe chosenRecipe;
    private Forge_Operation chosenOperation;
    private readonly List<Craft_Recipe> craftMatches = new List<Craft_Recipe>();
    private readonly List<Forge_Operation> forgeMatches = new List<Forge_Operation>();
    private Craft_Status status;
    private Craft_Plan plan;
    private Item_Instance forgeTarget;

    // Panel xem trước nằm bên trái bảng: món đang Craft/Forge (cập nhật theo bàn) và khối "trước khi / vừa craft" để so sánh.
    private TextMeshProUGUI previewText, lowerLabel, lowerText;
    private RectTransform previewPanel;
    private string lowerString;
    private bool lowerIsForge;
    private Item_Instance lowerTarget;

    private Craft_Table Table => forgeTab ? forgeTable : craftTable;
    public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

    private void Awake()
    {
        if (instance == null) instance = this;

        craftTable = CreateTable("Craft_Table_Craft");
        forgeTable = CreateTable("Craft_Table_Forge");

        Build();
        canvas.gameObject.SetActive(false);
    }

    private Craft_Table CreateTable(string tableName)
    {
        var go = new GameObject(tableName);
        go.transform.SetParent(transform, false);
        return go.AddComponent<Craft_Table>();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    // ------------------------------------------------------------------
    // MỞ / ĐÓNG
    // ------------------------------------------------------------------

    public void Open(ICraft_Station npcCraft, World_Item_Picker interactor)
    {
        if (npcCraft == null || interactor == null) return;

        Unsubscribe();

        npc = npcCraft;
        inventory = interactor.Inventory;
        wallet = interactor.Wallet;
        player = interactor.transform;

        craftTable.TryResize(npc.TableColumns, npc.TableRows);
        forgeTable.TryResize(npc.TableColumns, npc.TableRows);

        titleText.text = npc.StationName;
        messageText.text = string.Empty;
        forgeTab = false;
        chosenRecipe = null;
        chosenOperation = null;
        lowerString = null;

        LayoutPanel();
        Subscribe();

        canvas.gameObject.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        Unsubscribe();
        Item_Drag_Controller.ReturnHeldIfAny();
        ReturnTable(craftTable);
        ReturnTable(forgeTable);

        npc = null;
        pointerInside = false;
        hoverShown = false;
        Item_Tooltip_UI.HideIfExists();
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void Subscribe()
    {
        craftTable.OnContainerChanged += HandleChanged;
        forgeTable.OnContainerChanged += HandleChanged;
        if (wallet != null) wallet.OnCoinsChanged += HandleCoinsChanged;
        if (inventory != null) inventory.OnContainerChanged += HandleChanged;
    }

    private void Unsubscribe()
    {
        if (craftTable != null) craftTable.OnContainerChanged -= HandleChanged;
        if (forgeTable != null) forgeTable.OnContainerChanged -= HandleChanged;
        if (wallet != null) wallet.OnCoinsChanged -= HandleCoinsChanged;
        if (inventory != null) inventory.OnContainerChanged -= HandleChanged;
    }

    private void HandleChanged()
    {
        if (IsOpen) Refresh();
    }

    private void HandleCoinsChanged(int coins)
    {
        if (IsOpen) Refresh();
    }

    // Trả mọi thứ trên bàn về Inventory. Kho hết chỗ thì phần đó ở lại bàn (hiện lại lần mở sau).
    private void ReturnTable(Craft_Table table)
    {
        if (table == null || inventory == null) return;

        var list = new List<Grid_Placement>();
        for (int i = 0; i < table.PlacementCount; i++) list.Add(table.GetPlacement(i));

        bool leftOver = false;
        foreach (Grid_Placement p in list)
        {
            if (p.Instance != null)
            {
                if (inventory.AddInstance(p.Instance)) table.TryRemoveInstance(p.Instance);
                else leftOver = true;
            }
            else
            {
                int left = inventory.Add(p.Item, p.Count);
                if (left < p.Count) table.TryRemove(p.Item, p.Count - left);
                if (left > 0) leftOver = true;
            }
        }

        if (leftOver) Debug.LogWarning($"[{nameof(Craft_UI)}] Inventory hết chỗ: một phần đồ ở lại bàn Craft/Forge.", this);
    }

    private void Update()
    {
        if (!IsOpen) return;

        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool gone = npc == null || (npc is Object o && o == null) || player == null || !npc.IsUsableBy(player);

        if (escape || gone)
        {
            Close();
            return;
        }

        if (npc.CellSize <= 0f && !Mathf.Approximately(Item_UI_Metrics.CellSize, cellStep))
        {
            LayoutPanel();
            Refresh();
        }

        UpdateHover();
    }

    // ------------------------------------------------------------------
    // LỌC + HIỂN THỊ
    // ------------------------------------------------------------------

    private void SetTab(bool forge)
    {
        if (forgeTab == forge) return;

        if (Item_Drag_Controller.IsHoldingItem) return; // đang cầm đồ thì chưa đổi tab, tránh thả nhầm bàn
        forgeTab = forge;
        chosenRecipe = null;
        chosenOperation = null;
        messageText.text = string.Empty;
        hoverShown = false;
        Item_Tooltip_UI.HideIfExists();
        LayoutPanel();
        Refresh();
    }

    private void Refresh()
    {
        if (!IsOpen || npc == null) return;

        int coins = wallet != null ? wallet.Coins : 0;
        coinText.text = "Coin: " + (wallet != null ? Player_Wallet.FormatCoins(coins) : "0");
        craftTabImage.color = forgeTab ? TabOffColor : TabOnColor;
        forgeTabImage.color = forgeTab ? TabOnColor : TabOffColor;

        Craft_Inputs inputs = Craft_Inputs.From(Table);
        forgeTarget = inputs.Equipment;
        plan = null;
        Item_Instance preview = null;

        if (forgeTab)
        {
            Craft_Filter.FilterForge(inputs, npc.Recipes.ForgeOperations, npc.AffixDatabase, npc.Recipes.CraftRecipes, forgeMatches);
            if (chosenOperation != null && !forgeMatches.Contains(chosenOperation)) chosenOperation = null;
            status = Craft_Filter.EvaluateForge(forgeMatches, inputs, npc.AffixDatabase, npc.Recipes.CraftRecipes, coins, chosenOperation, out Forge_Operation selected, out plan);
            BuildResultRows(forgeMatches.Count, i => forgeMatches[i].DisplayName,
                i => forgeMatches[i] == (chosenOperation != null ? chosenOperation : (forgeMatches.Count == 1 ? forgeMatches[0] : null)),
                i => { chosenOperation = forgeMatches[i]; Refresh(); });
            infoText.text = Describe(selected != null ? selected.DisplayName : null, selected != null ? selected.CoinCost : 0, inputs)
                          + (selected != null && forgeTarget != null ? "\n" + ForgeRequirementsText(selected, inputs, forgeTarget) : string.Empty);
            preview = forgeTarget;
        }
        else
        {
            Craft_Filter.FilterCraft(inputs, npc.Recipes.CraftRecipes, craftMatches);
            if (inputs.Blueprint == null) craftMatches.Clear(); // Craft bắt đầu từ Blueprint: chưa có thì chưa có kết quả, không đoán món
            if (chosenRecipe != null && !craftMatches.Contains(chosenRecipe)) chosenRecipe = null;
            if (chosenRecipe == null && craftMatches.Count > 1) chosenRecipe = craftMatches[0]; // trùng Blueprint: lấy dòng đầu, không bắt người chơi chọn
            status = Craft_Filter.EvaluateCraft(craftMatches, inputs, coins, chosenRecipe, out Craft_Recipe selected, out plan);
            infoText.text = Describe(selected != null ? RecipeName(selected) : null, selected != null ? selected.CoinCost : 0, inputs)
                          + (selected != null ? "\n" + RequirementsText(selected, inputs) : string.Empty);

            if (selected != null && selected.Result != null)
            {
                preview = Item_Instance.Create(selected.Result);
                preview.Tier = plan != null ? plan.Tier : 1;
            }
        }

        bool ready = status == Craft_Status.Ready;
        actionButton.interactable = ready;
        actionImage.color = ready ? ButtonColor : ButtonOffColor;
        actionLabel.text = forgeTab ? "Forge" : "Craft";

        RebuildItems();
        UpdatePreview(preview);
        hoverShown = false;
    }

    // ------------------------------------------------------------------
    // PANEL XEM TRƯỚC
    // ------------------------------------------------------------------

    // Lấy đúng chữ tooltip của món (dùng chung Item_Tooltip_UI nên luôn khớp tooltip khi rê chuột), rồi ẩn tooltip nổi.
    private static string TooltipText(Item_Instance instance)
    {
        if (instance == null) return string.Empty;

        Item_Tooltip_UI tip = Item_Tooltip_UI.Instance;
        tip.Show(instance, null, true);
        TextMeshProUGUI tmp = tip.GetComponentInChildren<TextMeshProUGUI>(true);
        string result = tmp != null ? tmp.text : string.Empty;
        tip.Hide();
        return result;
    }

    private void UpdatePreview(Item_Instance preview)
    {
        // Khối so sánh chỉ giữ khi vẫn đang ở cùng tab và (Forge) cùng món.
        if (lowerString != null && (lowerIsForge != forgeTab || (forgeTab && lowerTarget != forgeTarget))) lowerString = null;

        if (preview != null)
        {
            string note = forgeTab ? string.Empty : "\n<size=80%><color=#8FA8C8>Base values shown; rolled when crafted.</color></size>";
            previewText.text = "<size=80%><color=#8FA8C8>" + (forgeTab ? "ITEM ON TABLE" : "CRAFT RESULT") + "</color></size>\n" + TooltipText(preview) + note;
        }
        else
        {
            previewText.text = "<color=#8FA8C8>" + (forgeTab ? "Place equipment on the table to see its stats."
                                                              : "Place a Blueprint to preview the result.") + "</color>";
        }

        bool hasLower = lowerString != null;
        lowerLabel.gameObject.SetActive(hasLower);
        lowerText.gameObject.SetActive(hasLower);
        if (hasLower)
        {
            lowerLabel.text = lowerIsForge ? "BEFORE LAST FORGE" : "LAST CRAFTED";
            lowerText.text = "<alpha=#B0>" + lowerString;
        }

        LayoutPreview(hasLower);
    }

    // Rộng theo dòng dài nhất, cao theo nội dung: hai khối xếp nối nhau từ trên xuống, không đè lên nhau.
    private void LayoutPreview(bool hasLower)
    {
        float textWidth = previewText.GetPreferredValues(previewText.text, 10000f, 0f).x;
        if (hasLower) textWidth = Mathf.Max(textWidth, lowerText.GetPreferredValues(lowerText.text, 10000f, 0f).x);

        float width = Mathf.Clamp(textWidth + Padding * 2f + 8f, PreviewMinWidth, PreviewMaxWidth);
        float inner = width - Padding * 2f;

        float y = Padding;
        float h1 = previewText.GetPreferredValues(previewText.text, inner, 0f).y;
        SetBlock(previewText.rectTransform, y, h1);
        y += h1;

        if (hasLower)
        {
            y += 12f;
            SetBlock(lowerLabel.rectTransform, y, 20f);
            y += 22f;

            float h2 = lowerText.GetPreferredValues(lowerText.text, inner, 0f).y;
            SetBlock(lowerText.rectTransform, y, h2);
            y += h2;
        }

        previewPanel.sizeDelta = new Vector2(width, y + Padding);
    }

    private static void SetBlock(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(Padding, -(top + height));
        rect.offsetMax = new Vector2(-Padding, -top);
    }

    // Mỗi dòng Requirements của công thức: tên họ nguyên liệu, số đang có trên bàn / số cần (xanh khi đủ, đỏ khi thiếu).
    private static string RequirementsText(Craft_Recipe recipe, Craft_Inputs inputs)
    {
        var sb = new System.Text.StringBuilder();
        foreach (Craft_Recipe.Material_Requirement r in recipe.Requirements)
        {
            int have = 0;
            if (r.family != null)
            {
                foreach (Material_Stack m in inputs.Materials)
                {
                    if (r.family.Contains(m.material)) have += m.count;
                }
            }

            string familyName = FamilyName(r.family);
            sb.Append("<color=").Append(have >= r.count ? "#7FE08A" : "#FF6B6B").Append('>')
              .Append(familyName).Append(": ").Append(have).Append(" / ").Append(r.count)
              .Append("</color>\n");
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static string FamilyName(Material_Family family)
    {
        return family != null ? family.name.Replace("_Material_Family", string.Empty).Replace("_Family", string.Empty).Replace('_', ' ') : "?";
    }

    // Yêu cầu nguyên liệu của thao tác Forge đang chọn.
    // Nâng Tier: họ và số lượng theo công thức của món, chỉ tính Material có Tier cao hơn món.
    // Thao tác khác: số đơn vị Material (đúng vai trò, Tier không thấp hơn món).
    private string ForgeRequirementsText(Forge_Operation op, Craft_Inputs inputs, Item_Instance item)
    {
        if (!op.NeedsMaterial) return "<color=#8FA8C8>No materials needed.</color>";

        var sb = new System.Text.StringBuilder();

        if (op.Type == Forge_Operation_Type.RaiseTier)
        {
            Craft_Recipe recipe = Craft_Filter.FindRecipeFor(item.Base, npc.Recipes.CraftRecipes);
            if (recipe == null) return "<color=#FF6B6B>This item has no recipe, so it cannot be raised.</color>";

            foreach (Craft_Recipe.Material_Requirement r in recipe.Requirements)
            {
                int have = 0;
                if (r.family != null)
                {
                    foreach (Material_Stack m in inputs.Materials)
                    {
                        if (m.material.RarityTier > item.Tier && r.family.Contains(m.material)) have += m.count;
                    }
                }

                sb.Append("<color=").Append(have >= r.count ? "#7FE08A" : "#FF6B6B").Append('>')
                  .Append(FamilyName(r.family)).Append(" (Tier > ").Append(item.Tier).Append("): ").Append(have).Append(" / ").Append(r.count)
                  .Append("</color>\n");
            }

            return sb.ToString().TrimEnd('\n');
        }

        int owned = 0;
        foreach (Material_Stack m in inputs.Materials)
        {
            if (m.material.HasRole(op.RequiredRole) && m.material.RarityTier >= item.Tier) owned += m.count;
        }

        sb.Append("<color=").Append(owned >= op.MaterialCount ? "#7FE08A" : "#FF6B6B").Append('>')
          .Append(op.RequiredRole).Append(" material (Tier >= ").Append(item.Tier).Append("): ").Append(owned).Append(" / ").Append(op.MaterialCount)
          .Append("</color>");
        return sb.ToString();
    }

    private static int MaxRequirementLines(Recipe_Database database)
    {
        int max = 1;
        if (database == null) return max;
        foreach (Craft_Recipe recipe in database.CraftRecipes)
        {
            if (recipe != null && recipe.Requirements.Count > max) max = recipe.Requirements.Count;
        }
        return max;
    }

    private static string RecipeName(Craft_Recipe recipe)
    {
        return recipe.Result != null ? recipe.Result.DisplayName : recipe.name;
    }

    private string Describe(string selectedName, int cost, Craft_Inputs inputs)
    {
        switch (status)
        {
            case Craft_Status.NoResult:
                if (inputs.Conflict) return "<color=#FF6B6B>Table has items that cannot be used here.</color>";
                if (forgeTab && Craft_Filter.HasLowerTierMaterial(inputs)) return "<color=#FF6B6B>Materials of a lower Tier than the item cannot be used on it.</color>";
                return forgeTab ? "Place ONE piece of equipment and the materials for an operation."
                                : "Place a Blueprint to see what it needs.";
            case Craft_Status.Multiple:
                return "Several operations match. Click one on the right to choose.";
            case Craft_Status.NeedMaterials:
                return "<color=#FF6B6B>Not enough materials for " + selectedName + ".</color>";
            case Craft_Status.NeedCoin:
                return "<color=#FF6B6B>Not enough Coin (" + cost + " needed).</color>";
            case Craft_Status.InfluNotAllowed:
                string slot = forgeTarget != null ? Influ_Text.Humanize(forgeTarget.Base.EquipSlot.ToString()) : "this item";
                return "<color=#FF6B6B>This Influ cannot be applied to " + slot + ".</color>";
            default:
                string tier = plan != null ? "  |  Tier " + plan.Tier : string.Empty;
                return "<color=#7FE08A>" + selectedName + tier + "  |  Cost " + cost + " Coin</color>";
        }
    }

    private void BuildResultRows(int count, System.Func<int, string> label, System.Func<int, bool> isChosen, System.Action<int> onClick)
    {
        foreach (Transform child in resultsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        int shown = Mathf.Min(count, MaxResultRows);
        for (int i = 0; i < shown; i++)
        {
            int index = i;
            var go = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(resultsRoot, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, -(i + 1) * (RowHeight + 2f));
            rect.offsetMax = new Vector2(0f, -i * (RowHeight + 2f));

            var image = go.GetComponent<Image>();
            image.color = isChosen(i) ? RowChosenColor : RowColor;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick(index));

            TextMeshProUGUI text = UI_Builder.CreateText("Label", go.transform, 16f, TextAlignmentOptions.MidlineLeft);
            text.text = label(i);
            // Chỉ thụt hai bên: dòng chỉ cao 26, thụt cả trên/dưới làm ô chữ thấp hơn một dòng nên chữ biến mất.
            var textRect = (RectTransform)text.transform;
            UI_Builder.Stretch(textRect);
            textRect.offsetMin = new Vector2(6f, 0f);
            textRect.offsetMax = new Vector2(-6f, 0f);
        }

        if (count > shown)
        {
            // Quá nhiều dòng: nhắc thu hẹp bằng cách bỏ bớt đồ trên bàn.
            TextMeshProUGUI more = UI_Builder.CreateText("More", resultsRoot, 16f, TextAlignmentOptions.MidlineLeft);
            more.text = "+" + (count - shown) + " more";
            var r = (RectTransform)more.transform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.offsetMin = new Vector2(8f, -(shown + 1) * (RowHeight + 2f));
            r.offsetMax = new Vector2(0f, -shown * (RowHeight + 2f));
        }
    }

    // ------------------------------------------------------------------
    // THỰC THI
    // ------------------------------------------------------------------

    private void Execute()
    {
        if (status != Craft_Status.Ready || plan == null || wallet == null || inventory == null) return;

        Craft_Result result;
        string doneName;
        string beforeString = forgeTab ? TooltipText(forgeTarget) : null;

        if (forgeTab)
        {
            if (forgeTarget == null) return;
            doneName = plan.Operation.DisplayName;
            result = Craft_Service.TryForge(plan, forgeTarget, Table, wallet, npc.AffixDatabase, new System.Random());
        }
        else
        {
            doneName = RecipeName(plan.Recipe);
            result = Craft_Service.TryCraft(plan, Table, inventory, wallet, new System.Random());
        }

        if (result.Success)
        {
            string tier = result.Item != null ? " (Tier " + result.Item.Tier + ")" : string.Empty;
            ShowMessage(doneName + " succeeded" + tier + (forgeTab ? "." : ". Item added to Inventory."), true);

            lowerIsForge = forgeTab;
            lowerTarget = forgeTab ? forgeTarget : null;
            lowerString = forgeTab ? beforeString : TooltipText(result.Item);
        }
        else
        {
            ShowMessage(ErrorText(result.Error), false);
        }

        Refresh();
    }

    private static string ErrorText(Craft_Error error)
    {
        switch (error)
        {
            case Craft_Error.NotEnoughCoin: return "Not enough Coin.";
            case Craft_Error.MissingItems: return "Missing items on the table.";
            case Craft_Error.NoSpace: return "Inventory is full.";
            case Craft_Error.RollFailed: return "Nothing to roll with these materials.";
            case Craft_Error.InfluNotAllowed: return "This Influ cannot be applied to this item slot.";
            default: return "Cannot do that. Nothing changed.";
        }
    }

    private void ShowMessage(string message, bool good)
    {
        messageText.text = "<color=" + (good ? "#7FE08A" : "#FF6B6B") + ">" + message + "</color>";
    }

    // ------------------------------------------------------------------
    // LƯỚI BÀN: HOVER / CLICK
    // ------------------------------------------------------------------

    private void UpdateHover()
    {
        if (!pointerInside || Mouse.current == null || !TryGetGridPixel(Mouse.current.position.ReadValue(), out Vector2 gridPixel))
        {
            HideHover();
            dropImage.gameObject.SetActive(false);
            return;
        }

        if (Item_Drag_Controller.IsHoldingItem)
        {
            HideHover();
            Grid_Placement held = Item_Drag_Controller.Instance.Held;
            Vector2Int origin = GetDropOrigin(held, gridPixel);
            PlaceRect(dropImage.rectTransform, origin, held.Size);
            dropImage.color = CanPlace(held) && Table.CanDrop(held, origin) ? DropOkColor : DropBadColor;
            dropImage.gameObject.SetActive(true);
            return;
        }

        dropImage.gameObject.SetActive(false);

        if (Table.TryGetPlacementAt(CellAt(gridPixel), out Grid_Placement placement))
        {
            if (hoverShown && hoverOrigin == placement.Origin) return;

            hoverShown = true;
            hoverOrigin = placement.Origin;
            PlaceRect(hoverImage.rectTransform, placement.Origin, placement.Size);
            hoverImage.gameObject.SetActive(true);
            Item_Tooltip_UI.Instance.Show(placement);
        }
        else
        {
            HideHover();
        }
    }

    private void HideHover()
    {
        if (!hoverShown && !hoverImage.gameObject.activeSelf) return;

        hoverShown = false;
        hoverImage.gameObject.SetActive(false);
        Item_Tooltip_UI.HideIfExists();
    }

    private static bool CanPlace(Grid_Placement held)
    {
        return !held.IsEmpty && held.Item.CanBeUsedFor(Item_Usage.Crafting);
    }

    private void HandleClick(PointerEventData eventData)
    {
        if (!TryGetGridPixel(eventData.position, out Vector2 gridPixel)) return;

        Item_Drag_Controller drag = Item_Drag_Controller.Instance;

        if (!drag.Held.IsEmpty)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            Grid_Placement held = drag.Held;
            if (!CanPlace(held))
            {
                ShowMessage("This item cannot be used here.", false);
                return;
            }

            if (Table.TryDrop(held, GetDropOrigin(held, gridPixel), out Grid_Placement leftover)) drag.SetHeld(leftover);
            return;
        }

        Vector2Int cell = CellAt(gridPixel);
        if (!Table.TryGetPlacementAt(cell, out Grid_Placement placement)) return;

        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (CtrlHeld)
        {
            // Ctrl + chuột trái: trả thẳng về Inventory.
            ReturnPlacementToInventory(placement);
            Item_Tooltip_UI.HideIfExists();
            return;
        }

        if (Table.TryRemoveAt(cell, out Grid_Placement removed))
        {
            Item_Tooltip_UI.HideIfExists();
            drag.SetHeld(removed);
        }
    }

    private void ReturnPlacementToInventory(Grid_Placement placement)
    {
        if (inventory == null) return;

        if (placement.Instance != null)
        {
            if (inventory.AddInstance(placement.Instance)) Table.TryRemoveInstance(placement.Instance);
            else ShowMessage("Inventory is full.", false);
        }
        else
        {
            int left = inventory.Add(placement.Item, placement.Count);
            if (left < placement.Count) Table.TryRemove(placement.Item, placement.Count - left);
            if (left > 0) ShowMessage("Inventory is full.", false);
        }
    }

    // ------------------------------------------------------------------
    // CTRL + CLICK TỪ INVENTORY
    // ------------------------------------------------------------------

    /// <summary>Đang giữ Ctrl (phím tắt chuyển nhanh đồ: Inventory -> bàn, bàn -> Inventory, mặc đồ).</summary>
    public static bool CtrlHeld => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;

    /// <summary>
    /// Save dùng: đồ đang nằm trên hai bàn Craft/Forge (đã rời Inventory, không lưu thì mất khi thoát lúc đang mở bảng).
    /// Không tự tạo UI.
    /// </summary>
    public static void CollectTableItems(List<Grid_Placement> result)
    {
        if (instance == null) return;

        AddTablePlacements(instance.craftTable, result);
        AddTablePlacements(instance.forgeTable, result);
    }

    /// <summary>Nạp save xong: bỏ đồ còn trên bàn (bản save đã chứa đủ vật phẩm), tránh nhân đôi.</summary>
    public static void DiscardTablesIfAny()
    {
        if (instance == null) return;

        if (instance.craftTable != null) instance.craftTable.ClearAll();
        if (instance.forgeTable != null) instance.forgeTable.ClearAll();
    }

    private static void AddTablePlacements(Craft_Table table, List<Grid_Placement> result)
    {
        if (table == null) return;

        for (int i = 0; i < table.PlacementCount; i++) result.Add(table.GetPlacement(i));
    }

    /// <summary>Bảng Craft/Forge đang mở (không tự tạo UI).</summary>
    public static bool IsShowing => instance != null && instance.IsOpen;

    /// <summary>
    /// Chuyển nhanh một chồng/món từ Inventory sang bàn của tab đang mở nếu phù hợp:
    /// tab Craft nhận Blueprint và nguyên liệu; tab Forge nhận đúng MỘT món trang bị và nguyên liệu.
    /// False nếu không phù hợp hoặc bàn hết chỗ (có báo lý do trên bảng); khi đó người gọi có thể làm việc khác (mặc đồ...).
    /// </summary>
    public bool TryQuickAdd(Grid_Placement placement) => TryQuickAddFrom(inventory, placement);

    /// <summary>
    /// Ctrl + chuột trái từ một kho bất kỳ (Inventory, Stash): món phù hợp tab hiện tại thì lên bàn.
    /// False = món không dùng được ở tab này (để nơi gọi xử lý tiếp).
    /// </summary>
    public bool TryQuickAddFrom(IItem_Container source, Grid_Placement placement)
    {
        if (!IsOpen || source == null || placement.IsEmpty) return false;
        if (!SuitsTable(placement.Item)) return false;
        if (ForgeHasEquipment(placement.Item)) return true; // đã báo lỗi, coi như đã xử lý

        if (placement.Instance != null)
        {
            if (!Table.CanAddInstance(placement.Instance))
            {
                ShowMessage("The table is full.", false);
                return true;
            }

            if (source.TryRemoveInstance(placement.Instance) && !Table.AddInstance(placement.Instance)) source.AddInstance(placement.Instance);
            return true;
        }

        int left = Table.Add(placement.Item, placement.Count);
        int moved = placement.Count - left;
        if (moved > 0) source.TryRemove(placement.Item, moved);
        if (left > 0) ShowMessage("The table is full.", false);
        return true;
    }

    /// <summary>
    /// Đưa tối đa count món xếp chồng lên bàn (dùng cho Stash đặc biệt, không phải IItem_Container).
    /// Trả về số đã lên bàn; -1 nếu món không dùng được ở tab hiện tại.
    /// </summary>
    public int AddToTable(Item_Data item, int count)
    {
        if (!IsOpen || item == null || count <= 0 || item.UsesInstance) return -1;
        if (!SuitsTable(item) || ForgeHasEquipment(item)) return -1;

        int left = Table.Add(item, count);
        if (left > 0) ShowMessage("The table is full.", false);
        return count - left;
    }

    // Món có hợp tab hiện tại không (Craft: nguyên liệu + Blueprint; Forge: nguyên liệu + trang bị).
    private bool SuitsTable(Item_Data item)
    {
        if (item == null || !item.CanBeUsedFor(Item_Usage.Crafting)) return false;
        return forgeTab
            ? item is Material_Item_Data || item is Equippable_Item_Data
            : item is Material_Item_Data || item is Blueprint_Item_Data;
    }

    // Bàn Forge chỉ nhận một trang bị: đã có thì báo lỗi.
    private bool ForgeHasEquipment(Item_Data item)
    {
        if (!forgeTab || !(item is Equippable_Item_Data) || Craft_Inputs.From(Table).Equipment == null) return false;
        ShowMessage("Only one piece of equipment on the Forge table.", false);
        return true;
    }

    private bool TryGetGridPixel(Vector2 screenPosition, out Vector2 gridPixel)
    {
        gridPixel = default;
        if (gridRect == null) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gridRect, screenPosition, null, out Vector2 local)) return false;

        gridPixel = new Vector2(local.x, -local.y);
        return true;
    }

    private Vector2Int CellAt(Vector2 gridPixel)
    {
        return new Vector2Int(Mathf.FloorToInt(gridPixel.x / cellStep), Mathf.FloorToInt(gridPixel.y / cellStep));
    }

    private Vector2Int GetDropOrigin(Grid_Placement held, Vector2 gridPixel)
    {
        Vector2 topLeft = gridPixel - (Vector2)held.Size * cellStep * 0.5f;
        var origin = new Vector2Int(Mathf.RoundToInt(topLeft.x / cellStep), Mathf.RoundToInt(topLeft.y / cellStep));
        origin.x = Mathf.Clamp(origin.x, 0, Mathf.Max(0, Table.Width - held.Size.x));
        origin.y = Mathf.Clamp(origin.y, 0, Mathf.Max(0, Table.Height - held.Size.y));
        return origin;
    }

    private void PlaceRect(RectTransform rect, Vector2Int origin, Vector2Int size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(origin.x * cellStep + CellGap * 0.5f, -(origin.y * cellStep + CellGap * 0.5f));
        rect.sizeDelta = new Vector2(size.x * cellStep - CellGap, size.y * cellStep - CellGap);
    }

    // ------------------------------------------------------------------
    // DỰNG LƯỚI
    // ------------------------------------------------------------------

    // Cỡ ô chốt lúc dựng; đặt lại bố cục khi mở hoặc khi Inventory_UI đổi cỡ ô.
    private void LayoutPanel()
    {
        cellStep = npc != null && npc.CellSize > 0f ? npc.CellSize : Item_UI_Metrics.CellSize;

        float gridW = npc.TableColumns * cellStep;
        float gridH = npc.TableRows * cellStep;
        // Tab Forge: các nút chọn thao tác nằm bên PHẢI lưới. Tab Craft: Blueprint quyết định món ra nên không có danh sách.
        float width = forgeTab
            ? gridW + ResultColumnWidth + Padding * 3f
            : Mathf.Max(MinPanelWidth, gridW + Padding * 2f);

        // Từ trên xuống: tiêu đề + tab + coin, lưới (kèm cột nút ở tab Forge), thông tin, nút, thông báo.
        float gridTop = 128f;
        resultsRoot.gameObject.SetActive(forgeTab);
        float infoTop = gridTop + gridH + 12f;
        float infoH = 46f + MaxRequirementLines(npc.Recipes) * 24f;
        float buttonTop = infoTop + infoH + 4f;
        float messageTop = buttonTop + 48f;

        panel.sizeDelta = new Vector2(width, messageTop + 34f);

        gridRect.anchoredPosition = new Vector2(Padding, -gridTop);
        SetTopRect(resultsRoot, Padding + gridW + Padding, Padding, gridH, gridTop);
        SetTopRect((RectTransform)infoText.transform, Padding, Padding, infoH, infoTop);
        SetTopRect((RectTransform)actionButton.transform, Padding, Padding, 40f, buttonTop);
        SetTopRect((RectTransform)messageText.transform, Padding, Padding, 28f, messageTop);

        RebuildGrid();
    }

    private void RebuildGrid()
    {
        int columns = Table.Width;
        int rows = Table.Height;
        gridRect.sizeDelta = new Vector2(columns * cellStep, rows * cellStep);

        foreach (Transform child in cellsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var cell = new GameObject("Cell", typeof(RectTransform), typeof(Image));
                cell.transform.SetParent(cellsRoot, false);
                var image = cell.GetComponent<Image>();
                image.color = CellColor;
                image.raycastTarget = false;
                PlaceRect(image.rectTransform, new Vector2Int(x, y), Vector2Int.one);
            }
        }

        RebuildItems();
    }

    private void RebuildItems()
    {
        foreach (Transform child in itemsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        for (int i = 0; i < Table.PlacementCount; i++) CreateItemView(Table.GetPlacement(i));
    }

    private void CreateItemView(Grid_Placement placement)
    {
        if (placement.IsEmpty) return;

        var go = new GameObject(placement.Item.name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(itemsRoot, false);

        var back = go.GetComponent<Image>();
        back.color = ItemBackColor;
        back.raycastTarget = false;
        PlaceRect(back.rectTransform, placement.Origin, placement.Size);

        if (placement.Item.Icon != null)
        {
            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(go.transform, false);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = placement.Item.Icon;
            icon.raycastTarget = false;
            UI_Builder.Stretch((RectTransform)iconObject.transform);
        }
        else
        {
            TextMeshProUGUI label = UI_Builder.CreateText("Name", go.transform, 13f, TextAlignmentOptions.Center);
            label.text = placement.Item.DisplayName;
            UI_Builder.Stretch((RectTransform)label.transform, 2f);
        }

        if (placement.Count > 1)
        {
            TextMeshProUGUI count = UI_Builder.CreateText("Count", go.transform, 16f, TextAlignmentOptions.BottomRight);
            count.text = placement.Count.ToString();
            count.fontStyle = FontStyles.Bold;
            UI_Builder.Stretch((RectTransform)count.transform, 3f);
        }
    }

    // ------------------------------------------------------------------
    // DỰNG GIAO DIỆN
    // ------------------------------------------------------------------

    private void Build()
    {
        canvas = UI_Builder.CreateOverlayCanvas("Craft_Canvas", transform, 80, true, true);

        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(canvas.transform, false);
        panel = (RectTransform)panelObject.transform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.anchoredPosition = new Vector2(-20f, 0f);
        panelObject.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.09f, 0.96f);
        panelObject.AddComponent<UI_Draggable_Panel>();

        BuildPreviewPanel();

        titleText = UI_Builder.CreateText("Title", panel, 26f, TextAlignmentOptions.MidlineLeft, true);
        titleText.fontStyle = FontStyles.Bold;
        SetTopRect((RectTransform)titleText.transform, Padding, 56f, 44f, 8f);

        CreateButton("Close", panel, new Color(0.6f, 0.2f, 0.2f, 1f), "X", Close, out _, out RectTransform closeRect);
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-10f, -10f);
        closeRect.sizeDelta = new Vector2(36f, 36f);

        // Hai tab.
        CreateButton("Tab_Craft", panel, TabOnColor, "Craft", () => SetTab(false), out craftTabImage, out RectTransform craftRect);
        craftRect.anchorMin = craftRect.anchorMax = new Vector2(0f, 1f);
        craftRect.pivot = new Vector2(0f, 1f);
        craftRect.anchoredPosition = new Vector2(Padding, -54f);
        craftRect.sizeDelta = new Vector2(110f, 32f);

        CreateButton("Tab_Forge", panel, TabOffColor, "Forge", () => SetTab(true), out forgeTabImage, out RectTransform forgeRect);
        forgeRect.anchorMin = forgeRect.anchorMax = new Vector2(0f, 1f);
        forgeRect.pivot = new Vector2(0f, 1f);
        forgeRect.anchoredPosition = new Vector2(Padding + 118f, -54f);
        forgeRect.sizeDelta = new Vector2(110f, 32f);

        coinText = UI_Builder.CreateText("Coin", panel, 20f, TextAlignmentOptions.MidlineLeft, true);
        coinText.color = new Color(1f, 0.82f, 0.5f);
        SetTopRect((RectTransform)coinText.transform, Padding, Padding, 28f, 92f);

        // Lưới bàn.
        var gridObject = new GameObject("Table_Grid", typeof(RectTransform));
        gridObject.transform.SetParent(panel, false);
        gridRect = (RectTransform)gridObject.transform;
        gridRect.anchorMin = gridRect.anchorMax = new Vector2(0f, 1f);
        gridRect.pivot = new Vector2(0f, 1f);

        cellsRoot = UI_Builder.CreateStretchedChild("Cells", gridRect);
        itemsRoot = UI_Builder.CreateStretchedChild("Items", gridRect);

        hoverImage = CreateOverlay("Hover", HoverColor);
        dropImage = CreateOverlay("Drop_Preview", DropOkColor);

        RectTransform hit = UI_Builder.CreateStretchedChild("Hit_Area", gridRect);
        var hitImage = hit.gameObject.AddComponent<Image>();
        hitImage.color = new Color(1f, 1f, 1f, 0.004f);
        hitImage.raycastTarget = true;
        var relay = hit.gameObject.AddComponent<UI_Pointer_Relay>();
        relay.OnClick += HandleClick;
        relay.OnEnter += () => pointerInside = true;
        relay.OnExit += () =>
        {
            pointerInside = false;
            HideHover();
            dropImage.gameObject.SetActive(false);
        };

        // Danh sách kết quả.
        var resultsObject = new GameObject("Results", typeof(RectTransform));
        resultsObject.transform.SetParent(panel, false);
        resultsRoot = (RectTransform)resultsObject.transform;

        infoText = UI_Builder.CreateText("Info", panel, 18f, TextAlignmentOptions.TopLeft, true);

        CreateButton("Action", panel, ButtonOffColor, "Craft", Execute, out actionImage, out RectTransform actionRect);
        actionButton = actionRect.GetComponent<Button>();
        actionLabel = actionRect.GetComponentInChildren<TextMeshProUGUI>();

        messageText = UI_Builder.CreateText("Message", panel, 18f, TextAlignmentOptions.MidlineLeft, true);
    }

    // Panel xem trước: con của bảng chính (kéo bảng thì đi theo), dán sát mép trái, cao bằng bảng.
    private void BuildPreviewPanel()
    {
        var go = new GameObject("Preview_Panel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(panel, false);
        go.transform.SetAsFirstSibling();

        previewPanel = (RectTransform)go.transform;
        previewPanel.anchorMin = previewPanel.anchorMax = new Vector2(0f, 1f); // dán góc trên-trái của bảng, cao theo nội dung
        previewPanel.pivot = new Vector2(1f, 1f);
        previewPanel.anchoredPosition = new Vector2(-6f, 0f);
        previewPanel.sizeDelta = new Vector2(PreviewMinWidth, 100f);
        go.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.09f, 0.96f);

        previewText = UI_Builder.CreateText("Preview_Text", previewPanel, 18f, TextAlignmentOptions.Center, true);

        lowerLabel = UI_Builder.CreateText("Lower_Label", previewPanel, 14f, TextAlignmentOptions.Center, true);
        lowerLabel.color = new Color(0.56f, 0.66f, 0.78f);

        lowerText = UI_Builder.CreateText("Lower_Text", previewPanel, 18f, TextAlignmentOptions.Center, true);

        lowerLabel.gameObject.SetActive(false);
        lowerText.gameObject.SetActive(false);
    }

    private Image CreateOverlay(string objectName, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(gridRect, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        go.SetActive(false);
        return image;
    }

    private static void CreateButton(string objectName, Transform parent, Color color, string text, UnityEngine.Events.UnityAction onClick,
        out Image image, out RectTransform rect)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        rect = (RectTransform)go.transform;
        image = go.GetComponent<Image>();
        image.color = color;
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        TextMeshProUGUI label = UI_Builder.CreateText("Label", go.transform, 20f, TextAlignmentOptions.Center);
        label.text = text;
        UI_Builder.Stretch((RectTransform)label.transform);
    }

    private static void SetTopRect(RectTransform rect, float left, float right, float height, float top)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
