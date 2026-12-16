using UnityEditor;
using UnityEngine;

/// <summary>
/// Dựng 3 prefab VFX trúng đòn cho Combat_Feedback_Config (Hit / Critical / Kill) bằng Particle System + 2 shader tự viết:
///   RAC/FX/Procedural_Additive (chấm, vòng, sao 4 cánh - không cần texture) và RAC/FX/Shockwave_Distort (méo màn hình).
/// Chạy lại menu RAC/VFX/Build Hit FX Prefabs sau khi sửa số ở đây: material và prefab được ghi đè cùng đường dẫn
/// (GUID giữ nguyên nên ô trong Config không mất).
/// Prefab hướng +Z = hướng đòn đánh (Combat_Feedback quay prefab theo hướng từ người đánh tới mục tiêu).
/// </summary>
public static class Hit_FX_Builder
{
    private const string Root = "Assets/Raid And Craft/Visual/VFX/Hit_FX";
    private const string MatDir = Root + "/Materials";

    // Màu chung
    private static readonly Color HitWarm = new Color(1f, 0.93f, 0.75f);
    private static readonly Color SparkYellow = new Color(1f, 0.82f, 0.45f);
    private static readonly Color CritGold = new Color(1f, 0.72f, 0.25f);
    private static readonly Color KillCrimson = new Color(0.95f, 0.12f, 0.16f);
    private static readonly Color KillEmber = new Color(1f, 0.45f, 0.2f);

    [MenuItem("RAC/VFX/Build Hit FX Prefabs")]
    public static void Build()
    {
        EnsureFolder("Assets/Raid And Craft/Visual", "VFX");
        EnsureFolder("Assets/Raid And Craft/Visual/VFX", "Hit_FX");
        EnsureFolder(Root, "Materials");

        Material dot = ProceduralMat("Mat_FX_Dot", 0, intensity: 2f, falloff: 2f);
        Material spark = ProceduralMat("Mat_FX_Spark", 0, intensity: 3f, falloff: 1.2f);
        Material ring = ProceduralMat("Mat_FX_Ring", 1, intensity: 2.5f, ringRadius: 0.82f, ringWidth: 0.1f);
        Material star = ProceduralMat("Mat_FX_Star", 2, intensity: 2.5f, starSharpness: 45f);
        Material shock = ShockwaveMat("Mat_FX_Shockwave", 0.06f, CritGold, 0.25f, 0.4f, ringWidth: 0.18f);
        Material shockSmall = ShockwaveMat("Mat_FX_Shockwave_Kill", 0.03f, KillCrimson, 0.35f, 0.2f, ringWidth: 0.2f);

        SavePrefab(BuildHit(dot, spark, ring, star), "FX_Hit");
        SavePrefab(BuildCritical(dot, spark, ring, star, shock), "FX_Critical");
        SavePrefab(BuildKill(dot, spark, ring, shockSmall), "FX_Kill");

        AssetDatabase.SaveAssets();
        Debug.Log("[Hit_FX_Builder] Đã dựng FX_Hit, FX_Critical, FX_Kill tại " + Root);
    }

    /// <summary>Đường dẫn prefab theo tên (FX_Hit, FX_Critical, FX_Kill).</summary>
    public static string PrefabPath(string name) => Root + "/" + name + ".prefab";

    // ------------------------------------------------------------------
    // HIT: chớp nhỏ - sao 4 cánh lướt qua, lõi sáng, 8 tia lửa ngắn, vòng nhỏ.
    // ------------------------------------------------------------------
    private static GameObject BuildHit(Material dot, Material spark, Material ring, Material star)
    {
        var root = new GameObject("FX_Hit");

        Flash(root.transform, "Star", star, HitWarm, size: 0.6f, life: 0.13f, randomRotation: true);
        Flash(root.transform, "Core", dot, Color.white, size: 0.32f, life: 0.1f);
        Sparks(root.transform, "Sparks", spark, SparkYellow, count: 8, speed: new Vector2(4f, 8f),
            life: new Vector2(0.08f, 0.18f), size: new Vector2(0.05f, 0.09f), coneAngle: 35f, gravity: 0f);
        Ring(root.transform, "Ring", ring, HitWarm, size: 0.7f, life: 0.15f, horizontal: false, alpha: 0.6f);

        return root;
    }

    // ------------------------------------------------------------------
    // CRITICAL: sóng méo màn hình + chớp vàng lớn + 18 tia lửa + vòng sáng mảnh.
    // ------------------------------------------------------------------
    private static GameObject BuildCritical(Material dot, Material spark, Material ring, Material star, Material shock)
    {
        var root = new GameObject("FX_Critical");

        Shockwave(root.transform, "Shockwave", shock, size: 3.2f, life: 0.42f);
        Flash(root.transform, "Star", star, CritGold, size: 1.3f, life: 0.13f, randomRotation: true);
        Flash(root.transform, "Core", dot, Color.white, size: 0.7f, life: 0.1f);
        Sparks(root.transform, "Sparks", spark, CritGold, count: 18, speed: new Vector2(6f, 12f),
            life: new Vector2(0.12f, 0.3f), size: new Vector2(0.06f, 0.12f), coneAngle: 50f, gravity: 0.6f);
        Ring(root.transform, "Ring", ring, CritGold, size: 2.2f, life: 0.25f, horizontal: false, alpha: 0.5f);

        return root;
    }

    // ------------------------------------------------------------------
    // KILL: chớp trắng-đỏ, 20 mảnh đỏ văng ra rồi rơi, tàn lửa bay lên, vòng phẳng loang quanh mục tiêu, sóng méo nhỏ.
    // ------------------------------------------------------------------
    private static GameObject BuildKill(Material dot, Material spark, Material ring, Material shock)
    {
        var root = new GameObject("FX_Kill");

        Shockwave(root.transform, "Shockwave", shock, size: 2.2f, life: 0.35f);
        Flash(root.transform, "Flash", dot, new Color(1f, 0.75f, 0.75f), size: 1.1f, life: 0.12f);

        ParticleSystem shards = Sparks(root.transform, "Shards", spark, new Color(1f, 0.22f, 0.25f), count: 20, speed: new Vector2(4f, 8f),
            life: new Vector2(0.4f, 0.7f), size: new Vector2(0.08f, 0.14f), coneAngle: 0f, gravity: 1.6f);
        var shape = shards.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere; // văng ra mọi phía phía trên
        shape.radius = 0.15f;
        shards.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // bán cầu hướng lên
        FadeTo(shards, new Color(1f, 0.22f, 0.25f), new Color(0.35f, 0.02f, 0.05f));

        ParticleSystem embers = Sparks(root.transform, "Embers", dot, KillEmber, count: 12, speed: new Vector2(0.4f, 1.2f),
            life: new Vector2(0.7f, 1.2f), size: new Vector2(0.05f, 0.1f), coneAngle: 0f, gravity: -0.4f);
        var es = embers.shape;
        es.shapeType = ParticleSystemShapeType.Sphere;
        es.radius = 0.3f;
        embers.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;

        Ring(root.transform, "Ground_Ring", ring, KillCrimson, size: 2.6f, life: 0.45f, horizontal: true, alpha: 0.9f);

        return root;
    }

    // ------------------------------------------------------------------
    // Khối dựng
    // ------------------------------------------------------------------

    private static ParticleSystem NewSystem(Transform parent, string name, Material mat, out ParticleSystemRenderer r)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = true;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.useUnscaledTime = true; // vẫn chạy khi hit-stop

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = false;

        r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static void Burst(ParticleSystem ps, int count)
    {
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
    }

    // Một hạt đứng yên, nở nhanh rồi tắt.
    private static ParticleSystem Flash(Transform parent, string name, Material mat, Color color, float size, float life, bool randomRotation = false)
    {
        ParticleSystem ps = NewSystem(parent, name, mat, out _);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = size;
        main.startColor = color;
        if (randomRotation) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 0.5f);
        Burst(ps, 1);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 4f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.85f)));

        AlphaFade(ps, 0.3f, 1f);
        return ps;
    }

    // Tia lửa kéo dài theo vận tốc, bắn theo nón về +Z.
    private static ParticleSystem Sparks(Transform parent, string name, Material mat, Color color, int count, Vector2 speed,
        Vector2 life, Vector2 size, float coneAngle, float gravity)
    {
        ParticleSystem ps = NewSystem(parent, name, mat, out ParticleSystemRenderer r);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        Burst(ps, count);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.05f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.15f;
        limit.limit = 0f;

        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f;
        r.lengthScale = 1.6f;

        AlphaFade(ps, 0.5f, 1f);
        return ps;
    }

    // Vòng nở ra (mặt hướng camera hoặc nằm ngang).
    private static ParticleSystem Ring(Transform parent, string name, Material mat, Color color, float size, float life, bool horizontal, float alpha)
    {
        ParticleSystem ps = NewSystem(parent, name, mat, out ParticleSystemRenderer r);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = size;
        color.a = alpha;
        main.startColor = color;
        Burst(ps, 1);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 3f), new Keyframe(1f, 1f, 0.2f, 0f)));

        AlphaFade(ps, 0.1f, 1f);
        if (horizontal) r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        return ps;
    }

    // Sóng méo: alpha của Vertex Color = độ méo, tắt dần.
    private static ParticleSystem Shockwave(Transform parent, string name, Material mat, float size, float life)
    {
        ParticleSystem ps = NewSystem(parent, name, mat, out ParticleSystemRenderer r);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = size;
        main.startColor = Color.white;
        Burst(ps, 1);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.08f, 0f, 3.5f), new Keyframe(1f, 1f, 0.15f, 0f)));

        AlphaFade(ps, 0.15f, 1f);
        r.sortingFudge = -10f; // vẽ sau các particle khác của cùng hiệu ứng
        return ps;
    }

    private static void AlphaFade(ParticleSystem ps, float holdUntil, float fadeEnd)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, fadeEnd) });
        col.color = g;
    }

    private static void FadeTo(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(to.r / Mathf.Max(0.01f, from.r), to.g / Mathf.Max(0.01f, from.g), to.b / Mathf.Max(0.01f, from.b)), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // ------------------------------------------------------------------
    // Material / prefab
    // ------------------------------------------------------------------

    private static Material ProceduralMat(string name, int shape, float intensity, float falloff = 2f,
        float ringRadius = 0.8f, float ringWidth = 0.12f, float starSharpness = 40f)
    {
        Material m = LoadOrCreateMat(name, "RAC/FX/Procedural_Additive");
        m.SetFloat("_Shape", shape);
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_Falloff", falloff);
        m.SetFloat("_RingRadius", ringRadius);
        m.SetFloat("_RingWidth", ringWidth);
        m.SetFloat("_StarSharpness", starSharpness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material ShockwaveMat(string name, float strength, Color rim, float rimIntensity, float chromatic, float ringWidth)
    {
        Material m = LoadOrCreateMat(name, "RAC/FX/Shockwave_Distort");
        m.SetFloat("_Strength", strength);
        m.SetFloat("_RingWidth", ringWidth);
        m.SetColor("_RimColor", rim);
        m.SetFloat("_RimIntensity", rimIntensity);
        m.SetFloat("_Chromatic", chromatic);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material LoadOrCreateMat(string name, string shaderName)
    {
        string path = MatDir + "/" + name + ".mat";
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new System.Exception("[Hit_FX_Builder] Không tìm thấy shader " + shaderName);

        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        return m;
    }

    private static void SavePrefab(GameObject root, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name));
        Object.DestroyImmediate(root);
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
    }
}
