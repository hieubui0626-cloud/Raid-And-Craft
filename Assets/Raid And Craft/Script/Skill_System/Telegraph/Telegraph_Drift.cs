using UnityEngine;

/// <summary>Dòng chảy của gió trong một dấu hiệu.</summary>
public enum Drift_Flow { Swirl_In, Gust_Out, Stream, Pull_In, Rise }

/// <summary>
/// Sương bụi mỏng và lá bị gió cuốn trên mặt đất, đi kèm dấu hiệu báo đòn. Hạt đổi hướng liên tục theo dòng chảy.
/// Telegraph_Theme tạo; tự huỷ khi hạt tan hết.
/// </summary>
public class Telegraph_Drift : MonoBehaviour
{
    private const int Max = 160;
    private static readonly ParticleSystem.Particle[] Buffer = new ParticleSystem.Particle[Max];

    private Telegraph_Theme theme;
    private Drift_Flow flow;
    private ParticleSystem mist, leaves;
    private Vector3 center, direction, right;
    private float width, length, halfAngle, start, fill, end, mistDebt, leafDebt, area;
    private bool lane;

    /// <summary>size: bán kính (x) hoặc rộng x dài của làn. leafScale: 0 = không có lá.</summary>
    public static Telegraph_Drift Show(Telegraph_Theme theme, Drift_Flow flow, Telegraph_Shape shape, Vector3 center, Vector3 direction,
                                       Vector2 size, float angle, float fill, float hold, float leafScale)
    {
        if (theme == null) return null;
        var t = new GameObject("Telegraph_Drift").AddComponent<Telegraph_Drift>();
        t.theme = theme;
        t.flow = flow;
        t.lane = shape == Telegraph_Shape.Lane;
        t.width = size.x;
        t.length = size.y;
        t.halfAngle = shape == Telegraph_Shape.Sector ? angle * 0.5f : 180f;
        t.area = t.lane ? size.x * size.y : Mathf.PI * size.x * size.x * t.halfAngle / 180f;
        t.start = Time.time;
        t.fill = Mathf.Max(0.05f, fill);
        t.end = Time.time + t.fill + hold;
        t.Place(center, direction);
        if (theme.mistMaterial != null) t.mist = t.Build("Mist", theme.mistMaterial, false);
        if (theme.leafMaterial != null && leafScale > 0f) { t.leaves = t.Build("Leaves", theme.leafMaterial, true); t.leafRate = leafScale; }
        return t;
    }

    private float leafRate;

    public void Place(Vector3 at, Vector3 along)
    {
        center = at;
        along.y = 0f;
        direction = along.sqrMagnitude > 0.0001f ? along.normalized : Vector3.forward;
        right = Vector3.Cross(Vector3.up, direction);
    }

    public void Stop() => end = Mathf.Min(end, Time.time);

    private ParticleSystem Build(string label, Material material, bool leaf)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Max;
        main.startRotation3D = leaf;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        if (leaf)
        {
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
            spin.y = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            r.alignment = ParticleSystemRenderSpace.World;
        }
        else
        {
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.35f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            // Shader Weapon_Soft (Mist) cần số ngẫu nhiên và tuổi hạt.
            r.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.AgePercent
            });
        }
        ps.Play();
        return ps;
    }

    // Vận tốc dòng gió tại một điểm.
    private Vector3 Flow(Vector3 p, float k)
    {
        if (flow == Drift_Flow.Stream) return direction * 2.4f;
        if (flow == Drift_Flow.Rise) return Vector3.up * 0.25f;
        Vector3 d = p - center;
        d.y = 0f;
        float r = d.magnitude;
        Vector3 outward = r > 0.05f ? d / r : Vector3.zero, around = Vector3.Cross(Vector3.up, outward);
        switch (flow)
        {
            case Drift_Flow.Gust_Out: return outward * 1.5f;
            case Drift_Flow.Pull_In: return -outward * Mathf.Min(r * 2.5f, Mathf.Lerp(0.8f, 3f, k));
            default: return around * Mathf.Min(r * 4f, 1.9f) - outward * Mathf.Min(r * 1.5f, Mathf.Lerp(0.5f, 1.3f, k));
        }
    }

    private Vector3 Spawn(float k)
    {
        if (lane)
            return center + direction * (Random.Range(0f, 0.95f) * k * length) + right * (Random.Range(-0.42f, 0.42f) * width);
        float from = 0f, to = 1f;
        switch (flow)
        {
            case Drift_Flow.Swirl_In: from = 0.15f; to = Mathf.Lerp(0.95f, 0.45f, k); break;
            case Drift_Flow.Pull_In: from = 0.55f; to = 0.95f; break;
            case Drift_Flow.Gust_Out: from = 0.1f; to = Mathf.Max(0.2f, k * 0.85f); break;
            default: to = Mathf.Max(0.15f, k * 0.9f); break;
        }
        float r = width * Mathf.Sqrt(Mathf.Lerp(from * from, to * to, Random.value));
        return center + Quaternion.AngleAxis(Random.Range(-0.85f, 0.85f) * halfAngle, Vector3.up) * direction * r;
    }

    private void Update()
    {
        float k = Mathf.Clamp01((Time.time - start) / fill);
        if (Time.time < end)
        {
            Emit(k);
        }
        else if (Time.time > end + 1.8f) { Destroy(gameObject); return; }
        Steer(mist, k, 5f, 0.35f);
        Steer(leaves, k, 3f, 1.1f);
    }

    private void Emit(float k)
    {
        float grow = Mathf.Lerp(0.5f, 1f, k);
        mistDebt = mist != null ? Mathf.Min(mistDebt + Time.deltaTime * theme.mistDensity * area * grow, 8f) : 0f;
        for (; mistDebt >= 1f; mistDebt -= 1f)
        {
            Vector3 p = Ground_Telegraph.OnGround(Spawn(k));
            Color c = theme.mistColor;
            c.a *= Random.Range(0.6f, 1f);
            float scale = lane ? Mathf.Clamp(width * 0.75f, 0.7f, 1.3f) : Mathf.Clamp(width * 0.55f, 0.6f, 1.3f);
            mist.Emit(new ParticleSystem.EmitParams
            {
                position = p + Vector3.up * Random.Range(0.08f, 0.25f),
                velocity = Flow(p, k),
                startSize = Random.Range(0.7f, 1.25f) * scale,
                startLifetime = Random.Range(0.55f, 1f),
                rotation = Random.Range(0f, 360f),
                startColor = c
            }, 1);
        }
        leafDebt = leaves != null ? Mathf.Min(leafDebt + Time.deltaTime * theme.leafDensity * area * leafRate * grow, 8f) : 0f;
        for (; leafDebt >= 1f; leafDebt -= 1f)
        {
            Vector3 p = Ground_Telegraph.OnGround(Spawn(k));
            // Phần lớn là lá vụn nhỏ, thỉnh thoảng một lá lớn.
            float big = Random.value;
            leaves.Emit(new ParticleSystem.EmitParams
            {
                position = p + Vector3.up * Random.Range(0.05f, 0.35f),
                velocity = Flow(p, k) * Random.Range(0.5f, 1.1f) + Vector3.up * Random.Range(0f, 0.5f),
                startSize = Mathf.Lerp(0.05f, 0.21f, big * big),
                startLifetime = Random.Range(0.5f, 1.1f),
                startColor = Color.Lerp(theme.leafColorA, theme.leafColorB, Random.value) * new Color(1f, 1f, 1f, 1f),
                rotation3D = new Vector3(90f + Random.Range(-50f, 50f), Random.Range(0f, 360f), Random.Range(-40f, 40f))
            }, 1);
        }
    }

    // Kéo hạt theo dòng gió, thêm chút chao để không bay thẳng hàng.
    private void Steer(ParticleSystem ps, float k, float grip, float flutter)
    {
        if (ps == null) return;
        int count = ps.GetParticles(Buffer);
        float blend = 1f - Mathf.Exp(-grip * Time.deltaTime), t = Time.time;
        for (int i = 0; i < count; i++)
        {
            float seed = Buffer[i].randomSeed % 1000 * 0.37f;
            Vector3 wobble = new Vector3(Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f, (Mathf.PerlinNoise(t * 1.7f, seed + 50f) - 0.55f) * 0.7f, Mathf.PerlinNoise(t * 1.3f, seed + 90f) - 0.5f) * flutter * 2f;
            Buffer[i].velocity = Vector3.Lerp(Buffer[i].velocity, Flow(Buffer[i].position, k) + wobble, blend);
        }
        ps.SetParticles(Buffer, count);
    }
}
