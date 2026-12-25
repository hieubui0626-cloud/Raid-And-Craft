using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Viên đạn do Skill_Caster bắn ra. Bay thẳng theo hướng nhắm, chạm mục tiêu thì gây sát thương (Damage_Info dựng sẵn lúc bắn),
/// chạm vật cản thì biến mất, hết thời gian thì biến mất.
/// - Tự đảm bảo có Rigidbody (kinematic) + Collider (trigger), nên prefab chỉ cần phần hình ảnh; muốn đạn to hơn hãy
///   tự thêm Collider vào prefab.
/// - Mỗi mục tiêu chỉ bị trúng một lần bởi cùng một viên đạn (kể cả khi xuyên).
/// - Không cần gắn tay: bỏ trống prefab trong Skill_Delivery thì Skill_Projectile.Create_Default tự tạo quả cầu thử nghiệm.
/// </summary>
public class Skill_Projectile : MonoBehaviour
{
    private const float DefaultRadius = 0.25f;

    private Character_Stats owner;
    private Skill_Delivery delivery;
    private Damage_Info info;
    private Vector3 direction;
    private float speed;
    private float speedStart;   // hệ số tốc độ lúc bắn
    private float speedEnd;     // hệ số tốc độ lúc hết lifetime
    private float lifetime;
    private float elapsed;
    private int remainingHits;
    private LayerMask targetMask;
    private LayerMask obstacleMask;
    private bool launched;
    private bool finished;

    /// <summary>Giây còn bay trước khi tự biến mất (phần hình ảnh dùng để mờ dần, không tắt phụt).</summary>
    public float RemainingTime => launched ? Mathf.Max(0f, lifetime - elapsed) : float.MaxValue;

    private readonly HashSet<Character_Stats> alreadyHit = new HashSet<Character_Stats>();

    private void Awake()
    {
        EnsurePhysics();
    }

    private void EnsurePhysics()
    {
        if (!TryGetComponent(out Rigidbody body)) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
        {
            var sphere = gameObject.AddComponent<SphereCollider>();
            sphere.radius = DefaultRadius;
            colliders = new Collider[] { sphere };
        }

        foreach (Collider c in colliders) c.isTrigger = true;
    }

    /// <summary>Tạo đạn thử nghiệm (quả cầu nhỏ) khi Skill_Delivery chưa gán prefab.</summary>
    public static Skill_Projectile Create_Default(Vector3 position, Quaternion rotation)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Projectile_Default";
        sphere.transform.SetPositionAndRotation(position, rotation);
        sphere.transform.localScale = Vector3.one * DefaultRadius * 2f;

        // Giữ SphereCollider của quả cầu (bán kính thế giới = DefaultRadius); Awake của Skill_Projectile sẽ chuyển nó thành trigger.
        return sphere.AddComponent<Skill_Projectile>();
    }

    /// <summary>Bắn đạn đi. targetMask: Layer mục tiêu; obstacleMask: Layer vật cản (tường...). Đạn tự huỷ sau lifetime giây.</summary>
    public void Launch(Character_Stats owner, Damage_Info info, Vector3 direction, Skill_Delivery delivery,
                       LayerMask targetMask, LayerMask obstacleMask)
    {
        this.owner = owner;
        this.delivery = delivery;
        this.info = info;
        this.direction = direction.normalized;
        this.targetMask = targetMask;
        this.obstacleMask = obstacleMask;

        speed = delivery.projectileSpeed;
        lifetime = delivery.projectileLifetime;
        elapsed = 0f;
        SpeedCurve(delivery.projectileSpeedFalloff, out speedStart, out speedEnd);
        remainingHits = Mathf.Max(0, delivery.pierce) + 1;
        launched = true;

        Destroy(gameObject, delivery.projectileLifetime + 1f); // dự phòng: bình thường Update kết thúc đúng lifetime
        Combat_Events.ReportProjectileLaunched(owner, delivery, transform.position, this.direction);
    }

    private void Update()
    {
        if (!launched || finished) return;

        float dt = Time.deltaTime;
        elapsed += dt;
        if (elapsed >= lifetime)
        {
            Finish();
            return;
        }
        transform.position += direction * (speed * SpeedFactor(elapsed / lifetime) * dt);
    }

    // f(u) = end + (start - end) * (1 - u)^2, u = 0..1: parabol giảm dần, phẳng ở cuối (không về 0).
    // Trung bình của (1-u)^2 trên [0,1] là 1/3 -> chọn end sao cho trung bình f = 1 (tầm bay không đổi).
    private static void SpeedCurve(float ratio, out float start, out float end)
    {
        ratio = Mathf.Max(1f, ratio);
        end = 1f / (1f + (ratio - 1f) / 3f);
        start = end * ratio;
    }

    private float SpeedFactor(float u)
    {
        float k = 1f - Mathf.Clamp01(u);
        return speedEnd + (speedStart - speedEnd) * k * k;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!launched || finished || other.isTrigger) return;

        int layerBit = 1 << other.gameObject.layer;

        if ((targetMask.value & layerBit) != 0)
        {
            Character_Stats target = other.GetComponentInParent<Character_Stats>();

            if (target == null)
            {
                // Layer mục tiêu nhưng không có chỉ số (vật thể không phá được): coi như vật cản.
                ReportImpact(other);
                Finish();
                return;
            }

            if (target == owner || target.IsDead || !alreadyHit.Add(target)) return;

            Damage_Result result = target.TakeDamage(info);
            Combat_Events.Report(owner, target, result);
            if (result.outcome == Damage_Outcome.Hit || result.outcome == Damage_Outcome.Blocked) ReportImpact(other);

            remainingHits--;
            if (remainingHits <= 0) Finish();
        }
        else if ((obstacleMask.value & layerBit) != 0)
        {
            ReportImpact(other);
            Finish();
        }
    }

    // Điểm chạm = điểm trên bề mặt Collider gần viên đạn nhất. Collider vừa bị tắt (mục tiêu chết), Terrain và
    // MeshCollider lõm không tính được ClosestPoint: dùng vị trí viên đạn.
    private void ReportImpact(Collider other)
    {
        Vector3 from = transform.position - direction * 0.5f, point = transform.position;
        bool canUse = other.enabled && !(other is TerrainCollider) && !(other is MeshCollider mesh && !mesh.convex);
        if (canUse) point = other.ClosestPoint(from);
        Combat_Events.ReportProjectileImpact(owner, delivery, point, direction);
    }

    private void Finish()
    {
        finished = true;
        if (TryGetComponent(out Projectile_Visual visual)) visual.Release(); // để vệt bay tan nốt, không mất cùng viên đạn
        Destroy(gameObject);
    }
}
