using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Gốc của MỘT NPC: tên, tầm tương tác, model tạm, collider, thẻ tên. Chứa nhiều tính năng (Npc_Feature) trên cùng GameObject:
/// Npc_Shop, Npc_Craft, Npc_Talk... Thêm tính năng mới = viết class kế thừa Npc_Feature, không cần sửa file này.
/// Click chuột trái vào NPC: Player đi tới, đủ gần thì
/// - có 1 tính năng và bật Open Directly If Single: mở luôn tính năng đó;
/// - còn lại: hiện bảng tương tác (Npc_Interaction_UI) liệt kê các thao tác để chọn.
/// </summary>
[DisallowMultipleComponent]
public class Npc_Manager : MonoBehaviour, IWorld_Interactable
{
    [Header("NPC")]
    [SerializeField] private string npcName = "NPC";

    [Tooltip("Khoảng cách (mét) Player phải tới để tương tác; đi xa hơn một chút thì bảng đang mở tự đóng.")]
    [SerializeField, Min(0.5f)] private float interactRange = 2.5f;

    [Tooltip("Câu chào hiện trên bảng tương tác (để trống thì không hiện).")]
    [SerializeField, TextArea(1, 3)] private string greeting = string.Empty;

    [Tooltip("Chỉ có 1 tính năng thì mở thẳng, không hiện bảng chọn.")]
    [SerializeField] private bool openDirectlyIfSingle = false;

    [Header("Thẻ tên")]
    [SerializeField] private bool showLabel = true;
    [SerializeField, Min(0f)] private float labelHeight = 2.4f;
    [SerializeField, Min(1f)] private float labelSize = 5f;
    [SerializeField] private Color labelColor = new Color(1f, 0.82f, 0.5f);

    private readonly List<Npc_Feature> featureBuffer = new List<Npc_Feature>();
    private TextMeshPro label;
    private Camera cam;

    public string NpcName => npcName;
    public string Greeting => greeting;
    public Vector3 Position => transform.position;
    public float InteractRange => interactRange;

    public void Interact(World_Item_Picker interactor)
    {
        if (interactor == null) return;

        List<Npc_Feature> features = GetAvailableFeatures(interactor);
        if (features.Count == 1 && openDirectlyIfSingle)
        {
            features[0].Open(interactor);
            return;
        }

        if (features.Count == 0) Debug.LogWarning($"[{nameof(Npc_Manager)}] '{name}' chưa có tính năng nào (Npc_Shop, Npc_Craft, Npc_Talk...).", this);
        Npc_Interaction_UI.Instance.ShowMenu(this, interactor, features);
    }

    /// <summary>Hiện bảng chọn thao tác (luôn hiện, kể cả khi chỉ có 1 tính năng). Dùng cho nút "Quay lại".</summary>
    public void ShowMenu(World_Item_Picker interactor)
    {
        if (interactor == null) return;
        Npc_Interaction_UI.Instance.ShowMenu(this, interactor, GetAvailableFeatures(interactor));
    }

    /// <summary>Các tính năng đang bật và dùng được với Player này, sắp theo Order.</summary>
    public List<Npc_Feature> GetAvailableFeatures(World_Item_Picker interactor)
    {
        var result = new List<Npc_Feature>();
        GetComponents(featureBuffer);

        foreach (Npc_Feature feature in featureBuffer)
        {
            if (feature != null && feature.enabled && feature.IsAvailable(interactor)) result.Add(feature);
        }

        result.Sort((a, b) => a.Order.CompareTo(b.Order));
        return result;
    }

    private void Start()
    {
        // Collider TRƯỚC model: collider của khối tạm bị Destroy chỉ có hiệu lực cuối frame,
        // nếu kiểm tra sau sẽ tưởng đã có collider và NPC không bấm được.
        BuildCollider();
        BuildVisual();
        BuildLabel();
    }

    private void BuildVisual()
    {
        if (GetComponentInChildren<Renderer>() != null) return; // người dùng tự đặt model làm con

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

        // Cao tới thẻ tên để bấm vào chữ cũng được. Là trigger nên không cản Player/NavMesh.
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
        label.color = labelColor;
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color32(0, 0, 0, 255);
    }

    // Thẻ tên luôn quay mặt về camera.
    private void LateUpdate()
    {
        if (label == null) return;

        if (cam == null) cam = Camera.main;
        if (cam != null) label.transform.rotation = cam.transform.rotation;
    }
}
