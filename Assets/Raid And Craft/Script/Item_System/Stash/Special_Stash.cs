using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kho đặc biệt (Q6b): chỉ lưu SỐ LƯỢNG theo loại vật phẩm xếp chồng (không vị trí, không theo Max Stack).
/// Ô nào hiện ở đâu do Stash_Layout quyết định. Chung cả tài khoản như Stash (lưu trong account.json).
/// Gắn lên PlayerPrefab; thiếu thì Player_Save tự thêm.
/// </summary>
[DisallowMultipleComponent]
public class Special_Stash : MonoBehaviour
{
    [Serializable]
    public struct Entry
    {
        public Item_Data item;
        public int count;
    }

    [Tooltip("Số lượng tối đa của MỖI loại vật phẩm.")]
    [SerializeField, Min(1)] private int maxPerItem = 9999;

    private readonly List<Entry> entries = new List<Entry>(); // theo thứ tự gửi vào (lưới stack lớn hiện theo thứ tự này)

    public event Action OnChanged;

    private static Special_Stash active;
    public static Special_Stash Active => active != null ? active : (active = FindFirstObjectByType<Special_Stash>());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private void Awake() => active = this;
    private void OnDestroy() { if (active == this) active = null; }

    public int MaxPerItem => maxPerItem;
    public IReadOnlyList<Entry> Entries => entries;

    /// <summary>Chỉ nhận vật phẩm xếp chồng (trang bị có roll riêng thì không).</summary>
    public static bool CanStore(Item_Data item) => item != null && !item.UsesInstance;

    public int GetCount(Item_Data item)
    {
        int i = IndexOf(item);
        return i >= 0 ? entries[i].count : 0;
    }

    public int SpaceFor(Item_Data item) => CanStore(item) ? Mathf.Max(0, maxPerItem - GetCount(item)) : 0;

    /// <summary>Thêm, trả về phần dư không vừa.</summary>
    public int Add(Item_Data item, int count)
    {
        if (!CanStore(item) || count <= 0) return Mathf.Max(0, count);

        int add = Mathf.Min(count, SpaceFor(item));
        if (add <= 0) return count;

        int i = IndexOf(item);
        if (i >= 0) entries[i] = new Entry { item = item, count = entries[i].count + add };
        else entries.Add(new Entry { item = item, count = add });

        OnChanged?.Invoke();
        return count - add;
    }

    public bool TryRemove(Item_Data item, int count)
    {
        int i = IndexOf(item);
        if (i < 0 || count <= 0 || entries[i].count < count) return false;

        int left = entries[i].count - count;
        if (left > 0) entries[i] = new Entry { item = item, count = left };
        else entries.RemoveAt(i);

        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Đặt lại toàn bộ (nạp save). Không giới hạn theo Max Per Item để khỏi mất đồ khi chỉnh số nhỏ lại.</summary>
    public void SetAll(IEnumerable<Entry> list)
    {
        entries.Clear();
        foreach (Entry e in list)
        {
            if (!CanStore(e.item) || e.count <= 0) continue;
            int i = IndexOf(e.item);
            if (i >= 0) entries[i] = new Entry { item = e.item, count = entries[i].count + e.count };
            else entries.Add(e);
        }
        OnChanged?.Invoke();
    }

    private int IndexOf(Item_Data item)
    {
        if (item == null) return -1;
        for (int i = 0; i < entries.Count; i++) if (entries[i].item == item) return i;
        return -1;
    }
}
