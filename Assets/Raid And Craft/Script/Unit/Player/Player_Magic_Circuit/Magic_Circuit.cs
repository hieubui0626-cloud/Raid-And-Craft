using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Magic Circuit của Player (gần giống passive tree của PoE, nhưng node chứa Ô TRỐNG để lắp vật phẩm).
/// - Mỗi cấp cho điểm (Player_Circuit_Points). Dùng điểm để mở node kề node đã mở; người chơi tự chọn hướng đi.
/// - Mỗi node có socketCount ô; MỌI ô nhận mọi Circuit_Item_Data (Rune cộng chỉ số, Skill Rune thêm skill...), lấy từ Inventory.
/// - Node thuộc vùng (zone) có thể làm Rune mạnh hơn (runeEffectBonus).
/// - Gỡ vật phẩm: trả về Inventory, có thể tốn phí (removalCostItem x removalCostCount, hiện để 0 = miễn phí).
/// - Gỡ node (respec từng node): chỉ khi các node còn lại vẫn nối với node xuất phát; vật phẩm trong node trả về Inventory, hoàn điểm.
/// Player_Save lưu node đã mở + vật phẩm theo ô (xem ResetState/RestoreUnlocked/RestoreSocket). UI: Magic_Circuit_UI (phím V).
/// Gắn lên PlayerPrefab (cùng Character_Stats, Player_Skill_Slots, Player_Circuit_Points, Inventory).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
[RequireComponent(typeof(Player_Skill_Slots))]
[RequireComponent(typeof(Player_Circuit_Points))]
public class Magic_Circuit : MonoBehaviour
{
    // Khoá nguồn riêng cho từng ô: modifier của ô nào gỡ đúng của ô đó.
    private sealed class Socket_Source
    {
        public readonly string NodeId;
        public readonly int Index;

        public Socket_Source(string nodeId, int index)
        {
            NodeId = nodeId;
            Index = index;
        }
    }

    /// <summary>Bắn khi bất kỳ điều gì đổi (mở/gỡ node, lắp/gỡ vật phẩm). UI vẽ lại.</summary>
    public event Action OnCircuitChanged;
    public event Action<string> OnNodeUnlocked;
    public event Action<string> OnNodeLocked;

    /// <summary>Bắn khi một ô đổi vật phẩm (nodeId, chỉ số ô).</summary>
    public event Action<string, int> OnSocketChanged;

    [SerializeField] private Magic_Circuit_Layout layout;

    [Tooltip("Bỏ trống thì tự tìm trên cùng object.")]
    [SerializeField] private Inventory inventory;

    [Header("Phí gỡ vật phẩm khỏi ô (chừa sẵn, hiện miễn phí)")]
    [Tooltip("Vật phẩm bị trừ mỗi lần gỡ một vật phẩm khỏi ô. Bỏ trống = miễn phí.")]
    [SerializeField] private Item_Data removalCostItem;

    [Tooltip("Số lượng trừ mỗi lần gỡ. 0 = miễn phí.")]
    [SerializeField, Min(0)] private int removalCostCount = 0;

    [Header("Nhân vật mới")]
    [Tooltip("Lắp sẵn vào node xuất phát khi tạo nhân vật mới (không lấy từ Inventory). Nhân vật đã có save thì dùng dữ liệu save thay thế.")]
    [SerializeField] private List<Item_Data> starterSockets = new List<Item_Data>();

    [Tooltip("Skill của Skill Rune lắp sẵn đầu tiên được gán vào ô này (0-9 = 1,2,3,4,5,Q,W,E,R,T; 5 = Q). -1 = không gán.")]
    [SerializeField, Range(-1, Player_Skill_Slots.SlotCount - 1)] private int starterSkillSlot = 5;

    private Character_Stats stats;
    private Player_Skill_Slots skillSlots;
    private Player_Circuit_Points points;

    private readonly HashSet<string> unlocked = new HashSet<string>();
    private readonly Dictionary<string, Item_Data[]> sockets = new Dictionary<string, Item_Data[]>();
    private readonly Dictionary<string, Socket_Source[]> sources = new Dictionary<string, Socket_Source[]>();

    // Đếm tham chiếu skill: hai Skill Rune cùng skill thì chỉ mất skill khi gỡ cái cuối.
    private readonly Dictionary<Skill_Data, int> skillRefs = new Dictionary<Skill_Data, int>();
    // Chỉ những skill do Magic Circuit thêm mới bị gỡ (skill có sẵn từ nguồn khác thì giữ).
    private readonly HashSet<Skill_Data> learnedByCircuit = new HashSet<Skill_Data>();

    public Magic_Circuit_Layout Layout => layout;
    public Character_Stats Stats => stats;
    public int UnlockedCount => unlocked.Count;
    public int RemovalCostCount => removalCostCount;
    public Item_Data RemovalCostItem => removalCostItem;

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
        skillSlots = GetComponent<Player_Skill_Slots>();
        points = GetComponent<Player_Circuit_Points>();
        if (inventory == null) inventory = GetComponent<Inventory>();

        if (layout == null || inventory == null)
        {
            Debug.LogError($"[{nameof(Magic_Circuit)}] Thiếu Layout hoặc Inventory.", this);
            enabled = false;
            return;
        }

        Circuit_Node start = layout.StartNode;
        if (start == null)
        {
            Debug.LogError($"[{nameof(Magic_Circuit)}] Layout chưa có node xuất phát.", this);
            enabled = false;
            return;
        }

        UnlockInternal(start);
    }

    // Chạy sau mọi Awake (Player_Skill_Slots đã dọn kho skill). Có save thì Player_Save nạp sau đó:
    // ResetState thu hồi đồ lắp sẵn (không trả về Inventory) rồi lắp lại theo save, nên không bị nhân đôi.
    private void Start()
    {
        SocketStarterItems();
    }

    private void SocketStarterItems()
    {
        if (starterSockets == null || starterSockets.Count == 0) return;

        Circuit_Node start = layout.StartNode;
        bool skillAssigned = false;

        foreach (Item_Data item in starterSockets)
        {
            if (item == null) continue;

            int index = FirstEmptySocket(start.id);
            if (index < 0 || !RestoreSocket(start.id, index, item))
            {
                Debug.LogWarning($"[{nameof(Magic_Circuit)}] Không lắp sẵn được '{item.name}' vào node xuất phát '{start.id}' (hết ô hoặc vật phẩm không hợp lệ).", this);
                continue;
            }

            OnSocketChanged?.Invoke(start.id, index);

            if (!skillAssigned && starterSkillSlot >= 0 && item is Skill_Rune_Data rune && rune.Skill != null)
            {
                skillAssigned = skillSlots.Assign(starterSkillSlot, rune.Skill);
            }
        }

        OnCircuitChanged?.Invoke();
    }

    // ------------------------------------------------------------------
    // ĐỌC
    // ------------------------------------------------------------------

    public bool IsUnlocked(string nodeId)
    {
        return nodeId != null && unlocked.Contains(nodeId);
    }

    /// <summary>Vật phẩm đang lắp ở ô (null nếu trống hoặc ô/node không hợp lệ).</summary>
    public Item_Data GetSocketItem(string nodeId, int socketIndex)
    {
        if (nodeId == null || !sockets.TryGetValue(nodeId, out Item_Data[] arr)) return null;
        return socketIndex >= 0 && socketIndex < arr.Length ? arr[socketIndex] : null;
    }

    /// <summary>Hệ số hiệu ứng của vùng chứa node, chưa xét lọc chỉ số (1 = không có vùng/không bonus).</summary>
    public float GetEffectMultiplier(string nodeId)
    {
        Circuit_Zone zone = GetZoneOf(nodeId);
        return 1f + (zone != null ? zone.runeEffectBonus : 0f);
    }

    /// <summary>Hệ số cho MỘT chỉ số của Rune lắp ở node: chỉ tăng khi vùng có tăng chỉ số đó (Circuit_Zone.affectedStats).</summary>
    public float GetStatMultiplier(string nodeId, Player_Stat_Type stat)
    {
        Circuit_Zone zone = GetZoneOf(nodeId);
        return zone != null && zone.Affects(stat) ? 1f + zone.runeEffectBonus : 1f;
    }

    /// <summary>Như trên, theo khoá ô mà Rune nhận trong Apply.</summary>
    public float GetStatMultiplier(object source, Player_Stat_Type stat)
    {
        return source is Socket_Source s ? GetStatMultiplier(s.NodeId, stat) : 1f;
    }

    public Circuit_Zone GetZoneOf(string nodeId)
    {
        return layout.TryGetNode(nodeId, out Circuit_Node node) ? layout.GetZone(node.zoneId) : null;
    }

    // ------------------------------------------------------------------
    // MỞ / GỠ NODE
    // ------------------------------------------------------------------

    /// <summary>Mở được khi: node tồn tại, chưa mở, kề một node đã mở, và đủ điểm.</summary>
    public bool CanUnlock(string nodeId)
    {
        if (!layout.TryGetNode(nodeId, out Circuit_Node node)) return false;
        if (unlocked.Contains(nodeId)) return false;
        if (points.AvailablePoints < node.unlockCost) return false;

        foreach (string neighborId in layout.GetNeighbors(nodeId))
        {
            if (unlocked.Contains(neighborId)) return true;
        }
        return false;
    }

    public bool TryUnlock(string nodeId)
    {
        if (!CanUnlock(nodeId)) return false;

        layout.TryGetNode(nodeId, out Circuit_Node node);
        if (node.unlockCost > 0 && !points.TrySpend(node.unlockCost)) return false;

        UnlockInternal(node);
        OnNodeUnlocked?.Invoke(nodeId);
        OnCircuitChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Gỡ node được khi: không phải node xuất phát, các node đã mở còn lại vẫn nối với node xuất phát,
    /// Inventory đủ chỗ nhận lại vật phẩm trong node, và đủ vật phẩm trả phí gỡ.
    /// </summary>
    public bool CanLock(string nodeId)
    {
        if (!layout.TryGetNode(nodeId, out Circuit_Node node)) return false;
        if (node.isStart || !unlocked.Contains(nodeId)) return false;
        if (!RemainsConnectedWithout(nodeId)) return false;

        List<Item_Data> filled = CollectSocketItems(nodeId);
        return CanPayRemovalCost(filled.Count) && inventory.CanAddAll(filled);
    }

    public bool TryLock(string nodeId)
    {
        if (!CanLock(nodeId)) return false;

        layout.TryGetNode(nodeId, out Circuit_Node node);

        Item_Data[] arr = sockets[nodeId];
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] != null) UnsocketInternal(nodeId, i);
        }

        unlocked.Remove(nodeId);
        sockets.Remove(nodeId);
        sources.Remove(nodeId);
        if (node.unlockCost > 0) points.Refund(node.unlockCost);

        OnNodeLocked?.Invoke(nodeId);
        OnCircuitChanged?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------
    // LẮP / GỠ VẬT PHẨM
    // ------------------------------------------------------------------

    /// <summary>Skill Rune có skill đã có trong Circuit (đã lắp Skill Rune cùng skill): không lắp thêm được.</summary>
    public bool IsDuplicateSkill(Item_Data item)
    {
        return item is Skill_Rune_Data rune && rune.Skill != null && skillRefs.ContainsKey(rune.Skill);
    }

    public bool CanSocket(string nodeId, int socketIndex, Item_Data item)
    {
        if (item == null || !(item is Circuit_Item_Data) || !item.CanBeUsedFor(Item_Usage.MagicCircuit)) return false;
        if (IsDuplicateSkill(item)) return false;
        if (!sockets.TryGetValue(nodeId ?? string.Empty, out Item_Data[] arr)) return false;
        if (socketIndex < 0 || socketIndex >= arr.Length || arr[socketIndex] != null) return false;
        return inventory.Has(item);
    }

    /// <summary>Lấy 1 vật phẩm từ Inventory lắp vào ô trống. Chỉ số/skill áp dụng ngay.</summary>
    public bool TrySocket(string nodeId, int socketIndex, Item_Data item)
    {
        if (!CanSocket(nodeId, socketIndex, item)) return false;
        if (!inventory.TryRemove(item, 1)) return false;

        sockets[nodeId][socketIndex] = item;

        var source = new Socket_Source(nodeId, socketIndex);
        sources[nodeId][socketIndex] = source;
        ((Circuit_Item_Data)item).Apply(this, source, GetEffectMultiplier(nodeId));

        OnSocketChanged?.Invoke(nodeId, socketIndex);
        OnCircuitChanged?.Invoke();
        return true;
    }

    public bool CanUnsocket(string nodeId, int socketIndex)
    {
        Item_Data item = GetSocketItem(nodeId, socketIndex);
        return item != null && CanPayRemovalCost(1) && inventory.CanAdd(item, 1);
    }

    /// <summary>Gỡ vật phẩm khỏi ô, trả về Inventory (trừ phí gỡ nếu có). Chỉ số/skill thu hồi ngay.</summary>
    public bool TryUnsocket(string nodeId, int socketIndex)
    {
        if (!CanUnsocket(nodeId, socketIndex)) return false;

        UnsocketInternal(nodeId, socketIndex);
        OnCircuitChanged?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------
    // LẮP / NHẤC BẰNG CON TRỎ (UI): vật phẩm đang cầm đã rời Inventory nên không lấy/trả Inventory
    // ------------------------------------------------------------------

    /// <summary>Ô trống đầu tiên của node đã mở, -1 nếu node chưa mở hoặc đã đầy.</summary>
    public int FirstEmptySocket(string nodeId)
    {
        if (nodeId == null || !sockets.TryGetValue(nodeId, out Item_Data[] arr)) return -1;
        for (int i = 0; i < arr.Length; i++) if (arr[i] == null) return i;
        return -1;
    }

    /// <summary>Ô có đồ cuối cùng của node, -1 nếu node trống.</summary>
    public int LastFilledSocket(string nodeId)
    {
        if (nodeId == null || !sockets.TryGetValue(nodeId, out Item_Data[] arr)) return -1;
        for (int i = arr.Length - 1; i >= 0; i--) if (arr[i] != null) return i;
        return -1;
    }

    /// <summary>Vật phẩm này lắp được vào Magic Circuit không (Rune, Skill Rune...).</summary>
    public static bool IsSocketable(Item_Data item)
    {
        return item is Circuit_Item_Data && item.CanBeUsedFor(Item_Usage.MagicCircuit);
    }

    /// <summary>Lắp vật phẩm ĐANG CẦM trên con trỏ (không lấy từ Inventory). Nơi gọi tự bớt 1 khỏi con trỏ khi true.</summary>
    public bool TrySocketFromHand(string nodeId, int socketIndex, Item_Data item)
    {
        if (!RestoreSocket(nodeId, socketIndex, item)) return false;

        OnSocketChanged?.Invoke(nodeId, socketIndex);
        OnCircuitChanged?.Invoke();
        return true;
    }

    /// <summary>Gỡ vật phẩm khỏi ô để CẦM lên con trỏ (không trả Inventory, vẫn trừ phí gỡ nếu bật).</summary>
    public bool TryTakeSocketed(string nodeId, int socketIndex, out Item_Data item)
    {
        item = GetSocketItem(nodeId, socketIndex);
        if (item == null || !CanPayRemovalCost(1)) { item = null; return false; }

        Socket_Source source = sources[nodeId][socketIndex];
        PayRemovalCost(1);
        ((Circuit_Item_Data)item).Remove(this, source);
        sockets[nodeId][socketIndex] = null;
        sources[nodeId][socketIndex] = null;

        OnSocketChanged?.Invoke(nodeId, socketIndex);
        OnCircuitChanged?.Invoke();
        return true;
    }

    /// <summary>Lấy 1 vật phẩm từ Inventory lắp vào ô trống đầu tiên của node đã mở đầu tiên còn chỗ (Ctrl + click trong Inventory).</summary>
    public bool TryQuickSocket(Item_Data item)
    {
        if (!IsSocketable(item) || !inventory.Has(item)) return false;

        foreach (Circuit_Node node in layout.Nodes)
        {
            if (node == null || !unlocked.Contains(node.id)) continue;
            int index = FirstEmptySocket(node.id);
            if (index >= 0) return TrySocket(node.id, index, item);
        }
        return false;
    }

    // ------------------------------------------------------------------
    // TỔNG CHỈ SỐ (bảng tổng của UI)
    // ------------------------------------------------------------------

    /// <summary>Một dòng tổng: chỉ số + kiểu modifier. PercentMult đã nhân dồn: Value = tích(1 + v) - 1.</summary>
    public struct Stat_Total
    {
        public Player_Stat_Type Stat;
        public Player_Stat_Modifier_Type Type;
        public float Value;
    }

    /// <summary>
    /// Tổng mọi chỉ số đến từ Rune đang lắp (đã nhân hệ số zone), gom theo chỉ số + kiểu, sắp theo thứ tự enum.
    /// skills nhận các skill từ Skill Rune (không trùng). Dùng cho bảng tổng chỉ số của Magic_Circuit_UI.
    /// </summary>
    public List<Stat_Total> GetStatTotals(List<Skill_Data> skills = null, List<Item_Data> otherItems = null)
    {
        var map = new Dictionary<(Player_Stat_Type, Player_Stat_Modifier_Type), float>();
        skills?.Clear();
        otherItems?.Clear();

        foreach (KeyValuePair<string, Item_Data[]> pair in sockets)
        {
            foreach (Item_Data item in pair.Value)
            {
                if (item is Rune_Data rune)
                {
                    foreach (Stat_Modifier_Entry m in rune.StatModifiers)
                    {
                        var key = (m.stat, m.modifierType);
                        float v = m.value * GetStatMultiplier(pair.Key, m.stat);
                        bool has = map.TryGetValue(key, out float cur);
                        if (m.modifierType == Player_Stat_Modifier_Type.PercentMult)
                            map[key] = has ? (1f + cur) * (1f + v) - 1f : v;
                        else
                            map[key] = cur + v;
                    }
                }
                else if (item is Skill_Rune_Data stone)
                {
                    if (skills != null && stone.Skill != null && !skills.Contains(stone.Skill)) skills.Add(stone.Skill);
                }
                else if (item != null) otherItems?.Add(item);
            }
        }

        var result = new List<Stat_Total>(map.Count);
        foreach (var pair in map)
        {
            if (Mathf.Approximately(pair.Value, 0f)) continue;
            result.Add(new Stat_Total { Stat = pair.Key.Item1, Type = pair.Key.Item2, Value = pair.Value });
        }
        result.Sort((a, b) => a.Stat != b.Stat ? a.Stat.CompareTo(b.Stat) : a.Type.CompareTo(b.Type));
        return result;
    }

    /// <summary>Số ô đã có đồ / tổng số ô của các node đã mở.</summary>
    public void CountSockets(out int filled, out int total)
    {
        filled = 0;
        total = 0;
        foreach (Item_Data[] arr in sockets.Values)
        {
            total += arr.Length;
            foreach (Item_Data item in arr) if (item != null) filled++;
        }
    }

    /// <summary>Điểm Magic Circuit còn lại (UI hiển thị).</summary>
    public int AvailablePoints => points != null ? points.AvailablePoints : 0;
    public Player_Circuit_Points Points => points;

    // ------------------------------------------------------------------
    // DÀNH CHO Circuit_Item_Data (Rune/Skill Rune gọi)
    // ------------------------------------------------------------------

    public void AcquireSkill(Skill_Data skill)
    {
        if (skill == null) return;

        skillRefs.TryGetValue(skill, out int refs);
        skillRefs[skill] = refs + 1;

        if (refs == 0 && skillSlots.Learn(skill)) learnedByCircuit.Add(skill);
    }

    public void ReleaseSkill(Skill_Data skill)
    {
        if (skill == null || !skillRefs.TryGetValue(skill, out int refs)) return;

        if (refs > 1)
        {
            skillRefs[skill] = refs - 1;
            return;
        }

        skillRefs.Remove(skill);
        if (learnedByCircuit.Remove(skill)) skillSlots.Forget(skill);
    }

    // ------------------------------------------------------------------
    // LƯU / NẠP (Player_Save gọi)
    // ------------------------------------------------------------------

    /// <summary>Id các node đã mở (gồm cả node xuất phát).</summary>
    public IEnumerable<string> UnlockedNodeIds => unlocked;

    /// <summary>Số ô của node đã mở (0 nếu node chưa mở).</summary>
    public int GetSocketCount(string nodeId)
    {
        return nodeId != null && sockets.TryGetValue(nodeId, out Item_Data[] arr) ? arr.Length : 0;
    }

    /// <summary>
    /// Skill này do Skill Rune của Circuit thêm vào kho (nên KHÔNG lưu vào kho skill gốc: Circuit tự thêm lại khi nạp).
    /// </summary>
    public bool IsLearnedByCircuit(Skill_Data skill)
    {
        return skill != null && learnedByCircuit.Contains(skill);
    }

    /// <summary>
    /// Load save, bước 1: đưa Circuit về trạng thái mới (chỉ node xuất phát, mọi ô trống). Thu hồi chỉ số/skill của mọi vật phẩm đang lắp
    /// nhưng KHÔNG trả vật phẩm về Inventory và KHÔNG hoàn điểm (Player_Save nạp lại Inventory và điểm đã tiêu từ bản save).
    /// </summary>
    public void ResetState()
    {
        if (layout == null) return;

        foreach (KeyValuePair<string, Item_Data[]> pair in sockets)
        {
            Item_Data[] items = pair.Value;
            Socket_Source[] itemSources = sources[pair.Key];

            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] is Circuit_Item_Data circuitItem) circuitItem.Remove(this, itemSources[i]);
            }
        }

        sockets.Clear();
        sources.Clear();
        unlocked.Clear();
        skillRefs.Clear();
        learnedByCircuit.Clear();

        Circuit_Node start = layout.StartNode;
        if (start != null) UnlockInternal(start);
    }

    /// <summary>Load save, bước 2: mở node theo bản save, KHÔNG tốn điểm và không kiểm tra node kề. False nếu node không còn trong Layout.</summary>
    public bool RestoreUnlocked(string nodeId)
    {
        if (layout == null || !layout.TryGetNode(nodeId, out Circuit_Node node)) return false;

        if (!unlocked.Contains(nodeId)) UnlockInternal(node);
        return true;
    }

    /// <summary>
    /// Load save, bước 3: lắp vật phẩm vào ô theo bản save, KHÔNG lấy từ Inventory (vật phẩm đã được lưu riêng trong ô).
    /// False nếu không lắp được (node chưa mở/không còn, ô không có, ô đã có đồ, vật phẩm không còn lắp được);
    /// Player_Save trả vật phẩm đó về Inventory để không mất.
    /// </summary>
    public bool RestoreSocket(string nodeId, int socketIndex, Item_Data item)
    {
        if (item == null || !(item is Circuit_Item_Data circuitItem) || !item.CanBeUsedFor(Item_Usage.MagicCircuit)) return false;
        if (IsDuplicateSkill(item)) return false; // Save cũ có 2 Rune cùng skill: Player_Save trả cái thừa về Inventory.
        if (nodeId == null || !sockets.TryGetValue(nodeId, out Item_Data[] arr)) return false;
        if (socketIndex < 0 || socketIndex >= arr.Length || arr[socketIndex] != null) return false;

        arr[socketIndex] = item;

        var source = new Socket_Source(nodeId, socketIndex);
        sources[nodeId][socketIndex] = source;
        circuitItem.Apply(this, source, GetEffectMultiplier(nodeId));
        return true;
    }

    /// <summary>Load save, bước cuối: báo UI vẽ lại một lần sau khi nạp xong (ResetState/Restore* không bắn sự kiện từng bước).</summary>
    public void NotifyRestored()
    {
        OnCircuitChanged?.Invoke();
    }

    // ------------------------------------------------------------------
    // NỘI BỘ
    // ------------------------------------------------------------------

    private void UnlockInternal(Circuit_Node node)
    {
        unlocked.Add(node.id);
        sockets[node.id] = new Item_Data[node.socketCount];
        sources[node.id] = new Socket_Source[node.socketCount];
    }

    // Gỡ không kiểm tra (đã kiểm ở CanUnsocket/CanLock): thu hồi tác động, trừ phí, trả vật phẩm về Inventory.
    private void UnsocketInternal(string nodeId, int socketIndex)
    {
        Item_Data item = sockets[nodeId][socketIndex];
        Socket_Source source = sources[nodeId][socketIndex];

        PayRemovalCost(1);
        ((Circuit_Item_Data)item).Remove(this, source);

        sockets[nodeId][socketIndex] = null;
        sources[nodeId][socketIndex] = null;
        inventory.Add(item, 1);

        OnSocketChanged?.Invoke(nodeId, socketIndex);
    }

    private List<Item_Data> CollectSocketItems(string nodeId)
    {
        var result = new List<Item_Data>();
        if (sockets.TryGetValue(nodeId, out Item_Data[] arr))
        {
            foreach (Item_Data item in arr)
            {
                if (item != null) result.Add(item);
            }
        }
        return result;
    }

    private bool CanPayRemovalCost(int times)
    {
        if (removalCostItem == null || removalCostCount <= 0 || times <= 0) return true;
        return inventory.Has(removalCostItem, removalCostCount * times);
    }

    private void PayRemovalCost(int times)
    {
        if (removalCostItem == null || removalCostCount <= 0 || times <= 0) return;
        inventory.TryRemove(removalCostItem, removalCostCount * times);
    }

    // Loại bỏ excludedId rồi duyệt từ node xuất phát: mọi node đã mở còn lại phải với tới được.
    private bool RemainsConnectedWithout(string excludedId)
    {
        Circuit_Node start = layout.StartNode;
        if (start == null) return false;

        var visited = new HashSet<string> { start.id };
        var queue = new Queue<string>();
        queue.Enqueue(start.id);

        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            foreach (string neighborId in layout.GetNeighbors(current))
            {
                if (neighborId == excludedId || !unlocked.Contains(neighborId)) continue;
                if (visited.Add(neighborId)) queue.Enqueue(neighborId);
            }
        }

        return visited.Count == unlocked.Count - 1;
    }

    [ContextMenu("Debug: Mở một node kề còn mở được")]
    private void DebugUnlockNextNode()
    {
        foreach (Circuit_Node node in layout.Nodes)
        {
            if (node != null && TryUnlock(node.id))
            {
                Debug.Log($"[{nameof(Magic_Circuit)}] Đã mở node '{node.id}'.", this);
                return;
            }
        }
        Debug.Log($"[{nameof(Magic_Circuit)}] Không có node nào mở được (hết điểm hoặc hết node kề).", this);
    }
}
