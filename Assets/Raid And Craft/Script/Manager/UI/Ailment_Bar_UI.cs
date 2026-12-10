using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Dải ô Ailment (debuff) của Player. Gắn lên Player_Effective_Debuff (có Grid Layout Group).
/// Mỗi LOẠI Ailment đang có = một ô: ô màu + viết tắt (chưa có icon), số stack, thời gian còn lại; rê chuột hiện tooltip.
/// Bỏ trống Slots thì dùng Ailment_Slot_UI con có sẵn, hoặc biến các object con (Image...) thành ô và nhân bản cho đủ Slot Count.
/// Bỏ trống Target thì tự tìm Player (object có Player_Skill_Slots).
/// </summary>
public class Ailment_Bar_UI : MonoBehaviour
{
    [Tooltip("Nhân vật theo dõi. Bỏ trống thì tự tìm Player trong Scene.")]
    [SerializeField] private Character_Stats target;

    [Tooltip("Bỏ trống thì tự lấy các Ailment_Slot_UI con theo thứ tự trong Hierarchy.")]
    [SerializeField] private List<Ailment_Slot_UI> slots = new List<Ailment_Slot_UI>();

    [Tooltip("Tổng số ô (7 = đủ mọi loại Ailment cùng lúc).")]
    [Min(1)] [SerializeField] private int slotCount = 7;

    [Tooltip("Tắt hẳn ô không có Ailment (ẩn cả khung). Mặc định bật để dải debuff gọn.")]
    [SerializeField] private bool hideEmptySlots = true;

    private Ailment_Controller controller;
    private int hovered = -1;
    private float nextFind;
    private readonly StringBuilder sb = new StringBuilder();

    // Gom theo loại: số stack, thời gian còn lại lâu nhất, tổng độ mạnh.
    private struct Group { public Ailment_Data data; public int count; public float remaining; public float duration; public float magnitude; }
    private readonly List<Group> groups = new List<Group>();

    private void Awake()
    {
        if (slots.Count == 0) slots.AddRange(GetComponentsInChildren<Ailment_Slot_UI>(true));
        if (slots.Count == 0) BuildSlots();
    }

    private void BuildSlots()
    {
        var frames = new List<GameObject>();
        foreach (Transform child in transform) frames.Add(child.gameObject);

        while (frames.Count < slotCount)
        {
            GameObject clone;
            if (frames.Count > 0)
            {
                clone = Instantiate(frames[0], transform);
                clone.name = frames[0].name + " (" + frames.Count + ")";
                foreach (Transform sub in clone.transform) Destroy(sub.gameObject);
            }
            else
            {
                clone = new GameObject("Ailment_Slot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                clone.transform.SetParent(transform, false);
                clone.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0.4f);
            }
            frames.Add(clone);
        }

        foreach (GameObject frame in frames)
        {
            Ailment_Slot_UI slot = frame.GetComponent<Ailment_Slot_UI>();
            if (slot == null) slot = frame.AddComponent<Ailment_Slot_UI>();
            slots.Add(slot);
        }
    }

    private void Start()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            int index = i;
            if (slots[i] == null || slots[i].Relay == null) continue;

            slots[i].Relay.OnEnter += () => { hovered = index; };
            slots[i].Relay.OnExit += () => { if (hovered == index) hovered = -1; Item_Tooltip_UI.HideIfExists(); };
        }
    }

    private void OnDisable()
    {
        hovered = -1;
        Item_Tooltip_UI.HideIfExists();
    }

    private void Update()
    {
        if (controller == null && !TryBind()) return;

        BuildGroups();

        for (int i = 0; i < slots.Count; i++)
        {
            Ailment_Slot_UI slot = slots[i];
            if (slot == null) continue;

            if (i < groups.Count)
            {
                if (!slot.gameObject.activeSelf) slot.gameObject.SetActive(true);
                Group g = groups[i];
                slot.Show(g.data, g.count, g.remaining, g.duration > 0f ? g.remaining / g.duration : 0f);
            }
            else
            {
                slot.Clear();
                if (hideEmptySlots && slot.gameObject.activeSelf) slot.gameObject.SetActive(false);
            }
        }

        if (hovered >= 0 && hovered < groups.Count) ShowTooltip(groups[hovered]);
        else if (hovered >= 0) { hovered = -1; Item_Tooltip_UI.HideIfExists(); }
    }

    private void BuildGroups()
    {
        groups.Clear();
        foreach (Ailment_Controller.Instance inst in controller.Active)
        {
            int index = groups.FindIndex(x => x.data == inst.Data);
            if (index < 0)
            {
                groups.Add(new Group { data = inst.Data, count = 1, remaining = inst.Remaining, duration = inst.Duration, magnitude = inst.Magnitude });
                continue;
            }

            Group g = groups[index];
            g.count++;
            g.magnitude += inst.Magnitude;
            if (inst.Remaining > g.remaining) { g.remaining = inst.Remaining; g.duration = inst.Duration; }
            groups[index] = g;
        }
    }

    private bool TryBind()
    {
        if (Time.unscaledTime < nextFind) return false;
        nextFind = Time.unscaledTime + 0.5f;

        if (target == null)
        {
            Player_Skill_Slots player = FindFirstObjectByType<Player_Skill_Slots>();
            if (player != null) target = player.GetComponent<Character_Stats>();
        }
        if (target == null) return false;

        controller = Ailment_Controller.GetOrAdd(target);
        return true;
    }

    private void ShowTooltip(Group g)
    {
        if (Item_Tooltip_UI.Instance == null) return;

        string hex = ColorUtility.ToHtmlStringRGB(g.data.color);
        sb.Clear();
        sb.Append("<size=130%><b><color=#").Append(hex).Append('>').Append(g.data.displayName).Append("</color></b></size>");
        if (g.count > 1) sb.Append("  x").Append(g.count);
        sb.Append('\n').Append(Describe(g)).Append('\n');
        sb.Append("<color=#FFD27F>").Append(Buff_Slot_UI.FormatTime(Mathf.Max(0f, g.remaining))).Append("s left</color>");

        Item_Tooltip_UI.Instance.ShowText(sb.ToString());
    }

    private static string Describe(Group g)
    {
        switch (g.data.type)
        {
            case Ailment_Type.Bleed:
            case Ailment_Type.Burn: return $"Taking {g.magnitude:0.#} {g.data.triggerDamage} damage per second";
            case Ailment_Type.Poison: return $"Bursts for {g.magnitude:0.#} Chaos damage in total";
            case Ailment_Type.Chill: return $"-{g.magnitude:0.#}% Movement Speed and Action Speed";
            case Ailment_Type.Freeze: return "Cannot move or act";
            case Ailment_Type.Shock: return $"Taking {g.magnitude:0.#}% increased damage";
            case Ailment_Type.Arcane: return $"Dealing {g.magnitude:0.#}% less damage";
            default: return string.Empty;
        }
    }
}
