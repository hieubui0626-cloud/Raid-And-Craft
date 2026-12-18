using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dựng scene thử môi trường (mặc định 24×24 m) để đo hiệu năng trên GTX 1660 trước khi làm map thật.
///  - Có prefab thật (Megascans, pack Unity) thì kéo vào các danh sách; để trống = dùng placeholder tự sinh
///    (đá méo, dương xỉ, bụi cỏ, cọ nhiệt đới) với shader RAC/Env/*.
///  - 2 preset: Wolcen (nắng + bóng tán lá loang, cỏ dày) và Immortal (tối, đuốc, cỏ thưa). F10 đổi khi Play.
///  - HUD: FPS, 1% low, Batches, Tris so với ngân sách. T = camera tự chạy, WASD, cuộn = zoom.
/// Menu: RAC/Environment/Env Test Scene Builder và RAC/Environment/Apply GTX 1660 Render Settings.
/// </summary>
public class Env_Test_Scene_Builder : EditorWindow
{
    private const string GenDir = "Assets/Raid And Craft/Visual/Environment/Test_Generated";
    private const string ScenePath = "Assets/Scenes/Test/Env_Test_Tropical.unity";

    [SerializeField] private List<GameObject> rockPrefabs = new List<GameObject>();
    [SerializeField] private List<GameObject> plantPrefabs = new List<GameObject>();
    [SerializeField] private List<GameObject> grassPrefabs = new List<GameObject>();
    [SerializeField] private List<GameObject> treePrefabs = new List<GameObject>();
    [SerializeField] private Material groundMaterial;
    [SerializeField] private float size = 24f;
    [SerializeField] private int rockCount = 30;
    [SerializeField] private int plantCount = 220;
    [SerializeField] private int grassCount = 900;
    [SerializeField] private int denseGrassCount = 1200;
    [SerializeField] private int treeCount = 10;
    [SerializeField] private int torchCount = 6;
    [SerializeField] private int seed = 1234;

    private SerializedObject so;
    private Vector2 scroll;

    [MenuItem("RAC/Environment/Env Test Scene Builder")]
    public static void Open() => GetWindow<Env_Test_Scene_Builder>("Env Test Scene");

    private void OnEnable() => so = new SerializedObject(this);

    private void OnGUI()
    {
        so.Update();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("Để trống danh sách = dùng placeholder tự sinh. Kéo prefab Megascans / pack vào để đo đúng asset thật.", MessageType.Info);
        EditorGUILayout.PropertyField(so.FindProperty("rockPrefabs"), true);
        EditorGUILayout.PropertyField(so.FindProperty("plantPrefabs"), true);
        EditorGUILayout.PropertyField(so.FindProperty("grassPrefabs"), true);
        EditorGUILayout.PropertyField(so.FindProperty("treePrefabs"), true);
        EditorGUILayout.PropertyField(so.FindProperty("groundMaterial"));
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(so.FindProperty("size"));
        EditorGUILayout.PropertyField(so.FindProperty("rockCount"));
        EditorGUILayout.PropertyField(so.FindProperty("plantCount"));
        EditorGUILayout.PropertyField(so.FindProperty("grassCount"));
        EditorGUILayout.PropertyField(so.FindProperty("denseGrassCount"), new GUIContent("Dense Grass (chỉ Wolcen)"));
        EditorGUILayout.PropertyField(so.FindProperty("treeCount"));
        EditorGUILayout.PropertyField(so.FindProperty("torchCount"));
        EditorGUILayout.PropertyField(so.FindProperty("seed"));
        so.ApplyModifiedProperties();
        EditorGUILayout.Space();
        if (GUILayout.Button("Build Test Scene", GUILayout.Height(32))) Build();
        if (GUILayout.Button("Apply GTX 1660 Render Settings")) ApplyRenderSettings();
        EditorGUILayout.EndScrollView();
    }

    // ==================================================================
    private void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder(GenDir);
        EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Random.InitState(seed);

        // ---- Placeholder assets ----
        var mats = Env_Placeholder_Assets.EnsureAll(GenDir);
        var rocks = rockPrefabs.Count > 0 ? rockPrefabs : mats.rocks;
        var plants = plantPrefabs.Count > 0 ? plantPrefabs : mats.plants;
        var grass = grassPrefabs.Count > 0 ? grassPrefabs : mats.grass;
        var trees = treePrefabs.Count > 0 ? treePrefabs : mats.trees;

        // ---- Sun + cookie ----
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;
        sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        sun.cookie = Env_Placeholder_Assets.CanopyCookie(GenDir);
        var sunData = sunGo.GetComponent<UniversalAdditionalLightData>();
        if (sunData == null) sunData = sunGo.AddComponent<UniversalAdditionalLightData>();
        sunData.lightCookieSize = new Vector2(11f, 11f);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.55f);
        RenderSettings.ambientEquatorColor = new Color(0.3f, 0.34f, 0.26f);
        RenderSettings.ambientGroundColor = new Color(0.14f, 0.12f, 0.08f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.32f, 0.38f, 0.3f);
        RenderSettings.fogStartDistance = 22f;
        RenderSettings.fogEndDistance = 60f;

        // ---- Ground ----
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(size / 10f + 1f, 1f, size / 10f + 1f);
        ground.GetComponent<Renderer>().sharedMaterial = groundMaterial != null ? groundMaterial : mats.groundMat;

        // ---- Scatter ----
        var envRoot = new GameObject("Environment").transform;
        float half = size * 0.5f;
        Scatter(rocks, rockCount, envRoot, "Rocks", half, 0.7f, 1.8f, avoidPath: 1.2f, sinkY: 0.15f);
        Scatter(trees, treeCount, envRoot, "Trees", half, 0.8f, 1.25f, avoidPath: 3f, edgeBias: true);
        Scatter(plants, plantCount, envRoot, "Plants", half, 0.7f, 1.4f, avoidPath: 1.4f);
        Scatter(grass, grassCount, envRoot, "Grass", half, 0.7f, 1.3f, avoidPath: 0.6f);
        var dense = Scatter(grass, denseGrassCount, envRoot, "Grass_Dense_Wolcen", half, 0.6f, 1.2f, avoidPath: 0.9f);

        // ---- Torches (Immortal) ----
        var torches = new GameObject("Torches_Immortal");
        for (int i = 0; i < torchCount; i++)
        {
            float z = Mathf.Lerp(-half * 0.8f, half * 0.8f, (i + 0.5f) / torchCount);
            float x = PathX(z) + (i % 2 == 0 ? 1.8f : -1.8f);
            var t = Env_Placeholder_Assets.Torch(mats.torchMat);
            t.transform.SetParent(torches.transform);
            t.transform.position = new Vector3(x, 0f, z);
        }

        // ---- Volumes ----
        var wolcenVol = MakeVolume("Volume_Wolcen", Env_Placeholder_Assets.WolcenProfile(GenDir));
        var immortalVol = MakeVolume("Volume_Immortal", Env_Placeholder_Assets.ImmortalProfile(GenDir));

        // ---- Camera ----
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 80f;
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var tc = camGo.AddComponent<Env_Test_Camera>();
        tc.tourRadius = half * 0.55f;
        camGo.AddComponent<Env_Perf_HUD>();

        // ---- Global settings ----
        var envGo = new GameObject("Env_Global_Settings");
        var env = envGo.AddComponent<Env_Global_Settings>();
        env.sun = sun;
        env.denseFoliageRoot = dense;
        env.torchesRoot = torches;
        env.wolcenVolume = wolcenVol;
        env.immortalVolume = immortalVol;
        env.mossAlbedo = mats.mossTex;
        env.ApplyPreset();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[Env Test] Đã dựng " + ScenePath + ". Bấm Play: HUD góc trái, F10 đổi preset Wolcen/Immortal, T camera tự chạy.");
    }

    private static float PathX(float z) => Mathf.Sin(z * 0.18f) * 3f;

    private GameObject Scatter(List<GameObject> prefabs, int count, Transform parent, string name, float half,
        float minScale, float maxScale, float avoidPath, float sinkY = 0f, bool edgeBias = false)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent);
        prefabs = prefabs.FindAll(p => p != null);
        if (prefabs.Count == 0 || count <= 0) return root;

        int placed = 0, guard = 0;
        while (placed < count && guard++ < count * 20)
        {
            float x = Random.Range(-half, half), z = Random.Range(-half, half);
            if (edgeBias && Mathf.Abs(x) < half * 0.55f && Mathf.Abs(z) < half * 0.55f && Random.value < 0.8f) continue;
            if (Mathf.Abs(x - PathX(z)) < avoidPath) continue;
            // Mật độ loang: dùng Perlin để cỏ mọc thành từng đám
            if (Mathf.PerlinNoise(x * 0.15f + 10f, z * 0.15f + 10f) < 0.35f && Random.value < 0.7f) continue;

            var prefab = prefabs[Random.Range(0, prefabs.Count)];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            float s = Random.Range(minScale, maxScale);
            go.transform.SetPositionAndRotation(new Vector3(x, -sinkY * s, z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.transform.localScale = Vector3.one * s;
            placed++;
        }
        return root;
    }

    private static Volume MakeVolume(string name, VolumeProfile profile)
    {
        var go = new GameObject(name);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
        return v;
    }

    // ==================================================================
    [MenuItem("RAC/Environment/Apply GTX 1660 Render Settings")]
    public static void ApplyRenderSettings()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) { Debug.LogError("[Env Test] Không tìm thấy URP asset đang dùng."); return; }
        var so = new SerializedObject(urp);
        SetInt(so, "m_GPUResidentDrawerMode", 1);                      // Instanced Drawing
        SetBool(so, "m_GPUResidentDrawerEnableOcclusionCullingInCameras", true);
        SetInt(so, "m_ShadowCascadeCount", 2);
        SetFloat(so, "m_Cascade2Split", 0.3f);
        SetFloat(so, "m_ShadowDistance", 45f);
        SetInt(so, "m_MainLightShadowmapResolution", 2048);
        SetBool(so, "m_SupportsLightCookies", true);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);

        // GPU Resident Drawer cần giữ BatchRendererGroup variants (Graphics Settings > Shader Stripping)
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gs != null && gs.Length > 0)
        {
            var gso = new SerializedObject(gs[0]);
            var brg = gso.FindProperty("m_BrgStripping");
            if (brg != null) { brg.intValue = 2; gso.ApplyModifiedPropertiesWithoutUndo(); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Env Test] Đã áp dụng cho {urp.name}: GPU Resident Drawer + Occlusion Culling, 2 cascade, shadow 45 m. " +
                  "Kiểm tra Project Settings > Graphics > BatchRendererGroup Variants = Keep All.");
    }

    private static void SetInt(SerializedObject so, string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("[Env Test] Không có " + n); }
    private static void SetFloat(SerializedObject so, string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; else Debug.LogWarning("[Env Test] Không có " + n); }
    private static void SetBool(SerializedObject so, string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("[Env Test] Không có " + n); }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
