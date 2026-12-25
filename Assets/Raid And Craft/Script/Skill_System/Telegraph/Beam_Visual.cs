using UnityEngine;

/// <summary>Hình tia (lõi + quầng + lá bay + điểm chạm đất) và hình tụ lực ở mắt. Eye_Beam_Effect tạo và tự huỷ.</summary>
public class Beam_Visual : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

    private LineRenderer core, glow;
    private Transform eye, orb, impact;
    private Material coreMaterial, glowMaterial, orbMaterial, impactMaterial, flameMaterial;
    private ParticleSystem leaves, flames;
    private float radius, impactSize, start, chargeTime, endAt = -1f;
    private bool charging;
    private float flameDebt, lightPower;
    private Light flash;

    /// <summary>Tia mảnh từ mắt xuống đất, sức nóng dồn ở điểm chạm (quầng + lửa tạt ngược hướng quét).</summary>
    public static Beam_Visual Sweep(Material source, Material leaf, Transform eye, Color glowColor, Color coreColor, float radius, float impactSize, float lightPower)
    {
        if (source == null) return null;
        Beam_Visual b = Create("FX_Eye_Beam", eye);
        b.radius = radius;
        b.glow = b.Line(source, glowColor, radius * 3.4f, out b.glowMaterial, 0);
        b.core = b.Line(source, coreColor, radius * 1.1f, out b.coreMaterial, 1);
        b.MakeOrb(source, Color.Lerp(glowColor, coreColor, 0.5f), 0.55f);
        b.impactSize = impactSize;
        b.impact = b.Quad(b.impactMaterial = b.OrbMaterial(source, Color.Lerp(glowColor, coreColor, 0.6f)), impactSize);
        b.impactMaterial.SetFloat(ShapeId, 2f);
        b.MakeFlames(b.flameMaterial = b.OrbMaterial(source, Color.Lerp(glowColor, coreColor, 0.45f)));
        b.MakeLight(Color.Lerp(glowColor, coreColor, 0.5f), impactSize, lightPower);
        b.MakeLeaves(leaf, false);
        return b;
    }

    public static Beam_Visual Charge(Material source, Material leaf, Transform eye, Color glowColor, Color coreColor, float time)
    {
        if (source == null) return null;
        Beam_Visual b = Create("FX_Eye_Charge", eye);
        b.charging = true;
        b.chargeTime = Mathf.Max(0.1f, time);
        b.MakeOrb(source, Color.Lerp(glowColor, coreColor, 0.35f), 0.1f);
        b.MakeLeaves(leaf, true);
        return b;
    }

    private static Beam_Visual Create(string name, Transform eye)
    {
        var b = new GameObject(name).AddComponent<Beam_Visual>();
        b.eye = eye;
        b.start = Time.time;
        b.transform.position = eye.position;
        return b;
    }

    private LineRenderer Line(Material source, Color color, float width, out Material material, int order)
    {
        var go = new GameObject("Line");
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        material = new Material(source);
        material.SetColor(ColorId, color);
        material.SetFloat(ShapeId, 0f);
        l.sharedMaterial = material;
        l.useWorldSpace = true;
        l.positionCount = 2;
        l.widthMultiplier = width;
        l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.15f, 1f), new Keyframe(1f, 1.1f));
        l.textureMode = LineTextureMode.Stretch;
        l.sortingOrder = order;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.enabled = false;
        return l;
    }

    private void MakeOrb(Material source, Color color, float size)
    {
        orbMaterial = OrbMaterial(source, color);
        orb = Quad(orbMaterial, size);
    }

    private Material OrbMaterial(Material source, Color color)
    {
        var m = new Material(source);
        m.SetColor(ColorId, color);
        m.SetFloat(ShapeId, 1f);
        return m;
    }

    private Transform Quad(Material material, float size)
    {
        Transform q = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        Destroy(q.GetComponent<Collider>());
        q.SetParent(transform, false);
        q.localScale = Vector3.one * size;
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return q;
    }

    // Đèn nhỏ ở điểm chạm: hắt sáng lên đất và người đứng gần để thấy sức nóng.
    private void MakeLight(Color color, float size, float power)
    {
        if (power <= 0f) return;
        lightPower = power;
        flash = new GameObject("Light").AddComponent<Light>();
        flash.transform.SetParent(transform, false);
        flash.type = LightType.Point;
        flash.color = color / Mathf.Max(0.01f, color.maxColorComponent);
        flash.range = size * 3.2f;
        flash.shadows = LightShadows.None;
        flash.intensity = 0f;
    }

    // Lưỡi lửa ở điểm chạm: vệt kéo dài theo vận tốc, phát bằng tay trong Set.
    private void MakeFlames(Material material)
    {
        var go = new GameObject("Flames");
        go.transform.SetParent(transform, false);
        flames = go.AddComponent<ParticleSystem>();
        flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flames.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        var emission = flames.emission;
        emission.rateOverTime = 0f;
        var size = flames.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.16f;
        r.lengthScale = 1.6f;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flames.Play();
    }

    // Tụ lực: lá bị hút về mắt. Bắn: lá cuốn dọc theo tia.
    private void MakeLeaves(Material leaf, bool inward)
    {
        if (leaf == null) return;
        var go = new GameObject("Leaves");
        go.transform.SetParent(transform, false);
        leaves = go.AddComponent<ParticleSystem>();
        leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = leaves.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = inward ? new ParticleSystem.MinMaxCurve(0.35f, 0.6f) : new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = inward ? new ParticleSystem.MinMaxCurve(-2.2f, -1.4f) : new ParticleSystem.MinMaxCurve(0.3f, 1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 0.5f, 0.2f), new Color(0.22f, 0.3f, 0.1f));
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.maxParticles = 200;
        var emission = leaves.emission;
        emission.rateOverTime = inward ? 26f : 0f;
        var shape = leaves.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = inward ? 1.1f : 0.15f;
        shape.radiusThickness = inward ? 0.2f : 1f;
        var spin = leaves.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        var size = leaves.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        r.sharedMaterial = leaf;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        leaves.Play();
    }

    /// <summary>along: hướng điểm chạm đang chạy trên đất.</summary>
    public void Set(Vector3 from, Vector3 to, Vector3 along)
    {
        if (core == null) return;
        core.enabled = glow.enabled = true;
        core.SetPosition(0, from); core.SetPosition(1, to);
        glow.SetPosition(0, from); glow.SetPosition(1, to);
        impact.position = to + Vector3.up * (impactSize * 0.1f);
        // Kéo quầng về phía camera để mặt đất không cắt ngang nó.
        if (Camera.main != null) impact.position += (Camera.main.transform.position - to).normalized * (impactSize * 0.15f);
        if (flash != null) flash.transform.position = to + Vector3.up * 0.7f;
        flameDebt = Mathf.Min(flameDebt + Time.deltaTime * 150f, 14f);
        for (; flameDebt >= 1f; flameDebt -= 1f)
            flames.Emit(new ParticleSystem.EmitParams
            {
                position = to + Vector3.up * 0.12f + Random.insideUnitSphere * (impactSize * 0.16f),
                velocity = -along * Random.Range(1.5f, 6.5f) + Vector3.up * Random.Range(0.6f, 3f) + Random.insideUnitSphere * 1.1f,
                startSize = Random.Range(0.18f, 0.42f) * impactSize,
                startLifetime = Random.Range(0.16f, 0.38f)
            }, 1);
        if (leaves == null) return;
        for (int i = 0; i < 2; i++)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = Vector3.Lerp(from, to, Random.value) + Random.insideUnitSphere * radius,
                velocity = (to - from).normalized * Random.Range(3f, 7f) + Random.insideUnitSphere * 1.5f
            };
            leaves.Emit(p, 1);
        }
    }

    public void End()
    {
        if (endAt >= 0f) return;
        endAt = Time.time;
        if (leaves != null) leaves.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private void LateUpdate()
    {
        if (eye != null) transform.position = eye.position;
        float alpha = Mathf.Clamp01((Time.time - start) / 0.08f);
        if (endAt >= 0f)
        {
            float k = (Time.time - endAt) / 0.16f;
            alpha *= Mathf.Clamp01(1f - k);
            if (k > 5f) { Destroy(gameObject); return; }
        }
        else if (eye == null) End();

        float pulse = 0.92f + 0.08f * Mathf.Sin(Time.time * 37f);
        if (coreMaterial != null) coreMaterial.SetFloat(AlphaId, alpha * pulse);
        if (glowMaterial != null) glowMaterial.SetFloat(AlphaId, alpha * pulse);
        Camera cam = Camera.main;
        if (impact != null)
        {
            if (cam != null) impact.rotation = Quaternion.LookRotation(impact.position - cam.transform.position);
            impact.localScale = Vector3.one * (impactSize * (0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 14f, 0f)));
            impactMaterial.SetFloat(AlphaId, alpha);
            if (flash != null) flash.intensity = lightPower * alpha * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 17f, 3f));
        }
        if (orb == null) return;
        if (cam != null) orb.rotation = Quaternion.LookRotation(orb.position - cam.transform.position);
        float grow = charging ? Mathf.Clamp01((Time.time - start) / chargeTime) : 1f;
        if (charging) orb.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.6f, grow * grow);
        orbMaterial.SetFloat(AlphaId, alpha * pulse * (charging ? 0.25f + 0.75f * grow : 1f));
    }

    private void OnDestroy()
    {
        if (coreMaterial != null) Destroy(coreMaterial);
        if (glowMaterial != null) Destroy(glowMaterial);
        if (orbMaterial != null) Destroy(orbMaterial);
        if (impactMaterial != null) Destroy(impactMaterial);
        if (flameMaterial != null) Destroy(flameMaterial);
    }
}
