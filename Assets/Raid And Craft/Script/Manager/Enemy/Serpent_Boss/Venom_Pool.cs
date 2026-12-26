using System.Collections.Generic;
using UnityEngine;

/// <summary>Vũng nọc trên sàn: đứng trong đó thì cứ mỗi nhịp dính sát thương và bị chậm. Tự tan khi hết giờ.</summary>
public class Venom_Pool : MonoBehaviour
{
    private const float TickInterval = 0.5f;
    private const float FadeTime = 0.6f;

    private Skill_Context context;
    private Damage_Effect damage;
    private Transform disc;
    private float radius, scale, slow, endTime, nextTick, bornTime;

    public static Venom_Pool Create(Vector3 ground, float radius, float duration, Material material, Skill_Context context, Damage_Effect damage, float scale, float slow)
    {
        var pool = new GameObject("Venom_Pool").AddComponent<Venom_Pool>();
        pool.transform.position = ground;
        pool.context = context;
        pool.damage = damage;
        pool.radius = radius;
        pool.scale = scale;
        pool.slow = slow;
        pool.bornTime = Time.time;
        pool.endTime = Time.time + duration;
        pool.nextTick = Time.time + 0.25f; // vừa rơi xuống thì còn kịp bước ra
        pool.disc = Serpent_Blockout.Shape(PrimitiveType.Cylinder, "Disc", pool.transform, new Vector3(0f, 0.03f, 0f), Vector3.zero, Vector3.zero, material);
        return pool;
    }

    private void Update()
    {
        // Boss chết hoặc bị xoá thì nọc cũng tan.
        bool alive = context.Caster != null && !context.Stats.IsDead;
        if (!alive) endTime = Mathf.Min(endTime, Time.time + FadeTime);
        float left = endTime - Time.time;
        if (left <= 0f) { Destroy(gameObject); return; }

        float size = radius * 2f * Mathf.Clamp01((Time.time - bornTime) / 0.2f) * Mathf.Clamp01(left / FadeTime);
        disc.localScale = new Vector3(size, 0.02f, size);

        if (!alive || left < FadeTime || Time.time < nextTick) return;
        nextTick = Time.time + TickInterval;
        List<Character_Stats> found = Skill_Targeting.Rent();
        Skill_Targeting.FindInArc(transform.position + Vector3.up, Vector3.forward, radius + 1f, 360f, 0, context.Caster.TargetMask, context.Stats, found);
        foreach (Character_Stats target in found)
        {
            Vector3 d = target.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= radius) Skill_Hit.Apply(context, target, damage, scale, null, 0f, slow, TickInterval + 0.2f, this);
        }
        Skill_Targeting.Release(found);
    }
}
