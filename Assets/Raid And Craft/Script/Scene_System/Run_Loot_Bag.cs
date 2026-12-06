using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TÚI LƯỢT của Farming: Material, vật phẩm và Coin nhặt trong Rank ĐANG DỞ nằm ở đây, chưa vào Inventory / Player_Wallet.
/// - Chốt (Commit): lên Rank, hoặc rời Scene (Scene_Transition). Đồ chuyển vào Inventory, Coin vào ví. Inventory đầy:
///   lên Rank thì phần dư ở lại túi; rời Scene thì phần dư bị mất (có thông báo). S4b sẽ lưu túi vào save.
/// - Chết: Discard, mất toàn bộ phần chưa chốt. EXP và đồ đã có từ trước không bị ảnh hưởng.
/// - Vật phẩm rơi ở Rank đã hoàn thành (gồm loot boss) nhặt là vào thẳng Inventory (World_Item.RunRank).
/// Chỉ hoạt động khi Scene đang Farming (Scene_Spawn_Director.IsFarming).
/// </summary>
public static class Run_Loot_Bag
{
    private struct Entry
    {
        public Item_Data item;
        public int count;
        public Item_Instance instance;
    }

    private static readonly List<Entry> entries = new List<Entry>();
    private static int coins;

    /// <summary>Bắn khi túi đổi (nhặt, chốt, mất).</summary>
    public static event Action OnChanged;

    public static bool IsActive => Scene_Spawn_Director.IsFarming;
    public static int Coins => coins;
    public static bool IsEmpty => entries.Count == 0 && coins == 0;

    /// <summary>Tổng số lượng vật phẩm trong túi (cộng cả số chồng).</summary>
    public static int ItemCount
    {
        get
        {
            int total = 0;
            foreach (Entry e in entries) total += e.count;
            return total;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        entries.Clear();
        coins = 0;
        OnChanged = null;
    }

    /// <summary>Bắt đầu lượt mới (Director gọi khi Scene Farming nạp): túi rỗng.</summary>
    public static void Begin()
    {
        entries.Clear();
        coins = 0;
        OnChanged?.Invoke();
    }

    public static void AddItem(Item_Data item, int count, Item_Instance instance)
    {
        if (item == null || count <= 0) return;

        if (instance == null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].instance != null || entries[i].item != item) continue;
                Entry merged = entries[i];
                merged.count += count;
                entries[i] = merged;
                OnChanged?.Invoke();
                return;
            }
        }

        entries.Add(new Entry { item = item, count = count, instance = instance });
        OnChanged?.Invoke();
    }

    public static void AddCoins(int amount)
    {
        if (amount <= 0) return;
        coins += amount;
        OnChanged?.Invoke();
    }

    /// <summary>
    /// Chuyển túi vào Inventory và ví của Player. Trả về số vật phẩm KHÔNG vào được (Inventory đầy); số đó ở lại túi.
    /// </summary>
    public static int Commit(GameObject player)
    {
        if (IsEmpty) return 0;
        if (player == null) player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return ItemCount;

        var wallet = player.GetComponent<Player_Wallet>();
        if (wallet != null && coins > 0)
        {
            wallet.Add(coins);
            coins = 0;
        }

        var inventory = player.GetComponent<Inventory>();
        int left = 0;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            if (inventory == null) { left += e.count; continue; }

            if (e.instance != null)
            {
                if (inventory.AddInstance(e.instance)) entries.RemoveAt(i);
                else left += e.count;
                continue;
            }

            int leftover = inventory.Add(e.item, e.count);
            if (leftover <= 0) entries.RemoveAt(i);
            else
            {
                e.count = leftover;
                entries[i] = e;
                left += leftover;
            }
        }

        OnChanged?.Invoke();
        return left;
    }

    /// <summary>Rời Scene: chốt hết; phần không vào được Inventory bị mất. Trả về số vật phẩm bị mất.</summary>
    public static int CommitAndClose(GameObject player)
    {
        if (IsEmpty) return 0;

        int lost = Commit(player);
        if (lost > 0) Scene_Transition.ReportMessage($"Inventory full: {lost} item(s) from the run bag were lost.");
        entries.Clear();
        coins = 0;
        OnChanged?.Invoke();
        return lost;
    }

    /// <summary>Chết: mất toàn bộ phần chưa chốt.</summary>
    public static void Discard()
    {
        if (IsEmpty) return;

        int items = ItemCount;
        int lostCoins = coins;
        entries.Clear();
        coins = 0;
        OnChanged?.Invoke();
        Scene_Transition.ReportMessage($"Unbanked loot lost: {items} item(s), {lostCoins} coin(s).");
    }
}
