using UnityEngine;

/// <summary>Nhấp nháy nhẹ cho đèn đuốc (Perlin noise). Chỉ chạy khi Play, rất rẻ (1 phép noise / frame / đèn).</summary>
[DisallowMultipleComponent]
public class Env_Light_Flicker : MonoBehaviour
{
    public Light target;
    [Range(0f, 1f)] public float amount = 0.25f;
    [Min(0f)] public float speed = 6f;

    private float baseIntensity;
    private float seed;

    private void Awake()
    {
        if (target == null) target = GetComponentInChildren<Light>();
        if (target != null) baseIntensity = target.intensity;
        seed = Random.value * 100f;
    }

    private void Update()
    {
        if (target == null) return;
        float n = Mathf.PerlinNoise(Time.time * speed, seed);
        target.intensity = baseIntensity * (1f - amount + 2f * amount * n);
    }
}
