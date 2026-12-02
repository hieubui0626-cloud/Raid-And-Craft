using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Dải ô buff của Player. Đặt lên object cha (ví dụ Player_Effective_Buff có Grid Layout Group). Bỏ trống Slots thì: dùng Buff_Slot_UI con có sẵn, hoặc biến các object con (Image) thành ô và nhân bản cho đủ Slot Count.
/// Buff hiện theo thứ tự áp dụng; nhiều hơn số ô thì phần dư không hiện. Rê chuột vào ô: tooltip tên, mô tả, thời gian còn lại.
/// Bỏ trống 'Target' thì tự tìm Player (object có Player_Skill_Slots).
/// </summary>
public class Buff_Bar_UI : MonoBehaviour
{
    [Tooltip("Nhân vật theo dõi. Bỏ trống thì tự tìm Player trong Scene.")]
    [SerializeField] private Character_Stats target;

    [Tooltip("Bỏ trống thì tự lấy các Buff_Slot_UI con theo thứ tự trong Hierarchy.")]
    [SerializeField] private List<Buff_Slot_UI> slots = new List<Buff_Slot_UI>();

    [Tooltip("Tổng số ô buff. Thiếu thì tự nhân bản từ ô con đầu tiên (hoặc tự tạo ô mới) cho đủ.")]
    [Min(1)] [SerializeField] private int slotCount = 10;

    [Tooltip("Tắt hẳn ô không có buff (ẩn cả khung).")]
    [SerializeField] private bool hideEmptySlots;

    private Buff_Tracker tracker;
    private int hovered = -1;
    private float nextFind;
    private readonly StringBuilder sb = new StringBuilder();

    private void Awake()
    {
        if (slots.Count == 0) slots.AddRange(GetComponentsInChildren<Buff_Slot_UI>(true));
        if (slots.Count == 0) BuildSlots();
    }

    // Dùng các object con có sẵn (Image) làm ô, thiếu thì nhân bản/tạo thêm cho đủ slotCount rồi gắn Buff_Slot_UI.
    // Đặt Player_Effective_Buff có Grid Layout Group thì các ô tự xếp theo lưới.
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
                clone = new GameObject("Buff_Slot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                clone.transform.SetParent(transform, false);
                clone.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.15f);
            }
            frames.Add(clone);
        }

        foreach (GameObject frame in frames)
        {
            Buff_Slot_UI slot = frame.GetComponent<Buff_Slot_UI>();
            if (slot == null) slot = frame.AddComponent<Buff_Slot_UI>();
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
        if (tracker == null && !TryBind()) return;

        IReadOnlyList<Buff_Instance> buffs = tracker.Active;

        for (int i = 0; i < slots.Count; i++)
        {
            Buff_Slot_UI slot = slots[i];
            if (slot == null) continue;

            if (i < buffs.Count)
            {
                slot.gameObject.SetActive(true);
                slot.Show(buffs[i]);
            }
            else
            {
                slot.Clear();
                if (hideEmptySlots) slot.gameObject.SetActive(false);
            }
        }

        if (hovered >= 0 && hovered < slots.Count && slots[hovered].Buff != null)
        {
            ShowTooltip(slots[hovered].Buff);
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

        tracker = Buff_Tracker.GetOrAdd(target);
        return true;
    }

    private void ShowTooltip(Buff_Instance buff)
    {
        sb.Clear();
        sb.Append("<size=130%><b>").Append(buff.Effect.DisplayName).Append("</b></size>\n");
        if (!string.IsNullOrWhiteSpace(buff.Effect.Description)) sb.Append("<color=#B8B8B8><i>").Append(buff.Effect.Description.Trim()).Append("</i></color>\n");
        sb.Append(buff.Effect.Describe()).Append('\n');
        sb.Append("<color=#FFD27F>").Append(Buff_Slot_UI.FormatTime(buff.Remaining)).Append("s left</color>");

        Item_Tooltip_UI.Instance.ShowText(sb.ToString());
    }
}
