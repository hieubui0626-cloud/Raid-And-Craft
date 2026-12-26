using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Sàn đấu của Sơn Lâm Thiên Vương: vòng thân rắn làm tường, đặt ở TÂM sàn trên NavMesh phẳng.
/// - Lúc đầu đoạn thân phía Nam chìm dưới đất làm lối vào. Seal(): trồi lên khép vòng, camera lùi xa. Open(): mở lại.
/// - Squeeze(): thân trượt vào, sàn hẹp lại, đẩy Player vào trong.
/// Tường chặn đường bằng NavMeshObstacle (carve), chặn đạn bằng Collider layer Obstacle, nên không cần bake lại NavMesh.
/// Phía Nam (gần camera) thân thấp hơn để không che Player.
/// </summary>
[DisallowMultipleComponent]
public class Serpent_Arena : MonoBehaviour
{
    private const int Segments = 32;
    private const float AgentRadius = 0.5f;

    [Header("Kích thước (m)")]
    [Tooltip("Bán kính sàn lúc đầu.")]
    [SerializeField, Min(6f)] private float radius = 11f;
    [Tooltip("Bán kính sàn sau khi siết.")]
    [SerializeField, Min(4f)] private float squeezedRadius = 7.5f;
    [SerializeField, Min(0.5f)] private float bodyThickness = 3f;
    [Tooltip("Đỉnh thân phía Bắc / phía Nam so với mặt đất.")]
    [SerializeField] private float topNorth = 2.3f;
    [SerializeField] private float topSouth = 1f;
    [Tooltip("Góc mở của lối vào phía Nam (độ).")]
    [SerializeField, Range(20f, 120f)] private float entranceAngle = 60f;

    [Header("Siết vòng (giây)")]
    [SerializeField, Min(0f)] private float squeezeWarning = 3f;
    [SerializeField, Min(0.2f)] private float squeezeTime = 2f;

    [Header("Camera trong trận")]
    [Tooltip("Thay Camera Offset của Player_Controller khi vòng khép. Z lớn hơn -Y = đẩy khung về phía Bắc, nơi đầu rắn xuất hiện.")]
    [SerializeField] private Vector3 fightCameraOffset = new Vector3(0f, 16f, -13f);

    [Header("Hình khối tạm")]
    [SerializeField] private Material baseMaterial;
    [SerializeField] private Color bodyColor = new Color(0.42f, 0.4f, 0.33f);
    [SerializeField] private Color floorColor = new Color(0.2f, 0.22f, 0.19f);
    [SerializeField] private Color warningColor = new Color(0.75f, 0.12f, 0.08f);

    private readonly Transform[] segments = new Transform[Segments];
    private readonly NavMeshObstacle[] obstacles = new NavMeshObstacle[Segments];
    private Material bodyMaterial, floorMaterial, warningMaterial;
    private LineRenderer warning;
    private Player_Controller cameraOwner;
    private NavMeshAgent player;
    private float rise; // 0 = lối vào mở, 1 = khép kín

    public static Serpent_Arena Active { get; private set; }
    public Vector3 Center => transform.position;
    /// <summary>Bán kính sàn hiện tại (mép trong của thân).</summary>
    public float CurrentRadius { get; private set; }
    public float BodyThickness => bodyThickness;
    public bool IsSealed { get; private set; }
    public bool IsSqueezing { get; private set; }

    private void Awake()
    {
        Active = this;
        CurrentRadius = radius;
        bodyMaterial = Serpent_Blockout.Tint(baseMaterial, bodyColor);
        floorMaterial = Serpent_Blockout.Tint(baseMaterial, floorColor);
        warningMaterial = Serpent_Blockout.Tint(baseMaterial, warningColor);
        Build();
        Layout();
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
        ReleaseCamera();
        Destroy(bodyMaterial);
        Destroy(floorMaterial);
        Destroy(warningMaterial);
    }

    private void Build()
    {
        int layer = LayerMask.NameToLayer("Obstacle");
        for (int i = 0; i < Segments; i++)
        {
            var go = new GameObject("Body_" + i) { layer = layer };
            go.transform.SetParent(transform, false);
            segments[i] = go.transform;

            // Dài hơn khoảng cách hai đốt để không hở.
            float length = 2f * Mathf.PI * (radius + bodyThickness) / Segments * 1.25f;
            Serpent_Blockout.Shape(PrimitiveType.Capsule, "Visual", go.transform, Vector3.zero, new Vector3(0f, 0f, 90f),
                                   new Vector3(bodyThickness, length * 0.5f + bodyThickness * 0.25f, bodyThickness), bodyMaterial);

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(length, bodyThickness, bodyThickness);

            NavMeshObstacle o = go.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            o.size = new Vector3(length, bodyThickness * 2f, bodyThickness);
            o.carving = true;
            o.carveOnlyStationary = true;
            o.carvingMoveThreshold = 0.05f;
            o.carvingTimeToStationary = 0.15f;
            obstacles[i] = o;
        }

        Serpent_Blockout.Shape(PrimitiveType.Cylinder, "Floor", transform, new Vector3(0f, 0.005f, 0f), Vector3.zero,
                               new Vector3(radius * 2f, 0.01f, radius * 2f), floorMaterial);

        var line = new GameObject("Squeeze_Warning");
        line.transform.SetParent(transform, false);
        warning = line.AddComponent<LineRenderer>();
        warning.useWorldSpace = false;
        warning.loop = true;
        warning.positionCount = 72;
        warning.widthMultiplier = 0.18f;
        warning.alignment = LineAlignment.TransformZ;
        line.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        for (int i = 0; i < 72; i++)
        {
            Vector3 p = Serpent_Geometry.OnCircle(i * 5f, squeezedRadius);
            warning.SetPosition(i, new Vector3(p.x, p.z, -0.06f));
        }
        if (warningMaterial != null) warningMaterial.SetFloat("_Cull", 0f); // nhìn từ mặt nào cũng thấy
        warning.generateLightingData = true;
        warning.sharedMaterial = warningMaterial;
        warning.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        warning.enabled = false;
    }

    private void Layout()
    {
        for (int i = 0; i < Segments; i++)
        {
            float angle = 360f * (i + 0.5f) / Segments;
            Vector3 p = Serpent_Geometry.OnCircle(angle, CurrentRadius + bodyThickness * 0.5f);
            float north = Mathf.Clamp01(Mathf.Sin(angle * Mathf.Deg2Rad) + 0.6f);
            float top = Mathf.Lerp(topSouth, topNorth, north);
            bool entrance = Mathf.Abs(Mathf.DeltaAngle(angle, 270f)) < entranceAngle * 0.5f;
            if (entrance) top = Mathf.Lerp(-0.4f, top, rise);
            p.y = top - bodyThickness * 0.5f;
            segments[i].localPosition = p;
            segments[i].localRotation = Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.z));
            // Đoạn đang chìm vẫn thò Obstacle lên mặt đất, nên phải tắt để đi qua được.
            obstacles[i].enabled = !entrance || rise > 0.99f;
        }
    }

    // ------------------------------------------------------------------
    // Khép / mở / siết
    // ------------------------------------------------------------------

    /// <summary>Khép lối vào và chuyển camera trận đấu.</summary>
    public IEnumerator Seal(Character_Stats target)
    {
        player = target.GetComponent<NavMeshAgent>();
        IsSealed = true;
        cameraOwner = FindFirstObjectByType<Player_Controller>();
        if (cameraOwner != null) cameraOwner.SetCameraOverride(fightCameraOffset);
        while (rise < 1f)
        {
            rise = Mathf.MoveTowards(rise, 1f, Time.deltaTime / 1.2f);
            Layout();
            yield return null;
        }
    }

    /// <summary>Trận kết thúc: mở lối vào, trả camera.</summary>
    public void Open()
    {
        StopAllCoroutines();
        IsSealed = false;
        IsSqueezing = false;
        warning.enabled = false;
        ReleaseCamera();
        StartCoroutine(Lower());
    }

    private IEnumerator Lower()
    {
        while (rise > 0f)
        {
            rise = Mathf.MoveTowards(rise, 0f, Time.deltaTime / 1.5f);
            Layout();
            yield return null;
        }
    }

    private void ReleaseCamera()
    {
        if (cameraOwner != null) cameraOwner.ClearCameraOverride();
        cameraOwner = null;
    }

    /// <summary>Báo trước bằng vòng đỏ rồi trượt thân vào tới Squeezed Radius.</summary>
    public IEnumerator Squeeze()
    {
        IsSqueezing = true;
        warning.enabled = true;
        yield return new WaitForSeconds(squeezeWarning);
        float from = CurrentRadius;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / squeezeTime);
            CurrentRadius = Mathf.Lerp(from, squeezedRadius, Mathf.SmoothStep(0f, 1f, t));
            Layout();
            yield return null;
        }
        // Chờ NavMesh khoét xong ở chỗ mới rồi mới coi là siết xong.
        yield return new WaitForSeconds(0.4f);
        warning.enabled = false;
        IsSqueezing = false;
    }

    // Thân đang trượt chưa khoét NavMesh, nên tự giữ Player ở trong sàn.
    private void LateUpdate()
    {
        if (!IsSealed || player == null || !player.enabled || !player.isOnNavMesh) return;
        Vector3 offset = player.transform.position - Center;
        offset.y = 0f;
        float distance = offset.magnitude, limit = CurrentRadius - AgentRadius;
        if (distance <= limit + 0.05f) return;
        Vector3 inward = -offset / distance;
        if (distance - limit < 1.5f)
        {
            player.Move(inward * (distance - limit));
            return;
        }
        // Bị kẹt hẳn ngoài vòng (lưới khoét ngay dưới chân): kéo thẳng vào trong.
        Vector3 inside = player.transform.position + inward * (distance - limit + 0.3f);
        if (NavMesh.SamplePosition(inside, out NavMeshHit hit, 2f, NavMesh.AllAreas)) player.Warp(hit.position);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.8f, 0.75f, 0.5f);
        DrawCircle(radius);
        DrawCircle(radius + bodyThickness);
        Gizmos.color = new Color(0.9f, 0.2f, 0.1f);
        DrawCircle(squeezedRadius);
    }

    private void DrawCircle(float r)
    {
        for (int i = 0; i < 48; i++)
            Gizmos.DrawLine(transform.position + Serpent_Geometry.OnCircle(i * 7.5f, r), transform.position + Serpent_Geometry.OnCircle((i + 1) * 7.5f, r));
    }
}
