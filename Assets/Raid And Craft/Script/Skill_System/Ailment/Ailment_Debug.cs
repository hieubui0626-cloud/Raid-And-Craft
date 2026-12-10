using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// DEBUG Ailment (gắn lên Player). Chỉ để thử, tắt/xoá khi build thật. Hai cách:
/// 1) ÉP CƠ HỘI khi đánh thật: Force Player -> Enemy / Force Enemy -> Player = cơ hội (%) thay cho cơ hội thật
///    (vẫn cần đòn có loại sát thương phù hợp, không bị block). Only Selected Type = chỉ ép loại đang chọn.
/// 2) GÂY THẲNG (không cần đánh): như thể trúng một đòn bằng Debug Hit Percent % MaxHealth của mục tiêu.
///    - Apply To Player Key (F9): quái gần nhất gây Selected Type lên Player.
///    - Apply To Enemies Key (F10): Player gây Selected Type lên quái trong Enemy Radius (hoặc quái gần nhất).
///    - Cycle Type Key (F11): đổi Selected Type. Clear Key (F12): xoá mọi Ailment trên Player và quái xung quanh.
///    Hoặc chuột phải component -> các mục "Debug: ...".
/// </summary>
[DisallowMultipleComponent]
public class Ailment_Debug : MonoBehaviour
{
    [Header("Ép cơ hội khi đánh thật")]
    [Tooltip("Bật để ép cơ hội Player -> quái.")]
    [SerializeField] private bool forcePlayerToEnemy;
    [SerializeField, Range(0f, 100f)] private float playerToEnemyChance = 100f;
    [Tooltip("Bật để ép cơ hội quái -> Player.")]
    [SerializeField] private bool forceEnemyToPlayer;
    [SerializeField, Range(0f, 100f)] private float enemyToPlayerChance = 100f;
    [Tooltip("Chỉ ép loại Selected Type (các loại khác dùng cơ hội thật).")]
    [SerializeField] private bool onlySelectedType;

    [Header("Gây thẳng")]
    [SerializeField] private Ailment_Type selectedType = Ailment_Type.Bleed;
    [Tooltip("Đòn giả gây bấy nhiêu % MaxHealth của mục tiêu (quyết định độ mạnh DoT/debuff và ngưỡng Freeze).")]
    [SerializeField, Range(1f, 100f)] private float debugHitPercent = 10f;
    [Tooltip("Bán kính tìm quái khi gây lên quái. 0 = chỉ quái gần nhất.")]
    [SerializeField, Min(0f)] private float enemyRadius = 8f;

    [Header("Phím")]
    [SerializeField] private bool enableHotkeys = true;
    [SerializeField] private Key applyToPlayerKey = Key.F9;
    [SerializeField] private Key applyToEnemiesKey = Key.F10;
    [SerializeField] private Key cycleTypeKey = Key.F11;
    [SerializeField] private Key clearKey = Key.F12;

    private Character_Stats player;

    private void Awake() => player = GetComponent<Character_Stats>();

    private void OnEnable() => SyncForce();
    private void OnValidate() { if (Application.isPlaying && isActiveAndEnabled) SyncForce(); }

    private void OnDisable()
    {
        Ailment_Applier.DebugChancePlayerToEnemy = -1f;
        Ailment_Applier.DebugChanceEnemyToPlayer = -1f;
        Ailment_Applier.DebugOnlyType = null;
    }

    private void SyncForce()
    {
        Ailment_Applier.DebugChancePlayerToEnemy = forcePlayerToEnemy ? playerToEnemyChance : -1f;
        Ailment_Applier.DebugChanceEnemyToPlayer = forceEnemyToPlayer ? enemyToPlayerChance : -1f;
        Ailment_Applier.DebugOnlyType = onlySelectedType ? selectedType : (Ailment_Type?)null;
    }

    private void Update()
    {
        if (!enableHotkeys || Keyboard.current == null) return;
        if (Keyboard.current[applyToPlayerKey].wasPressedThisFrame) ApplyToPlayer();
        if (Keyboard.current[applyToEnemiesKey].wasPressedThisFrame) ApplyToEnemies();
        if (Keyboard.current[cycleTypeKey].wasPressedThisFrame) CycleType();
        if (Keyboard.current[clearKey].wasPressedThisFrame) ClearAll();
    }

    [ContextMenu("Debug: Quái -> Player (Selected Type)")]
    public void ApplyToPlayer()
    {
        if (player == null || player.IsDead) return;
        Character_Stats source = FindNearestEnemy(0f);
        Apply(source, player);
        Debug.Log($"[{nameof(Ailment_Debug)}] {selectedType} -> Player (nguồn: {(source != null ? source.name : "không có")}).", this);
    }

    [ContextMenu("Debug: Player -> Quái (Selected Type)")]
    public void ApplyToEnemies()
    {
        if (player == null) return;

        int count = 0;
        if (enemyRadius <= 0f)
        {
            Character_Stats nearest = FindNearestEnemy(0f);
            if (nearest != null) { Apply(player, nearest); count = 1; }
        }
        else
        {
            foreach (Character_Stats c in FindObjectsByType<Character_Stats>(FindObjectsSortMode.None))
            {
                if (!IsEnemy(c) || Vector3.Distance(c.transform.position, transform.position) > enemyRadius) continue;
                Apply(player, c);
                count++;
            }
        }
        Debug.Log($"[{nameof(Ailment_Debug)}] {selectedType} -> {count} quái.", this);
    }

    [ContextMenu("Debug: Đổi loại Ailment")]
    public void CycleType()
    {
        int n = System.Enum.GetValues(typeof(Ailment_Type)).Length;
        selectedType = (Ailment_Type)(((int)selectedType + 1) % n);
        SyncForce();
        Debug.Log($"[{nameof(Ailment_Debug)}] Selected Type = {selectedType}", this);
    }

    [ContextMenu("Debug: Xoá mọi Ailment")]
    public void ClearAll()
    {
        foreach (Ailment_Controller c in FindObjectsByType<Ailment_Controller>(FindObjectsSortMode.None)) c.ClearAll();
        Debug.Log($"[{nameof(Ailment_Debug)}] Đã xoá mọi Ailment.", this);
    }

    private void Apply(Character_Stats source, Character_Stats target)
    {
        if (target == null || target.IsDead) return;
        Ailment_Data data = Ailment_Database.Get(selectedType);
        float hit = Mathf.Max(1f, target.MaxHealth) * debugHitPercent / 100f;
        Ailment_Controller.GetOrAdd(target).Apply(data, source, hit);
    }

    private bool IsEnemy(Character_Stats c) =>
        c != null && c != player && !c.IsDead && c.GetComponent<Player_Skill_Slots>() == null;

    private Character_Stats FindNearestEnemy(float maxDistance)
    {
        Character_Stats best = null;
        float bestDistance = float.MaxValue;
        foreach (Character_Stats c in FindObjectsByType<Character_Stats>(FindObjectsSortMode.None))
        {
            if (!IsEnemy(c)) continue;
            float d = Vector3.Distance(c.transform.position, transform.position);
            if (maxDistance > 0f && d > maxDistance) continue;
            if (d < bestDistance) { bestDistance = d; best = c; }
        }
        return best;
    }
}
