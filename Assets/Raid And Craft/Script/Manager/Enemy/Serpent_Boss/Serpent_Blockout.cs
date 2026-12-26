using UnityEngine;

/// <summary>Hình khối tạm cho bản thử (chưa có model). Khi có model thật thì bỏ lớp này.</summary>
public static class Serpent_Blockout
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    public static Material Tint(Material source, Color color)
    {
        if (source == null) return null;
        var m = new Material(source);
        m.SetColor(BaseColorId, color);
        m.SetFloat(SmoothnessId, 0.15f);
        return m;
    }

    public static Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        // Destroy chỉ chạy cuối frame: tắt trước để không chặn gì trong frame này.
        Collider c = go.GetComponent<Collider>();
        c.enabled = false;
        Object.Destroy(c);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
        return go.transform;
    }
}
