using System.Collections.Generic;
using UnityEngine;

public enum Telegraph_Shape { Circle = 0, Lane = 1, Sector = 2 }

/// <summary>
/// Dấu hiệu báo đòn trên mặt đất: lưới mỏng ôm theo địa hình, phần tô lan dần và đầy đúng lúc đòn chạm.
/// Tạo bằng code (Show...), tự tan sau khi đầy.
/// </summary>
public class Ground_Telegraph : MonoBehaviour
{
    private const float Lift = 0.07f;
    private const float FadeIn = 0.18f;

    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int AngleId = Shader.PropertyToID("_Half_Angle");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static int groundMask = -1;

    private Mesh mesh;
    private Material material;
    private Telegraph_Shape shape;
    private float width, length, startTime, fillTime, holdTime, fadeOut, backOffset, alpha, fadeStart = -1f;
    private readonly List<Vector3> vertices = new List<Vector3>();

    /// <summary>center: tâm (tròn / quạt) hoặc đầu gần (làn). size: bán kính (x) hoặc rộng x dài. fill: giây tới lúc đòn chạm. hold: giữ lại bao lâu sau khi đầy rồi mới tan.</summary>
    public static Ground_Telegraph Show(Material source, Telegraph_Shape shape, Vector3 center, Vector3 direction,
                                        Vector2 size, float angle, float fill, Color color,
                                        float hold = 0f, float fadeOut = 0.22f, float back = 0f)
    {
        if (source == null) return null;
        var go = new GameObject("Ground_Telegraph");
        var t = go.AddComponent<Ground_Telegraph>();
        t.shape = shape;
        t.width = size.x;
        t.length = size.y;
        t.startTime = Time.time;
        t.fillTime = Mathf.Max(0.05f, fill);
        t.holdTime = hold;
        t.backOffset = back;
        t.fadeOut = Mathf.Max(0.01f, fadeOut);
        t.mesh = new Mesh { name = "Ground_Telegraph" };
        t.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = t.mesh;
        var r = go.AddComponent<MeshRenderer>();
        t.material = new Material(source);
        r.sharedMaterial = t.material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        t.material.SetFloat(ShapeId, (float)shape);
        t.material.SetColor(ColorId, color);
        t.material.SetFloat(AngleId, angle * 0.5f);
        t.material.SetFloat(AspectId, shape == Telegraph_Shape.Lane ? size.y / Mathf.Max(0.01f, size.x) : 1f);
        t.BuildTopology();
        t.Place(center, direction);
        t.Update();
        return t;
    }

    /// <summary>Chỉnh thêm thông số riêng của shader (độ dày viền, kiểu gió...).</summary>
    public void SetFloat(int id, float value) => material.SetFloat(id, value);

    public void Fade() { if (fadeStart < 0f) fadeStart = Time.time; }

    private int Columns => shape == Telegraph_Shape.Lane ? Mathf.Clamp(Mathf.CeilToInt(width / 0.5f), 2, 8) : 14;
    private int Rows => shape == Telegraph_Shape.Lane ? Mathf.Clamp(Mathf.CeilToInt(length / 0.5f), 4, 32) : 14;

    private void BuildTopology()
    {
        int c = Columns, n = Rows;
        var uv = new List<Vector2>();
        var tris = new List<int>();
        for (int y = 0; y <= n; y++)
            for (int x = 0; x <= c; x++)
            {
                vertices.Add(Vector3.zero);
                float v = (float)y / n;
                uv.Add(new Vector2(2f * x / c - 1f, shape == Telegraph_Shape.Lane ? v : 2f * v - 1f));
            }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < c; x++)
            {
                int i = y * (c + 1) + x;
                tris.Add(i); tris.Add(i + c + 1); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + c + 1); tris.Add(i + c + 2);
            }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
    }

    /// <summary>Đặt lại vị trí / hướng (dấu hiệu đi theo hướng ngắm).</summary>
    public void Place(Vector3 center, Vector3 direction)
    {
        direction.y = 0f;
        direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, direction);
        center -= direction * backOffset;
        int c = Columns, n = Rows, i = 0;
        for (int y = 0; y <= n; y++)
            for (int x = 0; x <= c; x++)
            {
                float u = 2f * x / c - 1f, v = (float)y / n;
                Vector3 p = shape == Telegraph_Shape.Lane
                    ? center + right * (u * width * 0.5f) + direction * (v * length)
                    : center + right * (u * width) + direction * ((2f * v - 1f) * width);
                vertices[i++] = OnGround(p) + Vector3.up * Lift;
            }
        mesh.SetVertices(vertices);
        mesh.RecalculateBounds();
    }

    /// <summary>Điểm trên mặt đất gần p (bỏ qua unit); không thấy đất thì giữ nguyên độ cao.</summary>
    public static Vector3 OnGround(Vector3 p)
    {
        if (groundMask < 0) groundMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Enemy", "Player", "Obstacle", "Water");
        return Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 3.2f, groundMask, QueryTriggerInteraction.Ignore)
            ? hit.point : p;
    }

    private void Update()
    {
        float t = Time.time - startTime;
        if (t >= fillTime + holdTime) Fade();
        alpha = Mathf.Clamp01(t / FadeIn);
        if (fadeStart >= 0f)
        {
            float f = (Time.time - fadeStart) / fadeOut;
            if (f >= 1f) { Destroy(gameObject); return; }
            alpha *= 1f - f;
        }
        // Có hold thì để vượt quá 1: vết nứt dựa vào đó để nguội dần.
        material.SetFloat(ProgressId, holdTime > 0f ? t / fillTime : Mathf.Clamp01(t / fillTime));
        material.SetFloat(AlphaId, alpha);
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
