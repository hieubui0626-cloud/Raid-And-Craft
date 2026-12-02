using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Một buff đang chạy.</summary>
public sealed class Buff_Instance
{
    public Buff_Effect Effect { get; }
    public float Remaining { get; internal set; }

    internal Buff_Instance(Buff_Effect effect)
    {
        Effect = effect;
        Remaining = effect.Duration;
    }

    /// <summary>Phần thời gian còn lại 0..1.</summary>
    public float Fraction => Mathf.Clamp01(Remaining / Effect.Duration);
}

/// <summary>
/// Các buff đang chạy trên MỘT nhân vật. Tự thêm vào nhân vật ở lần áp buff đầu tiên (GetOrAdd).
/// Dùng lại buff đang chạy thì đếm lại từ đầu. Mất hết khi nhân vật chết hoặc bị tắt/huỷ. Không lưu vào save.
/// </summary>
[DisallowMultipleComponent]
public class Buff_Tracker : MonoBehaviour
{
    /// <summary>Bắn khi danh sách buff đổi (thêm/bớt). Đếm lại giờ không bắn.</summary>
    public event Action OnBuffsChanged;

    private readonly List<Buff_Instance> active = new List<Buff_Instance>();
    private Character_Stats stats;

    public IReadOnlyList<Buff_Instance> Active => active;

    public static Buff_Tracker Find(Character_Stats user)
    {
        return user != null ? user.GetComponent<Buff_Tracker>() : null;
    }

    public static Buff_Tracker GetOrAdd(Character_Stats user)
    {
        Buff_Tracker tracker = Find(user);
        return tracker != null ? tracker : user.gameObject.AddComponent<Buff_Tracker>();
    }

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
    }

    private void OnEnable()
    {
        if (stats == null) stats = GetComponent<Character_Stats>();
        if (stats != null) stats.OnDeath += ClearAll;
    }

    private void OnDisable()
    {
        if (stats != null) stats.OnDeath -= ClearAll;
        ClearAll();
    }

    public void Apply(Buff_Effect effect)
    {
        if (effect == null || stats == null || stats.IsDead) return;

        Buff_Instance existing = active.Find(b => b.Effect == effect);
        if (existing != null)
        {
            existing.Remaining = effect.Duration; // dùng lại: đếm lại từ đầu
            return;
        }

        var instance = new Buff_Instance(effect);
        active.Add(instance);
        effect.OnStart(stats, instance);
        OnBuffsChanged?.Invoke();
    }

    public bool Has(Buff_Effect effect)
    {
        return active.Exists(b => b.Effect == effect);
    }

    public void ClearAll()
    {
        if (active.Count == 0) return;

        for (int i = active.Count - 1; i >= 0; i--) End(active[i]);
        active.Clear();
        OnBuffsChanged?.Invoke();
    }

    private void Update()
    {
        if (active.Count == 0 || stats == null) return;

        float dt = Time.deltaTime;
        bool changed = false;

        for (int i = 0; i < active.Count; i++)
        {
            Buff_Instance buff = active[i];
            buff.Effect.OnTick(stats, buff, dt);
            buff.Remaining -= dt;
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].Remaining > 0f) continue;

            End(active[i]);
            active.RemoveAt(i);
            changed = true;
        }

        if (changed) OnBuffsChanged?.Invoke();
    }

    private void End(Buff_Instance buff)
    {
        if (stats != null) buff.Effect.OnEnd(stats, buff);
    }
}
