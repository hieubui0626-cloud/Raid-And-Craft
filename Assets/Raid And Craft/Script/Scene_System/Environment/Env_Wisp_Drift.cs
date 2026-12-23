using UnityEngine;

/// <summary>Ma trơi lơ lửng: trôi chậm quanh vị trí đặt ban đầu. Chỉ chạy khi Play.</summary>
[DisallowMultipleComponent]
public class Env_Wisp_Drift : MonoBehaviour
{
    [SerializeField, Min(0f)] private float radius = 0.7f;
    [SerializeField, Min(0f)] private float bob = 0.35f;
    [SerializeField, Min(0f)] private float speed = 0.25f;

    private Vector3 origin;
    private float seed;

    private void Awake()
    {
        origin = transform.localPosition;
        seed = Random.value * 100f;
    }

    private void Update()
    {
        float t = Time.time * speed;
        transform.localPosition = origin + new Vector3(
            (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f * radius,
            Mathf.Sin((t + seed) * 4f) * bob,
            (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * radius);
    }
}
