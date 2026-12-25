using UnityEngine;

/// <summary>
/// Phần nhìn của viên đạn. Đặt trên prefab CÙNG GameObject với Skill_Projectile.
/// - Xoay quanh trục bay (tên, phi tiêu).
/// - Sắp hết tầm thì thu nhỏ dần thay vì biến mất đột ngột.
/// - Lúc trúng / hết tầm: tách vệt bay và hạt ra khỏi viên đạn để chúng tan nốt.
/// </summary>
[DisallowMultipleComponent]
public class Projectile_Visual : MonoBehaviour
{
    [Tooltip("Phần thân viên đạn (model, đốm sáng): xoay và thu nhỏ khi sắp hết tầm.")]
    [SerializeField] private Transform body;
    [Tooltip("Vệt bay và hạt: được tách ra để tan nốt khi viên đạn mất.")]
    [SerializeField] private Transform trail;
    [Tooltip("Độ / giây quanh trục bay.")]
    [SerializeField] private float spin;
    [Tooltip("Thu nhỏ dần trong bao nhiêu giây cuối.")]
    [Min(0f)] [SerializeField] private float fadeOut = 0.15f;
    [Tooltip("Vệt bay tồn tại thêm bao nhiêu giây sau khi viên đạn mất.")]
    [Min(0f)] [SerializeField] private float trailLinger = 1f;

    private Skill_Projectile projectile;
    private Vector3 bodyScale;

    private void Awake()
    {
        projectile = GetComponent<Skill_Projectile>();
        if (body != null) bodyScale = body.localScale;
    }

    private void Update()
    {
        if (body == null) return;
        if (spin != 0f) body.Rotate(transform.forward, spin * Time.deltaTime, Space.World);
        if (projectile == null || fadeOut <= 0f) return;
        float left = projectile.RemainingTime;
        if (left < fadeOut) body.localScale = bodyScale * (left / fadeOut);
    }

    /// <summary>Skill_Projectile gọi ngay trước khi tự huỷ.</summary>
    public void Release()
    {
        if (trail == null) return;
        trail.SetParent(null, true);
        foreach (ParticleSystem ps in trail.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        foreach (TrailRenderer line in trail.GetComponentsInChildren<TrailRenderer>())
            line.emitting = false;
        Destroy(trail.gameObject, trailLinger);
    }
}
