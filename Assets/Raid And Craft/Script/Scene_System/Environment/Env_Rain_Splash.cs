using UnityEngine;

/// <summary>
/// Gợn nước và giọt bắn chỗ mưa chạm đất. Không dùng Particle Collision (tốn CPU): mỗi frame bắn vài raycast
/// xuống vùng camera đang nhìn rồi Emit hạt tại điểm trúng. Hai Particle System con phải để Simulation Space = World, rate = 0.
/// </summary>
[DisallowMultipleComponent]
public class Env_Rain_Splash : MonoBehaviour
{
    [SerializeField] private ParticleSystem ripples;
    [SerializeField] private ParticleSystem droplets;

    [Tooltip("Số điểm chạm đất mỗi giây (mỗi điểm = 1 raycast). Giảm nếu máy yếu.")]
    [SerializeField, Min(0f)] private float splashesPerSecond = 450f;
    [Tooltip("Vùng rải quanh điểm camera nhìn (m): ngang x dọc theo hướng camera.")]
    [SerializeField] private Vector2 area = new Vector2(24f, 20f);
    [Tooltip("Phần điểm chạm có thêm giọt nước bắn lên.")]
    [SerializeField, Range(0f, 1f)] private float dropletChance = 0.35f;
    [SerializeField] private float focusDistance = 14f;
    [SerializeField] private LayerMask groundMask = ~0;

    private Transform cam;
    private float pending;

    private void LateUpdate()
    {
        if (cam == null)
        {
            Camera main = Camera.main;
            if (main == null) return;
            cam = main.transform;
        }

        // Kẹp lại để một frame bị khựng không bắn dồn hàng trăm raycast.
        pending = Mathf.Min(pending + splashesPerSecond * Time.deltaTime, 24f);
        if (pending < 1f) return;

        Vector3 focus = cam.position + cam.forward * focusDistance;
        Quaternion yaw = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);

        for (; pending >= 1f; pending -= 1f)
        {
            var offset = new Vector3((Random.value - 0.5f) * area.x, 0f, (Random.value - 0.5f) * area.y);
            Vector3 origin = focus + yaw * offset + Vector3.up * 12f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 40f, groundMask, QueryTriggerInteraction.Ignore)) continue;

            var ripple = new ParticleSystem.EmitParams { position = hit.point + Vector3.up * 0.03f, applyShapeToPosition = false };
            ripples.Emit(ripple, 1);

            if (Random.value > dropletChance) continue;
            for (int i = 0; i < 3; i++)
            {
                Vector2 side = Random.insideUnitCircle * 0.5f;
                var drop = new ParticleSystem.EmitParams
                {
                    position = hit.point + Vector3.up * 0.05f,
                    velocity = new Vector3(side.x, Random.Range(0.9f, 1.8f), side.y),
                    applyShapeToPosition = false,
                };
                droplets.Emit(drop, 1);
            }
        }
    }
}
