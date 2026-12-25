using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Vệt chém của vũ khí cận chiến: dải lưới nối gốc lưỡi - mũi lưỡi qua các frame gần nhất, tắt dần.
/// Đặt CÙNG GameObject với Animator. Chỉ hiện trong đoạn vung thật của clip, lấy từ Sweep Delay / Duration của dòng Action
/// (Unit_Animation_Set), nên đổi thời điểm gây sát thương thì vệt chém đổi theo. Đoạn lấy đà và thu tay không có vệt.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)] // sau mọi script chỉnh tư thế trong LateUpdate
[RequireComponent(typeof(Animator))]
public class Weapon_Trail_Visual : MonoBehaviour
{
    [Serializable]
    public class Blade
    {
        [Tooltip("Model vũ khí. Đang tắt thì không có vệt.")]
        public GameObject model;
        [Tooltip("Gốc vệt chém, toạ độ của model.")]
        public Vector3 root;
        [Tooltip("Mũi vệt chém, toạ độ của model.")]
        public Vector3 tip;
        public Color color = Color.white;
    }

    private struct Sample
    {
        public Vector3 root, tip;
        public float time;
        public bool start; // đầu một vệt mới: không nối với mẫu trước
    }

    private struct Window
    {
        public float from, to; // giây theo clip
    }

    private class Ribbon
    {
        public readonly List<Sample> samples = new List<Sample>(32);
        public Mesh mesh;
        public MeshRenderer renderer;
        public Vector3 lastLocalTip;
        public bool hasLast, emitting;
    }

    [SerializeField] private Blade[] blades = new Blade[0];
    [Tooltip("Shader RAC/FX/Weapon_Additive, Shape = Trail.")]
    [SerializeField] private Material material;
    [Tooltip("Vệt tồn tại bao lâu (giây).")]
    [Min(0.02f)] [SerializeField] private float lifetime = 0.17f;
    [Tooltip("Hiện sớm trước lúc bắt đầu quét (giây theo clip).")]
    [Min(0f)] [SerializeField] private float lead = 0.05f;
    [Tooltip("Giữ thêm sau lúc quét xong (giây theo clip).")]
    [Min(0f)] [SerializeField] private float tail = 0.05f;
    [Tooltip("Mũi lưỡi chậm hơn mức này (m/s, so với thân) thì không vẽ: tay không vung sẽ không có vệt.")]
    [Min(0f)] [SerializeField] private float minSpeed = 5f;
    [Tooltip("Đuôi vệt thon lại bao nhiêu (0 = rộng đều, 1 = nhọn).")]
    [Range(0f, 1f)] [SerializeField] private float taper = 0.85f;
    [Tooltip("Số đoạn chia nhỏ giữa hai frame để cung chém tròn.")]
    [Range(1, 12)] [SerializeField] private int smooth = 6;

    private Animator animator;
    private Skill_Animation_Driver driver;
    private Unit_Animation_Set cachedSet;
    private int actionLayer = -1;
    private readonly Dictionary<int, Window> windows = new Dictionary<int, Window>();
    private Ribbon[] ribbons;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();

    private void Awake()
    {
        animator = GetComponent<Animator>();
        driver = GetComponent<Skill_Animation_Driver>();
        ribbons = new Ribbon[blades.Length];
        for (int i = 0; i < ribbons.Length; i++) ribbons[i] = new Ribbon();
    }

    private void OnDisable()
    {
        foreach (Ribbon ribbon in ribbons) Clear(ribbon);
    }

    private void OnDestroy()
    {
        foreach (Ribbon ribbon in ribbons)
        {
            if (ribbon.renderer != null) Destroy(ribbon.renderer.gameObject);
            if (ribbon.mesh != null) Destroy(ribbon.mesh);
        }
    }

    private void LateUpdate()
    {
        if (material == null || Time.deltaTime <= 0f) return;
        CacheWindows();
        bool swinging = IsSwinging();

        for (int i = 0; i < blades.Length; i++)
        {
            Blade blade = blades[i];
            Ribbon ribbon = ribbons[i];
            if (blade == null || blade.model == null) continue;

            if (blade.model.activeInHierarchy) AddSample(blade, ribbon, swinging);
            else ribbon.hasLast = ribbon.emitting = false;

            float now = Time.time;
            int old = 0;
            while (old < ribbon.samples.Count && now - ribbon.samples[old].time > lifetime) old++;
            if (old > 0) ribbon.samples.RemoveRange(0, old);

            if (ribbon.samples.Count >= 2) Build(ribbon, blade.color, now);
            else Clear(ribbon);
        }
    }

    // Bảng state -> đoạn vung, tính lại khi đổi bộ animation.
    private void CacheWindows()
    {
        Unit_Animation_Set set = driver != null ? driver.AnimationSet : null;
        if (set == cachedSet) return;
        cachedSet = set;
        windows.Clear();
        actionLayer = animator.GetLayerIndex("Action");
        if (set == null) return;

        foreach (Unit_Action_Clip action in set.actions)
        {
            if (action == null || action.clip == null) continue;
            string state = action.type.ToString();
            if (action.type == Skill_Animation_Type.Spin)
            {
                var always = new Window { from = 0f, to = float.MaxValue };
                windows[Animator.StringToHash(state)] = always;
                windows[Animator.StringToHash(state + "_Channel")] = always;
                continue;
            }
            if (action.type != Skill_Animation_Type.Attack_Slash && action.type != Skill_Animation_Type.Attack_Stab &&
                action.type != Skill_Animation_Type.Slam) continue;

            for (int variant = 0; variant < 2; variant++)
            {
                float delay = action.GetSweepDelay(variant), duration = Mathf.Max(0.08f, action.GetSweepDuration(variant));
                windows[Animator.StringToHash(variant == 0 ? state : state + "_B")] =
                    new Window { from = delay - lead, to = delay + duration + tail };
            }
        }
    }

    private bool IsSwinging()
    {
        if (actionLayer < 0) return false;
        // Đang chuyển sang đòn mới thì tính theo đòn mới.
        AnimatorStateInfo state = animator.IsInTransition(actionLayer)
            ? animator.GetNextAnimatorStateInfo(actionLayer)
            : animator.GetCurrentAnimatorStateInfo(actionLayer);
        if (!windows.TryGetValue(state.shortNameHash, out Window window)) return false;

        // state.length đã chia tốc độ: nhân lại để ra giây theo clip.
        float clipLength = state.length * Mathf.Max(0.01f, Mathf.Abs(state.speed * state.speedMultiplier));
        float t = state.normalizedTime * clipLength;
        return t >= window.from && t <= window.to;
    }

    private void AddSample(Blade blade, Ribbon ribbon, bool swinging)
    {
        Transform model = blade.model.transform;
        Vector3 tip = model.TransformPoint(blade.tip);
        Vector3 localTip = transform.InverseTransformPoint(tip);
        float speed = ribbon.hasLast ? (localTip - ribbon.lastLocalTip).magnitude / Time.deltaTime : 0f;
        ribbon.lastLocalTip = localTip;
        ribbon.hasLast = true;

        // Đã bắt đầu vung thì không ngắt giữa chừng khi chậm lại (hit-stop), chỉ ngắt khi hết đoạn vung.
        bool emit = swinging && (ribbon.emitting || speed >= minSpeed);
        if (emit)
            ribbon.samples.Add(new Sample { root = model.TransformPoint(blade.root), tip = tip, time = Time.time, start = !ribbon.emitting });
        ribbon.emitting = emit;
    }

    private void Build(Ribbon ribbon, Color color, float now)
    {
        EnsureRenderer(ribbon);
        vertices.Clear();
        colors.Clear();
        uvs.Clear();
        triangles.Clear();

        List<Sample> s = ribbon.samples;
        for (int i = 1; i < s.Count; i++)
        {
            if (s[i].start) continue;
            Sample a = s[i - 1], b = s[i];
            Sample before = i >= 2 && !a.start ? s[i - 2] : a;
            Sample after = i + 1 < s.Count && !s[i + 1].start ? s[i + 1] : b;
            for (int k = 0; k <= smooth; k++)
            {
                float t = k / (float)smooth;
                float age = Mathf.Clamp01((now - Mathf.Lerp(a.time, b.time, t)) / lifetime);
                int v = vertices.Count;
                Vector3 tip = Curve(before.tip, a.tip, b.tip, after.tip, t);
                Vector3 root = Curve(before.root, a.root, b.root, after.root, t);
                vertices.Add(Vector3.Lerp(root, tip, age * taper)); // đuôi vệt thon dần về phía mũi lưỡi
                vertices.Add(tip);
                colors.Add(color);
                colors.Add(color);
                uvs.Add(new Vector2(age, 0f));
                uvs.Add(new Vector2(age, 1f));
                if (k == 0) continue;
                triangles.Add(v - 2); triangles.Add(v - 1); triangles.Add(v);
                triangles.Add(v - 1); triangles.Add(v + 1); triangles.Add(v);
            }
        }

        ribbon.mesh.Clear();
        ribbon.mesh.SetVertices(vertices);
        ribbon.mesh.SetColors(colors);
        ribbon.mesh.SetUVs(0, uvs);
        ribbon.mesh.SetTriangles(triangles, 0);
        ribbon.renderer.enabled = triangles.Count > 0;
    }

    // Catmull-Rom: cong mượt qua các mẫu, chém nhanh ở FPS thấp vẫn ra hình cung.
    private static Vector3 Curve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    // Lưới nằm ở toạ độ thế giới, cùng Scene với nhân vật; đổi Scene mà bị xoá thì tạo lại.
    private void EnsureRenderer(Ribbon ribbon)
    {
        if (ribbon.mesh == null)
        {
            ribbon.mesh = new Mesh { name = "Weapon_Trail" };
            ribbon.mesh.MarkDynamic();
        }
        if (ribbon.renderer != null) return;

        var go = new GameObject("Weapon_Trail");
        if (go.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        go.AddComponent<MeshFilter>().sharedMesh = ribbon.mesh;
        ribbon.renderer = go.AddComponent<MeshRenderer>();
        ribbon.renderer.sharedMaterial = material;
        ribbon.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ribbon.renderer.receiveShadows = false;
    }

    private static void Clear(Ribbon ribbon)
    {
        if (ribbon.renderer != null) ribbon.renderer.enabled = false;
        if (ribbon.samples.Count == 1 && ribbon.emitting) return; // mẫu đầu của vệt mới
        ribbon.samples.Clear();
    }
}
