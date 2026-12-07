using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Một "ô rơi nguyên liệu" của quái: tung xác suất, trúng thì rơi một nguyên liệu do QUY CHẾ SCENE chọn (họ và tier), số lượng min..max.
/// Quái nhiều ô (hoặc ô xác suất cao) rơi nhiều hơn: ví dụ quái thường 1 ô 40%, elite 2 ô 100%.
/// </summary>
[System.Serializable]
public struct Material_Drop_Slot
{
    [Range(0f, 1f)] public float chance;
    [Min(1)] public int minCount;
    [Min(1)] public int maxCount;
}

/// <summary>
/// Phần thưởng khi quái chết: EXP, Coin và vật phẩm rơi (theo Loot_Table). Gắn lên Enemy cùng Character_Stats.
/// - Người nhận EXP/Coin: kẻ hạ gục (Character_Stats.LastAttacker) nếu có Player_Experience/Player_Wallet;
///   chết do DoT/môi trường (không có kẻ hạ gục) thì lấy Player (tag "Player").
/// - Coin cộng thẳng vào ví. Vật phẩm rơi xuống đất quanh xác (nhặt bằng click như vật phẩm thường).
/// - Mỗi Enemy prefab điền riêng EXP/Coin; dùng chung asset Loot_Table cho các quái cùng hạng.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
public class Enemy_Reward : MonoBehaviour
{
    [Header("Hạng quái")]
    [Tooltip("Hạng quyết định hệ số thưởng riêng của Scene (Rank_Rule trong Scene_Rules): Normal = quái thường, Boss = trùm. Scene không khai báo hạng thì hệ số bằng 1.")]
    [SerializeField] private Enemy_Rank rank = Enemy_Rank.Normal;

    public Enemy_Rank Rank => rank;
    public Character_Stats Stats => stats != null ? stats : (stats = GetComponent<Character_Stats>());

    private static readonly List<Enemy_Reward> activeBosses = new List<Enemy_Reward>();

    /// <summary>Mọi boss (Rank = Boss) đang có trong Scene, gồm cả boss đã chết nhưng chưa bị huỷ.</summary>
    public static IReadOnlyList<Enemy_Reward> ActiveBosses => activeBosses;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBossRegistry() => activeBosses.Clear();


    [Header("Kinh nghiệm")]
    [Tooltip("EXP cho người hạ gục.")]
    [SerializeField, Min(0)] private int exp = 10;

    [Header("Coin")]
    [Tooltip("Coin nhận được ngẫu nhiên trong [Min, Max]. Cả hai 0 = không có Coin.")]
    [SerializeField, Min(0)] private int coinMin;
    [SerializeField, Min(0)] private int coinMax;

    [Header("Nguyên liệu theo Scene")]
    [Tooltip("Mỗi ô tung riêng (xác suất nhân hệ số rơi của Scene/modifier/hạng, nên quái KHÔNG phải lúc nào cũng rơi); nguyên liệu cụ thể (họ, tier) do Scene_Rules của Scene hiện tại chọn, nên cùng quái ở Scene khác rơi khác. " +
             "Scene không có Rules thì các ô này không rơi gì.")]
    [SerializeField] private List<Material_Drop_Slot> materialSlots = new List<Material_Drop_Slot>
    {
        new Material_Drop_Slot { chance = 0.4f, minCount = 1, maxCount = 2 },
    };

    [Header("Vật phẩm rơi cố định")]
    [Tooltip("Các bảng rơi cố định (không phụ thuộc Scene); mỗi bảng tung riêng. Trống = không rơi vật phẩm cố định.")]
    [SerializeField] private List<Loot_Table> lootTables = new List<Loot_Table>();

    [Tooltip("Vật phẩm rơi rải ngẫu nhiên trong bán kính này (mét) quanh xác quái.")]
    [SerializeField, Min(0f)] private float scatterRadius = 1.2f;

    private static readonly List<Loot_Drop> DropBuffer = new List<Loot_Drop>();

    private Character_Stats stats;

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
    }

    private void OnEnable()
    {
        if (stats == null) stats = GetComponent<Character_Stats>();
        stats.OnDeath += HandleDeath;
        if (rank == Enemy_Rank.Boss && !activeBosses.Contains(this)) activeBosses.Add(this);
    }

    private void OnDisable()
    {
        if (stats != null) stats.OnDeath -= HandleDeath;
        activeBosses.Remove(this);
    }

    private void HandleDeath()
    {
        GameObject receiver = ResolveReceiver();
        Scene_Rule_Values rules = Scene_Info.Active != null ? Scene_Info.Active.Values : null;

        if (receiver != null)
        {
            int finalExp = rules != null ? rules.ScaleExp(exp, rank) : exp;
            if (finalExp > 0)
            {
                var experience = receiver.GetComponent<Player_Experience>();
                if (experience != null) experience.AddExp(finalExp);
            }

            int coin = Random.Range(Mathf.Min(coinMin, coinMax), Mathf.Max(coinMin, coinMax) + 1);
            if (rules != null) coin = rules.ScaleCoin(coin, rank);
            if (coin > 0)
            {
                if (Run_Loot_Bag.IsActive) Run_Loot_Bag.AddCoins(coin); // Farming: Coin vào túi lượt, chốt khi lên Rank / rời Scene
                else
                {
                    var wallet = receiver.GetComponent<Player_Wallet>();
                    if (wallet != null) wallet.Add(coin);
                }
            }
        }

        DropLoot(rules);
    }

    private GameObject ResolveReceiver()
    {
        Character_Stats killer = stats.LastAttacker;
        if (killer != null) return killer.gameObject;

        return GameObject.FindGameObjectWithTag("Player");
    }

    private void DropLoot(Scene_Rule_Values rules)
    {
        DropBuffer.Clear();
        foreach (Loot_Table table in lootTables)
        {
            if (table == null) continue;
            if (rules != null) table.Roll(DropBuffer, rules.DropChanceFactor(rank), rules.DropCountFactor(rank));
            else table.Roll(DropBuffer);
        }

        // Nguyên liệu do Scene chọn (họ + tier theo level Scene).
        if (rules != null)
        {
            foreach (Material_Drop_Slot slot in materialSlots)
            {
                if (slot.chance <= 0f || UnityEngine.Random.value > rules.ScaleDropChance(slot.chance, rank)) continue;

                Material_Item_Data material = rules.RollMaterial();
                if (material == null) continue;

                int count = 1;
                if (material.CanStack)
                {
                    int min = Mathf.Max(1, slot.minCount);
                    count = UnityEngine.Random.Range(min, Mathf.Max(min, slot.maxCount) + 1);
                    count = rules.ScaleCount(count, rank);
                    if (count <= 0) continue;
                }

                DropBuffer.Add(new Loot_Drop { item = material, count = count });
            }
        }

        SpawnDrops(DropBuffer, transform.position, scatterRadius);
        DropBuffer.Clear();
    }

    /// <summary>
    /// Rải vật phẩm quanh center (đặt lên NavMesh). Farming: gắn RunRank để vào túi lượt (runRank &lt; 0 = Rank hiện tại của Director).
    /// Boss_Signature dùng cho loot đặc trưng, truyền Rank của boss để đồ của Rank đã xong vào thẳng Inventory.
    /// </summary>
    public static void SpawnDrops(List<Loot_Drop> drops, Vector3 center, float radius, int runRank = -1)
    {
        foreach (Loot_Drop drop in drops)
        {
            if (drop.item == null || drop.count <= 0) continue;
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 position = center + new Vector3(offset.x, 0f, offset.y);

            // Đặt lên mặt NavMesh để vật phẩm nằm đúng mặt đất và Player tới nhặt được.
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) position = hit.position;
            else position = center;

            World_Item spawned = World_Item.Spawn(drop.item, drop.count, null, position);
            if (spawned != null && Scene_Spawn_Director.IsFarming) spawned.RunRank = runRank >= 0 ? runRank : Scene_Spawn_Director.Active.CurrentRank;
        }
    }

    private void OnValidate()
    {
        if (coinMax < coinMin) coinMax = coinMin;
    }
}
