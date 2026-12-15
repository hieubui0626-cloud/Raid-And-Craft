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
    private int colorId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var cfg = Resources.Load<Combat_Feedback_Config>(Combat_Feedback_Config.ResourcePath);
        if (cfg == null) return;

        var go = new GameObject(nameof(Combat_Feedback));
        DontDestroyOnLoad(go);
        go.AddComponent<Combat_Feedback>().config = cfg;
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
