using System.Collections;
using UnityEngine;

/// <summary>Hiệu ứng va chạm tạo bằng code: bụi mềm và gai / đá trồi lên khỏi đất rồi lún xuống.</summary>
public static class Impact_FX
{
    private static Mesh[] spikes;

    /// <summary>Cụm bụi bắn ra. radius: vòng phun; speed: tốc độ toả ra ngoài.</summary>
    public static void Dust(Material material, Vector3 position, float radius, float speed, float size, int count, Color color, float life = 0.9f)
    {
        if (material == null) return;
        var go = new GameObject("FX_Dust");
        go.transform.position = position + Vector3.up * 0.15f;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = color;
        main.gravityModifier = 0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(0.05f, radius);
        shape.radiusThickness = 0.35f;
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = speed * 0.15f;
        drag.dampen = 0.12f;
        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.4f));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.AgePercent
        });
        ps.Play();
    }

    /// <summary>Một gai trồi lên. host chạy coroutine (unit còn sống tới lúc gai lún xong; unit mất thì gai tự huỷ sau life).</summary>
    public static void Spike(MonoBehaviour host, Material material, Vector3 ground, Vector3 lean, float height, float hold = 0.55f)
    {
        if (material == null || host == null) return;
        if (spikes == null || spikes[0] == null) spikes = new[] { BuildSpike(1), BuildSpike(2), BuildSpike(3) };
        var go = new GameObject("FX_Spike");
        go.AddComponent<MeshFilter>().sharedMesh = spikes[Random.Range(0, spikes.Length)];
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        Vector3 up = (Vector3.up + lean * Random.Range(0.25f, 0.6f) + Random.insideUnitSphere * 0.18f).normalized;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Random.value * 360f, 0f);
        float s = height * Random.Range(0.75f, 1.2f);
        go.transform.localScale = new Vector3(s, s, s);
        go.transform.position = ground - up * s;
        Object.Destroy(go, hold + 1.2f);
        host.StartCoroutine(Rise(go.transform, ground, up * s, hold));
    }

    private static IEnumerator Rise(Transform t, Vector3 ground, Vector3 depth, float hold)
    {
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.09f)
        {
            if (t == null) yield break;
            t.position = ground - depth * (1f - Mathf.Sin(k * Mathf.PI * 0.5f));
            yield return null;
        }
        if (t != null) t.position = ground;
        yield return new WaitForSeconds(hold);
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.5f)
        {
            if (t == null) yield break;
            t.position = ground - depth * (k * k * 1.05f);
            yield return null;
        }
        if (t != null) Object.Destroy(t.gameObject);
    }

    // Gai cong 5 cạnh, cao 1, gốc ở 0.
    private static Mesh BuildSpike(int seed)
    {
        var random = new System.Random(seed);
        const int sides = 5, rings = 5;
        var v = new System.Collections.Generic.List<Vector3>();
        var t = new System.Collections.Generic.List<int>();
        float bend = 0.12f + 0.1f * (float)random.NextDouble();
        Vector3[,] p = new Vector3[rings + 1, sides];
        for (int r = 0; r <= rings; r++)
        {
            float k = (float)r / rings, radius = 0.22f * Mathf.Pow(1f - k, 0.8f) + 0.004f;
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides + k * 0.8f, w = radius * (0.8f + 0.4f * (float)random.NextDouble());
                p[r, s] = new Vector3(Mathf.Cos(a) * w + bend * k * k, k - 0.05f, Mathf.Sin(a) * w);
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides, i = v.Count;
                v.Add(p[r, s]); v.Add(p[r + 1, s]); v.Add(p[r + 1, n]); v.Add(p[r, n]);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        var m = new Mesh { name = "FX_Spike_" + seed };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
