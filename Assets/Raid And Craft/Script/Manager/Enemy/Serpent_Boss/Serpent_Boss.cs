using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss Sơn Lâm Thiên Vương (bản thử bằng hình khối): đứng cố định quanh sàn Serpent_Arena, KHÔNG dùng Enemy_AI và NavMeshAgent.
/// - Đầu là phần đánh chính: trồi lên ở một trong các điểm nửa Bắc của sàn, bám theo Player, đớp hoặc phun nọc vài lượt rồi lặn, đổi chỗ.
///   Đớp xong đầu kẹt lại trên sàn: lúc để cận chiến đánh trả.
/// - Đuôi là chướng ngại vật (từ phase 1): đập xuống chia sàn, dồn Player vào phần nhỏ; đầu trồi lên ở phía gần Player.
/// - Phase 2: vòng thân siết lại, đớp hai lần liền.
/// Phase lấy từ Boss_Signature (mục 0 = thêm đuôi, mục 1 = siết vòng).
/// Gốc transform đi theo đầu ở mặt đất (cao 1 m như các Unit khác) để đòn của Player tính đúng hướng.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Character_Stats))]
[RequireComponent(typeof(Skill_Caster))]
[RequireComponent(typeof(Boss_Signature))]
public class Serpent_Boss : MonoBehaviour
{
    private const float RootHeight = 1f;
    private const float NeckRadius = 1f;
    private const int NeckPieces = 11;

    [Header("Đòn đánh")]
    [Tooltip("Skill dùng để tính sát thương (tên, loại). Sát thương từng đòn = Damage x hệ số bên dưới.")]
    [SerializeField] private Skill_Data skill;
    [SerializeField] private Damage_Effect damage;
    [SerializeField, Min(0f)] private float biteScale = 1f;
    [SerializeField, Min(0f)] private float tailScale = 1.2f;
    [Tooltip("Mỗi nhịp 0.5 giây đứng trong vũng nọc.")]
    [SerializeField, Min(0f)] private float venomScale = 0.15f;

    [Header("Đầu")]
    [Tooltip("Các góc đầu có thể trồi lên (0 = Đông, 90 = Bắc). Không đặt ở phía Nam: đầu sẽ che Player.")]
    [SerializeField] private float[] entryAngles = { 15f, 52f, 90f, 128f, 165f };
    [SerializeField, Min(0.3f)] private float emergeWarning = 1.5f;
    [Tooltip("Số đòn trước khi lặn, từ x tới y.")]
    [SerializeField] private Vector2Int attacksPerEntry = new Vector2Int(2, 3);
    [Tooltip("Đầu giữ khoảng cách này với Player (m).")]
    [SerializeField, Min(2f)] private float hoverDistance = 5.5f;
    [SerializeField, Min(1f)] private float headSpeed = 6f;
    [SerializeField, Min(1f)] private float headHeight = 2.6f;

    [Header("Đớp")]
    [SerializeField, Min(0.3f)] private float biteWarning = 1.1f;
    [SerializeField, Min(0.5f)] private float biteRadius = 2f;
    [Tooltip("Đầu kẹt lại sau khi đớp (giây).")]
    [SerializeField, Min(0f)] private float stuckTime = 2.4f;

    [Header("Phun nọc")]
    [SerializeField, Range(0f, 1f)] private float spitChance = 0.35f;
    [SerializeField, Min(0.3f)] private float spitWarning = 1f;
    [SerializeField, Min(0.5f)] private float poolRadius = 1.8f;
    [SerializeField, Min(1f)] private float poolDuration = 7f;
    [SerializeField, Range(0f, 0.9f)] private float poolSlow = 0.3f;

    [Header("Đuôi")]
    [SerializeField, Min(0.5f)] private float tailWidth = 1.5f;
    [Tooltip("Lối chừa ở chóp đuôi (m). Phần đi lọt = số này trừ khoảng 1 m bề ngang người.")]
    [SerializeField, Min(2.5f)] private float tailGap = 4f;
    [Tooltip("Đuôi nằm cách tâm sàn bao xa theo tỉ lệ bán kính (0 = chia đôi đều).")]
    [SerializeField, Range(0f, 0.7f)] private float tailOffset = 0.3f;
    [SerializeField, Min(0.5f)] private float tailWarning = 1.5f;
    [SerializeField, Min(1f)] private float tailHold = 11f;
    [SerializeField, Min(0f)] private float tailRest = 4f;

    [Header("Hình")]
    [SerializeField] private Telegraph_Theme theme;
    [SerializeField] private Material dustMaterial;
    [SerializeField] private Color dustColor = new Color(0.35f, 0.32f, 0.28f, 0.5f);
    [SerializeField] private Material baseMaterial;
    [SerializeField] private Color headColor = new Color(0.55f, 0.52f, 0.43f);
    [SerializeField] private Color eyeColor = new Color(0.72f, 0.83f, 0.2f);
    [SerializeField] private Color venomColor = new Color(0.33f, 0.42f, 0.08f);

    private Character_Stats stats;
    private Skill_Caster caster;
    private Boss_Signature signature;
    private Serpent_Arena arena;
    private Serpent_Tail tail;
    private Character_Stats player;
    private UnityEngine.AI.NavMeshAgent playerAgent;

    private Collider[] hitboxes;
    private Transform head, jaw;
    private readonly Transform[] neck = new Transform[NeckPieces];
    private Material headMaterial, eyeMaterial, venomMaterial;

    private int phase;          // số phase đã vào
    private bool squeezed;
    private bool headVisible;
    private float entryAngle = 90f;
    private Vector3 ground;     // chỗ đầu đang đứng trên mặt đất, theo tâm sàn
    private float lift;         // độ cao đầu
    private float pitch;        // cúi xuống (độ)
    private float tailAngle = 999f;

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
        caster = GetComponent<Skill_Caster>();
        signature = GetComponent<Boss_Signature>();
        hitboxes = GetComponentsInChildren<Collider>();
        headMaterial = Serpent_Blockout.Tint(baseMaterial, headColor);
        eyeMaterial = Serpent_Blockout.Tint(baseMaterial, eyeColor);
        venomMaterial = Serpent_Blockout.Tint(baseMaterial, venomColor);
        BuildHead();
        SetHeadVisible(false);
    }

    private void OnEnable()
    {
        signature.OnPhaseEntered += HandlePhase;
        stats.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        signature.OnPhaseEntered -= HandlePhase;
        stats.OnDeath -= HandleDeath;
    }

    private void OnDestroy()
    {
        // Vũng nọc có thể còn giữ material tới lúc tan hẳn.
        Destroy(headMaterial);
        Destroy(eyeMaterial);
        Destroy(venomMaterial, 1f);
        if (tail != null) Destroy(tail.gameObject);
    }

    private void Start()
    {
        arena = Serpent_Arena.Active;
        if (arena == null || skill == null || damage == null)
        {
            Debug.LogError($"[{nameof(Serpent_Boss)}] Cần một Serpent_Arena trong Scene, và phải gán Skill, Damage.", this);
            enabled = false;
            return;
        }
        // Nằm trong Scene chứ không theo boss: gốc boss chạy theo đầu.
        tail = Serpent_Tail.Create(arena.transform, headMaterial, tailWidth);
        ground = Serpent_Geometry.OnCircle(entryAngle, arena.CurrentRadius);
        ApplyPose();
        StartCoroutine(Fight());
    }

    private void HandlePhase(int index) => phase = index + 1;

    // ------------------------------------------------------------------
    // Nhịp trận đấu
    // ------------------------------------------------------------------

    private IEnumerator Fight()
    {
        while (!PlayerInside()) yield return null;
        yield return arena.Seal(player);
        StartCoroutine(TailLoop());

        while (true)
        {
            if (phase >= 2 && !squeezed)
            {
                squeezed = true;
                // Đuôi đang nằm thì nhấc lên trước, không để thân trượt đè qua. arena.IsSqueezing bật ngay nên TailLoop không hạ thêm.
                yield return SqueezeArena();
            }
            yield return Emerge();
            int attacks = Random.Range(attacksPerEntry.x, attacksPerEntry.y + 1);
            for (int i = 0; i < attacks && !(phase >= 2 && !squeezed); i++)
            {
                yield return Track(Random.Range(0.8f, 1.4f));
                if (Random.value < spitChance) yield return Spit();
                else yield return Bite();
            }
            yield return Submerge();
        }
    }

    private bool PlayerInside()
    {
        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go == null || !go.TryGetComponent(out player)) return false;
            playerAgent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
        }
        return !player.IsDead && PlayerPoint().magnitude < arena.CurrentRadius - 2.5f;
    }

    private IEnumerator SqueezeArena()
    {
        Coroutine squeeze = arena.StartCoroutine(arena.Squeeze());
        yield return squeeze;
    }

    private IEnumerator TailLoop()
    {
        while (true)
        {
            while (phase < 1 || (phase >= 2 && !squeezed) || arena.IsSqueezing || player.IsDead) yield return null;

            Tail_Placement place = Serpent_Geometry.PickTail(PlayerPoint(), arena.CurrentRadius, tailGap,
                                                             arena.CurrentRadius * tailOffset, entryAngle, tailAngle);
            tailAngle = Serpent_Geometry.AngleOf(place.origin);
            Vector3 from = arena.Center + place.origin;
            if (theme != null) theme.Show(Telegraph_Hint.Crack, Telegraph_Shape.Lane, from, place.direction, new Vector2(tailWidth + 0.6f, place.length), 0f, tailWarning + 0.16f);
            yield return tail.Slam(place, arena.Center, tailWarning);

            for (float d = 1f; d < place.length; d += 2f) Dust(from + place.direction * d, 0.8f, 8);
            yield return KnockAside(place);
            tail.Block();

            // Vào phase siết vòng thì nhấc sớm.
            for (float t = 0f; t < tailHold && !(phase >= 2 && !squeezed) && !arena.IsSqueezing; t += Time.deltaTime) yield return null;
            yield return tail.Lift(0.8f);
            yield return new WaitForSeconds(tailRest);
        }
    }

    // Ai ở dưới đuôi thì dính đòn và bị hất sang bên gần hơn, xong mới bật tường (tường bật khi còn đứng dưới sẽ làm Player nhảy chỗ).
    private IEnumerator KnockAside(Tail_Placement place)
    {
        Vector3 p = PlayerPoint();
        float along = place.Along(p), side = place.Side(p), clear = tailWidth * 0.5f + 0.8f;
        if (player.IsDead || along < -0.5f || along > place.length + 0.4f || Mathf.Abs(side) >= clear) yield break;

        if (Mathf.Abs(side) <= tailWidth * 0.5f + 0.3f) Hit(player, tailScale);
        var right = new Vector3(place.direction.z, 0f, -place.direction.x);
        Vector3 push = right * ((side >= 0f ? 1f : -1f) * clear - side);
        const float time = 0.15f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            if (playerAgent != null && playerAgent.enabled && playerAgent.isOnNavMesh)
                playerAgent.Move(push * (Mathf.Min(Time.deltaTime, time - t) / time));
            yield return null;
        }
    }

    // ------------------------------------------------------------------
    // Đầu
    // ------------------------------------------------------------------

    // Điểm gần Player nhất nhưng khác chỗ vừa đứng.
    private float PickEntry()
    {
        float playerAngle = Serpent_Geometry.AngleOf(PlayerPoint()), best = 90f, bestScore = float.MaxValue;
        foreach (float a in entryAngles)
        {
            if (entryAngles.Length > 1 && Mathf.Approximately(a, entryAngle)) continue;
            float score = Mathf.Abs(Mathf.DeltaAngle(a, playerAngle)) + Random.Range(0f, 45f);
            if (score >= bestScore) continue;
            bestScore = score;
            best = a;
        }
        return best;
    }

    private IEnumerator Emerge()
    {
        entryAngle = PickEntry();
        Vector3 start = Serpent_Geometry.OnCircle(entryAngle, arena.CurrentRadius - 1.2f);
        ground = start;
        pitch = -20f;
        lift = -2.5f;
        ApplyPose();
        // Báo trước: bụi bốc ở mép thân.
        for (float t = 0f; t < emergeWarning; t += 0.25f)
        {
            Dust(arena.Center + Serpent_Geometry.OnCircle(entryAngle + Random.Range(-6f, 6f), arena.CurrentRadius), 1.2f, 6);
            yield return Wait(0.25f);
        }
        SetHeadVisible(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            lift = Mathf.Lerp(-2.5f, headHeight + 0.8f, Mathf.SmoothStep(0f, 1f, t));
            ApplyPose();
            yield return null;
        }
        SetHittable(true);
    }

    private IEnumerator Submerge()
    {
        SetHittable(false);
        Vector3 from = ground, to = Serpent_Geometry.OnCircle(entryAngle, arena.CurrentRadius + 1f);
        float high = lift;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            ground = Vector3.Lerp(from, to, k);
            lift = Mathf.Lerp(high, -2.5f, k * k);
            ApplyPose();
            yield return null;
        }
        SetHeadVisible(false);
    }

    // Lơ lửng trước mặt Player, về phía điểm trồi lên.
    private IEnumerator Track(float time)
    {
        for (float t = 0f; t < time || player.IsDead; t += Time.deltaTime)
        {
            if (!caster.IsControlled)
            {
                Vector3 p = PlayerPoint(), entry = Serpent_Geometry.OnCircle(entryAngle, arena.CurrentRadius), back = entry - p;
                Vector3 goal = p + back.normalized * Mathf.Min(hoverDistance, back.magnitude);
                Drift(Vector3.ClampMagnitude(goal, arena.CurrentRadius - 1.3f), headHeight, 0f, headSpeed);
            }
            yield return null;
        }
    }

    private IEnumerator Bite()
    {
        int count = phase >= 2 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            Vector3 target = Vector3.ClampMagnitude(PlayerPoint(), arena.CurrentRadius - 0.8f);
            float warning = i == 0 ? biteWarning : biteWarning * 0.75f;
            const float strike = 0.14f;
            if (theme != null) theme.Show(Telegraph_Hint.Swirl_In, Telegraph_Shape.Circle, arena.Center + target, Forward(), new Vector2(biteRadius, 0f), 360f, warning);

            // Rướn lên, há miệng.
            Vector3 rear = ground + (ground - target).normalized * 1.2f;
            for (float t = 0f; t < warning - strike; t += Time.deltaTime)
            {
                Drift(rear, headHeight + 1.2f, -25f, 3f);
                Look(target);
                jaw.localEulerAngles = new Vector3(Mathf.Lerp(5f, 40f, t / warning), 0f, 0f);
                yield return null;
            }
            Vector3 from = ground;
            float high = lift;
            for (float t = 0f; t < 1f; t += Time.deltaTime / strike)
            {
                ground = Vector3.Lerp(from, target, t);
                lift = Mathf.Lerp(high, 0.7f, t * t);
                pitch = Mathf.Lerp(-25f, 25f, t);
                ApplyPose();
                yield return null;
            }
            ground = target;
            lift = 0.7f;
            jaw.localEulerAngles = new Vector3(5f, 0f, 0f);
            ApplyPose();
            Dust(arena.Center + target, biteRadius * 0.6f, 22);
            HitCircle(arena.Center + target, biteRadius, biteScale);
            yield return Wait(i == count - 1 ? stuckTime : 0.35f);
        }
    }

    private IEnumerator Spit()
    {
        // Một vũng dưới chân, hai vũng đón đường chạy; ở phần sàn hẹp thì khó né cả ba.
        Vector3 p = PlayerPoint(), move = playerAgent != null ? playerAgent.velocity : Vector3.zero;
        move.y = 0f;
        Vector3 ahead = move.sqrMagnitude > 0.5f ? move.normalized : new Vector3(Random.value - 0.5f, 0f, Random.value - 0.5f).normalized;
        var side = new Vector3(ahead.z, 0f, -ahead.x);
        var spots = new[] { p, p + ahead * 3.6f, p + side * (Random.value < 0.5f ? 3.6f : -3.6f) };
        for (int i = 0; i < spots.Length; i++)
        {
            spots[i] = Vector3.ClampMagnitude(spots[i], arena.CurrentRadius - 1f);
            if (theme != null) theme.Show(Telegraph_Hint.Swirl_In, Telegraph_Shape.Circle, arena.Center + spots[i], Vector3.forward, new Vector2(poolRadius, 0f), 360f, spitWarning);
        }

        const float flight = 0.45f;
        for (float t = 0f; t < spitWarning - flight; t += Time.deltaTime)
        {
            Drift(ground, headHeight + 0.8f, -15f, 3f);
            Look(p);
            jaw.localEulerAngles = new Vector3(30f, 0f, 0f);
            yield return null;
        }

        Vector3 mouth = head.position + head.forward * 1.4f;
        var drops = new Transform[spots.Length];
        for (int i = 0; i < drops.Length; i++)
            drops[i] = Serpent_Blockout.Shape(PrimitiveType.Sphere, "Venom_Drop", arena.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.6f, venomMaterial);
        for (float t = 0f; t < 1f; t += Time.deltaTime / flight)
        {
            for (int i = 0; i < drops.Length; i++)
                drops[i].position = Vector3.Lerp(mouth, arena.Center + spots[i], t) + Vector3.up * (4f * t * (1f - t) * 1.5f);
            yield return null;
        }
        var context = new Skill_Context(caster, skill, player.transform.position);
        for (int i = 0; i < drops.Length; i++)
        {
            Destroy(drops[i].gameObject);
            Venom_Pool.Create(Ground_Telegraph.OnGround(arena.Center + spots[i]), poolRadius, poolDuration, venomMaterial, context, damage, venomScale, poolSlow);
        }
        jaw.localEulerAngles = new Vector3(5f, 0f, 0f);
        yield return Wait(0.5f);
    }

    private void Drift(Vector3 goal, float height, float tilt, float speed)
    {
        ground = Vector3.MoveTowards(ground, goal, speed * Time.deltaTime);
        lift = Mathf.MoveTowards(lift, height, 4f * Time.deltaTime);
        pitch = Mathf.MoveTowards(pitch, tilt, 90f * Time.deltaTime);
        Look(PlayerPoint());
    }

    private void Look(Vector3 point)
    {
        Vector3 d = point - ground;
        d.y = 0f;
        if (d.sqrMagnitude > 0.04f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 220f * Time.deltaTime);
        ApplyPose();
    }

    // Chờ; bị khống chế (Freeze) thì đồng hồ đứng lại.
    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds;)
        {
            if (!caster.IsControlled) t += Time.deltaTime;
            yield return null;
        }
    }

    // ------------------------------------------------------------------
    // Sát thương
    // ------------------------------------------------------------------

    private void Hit(Character_Stats target, float scale) =>
        Skill_Hit.Apply(new Skill_Context(caster, skill, target.transform.position), target, damage, scale, null, 0f, 0f, 0f, this);

    private void HitCircle(Vector3 center, float radius, float scale)
    {
        List<Character_Stats> found = Skill_Targeting.Rent();
        Skill_Targeting.FindInArc(center + Vector3.up, Vector3.forward, radius + 1f, 360f, 0, caster.TargetMask, stats, found);
        foreach (Character_Stats target in found)
        {
            Vector3 d = target.transform.position - center;
            d.y = 0f;
            if (d.magnitude <= radius + 0.25f) Hit(target, scale);
        }
        Skill_Targeting.Release(found);
    }

    private void HandleDeath()
    {
        StopAllCoroutines();
        SetHittable(false);
        if (arena != null) arena.Open();
        StartCoroutine(Die());
    }

    private IEnumerator Die()
    {
        if (tail != null) tail.StartCoroutine(tail.Lift(1.2f));
        float high = lift, tilt = pitch;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            lift = Mathf.Lerp(high, 0.6f, t * t);
            pitch = Mathf.Lerp(tilt, 15f, t);
            ApplyPose();
            yield return null;
        }
        Dust(arena.Center + ground, 1.5f, 26);
        Destroy(gameObject, 4f);
    }

    // ------------------------------------------------------------------
    // Hình khối tạm
    // ------------------------------------------------------------------

    private Vector3 PlayerPoint()
    {
        Vector3 p = player.transform.position - arena.Center;
        p.y = 0f;
        return p;
    }

    private Vector3 Forward() { Vector3 f = transform.forward; f.y = 0f; return f; }

    private void Dust(Vector3 at, float size, int count) =>
        Impact_FX.Dust(dustMaterial, Ground_Telegraph.OnGround(at), size, 2f + size, 1f + size * 0.4f, count, dustColor);

    private void SetHittable(bool on) { foreach (Collider c in hitboxes) if (c != null) c.enabled = on; }

    private void SetHeadVisible(bool on)
    {
        headVisible = on;
        head.gameObject.SetActive(on);
        foreach (Transform n in neck) n.gameObject.SetActive(on);
        if (!on) SetHittable(false);
    }

    private void BuildHead()
    {
        head = new GameObject("Head").transform;
        head.SetParent(transform, false);
        Serpent_Blockout.Shape(PrimitiveType.Sphere, "Skull", head, Vector3.zero, Vector3.zero, new Vector3(2f, 1.4f, 2.4f), headMaterial);
        Serpent_Blockout.Shape(PrimitiveType.Cube, "Snout", head, new Vector3(0f, 0f, 1.2f), Vector3.zero, new Vector3(1.3f, 0.7f, 1.4f), headMaterial);
        for (int s = -1; s <= 1; s += 2)
        {
            Serpent_Blockout.Shape(PrimitiveType.Sphere, "Eye", head, new Vector3(0.62f * s, 0.42f, 0.75f), Vector3.zero, Vector3.one * 0.32f, eyeMaterial);
            Serpent_Blockout.Shape(PrimitiveType.Cube, "Spike", head, new Vector3(0.7f * s, 0.6f, -0.6f), new Vector3(-35f, 12f * s, 0f), new Vector3(0.25f, 0.25f, 1.1f), headMaterial);
        }
        jaw = new GameObject("Jaw").transform;
        jaw.SetParent(head, false);
        jaw.localPosition = new Vector3(0f, -0.35f, 0.2f);
        Serpent_Blockout.Shape(PrimitiveType.Cube, "Jaw_Shape", jaw, new Vector3(0f, -0.1f, 0.8f), Vector3.zero, new Vector3(1.15f, 0.3f, 1.6f), headMaterial);
        for (int i = 0; i < NeckPieces; i++)
        {
            float size = NeckRadius * 2f * Mathf.Lerp(1.15f, 0.8f, (float)i / (NeckPieces - 1));
            neck[i] = Serpent_Blockout.Shape(PrimitiveType.Sphere, "Neck_" + i, transform, Vector3.zero, Vector3.zero, Vector3.one * size, headMaterial);
        }
    }

    // Đặt gốc, đầu và các đốt cổ (đường cong từ mép thân tới sau gáy).
    private void ApplyPose()
    {
        transform.position = arena.Center + ground + Vector3.up * RootHeight;
        if (!headVisible) return;
        head.position = arena.Center + ground + Vector3.up * lift;
        head.localEulerAngles = new Vector3(pitch, 0f, 0f);

        Vector3 a = arena.Center + Serpent_Geometry.OnCircle(entryAngle, arena.CurrentRadius + arena.BodyThickness * 0.5f) + Vector3.up * 0.6f;
        Vector3 d = head.position - head.forward * 0.9f;
        float reach = Vector3.Distance(a, d);
        Vector3 b = a + Vector3.up * Mathf.Clamp(reach * 0.45f, 0.5f, 3.5f);
        Vector3 c = d - Forward().normalized * reach * 0.3f + Vector3.up * 0.8f;
        for (int i = 0; i < NeckPieces; i++)
        {
            float t = (float)i / (NeckPieces - 1), u = 1f - t;
            neck[i].position = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }
    }
}
