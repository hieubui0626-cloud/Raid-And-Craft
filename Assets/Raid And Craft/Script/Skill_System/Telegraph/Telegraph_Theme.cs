using System.Collections.Generic;
using UnityEngine;

/// <summary>Kiểu dấu hiệu báo đòn trên đất.</summary>
public enum Telegraph_Hint
{
    /// <summary>Chỉ có viền (nếu viền đang bật).</summary>
    None = 0,
    /// <summary>Xoáy gió thu nhỏ vào tâm (vồ, đập xuống).</summary>
    Swirl_In = 1,
    /// <summary>Cơn gió toả chậm ra theo hình quạt (cào).</summary>
    Gust_Out = 2,
    /// <summary>Lá và vệt gió bay dọc làn (Thiên Lộc).</summary>
    Leaf_Stream = 3,
    /// <summary>Đất nứt lan dần (húc).</summary>
    Crack = 4,
    /// <summary>Đất nứt lan dần + gió hút vào tâm (dậm đất).</summary>
    Crack_Pull_In = 5,
}

/// <summary>
/// Bộ hình DÙNG CHUNG cho mọi dấu hiệu báo đòn: đổi màu, bật/tắt viền ở đây là đổi cho tất cả skill.
/// </summary>
[CreateAssetMenu(menuName = "RAC/Skill/Telegraph Theme", fileName = "Telegraph_Theme")]
public class Telegraph_Theme : ScriptableObject
{
    [Header("Viền vùng nguy hiểm")]
    [Tooltip("Bật/tắt viền mảnh quanh vùng nguy hiểm của TẤT CẢ skill.")]
    public bool showOutline = true;
    public Color outlineColor = new Color(0.42f, 0.6f, 0.85f, 0.5f);
    [Tooltip("Độ dày viền (m).")]
    [Range(0.01f, 0.2f)] public float outlineWidth = 0.05f;
    public Material outlineMaterial;

    [Header("Gió")]
    public Material windMaterial;
    public Color windColor = new Color(0.5f, 0.62f, 0.76f, 1f);
    [Tooltip("Hạt sương bụi là là mặt đất, bị gió cuốn theo.")]
    public Material mistMaterial;
    public Color mistColor = new Color(0.36f, 0.43f, 0.52f, 0.28f);
    [Tooltip("Số cụm sương mỗi giây trên một mét vuông.")]
    [Min(0f)] public float mistDensity = 2.2f;

    [Header("Lá")]
    public Material leafMaterial;
    public Color leafColorA = new Color(0.4f, 0.44f, 0.2f, 1f);
    public Color leafColorB = new Color(0.3f, 0.24f, 0.12f, 1f);
    [Tooltip("Số lá mỗi giây trên một mét vuông, lúc dày nhất.")]
    [Min(0f)] public float leafDensity = 5f;

    [Header("Đất nứt")]
    public Material crackMaterial;
    [Tooltip("Màu mép khe nứt (bụi bắt sáng).")]
    public Color crackColor = new Color(0.2f, 0.26f, 0.34f, 0.95f);
    [Tooltip("Vết nứt ở lại bao lâu sau khi đòn chạm (giây).")]
    [Min(0f)] public float crackHold = 2f;
    [Min(0.05f)] public float crackFade = 0.9f;

    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int StyleId = Shader.PropertyToID("_Style");
    private static readonly int EdgeId = Shader.PropertyToID("_Edge");
    private static readonly int PadId = Shader.PropertyToID("_Pad");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private const float WindPad = 1.3f; // gió vẽ lố ra ngoài mép để có chỗ tan dần

    /// <summary>Tham số giống Ground_Telegraph.Show. hold: giữ viền / gió / lá thêm bao lâu sau khi đầy (đòn kéo dài).</summary>
    public Skill_Hint Show(Telegraph_Hint hint, Telegraph_Shape shape, Vector3 center, Vector3 direction, Vector2 size, float angle, float fill, float hold = 0f)
    {
        var result = new Skill_Hint();
        if (showOutline)
        {
            Ground_Telegraph line = Ground_Telegraph.Show(outlineMaterial, shape, center, direction, size, angle, fill, outlineColor, hold);
            if (line != null) line.SetFloat(EdgeId, outlineWidth / Mathf.Max(0.05f, shape == Telegraph_Shape.Lane ? size.x * 0.5f : size.x));
            result.Add(line);
        }
        switch (hint)
        {
            case Telegraph_Hint.Swirl_In: result.Add(Wind(0, shape, center, direction, size, angle, fill, hold, 0.15f)); break;
            // Gió còn thổi tiếp một chút sau nhát cào nên trông chậm và nhẹ.
            case Telegraph_Hint.Gust_Out: result.Add(Wind(1, shape, center, direction, size, angle, fill, hold + 0.2f, 0.4f)); break;
            case Telegraph_Hint.Leaf_Stream:
                result.Add(Wind(2, shape, center, direction, size, angle, fill, hold, 0.3f));
                break;
            case Telegraph_Hint.Crack: result.Add(Crack(shape, center, direction, size, angle, fill, hold)); break;
            case Telegraph_Hint.Crack_Pull_In:
                result.Add(Crack(shape, center, direction, size, angle, fill, hold));
                result.Add(Wind(3, shape, center, direction, size, angle, fill, hold, 0.15f));
                break;
        }
        if (hint != Telegraph_Hint.None)
            result.Drift = Telegraph_Drift.Show(this, FlowOf(hint), shape, center, direction, size, angle, fill, hold,
                                                hint == Telegraph_Hint.Leaf_Stream ? 1f : hint == Telegraph_Hint.Crack ? 0f : 0.3f);
        return result;
    }

    private static Drift_Flow FlowOf(Telegraph_Hint hint)
    {
        switch (hint)
        {
            case Telegraph_Hint.Gust_Out: return Drift_Flow.Gust_Out;
            case Telegraph_Hint.Leaf_Stream: return Drift_Flow.Stream;
            case Telegraph_Hint.Crack: return Drift_Flow.Rise;
            case Telegraph_Hint.Crack_Pull_In: return Drift_Flow.Pull_In;
            default: return Drift_Flow.Swirl_In;
        }
    }

    private Ground_Telegraph Wind(int style, Telegraph_Shape shape, Vector3 center, Vector3 direction, Vector2 size, float angle, float fill, float hold, float fade)
    {
        bool lane = shape == Telegraph_Shape.Lane;
        float radius = lane ? size.x * 0.5f : size.x, back = lane ? 0.35f : 0f;
        var padded = lane ? new Vector2(size.x * WindPad, size.y + back * 2f) : size * WindPad;
        Ground_Telegraph t = Ground_Telegraph.Show(windMaterial, shape, center, direction, padded, angle, fill, windColor, hold, fade, back);
        if (t == null) return null;
        t.SetFloat(StyleId, style);
        t.SetFloat(PadId, WindPad);
        t.SetFloat(RadiusId, radius);
        t.SetFloat(AspectId, lane ? padded.y / Mathf.Max(0.1f, size.x) : 1f);
        return t;
    }

    private Ground_Telegraph Crack(Telegraph_Shape shape, Vector3 center, Vector3 direction, Vector2 size, float angle, float fill, float hold)
        => Ground_Telegraph.Show(crackMaterial, shape, center, direction, size, angle, fill, crackColor, hold + crackHold, crackFade);
}

/// <summary>Các lớp hình của một dấu hiệu (viền + gió + sương, lá bay + nứt), điều khiển chung.</summary>
public sealed class Skill_Hint
{
    private readonly List<Ground_Telegraph> layers = new List<Ground_Telegraph>(3);
    public Telegraph_Drift Drift { get; set; }

    public void Add(Ground_Telegraph layer) { if (layer != null) layers.Add(layer); }

    public void Place(Vector3 center, Vector3 direction)
    {
        foreach (Ground_Telegraph l in layers) if (l != null) l.Place(center, direction);
        if (Drift != null) Drift.Place(center, direction);
    }

    public void Fade()
    {
        foreach (Ground_Telegraph l in layers) if (l != null) l.Fade();
        if (Drift != null) Drift.Stop();
    }
}
