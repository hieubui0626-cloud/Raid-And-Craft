using TMPro;
using UnityEngine;

/// <summary>
/// NPC Craft/Forge (một NPC, hai tab). Click chuột trái vào NPC, Player đi tới và mở Craft_UI.
/// Cách tạo: GameObject trong Scene, Add Component Npc_Craft, gán Recipe Database (bắt buộc) và Affix Database (để Forge Roll Affix tôn trọng nhóm loại trừ).
/// Chưa có Collider/model thì tự dựng (giống Npc_Shop).
/// </summary>
[DisallowMultipleComponent]
public class Npc_Craft : MonoBehaviour, IWorld_Interactable
{
    [Header("NPC")]
    [SerializeField] private string npcName = "Blacksmith";
    [SerializeField, Min(0.5f)] private float interactRange = 2.5f;

    [Header("Dữ liệu")]
    [SerializeField] private Recipe_Database recipes;
    [SerializeField] private Affix_Database affixDatabase;

    [Header("Bàn Craft/Forge")]
    [Tooltip("Số cột / hàng của bàn (mỗi tab một bàn riêng).")]
    [SerializeField, Min(1)] private int tableColumns = 6;
    [SerializeField, Min(1)] private int tableRows = 4;

    [Tooltip("Cạnh một ô (đơn vị Canvas). 0 = theo Cell Size của Inventory_UI.")]
    [SerializeField, Min(0f)] private float cellSize = 0f;

    [Header("Thẻ tên")]
    [SerializeField] private bool showLabel = true;
    [SerializeField, Min(0f)] private float labelHeight = 2.4f;
    [SerializeField, Min(1f)] private float labelSize = 5f;

    private TextMeshPro label;
    private Camera cam;

    public string NpcName => npcName;
    public Recipe_Database Recipes => recipes;
    public Affix_Database AffixDatabase => affixDatabase;
    public int TableColumns => tableColumns;
    public int TableRows => tableRows;
    public float CellSize => cellSize;
    public Vector3 Position => transform.position;
    public float InteractRange => interactRange;

    public void Interact(World_Item_Picker interactor)
    {
        if (interactor == null) return;
        if (recipes == null)
        {
            Debug.LogWarning($"[{nameof(Npc_Craft)}] '{name}' chưa gán Recipe Database.", this);
            return;
        }

        Craft_UI.Instance.Open(this, interactor);
    }

    private void Start()
    {
        BuildCollider();
        BuildVisual();
        BuildLabel();
    }

    private void BuildVisual()
    {
        if (GetComponentInChildren<Renderer>() != null) return;

        GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Collider primitiveCollider = capsule.GetComponent<Collider>();
        if (primitiveCollider != null) Destroy(primitiveCollider);

        capsule.name = "Placeholder_Model";
        capsule.transform.SetParent(transform, false);
        capsule.transform.localPosition = new Vector3(0f, 1f, 0f);
    }

    private void BuildCollider()
    {
        if (GetComponentInChildren<Collider>() != null) return;

        float height = (showLabel ? labelHeight : 2f) + 0.4f;
        var box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.2f, height, 1.2f);
        box.center = new Vector3(0f, height * 0.5f, 0f);
    }

    private void BuildLabel()
    {
        if (!showLabel) return;

        var labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, labelHeight, 0f);
        ((RectTransform)labelObject.transform).sizeDelta = new Vector2(8f, 1f);

        label = labelObject.AddComponent<TextMeshPro>();
        label.text = npcName;
        label.fontSize = labelSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.6f, 0.85f, 1f);
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color32(0, 0, 0, 255);
    }

    private void LateUpdate()
    {
        if (label == null) return;

        if (cam == null) cam = Camera.main;
        if (cam != null) label.transform.rotation = cam.transform.rotation;
    }
}
