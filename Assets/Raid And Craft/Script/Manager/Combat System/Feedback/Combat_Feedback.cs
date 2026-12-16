using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Cảm giác đánh" (A5): nghe Combat_Events.OnAnyAttackResolved rồi tạo hit-stop, rung camera, nháy màu, âm thanh.
/// Tự khởi động khi vào game nếu có Resources/Combat_Feedback_Config (không cần đặt vào Scene), sống qua mọi Scene.
/// </summary>
public class Combat_Feedback : MonoBehaviour
{
    private const string PlayerTag = "Player";
    private const int AudioPoolSize = 8;

    public static Combat_Feedback Instance { get; private set; }

    private Combat_Feedback_Config config;
    private readonly List<AudioSource> audioPool = new List<AudioSource>();
    private int audioIndex;

    private readonly Dictionary<Animator, float> frozenUntil = new Dictionary<Animator, float>();
    private readonly Dictionary<Animator, float> savedSpeed = new Dictionary<Animator, float>();
    private readonly Dictionary<Character_Stats, Coroutine> flashing = new Dictionary<Character_Stats, Coroutine>();
    private MaterialPropertyBlock block;
    private Player_Health_Vignette vignette;
    private GameObject sparkTemplate;
    private int colorId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var cfg = Resources.Load<Combat_Feedback_Config>(Combat_Feedback_Config.ResourcePath);
        if (cfg == null) return;

        var go = new GameObject(nameof(Combat_Feedback));
        DontDestroyOnLoad(go);
        var feedback = go.AddComponent<Combat_Feedback>();
        feedback.config = cfg;
        if (cfg.healthVignette) feedback.vignette = go.AddComponent<Player_Health_Vignette>();
        if (feedback.vignette != null) feedback.vignette.Init(cfg);
    }

    /// <summary>Bật / tắt toàn bộ lúc chạy (ví dụ menu Settings).</summary>
    public bool Enabled
    {
        get => config != null && config.enabled;
        set { if (config != null) config.enabled = value; }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        block = new MaterialPropertyBlock();

        for (int i = 0; i < AudioPoolSize; i++)
        {
            var child = new GameObject("Audio_" + i);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            audioPool.Add(source);
        }
    }

    private void OnEnable() => Combat_Events.OnAnyAttackResolved += HandleAttack;
    private void OnDisable() => Combat_Events.OnAnyAttackResolved -= HandleAttack;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------

    private static bool IsPlayer(Character_Stats stats) => stats != null && stats.CompareTag(PlayerTag);

    private void HandleAttack(Character_Stats attacker, Character_Stats target, Damage_Result result)
    {
        if (config == null || !config.enabled || target == null) return;

        bool playerAttacks = IsPlayer(attacker);
        bool playerHurt = IsPlayer(target);
        if (config.onlyWhenPlayerInvolved && !playerAttacks && !playerHurt) return;

        colorId = Shader.PropertyToID(config.colorProperty);
        Vector3 position = target.transform.position;

        switch (result.outcome)
        {
            case Damage_Outcome.Hit:
            case Damage_Outcome.Blocked:
                break;
            case Damage_Outcome.Evaded:
                PlaySound(config.missClips, position);
                return; // né: chỉ có âm thanh
            default:
                return; // bỏ qua (mục tiêu đã chết...)
        }

        bool killed = result.wasKilled;
        bool crit = result.isCritical;

        // Âm thanh
        if (killed) PlaySound(config.killClips, position);
        else if (result.WasBlocked) PlaySound(config.blockClips, position);
        else if (crit) PlaySound(config.criticalClips, position);
        else PlaySound(config.hitClips, position);
        if (playerHurt && !killed) PlaySound(config.playerHurtClips, position);

        // Rung camera
        if (config.cameraShake)
        {
            Shake_Settings shake = playerHurt ? config.shakeOnPlayerHurt
                : killed ? config.shakeOnKill
                : crit ? config.shakeOnCritical
                : config.shakeOnHit;
            ShakeCamera(shake);
        }

        // Nháy màu
        if (config.hitFlash && result.damageDealt > 0f) Flash(target);

        // VFX tại điểm trúng
        SpawnHitVfx(attacker, target, killed ? config.killVfxPrefab : crit ? config.criticalVfxPrefab : null);

        // Vignette: nháy khi Player bị trúng
        if (playerHurt && vignette != null) vignette.Pulse();

        // Hit-stop
        if (config.hitStop)
        {
            float max = target.MaxHealth;
            bool bigEnough = max <= 0f || result.damageDealt >= max * config.hitStopMinDamagePercent * 0.01f;
            if (killed || bigEnough)
            {
                float time = killed ? config.hitStopKill : crit ? config.hitStopCritical : config.hitStopNormal;
                Freeze(target, time);
                if (attacker != null && attacker != target) Freeze(attacker, time);
            }
        }
    }

    // ------------------------------------------------------------------
    // Hit-stop: hạ animator.speed trong thời gian thật, rồi trả lại
    // ------------------------------------------------------------------

    private void Freeze(Character_Stats unit, float duration)
    {
        if (duration <= 0f) return;
        Animator animator = unit.GetComponentInChildren<Animator>();
        if (animator == null) return;

        float until = Time.unscaledTime + duration;
        if (frozenUntil.TryGetValue(animator, out float existing))
        {
            if (until > existing) frozenUntil[animator] = until; // đang khựng: kéo dài thêm
            return;
        }

        savedSpeed[animator] = animator.speed;
        frozenUntil[animator] = until;
        animator.speed = config.hitStopSpeed;
    }

    private readonly List<Animator> releaseBuffer = new List<Animator>();

    private void Update()
    {
        if (frozenUntil.Count == 0) return;

        releaseBuffer.Clear();
        float now = Time.unscaledTime;
        foreach (var pair in frozenUntil)
            if (pair.Key == null || now >= pair.Value) releaseBuffer.Add(pair.Key);

        foreach (Animator animator in releaseBuffer)
        {
            if (animator != null && savedSpeed.TryGetValue(animator, out float speed)) animator.speed = speed;
            frozenUntil.Remove(animator);
            savedSpeed.Remove(animator);
        }
    }

    // ------------------------------------------------------------------

    private void ShakeCamera(Shake_Settings shake)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        var shaker = cam.GetComponent<Camera_Shake>();
        if (shaker == null) shaker = cam.gameObject.AddComponent<Camera_Shake>();
        shaker.Shake(shake.amplitude, shake.duration, config.shakeFrequency);
    }

    private void Flash(Character_Stats target)
    {
        if (flashing.TryGetValue(target, out Coroutine running) && running != null) StopCoroutine(running);
        flashing[target] = StartCoroutine(FlashRoutine(target));
    }

    private IEnumerator FlashRoutine(Character_Stats target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        SetFlash(renderers, true);
        yield return new WaitForSecondsRealtime(config.flashDuration);
        if (target != null) SetFlash(renderers, false);
        flashing.Remove(target);
    }

    private void SetFlash(Renderer[] renderers, bool on)
    {
        foreach (Renderer r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (on)
            {
                r.GetPropertyBlock(block);
                block.SetColor(colorId, config.flashColor);
                r.SetPropertyBlock(block);
            }
            else
            {
                r.SetPropertyBlock(null);
            }
        }
    }

    // ------------------------------------------------------------------
    // VFX
    // ------------------------------------------------------------------

    // Điểm trúng = điểm trên Collider của mục tiêu gần bên đánh nhất (không có Collider thì ngang ngực).
    // Đòn kết liễu: OnDeath (Enemy_AI) đã TẮT Collider trước khi Report tới đây. Collider tắt thì ClosestPoint(from)
    // trả về nguyên 'from' (= vị trí bên đánh) nên VFX hiện ngay trên Player; vì vậy không gọi ClosestPoint với Collider tắt.
    private static Vector3 HitPoint(Character_Stats attacker, Character_Stats target)
    {
        Collider col = FindCollider(target);
        if (col == null) return target.transform.position + Vector3.up;
        if (!col.enabled) return DisabledColliderPoint(col, attacker, target);

        Vector3 center = col.bounds.center;
        if (attacker == null || col is TerrainCollider) return center;

        Vector3 from = attacker.transform.position;
        from.y = center.y;
        Vector3 p = col is MeshCollider mc && !mc.convex ? col.ClosestPointOnBounds(from) : col.ClosestPoint(from);
        p.y = center.y;
        return p;
    }

    // Ưu tiên Collider đang bật; mục tiêu vừa chết thì mọi Collider đều tắt -> lấy cái đầu tiên.
    private static Collider FindCollider(Character_Stats target)
    {
        Collider first = null;
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
        {
            if (c.enabled) return c;
            if (first == null) first = c;
        }
        return first;
    }

    // Tâm + bán kính ngang tính từ hình dạng (không dùng bounds), rồi lùi ra mép phía bên đánh như đòn thường.
    private static Vector3 DisabledColliderPoint(Collider col, Character_Stats attacker, Character_Stats target)
    {
        Transform t = col.transform;
        Vector3 scale = t.lossyScale;
        float horizontalScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        Vector3 center;
        float radius;

        switch (col)
        {
            case CapsuleCollider cap:
                center = t.TransformPoint(cap.center);
                radius = cap.radius * horizontalScale;
                break;
            case SphereCollider sph:
                center = t.TransformPoint(sph.center);
                radius = sph.radius * horizontalScale;
                break;
            case BoxCollider box:
                center = t.TransformPoint(box.center);
                radius = Mathf.Min(box.size.x * Mathf.Abs(scale.x), box.size.z * Mathf.Abs(scale.z)) * 0.5f;
                break;
            case CharacterController cc:
                center = t.TransformPoint(cc.center);
                radius = cc.radius * horizontalScale;
                break;
            default:
                center = target.transform.position + Vector3.up;
                radius = 0f;
                break;
        }

        if (attacker == null || radius <= 0f) return center;
        Vector3 to = attacker.transform.position - center;
        to.y = 0f;
        float dist = to.magnitude;
        return dist > 0.0001f ? center + to / dist * Mathf.Min(radius, dist) : center;
    }

    private void SpawnHitVfx(Character_Stats attacker, Character_Stats target, GameObject special)
    {
        GameObject prefab = special != null ? special : config.hitVfxPrefab;
        if (prefab == null && !config.builtInHitSpark) return;

        Vector3 point = HitPoint(attacker, target);
        Vector3 dir = attacker != null ? point - attacker.transform.position : -target.transform.forward;
        dir.y = 0f;
        Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity;

        GameObject fx;
        if (prefab != null) fx = Instantiate(prefab, point, rot);
        else
        {
            if (sparkTemplate == null) sparkTemplate = BuildSparkTemplate();
            if (sparkTemplate == null) return;
            fx = Instantiate(sparkTemplate, point, rot);
            fx.SetActive(true);
        }
        Destroy(fx, config.vfxLifetime);
    }

    // Tia chớp nhỏ: Particle System dựng bằng code (một lần), bắn tung theo hình nón về phía sau mục tiêu.
    private GameObject BuildSparkTemplate()
    {
        Material mat = config.sparkMaterial;
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            mat = new Material(shader);
            mat.SetColor("_BaseColor", Color.white);
            // Additive cho sáng
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        var go = new GameObject("Hit_Spark_Template");
        go.SetActive(false);
        go.transform.SetParent(transform, false);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(config.sparkSize * 0.5f, config.sparkSize);
        main.startColor = config.sparkColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true; // vẫn chạy khi hit-stop
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)config.sparkCount) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.05f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 1.5f;
        r.sharedMaterial = mat;

        return go;
    }

    // ------------------------------------------------------------------

    private void PlaySound(AudioClip[] clips, Vector3 position)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        AudioSource source = audioPool[audioIndex];
        audioIndex = (audioIndex + 1) % audioPool.Count;

        source.transform.position = position;
        source.spatialBlend = config.spatialBlend;
        source.pitch = 1f + Random.Range(-config.pitchVariation, config.pitchVariation);
        source.PlayOneShot(clip, config.volume);
    }
}
