using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Bảng tương tác NPC: tiêu đề (tên NPC), một đoạn chữ (câu chào / thoại) và danh sách nút thao tác.
/// - ShowMenu: mỗi Npc_Feature của NPC một nút (Cửa hàng, Chế tạo / Rèn, Nói chuyện...). Bấm nút: đóng bảng rồi mở tính năng.
/// - Show: hiện chữ + nút tuỳ ý (Npc_Talk dùng để chạy thoại; tính năng khác dùng lại được).
/// Đóng: nút X, Esc, hoặc Player đi xa NPC. Tự dựng giao diện bằng code, không cần đặt vào Scene.
/// </summary>
public class Npc_Interaction_UI : MonoBehaviour
{
    private const float PanelWidth = 380f;
    private const float ButtonHeight = 46f;
    private const float CloseExtraDistance = 1.5f;

    private static readonly Color PanelColor = new Color(0.05f, 0.06f, 0.09f, 0.96f);
    private static readonly Color ButtonColor = new Color(0.16f, 0.2f, 0.28f, 1f);
    private static readonly Color ButtonHoverColor = new Color(0.26f, 0.32f, 0.45f, 1f);

    /// <summary>Một nút trên bảng.</summary>
    public readonly struct Option
    {
        public readonly string Label;
        public readonly Action OnSelect;

        public Option(string label, Action onSelect)
        {
            Label = label;
            OnSelect = onSelect;
        }
    }

    private static Npc_Interaction_UI instance;

    public static Npc_Interaction_UI Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<Npc_Interaction_UI>();
            if (instance == null) instance = new GameObject("Npc_Interaction_UI").AddComponent<Npc_Interaction_UI>();
            return instance;
        }
    }

    public static bool IsShowing => instance != null && instance.IsOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private Canvas canvas;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private RectTransform buttonsRoot;

    private Npc_Manager npc;
    private Transform player;

    public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

    private void Awake()
    {
        if (instance == null) instance = this;
        Build();
        canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ------------------------------------------------------------------
    // MỞ / ĐÓNG
    // ------------------------------------------------------------------

    /// <summary>Bảng chọn thao tác: mỗi tính năng một nút, kèm câu chào của NPC.</summary>
    public void ShowMenu(Npc_Manager npcManager, World_Item_Picker interactor, IReadOnlyList<Npc_Feature> features)
    {
        var options = new List<Option>();
        foreach (Npc_Feature feature in features)
        {
            Npc_Feature captured = feature;
            options.Add(new Option(captured.OptionLabel, () =>
            {
                Close();
                if (captured != null) captured.Open(interactor);
            }));
        }

        options.Add(new Option("Tạm biệt", Close));

        string body = npcManager != null ? npcManager.Greeting : string.Empty;
        if (features.Count == 0) body = "(NPC này chưa có thao tác nào)";
        Show(npcManager, interactor, body, options);
    }

    /// <summary>Hiện chữ + các nút tuỳ ý. Gọi lại khi đang mở thì thay nội dung.</summary>
    public void Show(Npc_Manager npcManager, World_Item_Picker interactor, string body, IReadOnlyList<Option> options)
    {
        if (npcManager == null || interactor == null) return;

        npc = npcManager;
        player = interactor.transform;

        titleText.text = npc.NpcName;
        bodyText.text = body ?? string.Empty;
        bodyText.gameObject.SetActive(!string.IsNullOrWhiteSpace(body));

        RebuildButtons(options);
        Item_Tooltip_UI.HideIfExists();
        canvas.gameObject.SetActive(true);
    }

    public void Close()
    {
        npc = null;
        player = null;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!IsOpen) return;

        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool gone = npc == null || player == null;

        if (!gone)
        {
            Vector3 delta = npc.Position - player.position;
            delta.y = 0f;
            float limit = npc.InteractRange + CloseExtraDistance;
            gone = delta.sqrMagnitude > limit * limit;
        }

        if (escape || gone) Close();
    }

    // ------------------------------------------------------------------
    // DỰNG GIAO DIỆN
    // ------------------------------------------------------------------

    private void RebuildButtons(IReadOnlyList<Option> options)
    {
        // Ẩn trước rồi mới Destroy (Destroy chỉ có hiệu lực cuối frame, layout không tính nút cũ nữa).
        for (int i = buttonsRoot.childCount - 1; i >= 0; i--)
        {
            GameObject old = buttonsRoot.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }

        if (options == null) return;
        foreach (Option option in options) CreateButton(option);

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)buttonsRoot.parent);
    }

    private void CreateButton(Option option)
    {
        var go = new GameObject("Option_" + option.Label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(buttonsRoot, false);
        go.GetComponent<LayoutElement>().preferredHeight = ButtonHeight;

        var image = go.GetComponent<Image>();
        image.color = Color.white;

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = ButtonHoverColor;
        colors.selectedColor = ButtonColor;
        colors.pressedColor = ButtonHoverColor * 0.8f;
        button.colors = colors;

        Action onSelect = option.OnSelect;
        button.onClick.AddListener(() => onSelect?.Invoke());

        TextMeshProUGUI text = UI_Builder.CreateText("Label", go.transform, 22f, TextAlignmentOptions.Center);
        text.text = option.Label;
        UI_Builder.Stretch((RectTransform)text.transform, 4f);
    }

    private void Build()
    {
        canvas = UI_Builder.CreateOverlayCanvas("Npc_Interaction_Canvas", transform, 82, true, true); // trên Shop (80), dưới tooltip (110)

        // Bảng tự co chiều cao theo nội dung. Image bật Raycast Target để chặn click ra thế giới.
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panelObject.transform.SetParent(canvas.transform, false);
        var panel = (RectTransform)panelObject.transform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, 60f);
        panel.sizeDelta = new Vector2(PanelWidth, 0f);
        panelObject.GetComponent<Image>().color = PanelColor;
        panelObject.AddComponent<UI_Draggable_Panel>();

        var layout = panelObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 16);
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = panelObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Tiêu đề (chừa chỗ bên phải cho nút X).
        titleText = UI_Builder.CreateText("Title", panel, 26f, TextAlignmentOptions.MidlineLeft);
        titleText.fontStyle = FontStyles.Bold;
        titleText.color = new Color(1f, 0.82f, 0.5f);
        titleText.margin = new Vector4(0f, 0f, 40f, 0f);
        titleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        // Nút đóng, nằm ngoài layout.
        var closeObject = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        closeObject.transform.SetParent(panel, false);
        closeObject.GetComponent<LayoutElement>().ignoreLayout = true;
        var closeRect = (RectTransform)closeObject.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-10f, -10f);
        closeRect.sizeDelta = new Vector2(36f, 36f);
        var closeImage = closeObject.GetComponent<Image>();
        closeImage.color = new Color(0.6f, 0.2f, 0.2f, 1f);
        var closeButton = closeObject.GetComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.onClick.AddListener(Close);
        TextMeshProUGUI closeText = UI_Builder.CreateText("X", closeObject.transform, 20f, TextAlignmentOptions.Center);
        closeText.text = "X";
        UI_Builder.Stretch((RectTransform)closeText.transform);

        // Đoạn chữ (câu chào / thoại), tự xuống dòng.
        bodyText = UI_Builder.CreateText("Body", panel, 20f, TextAlignmentOptions.TopLeft, true);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.color = new Color(0.88f, 0.9f, 0.95f);

        // Danh sách nút.
        var buttonsObject = new GameObject("Options", typeof(RectTransform), typeof(VerticalLayoutGroup));
        buttonsObject.transform.SetParent(panel, false);
        buttonsRoot = (RectTransform)buttonsObject.transform;
        var buttonsLayout = buttonsObject.GetComponent<VerticalLayoutGroup>();
        buttonsLayout.spacing = 6f;
        buttonsLayout.childControlWidth = true;
        buttonsLayout.childControlHeight = true;
        buttonsLayout.childForceExpandWidth = true;
        buttonsLayout.childForceExpandHeight = false;
    }
}
