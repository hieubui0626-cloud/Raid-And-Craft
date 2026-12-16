using UnityEngine;

/// <summary>
/// Rung camera cộng thêm lên vị trí camera mà KHÔNG làm lệch việc camera bám Player:
/// Update gỡ độ lệch của frame trước (trước khi Player_Controller.LateUpdate tính vị trí),
/// LateUpdate (chạy sau cùng) cộng độ lệch mới. Combat_Feedback tự thêm vào Main Camera.
/// </summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public class Camera_Shake : MonoBehaviour
{
    private Vector3 appliedOffset;
    private float amplitude;
    private float timeLeft;
    private float duration;
    private float frequency = 30f;
    private float seed;

    /// <summary>Rung một lần. Rung mạnh hơn đè rung yếu đang chạy.</summary>
    public void Shake(float newAmplitude, float newDuration, float newFrequency)
    {
        if (newAmplitude <= 0f || newDuration <= 0f) return;
        float current = duration > 0f ? amplitude * (timeLeft / duration) : 0f;
        if (newAmplitude < current) return;

        amplitude = newAmplitude;
        duration = timeLeft = newDuration;
        frequency = newFrequency;
        seed = Random.value * 100f;
    }

    private void Update()
    {
        transform.position -= appliedOffset;
        appliedOffset = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (timeLeft <= 0f) return;

        timeLeft -= Time.unscaledDeltaTime;
        float strength = amplitude * Mathf.Clamp01(timeLeft / duration);
        float t = Time.unscaledTime * frequency;
        var offset = new Vector3(
            (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f,
            (Mathf.PerlinNoise(seed + 10f, t) - 0.5f) * 2f,
            0f) * strength;

        appliedOffset = transform.rotation * offset; // rung theo mặt phẳng màn hình
        transform.position += appliedOffset;
    }

    private void OnDisable()
    {
        transform.position -= appliedOffset;
        appliedOffset = Vector3.zero;
        timeLeft = 0f;
    }
}
