using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Env Manager: quản lý và dựng môi trường (cây, bụi, đá, log) cho scene.
///  Tổng quan · Thư viện · Thêm tài nguyên · Dựng scene · Vẽ tay · Kiểm tra · Cài đặt.
/// Menu: RAC/Environment/Env Manager.
/// </summary>
public class Env_Manager_Window : EditorWindow
{
    private enum Tab { Overview, Library, AddAsset, Build, Look, Paint, Validate, Settings }
    private static readonly string[] TabNames = { "Tổng quan", "Thư viện", "Thêm tài nguyên", "Dựng scene", "Ánh sáng", "Vẽ tay", "Kiểm tra", "Cài đặt" };
    [SerializeField] private Env_Look_Profile lookProfile;
    [SerializeField] private float dustSoftness = 3f;
    [SerializeField] private float dustDensity = 0.35f;
    private SerializedObject lookSO;

    [SerializeField] private Tab tab;
    [SerializeField] private Env_Build_Profile profile;
    [SerializeField] private Env_Import_Job job = new Env_Import_Job();
    [SerializeField] private DefaultAsset folderObj;
    [SerializeField] private bool[] stepDone = new bool[5];
    [SerializeField] private List<string> log = new List<string>();
    // thư viện
    [SerializeField] private string search = "";
    [SerializeField] private int catFilter;      // 0 = tất cả
    [SerializeField] private DefaultAsset scanFolder;
    // vẽ tay
    [SerializeField] private bool paintMode;
    [SerializeField] private Env_Category paintCategory = Env_Category.Plant;
    [SerializeField] private string paintTags = "";
    [SerializeField] private float brushRadius = 3f;
    [SerializeField] private int brushCount = 3;
    [SerializeField] private Vector2 paintScale = new Vector2(1.2f, 2f);
    [SerializeField] private bool paintSnap = true;

    private Env_Library lib;
    private Vector2 scroll;
    private SerializedObject profileSO, libSO;
    private List<(Env_Entry e, List<Env_Validator.Issue> issues)> assetReport;
    private Env_Validator.Scene_Stats sceneStats;
    private bool showHelp = true;

    [MenuItem("RAC/Environment/Env Manager")]
    public static void Open() => GetWindow<Env_Manager_Window>("Env Manager");

    private void OnEnable()
    {
        lib = Env_Library.Get();
        if (profile == null)
        {
            var g = AssetDatabase.FindAssets("t:Env_Build_Profile").FirstOrDefault();
            if (g != null) profile = AssetDatabase.LoadAssetAtPath<Env_Build_Profile>(AssetDatabase.GUIDToAssetPath(g));
        }
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable() => SceneView.duringSceneGui -= OnSceneGUI;

    private void Log(string s) { log.Add(s); if (log.Count > 60) log.RemoveAt(0); Debug.Log("[Env] " + s); }

    private void OnGUI()
    {
        if (lib == null) lib = Env_Library.Get();
        tab = (Tab)GUILayout.Toolbar((int)tab, TabNames, GUILayout.Height(26));
        EditorGUILayout.Space(4);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        switch (tab)
        {
            case Tab.Overview: DrawOverview(); break;
            case Tab.Library: DrawLibrary(); break;
            case Tab.AddAsset: DrawAdd(); break;
            case Tab.Build: DrawBuild(); break;
            case Tab.Look: DrawLook(); break;
            case Tab.Paint: DrawPaint(); break;
            case Tab.Validate: DrawValidate(); break;
            case Tab.Settings: DrawSettings(); break;
        }
        EditorGUILayout.EndScrollView();
        if (tab != Tab.Overview && tab != Tab.Settings) DrawLog();
    }

    private static void Header(string t) { EditorGUILayout.Space(6); EditorGUILayout.LabelField(t, EditorStyles.boldLabel); }

    private void DrawLog()
    {
        if (log.Count == 0) return;
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Nhật ký", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("Xoá", EditorStyles.miniButton, GUILayout.Width(40))) log.Clear();
        EditorGUILayout.EndHorizontal();
        foreach (var l in log.Skip(Mathf.Max(0, log.Count - 6))) EditorGUILayout.LabelField(l, EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    // ================================================================== Tổng quan
    private void DrawOverview()
    {
        Header("Thư viện");
        foreach (Env_Category c in Enum.GetValues(typeof(Env_Category)))
        {
            int n = lib.entries.Count(e => e.category == c);
            if (n > 0) EditorGUILayout.LabelField(c.ToString(), $"{n} asset");
        }
        EditorGUILayout.LabelField("Tổng", $"{lib.entries.Count} asset ({lib.entries.Count(e => e.prefab == null)} bị mất prefab)");
        Header("Scene & profile");
        EditorGUILayout.LabelField("Scene", EditorSceneManager.GetActiveScene().name);
        profile = (Env_Build_Profile)EditorGUILayout.ObjectField("Profile dựng", profile, typeof(Env_Build_Profile), false);
        var root = profile != null ? Env_Scatter.GetRoot(profile, false) : null;
        EditorGUILayout.LabelField("Đã dựng", root != null ? $"{root.childCount} layer, {root.GetComponentsInChildren<Transform>().Length - 1 - root.childCount} instance" : "chưa có");
        Header("Quy trình gợi ý");
        EditorGUILayout.HelpBox(
            "1. Thêm tài nguyên: nhập pack mới (tab 'Thêm tài nguyên'), tool tự cấu hình texture/model/material/prefab và đăng ký vào Thư viện.\n" +
            "2. Thư viện: chỉnh tag, scale, bật/tắt từng asset.\n" +
            "3. Dựng scene: tạo Profile cho scene, thêm layer, bấm Build (rải tự động, xoá/dựng lại từng layer được).\n" +
            "4. Vẽ tay: chỉnh sửa chi tiết ngoài lề, đặt/xoá bằng cọ trong Scene view.\n" +
            "5. Kiểm tra: đối chiếu ngân sách tris/texture trước khi chốt.", MessageType.None);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Thêm tài nguyên")) tab = Tab.AddAsset;
        if (GUILayout.Button("Dựng scene")) tab = Tab.Build;
        if (GUILayout.Button("Kiểm tra")) tab = Tab.Validate;
        EditorGUILayout.EndHorizontal();
    }

    // ================================================================== Thư viện
    private void DrawLibrary()
    {
        EditorGUILayout.BeginHorizontal();
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
        var names = new[] { "Tất cả" }.Concat(Enum.GetNames(typeof(Env_Category))).ToArray();
        catFilter = EditorGUILayout.Popup(catFilter, names, GUILayout.Width(90));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        scanFolder = (DefaultAsset)EditorGUILayout.ObjectField("Quét prefab trong", scanFolder, typeof(DefaultAsset), false);
        using (new EditorGUI.DisabledScope(scanFolder == null))
            if (GUILayout.Button("Quét & đăng ký", GUILayout.Width(110)))
                Log($"Quét: thêm {Env_Asset_Pipeline.RegisterExisting(lib, AssetDatabase.GetAssetPath(scanFolder))} asset mới");
        if (GUILayout.Button("Dọn prefab mất", GUILayout.Width(100)))
        {
            int n = lib.entries.RemoveAll(e => e.prefab == null); EditorUtility.SetDirty(lib); Log($"Đã xoá {n} entry mất prefab");
        }
        EditorGUILayout.EndHorizontal();

        var shown = lib.entries.Where(e => (catFilter == 0 || (int)e.category == catFilter - 1)
            && (string.IsNullOrEmpty(search) || e.id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || (e.tags ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        EditorGUILayout.LabelField($"{shown.Count}/{lib.entries.Count} asset", EditorStyles.miniLabel);
        Entry_Header();
        Env_Entry remove = null;
        bool loading = false;
        foreach (var e in shown)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            Texture2D pv = e.prefab != null ? AssetPreview.GetAssetPreview(e.prefab) : null;
            if (e.prefab != null && AssetPreview.IsLoadingAssetPreview(e.prefab.GetInstanceID())) loading = true;
            GUILayout.Label(pv != null ? pv : Texture2D.grayTexture, GUILayout.Width(44), GUILayout.Height(44));
            EditorGUILayout.BeginVertical();
            EditorGUILayout.BeginHorizontal();
            e.enabled = EditorGUILayout.Toggle(e.enabled, GUILayout.Width(16));
            if (GUILayout.Button(e.id, EditorStyles.linkLabel) && e.prefab != null) { EditorGUIUtility.PingObject(e.prefab); Selection.activeObject = e.prefab; }
            e.category = (Env_Category)EditorGUILayout.EnumPopup(e.category, GUILayout.Width(70));
            if (GUILayout.Button("✕", GUILayout.Width(22))) remove = e;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("tag", GUILayout.Width(24));
            e.tags = EditorGUILayout.TextField(e.tags);
            EditorGUILayout.LabelField("scale", GUILayout.Width(36));
            e.scaleRange.x = EditorGUILayout.FloatField(e.scaleRange.x, GUILayout.Width(40));
            e.scaleRange.y = EditorGUILayout.FloatField(e.scaleRange.y, GUILayout.Width(40));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField($"{e.lod0Tris} tris · {e.lodCount} LOD · {e.size.x:F1}×{e.size.y:F1}×{e.size.z:F1} m" + (string.IsNullOrEmpty(e.pack) ? "" : " · " + e.pack), EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(lib);
        }
        if (remove != null) { lib.entries.Remove(remove); EditorUtility.SetDirty(lib); }
        if (loading) Repaint();
    }

    private static void Entry_Header() { }

    // ================================================================== Thêm tài nguyên
    private void DrawAdd()
    {
        showHelp = EditorGUILayout.Foldout(showHelp, "Quy ước trước khi nhập (đọc trước)", true);
        if (showHelp)
            EditorGUILayout.HelpBox(
                "Blender / DCC:\n" +
                " • Đơn vị mét, scale 1, pivot ở đáy giữa, trục Y lên. (Megascans xuất cm → nhớ scale 0.01, tool sẽ cảnh báo nếu > 15 m.)\n" +
                " • Tên file: SM_[Tên].fbx hoặc SM_[Tên]_VarA.fbx. Mesh con _LOD0.._LOD3; LOD cuối của cây có thể là billboard (≤ 20 tris, material M_[Tên]_BB).\n" +
                " • Material trong FBX: M_[Tên]. Texture: T_[Tên]_BC (+alpha với cây), T_[Tên]_N (OpenGL), T_[Tên]_MS (R metal, G AO, A smoothness), T_[Tên]_BB_BC.\n" +
                "Ngân sách: xem tab Cài đặt (tris LOD0 theo category, texture 1K / mask 512).", MessageType.Info);

        Header("1. Nguồn");
        job.pack = EditorGUILayout.TextField("Tên pack", job.pack);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Chọn thư mục ngoài Project và copy vào…"))
        {
            string src = EditorUtility.OpenFolderPanel("Thư mục chứa FBX + texture", "", "");
            if (!string.IsNullOrEmpty(src)) { Log(Env_Asset_Pipeline.CopyExternal(src, job, lib)); folderObj = AssetDatabase.LoadAssetAtPath<DefaultAsset>(job.folder); ResetSteps(); }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUI.BeginChangeCheck();
        folderObj = (DefaultAsset)EditorGUILayout.ObjectField("…hoặc thư mục trong Project", folderObj, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && folderObj != null) { job.folder = AssetDatabase.GetAssetPath(folderObj); ResetSteps(); }
        EditorGUILayout.LabelField("Thư mục pack", string.IsNullOrEmpty(job.folder) ? "(chưa chọn)" : job.folder);
        if (!string.IsNullOrEmpty(job.folder)) EditorGUILayout.LabelField("Quét", Env_Asset_Pipeline.Scan(job), EditorStyles.miniLabel);

        Header("2. Phân loại");
        EditorGUI.BeginChangeCheck();
        job.category = (Env_Category)EditorGUILayout.EnumPopup("Category", job.category);
        if (EditorGUI.EndChangeCheck())
            job.collider = job.category == Env_Category.Tree ? Env_Collider_Mode.Capsule
                         : job.category == Env_Category.Rock || job.category == Env_Category.Log ? Env_Collider_Mode.Box : Env_Collider_Mode.None;
        job.tags = EditorGUILayout.TextField(new GUIContent("Tag thêm", "Phân tách bằng dấu phẩy. Tên asset tự thành tag."), job.tags);
        job.scaleRange = EditorGUILayout.Vector2Field("Scale riêng (min,max)", job.scaleRange);
        job.collider = (Env_Collider_Mode)EditorGUILayout.EnumPopup("Collider cho prefab", job.collider);
        EditorGUILayout.LabelField("Shader", job.category == Env_Category.Plant ? lib.foliageShader + " (alpha cutout, 2 mặt, gió)" : lib.solidShader, EditorStyles.miniLabel);

        Header("3. Xử lý (chạy theo thứ tự)");
        bool ready = !string.IsNullOrEmpty(job.folder);
        using (new EditorGUI.DisabledScope(!ready))
        {
            Step(0, "Cấu hình texture (nén, size, alpha, mip)", () => Env_Asset_Pipeline.ConfigureTextures(job, lib));
            Step(1, "Cấu hình model (scale, mesh, LODGroup)", () => Env_Asset_Pipeline.ConfigureModels(job));
            Step(2, "Tạo material + gán vào model", () => Env_Asset_Pipeline.CreateMaterials(job, lib));
            Step(3, "Tạo prefab (chạm đất, collider)", () => Env_Asset_Pipeline.CreatePrefabs(job, lib));
            Step(4, "Đăng ký vào Thư viện", () => Env_Asset_Pipeline.Register(job, lib));
            if (GUILayout.Button("Chạy tất cả", GUILayout.Height(28)))
            {
                RunStep(0, () => Env_Asset_Pipeline.ConfigureTextures(job, lib));
                RunStep(1, () => Env_Asset_Pipeline.ConfigureModels(job));
                RunStep(2, () => Env_Asset_Pipeline.CreateMaterials(job, lib));
                RunStep(3, () => Env_Asset_Pipeline.CreatePrefabs(job, lib));
                RunStep(4, () => Env_Asset_Pipeline.Register(job, lib));
            }
        }

        Header("4. Kiểm tra kết quả");
        using (new EditorGUI.DisabledScope(job.prefabs.Count == 0))
            if (GUILayout.Button("Kiểm tra các asset vừa nhập"))
            {
                assetReport = job.prefabs.Select(p => lib.Find(Env_Asset_Pipeline.IdFromPrefab(p))).Where(e => e != null)
                    .Select(e => (e, Env_Validator.CheckEntry(lib, e))).ToList();
                int bad = assetReport.Count(r => r.issues.Count > 0);
                Log($"Kiểm tra {assetReport.Count} asset: {bad} có vấn đề");
            }
        if (assetReport != null) DrawReport(assetReport.Where(r => job.prefabs.Any(p => Env_Asset_Pipeline.IdFromPrefab(p) == r.e.id)).ToList());
    }

    private void ResetSteps() { stepDone = new bool[5]; job.prefabs.Clear(); }

    private void Step(int i, string label, Func<string> run)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(stepDone[i] ? "✔" : "○", GUILayout.Width(18));
        if (GUILayout.Button($"{i + 1}. {label}", EditorStyles.miniButtonLeft)) RunStep(i, run);
        EditorGUILayout.EndHorizontal();
    }

    private void RunStep(int i, Func<string> run)
    {
        try { Log(run()); stepDone[i] = true; }
        catch (Exception ex) { Log("LỖI: " + ex.Message); Debug.LogException(ex); }
    }

    // ================================================================== Dựng scene
    private void DrawBuild()
    {
        EditorGUILayout.BeginHorizontal();
        profile = (Env_Build_Profile)EditorGUILayout.ObjectField("Profile", profile, typeof(Env_Build_Profile), false);
        if (GUILayout.Button("Tạo mới", GUILayout.Width(70))) CreateProfile();
        EditorGUILayout.EndHorizontal();
        if (profile == null) { EditorGUILayout.HelpBox("Tạo (hoặc kéo) một Profile cho scene này. Profile lưu vùng, lối đi, vùng cấm và các layer rải.", MessageType.Info); return; }

        if (profileSO == null || profileSO.targetObject != profile) profileSO = new SerializedObject(profile);
        profileSO.Update();
        Header("Vùng & lối đi");
        EditorGUILayout.PropertyField(profileSO.FindProperty("rootName"));
        EditorGUILayout.PropertyField(profileSO.FindProperty("pathObject"));
        EditorGUILayout.PropertyField(profileSO.FindProperty("area"));
        EditorGUILayout.PropertyField(profileSO.FindProperty("groundY"));
        EditorGUILayout.PropertyField(profileSO.FindProperty("avoidPaths"), true);
        EditorGUILayout.PropertyField(profileSO.FindProperty("avoidRadius"));
        EditorGUILayout.PropertyField(profileSO.FindProperty("exclusions"), true);
        if (GUILayout.Button("Thêm vùng cấm từ các object đang chọn (theo bounds)"))
        {
            foreach (var go in Selection.gameObjects)
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                profile.exclusions.Add(new Rect(b.min.x - 0.5f, b.min.z - 0.5f, b.size.x + 1f, b.size.z + 1f));
            }
            EditorUtility.SetDirty(profile); profileSO.Update();
        }

        Header("Layer rải");
        EditorGUILayout.PropertyField(profileSO.FindProperty("layers"), true);
        profileSO.ApplyModifiedProperties();
        if (profile.layers.Count == 0 && GUILayout.Button("Thêm layer mẫu")) { profile.AddSampleLayers(); EditorUtility.SetDirty(profile); }

        EditorGUILayout.Space(4);
        var field = (Env_Scatter.Path_Field)null;
        for (int i = 0; i < profile.layers.Count; i++)
        {
            var l = profile.layers[i];
            int pool = lib.Pool(l.category, l.tags).Count();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{l.name}  ({pool} asset)", GUILayout.MinWidth(120));
            if (GUILayout.Button("Build", EditorStyles.miniButtonLeft, GUILayout.Width(50)))
            {
                field = field ?? Env_Scatter.BuildField(profile.pathObject);
                Env_Scatter.BuildLayer(lib, profile, l, field, out string msg); Log(msg);
            }
            if (GUILayout.Button("Xoá", EditorStyles.miniButtonRight, GUILayout.Width(40))) Env_Scatter.ClearLayer(profile, l.name);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Build tất cả layer", GUILayout.Height(28))) foreach (var m in Env_Scatter.BuildAll(lib, profile)) Log(m);
        if (GUILayout.Button("Xoá tất cả", GUILayout.Height(28), GUILayout.Width(90)) && EditorUtility.DisplayDialog("Xoá", $"Xoá toàn bộ '{profile.rootName}' (kể cả phần vẽ tay trong đó)?", "Xoá", "Huỷ"))
            Env_Scatter.ClearAll(profile);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("Build chỉ tạo/xoá object trong root của profile. Object đặt tay ngoài root không bị đụng; thêm đường dẫn vào 'Avoid Paths' để layer tránh chúng.", MessageType.None);
    }

    private void CreateProfile()
    {
        string scene = EditorSceneManager.GetActiveScene().path;
        string dir = string.IsNullOrEmpty(scene) ? "Assets" : Path.GetDirectoryName(scene).Replace('\\', '/');
        string path = AssetDatabase.GenerateUniqueAssetPath($"{dir}/Env_Profile_{EditorSceneManager.GetActiveScene().name}.asset");
        var p = CreateInstance<Env_Build_Profile>();
        AssetDatabase.CreateAsset(p, path); AssetDatabase.SaveAssets();
        profile = p; Log("Đã tạo profile: " + path);
    }

    // ================================================================== Ánh sáng
    private void DrawLook()
    {
        EditorGUILayout.HelpBox("Mỗi scene một tâm trạng cố định: chọn preset rồi 'Áp vào scene'. Nắng, ambient, sương và hậu kỳ cập nhật ngay trong Scene/Game view. " +
            "Camera cần bật Post Processing thì mới thấy hậu kỳ.", MessageType.Info);
        var guids = AssetDatabase.FindAssets("t:Env_Look_Profile");
        if (guids.Length == 0)
        {
            if (GUILayout.Button("Tạo 3 preset mẫu (Tropical_Day, Overcast_Wet, Ruins_Torch)", GUILayout.Height(28))) Env_Look_Builder.CreateDefaults();
            return;
        }
        var inScene = FindFirstObjectByType<Env_Look_Director>(FindObjectsInactive.Include);
        EditorGUILayout.LabelField("Đang áp trong scene", inScene != null && inScene.profile != null ? inScene.profile.name : "(chưa có)");

        Header("Preset");
        foreach (var g in guids)
        {
            var p = AssetDatabase.LoadAssetAtPath<Env_Look_Profile>(AssetDatabase.GUIDToAssetPath(g));
            bool active = inScene != null && inScene.profile == p;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField((active ? "● " : "○ ") + p.name, EditorStyles.boldLabel);
            if (GUILayout.Button("Áp vào scene", GUILayout.Width(100))) { Env_Look_Builder.ApplyToScene(p); lookProfile = p; Log("Đã áp " + p.name); }
            if (GUILayout.Button("Sửa", GUILayout.Width(50))) { lookProfile = p; lookSO = null; }
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(p.description)) EditorGUILayout.LabelField(p.description, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Tạo lại 3 preset mẫu")) Env_Look_Builder.CreateDefaults();
        using (new EditorGUI.DisabledScope(inScene == null))
            if (GUILayout.Button("Gỡ khỏi scene")) { Undo.DestroyObjectImmediate(inScene.gameObject); Log("Đã gỡ Env_Look khỏi scene (ambient/sương giữ nguyên giá trị cuối)"); }
        EditorGUILayout.EndHorizontal();

        Header("Sương bụi (mảng bụi mỏng bốc trên lối đi)");
        profile = (Env_Build_Profile)EditorGUILayout.ObjectField("Profile dựng (lối đi + vùng)", profile, typeof(Env_Build_Profile), false);
        dustSoftness = EditorGUILayout.Slider(new GUIContent("Mép mềm (m)", "Bụi lan ra ngoài mép lối đi bao xa"), dustSoftness, 0.5f, 8f);
        dustDensity = EditorGUILayout.Slider("Mật độ", dustDensity, 0.1f, 1.5f);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(profile == null))
            if (GUILayout.Button("Tạo / bake lại sương bụi")) Log(Env_Look_Extras.BuildDust(profile, dustSoftness, dustDensity));
        if (GUILayout.Button("Gỡ sương bụi")) Log(Env_Look_Extras.RemoveDust() ? "Đã gỡ Env_Dust" : "Scene chưa có Env_Dust");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("Màu, mật độ, độ trôi chỉnh trong material M_Dust_<scene> (đi theo màu nắng của preset).", EditorStyles.miniLabel);

        Header("Đèn (đuốc)");
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Tạo prefab đuốc + đăng ký Thư viện")) Log(Env_Look_Extras.CreateTorchPrefab(lib));
        using (new EditorGUI.DisabledScope(profile == null))
            if (GUILayout.Button("Thêm layer 'Duoc' vào profile dựng")) { Env_Look_Extras.AddTorchLayer(profile); Log("Đã thêm layer Duoc - sang tab Dựng scene để Build"); }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("Mỗi đuốc là 1 Point Light không đổ bóng. Giữ ≤ 6–8 đèn chồng nhau trong tầm nhìn (xem tab Kiểm tra). Đèn đổ bóng rất đắt, tránh dùng.", MessageType.None);

        if (lookProfile != null)
        {
            Header("Chỉnh: " + lookProfile.name);
            if (lookSO == null || lookSO.targetObject != lookProfile) lookSO = new SerializedObject(lookProfile);
            lookSO.Update();
            EditorGUI.BeginChangeCheck();
            var it = lookSO.GetIterator(); it.NextVisible(true);
            while (it.NextVisible(false)) EditorGUILayout.PropertyField(it, true);
            bool changed = lookSO.ApplyModifiedProperties();
            changed |= EditorGUI.EndChangeCheck();
            if (changed && inScene != null && inScene.profile == lookProfile) inScene.Apply();
            if (lookProfile.volume != null && GUILayout.Button("Mở Volume Profile (chỉnh hậu kỳ)")) Selection.activeObject = lookProfile.volume;
        }
    }

    // ================================================================== Vẽ tay
    private void DrawPaint()
    {
        EditorGUILayout.HelpBox("Bật chế độ vẽ rồi click trong Scene view: Click = đặt, Ctrl+Click = xoá trong bán kính cọ. Object nằm dưới '<root>/Painted'.", MessageType.Info);
        paintMode = EditorGUILayout.Toggle("Chế độ vẽ", paintMode);
        paintCategory = (Env_Category)EditorGUILayout.EnumPopup("Category", paintCategory);
        paintTags = EditorGUILayout.TextField(new GUIContent("Lọc tag", "Rỗng = mọi asset của category; nhập id/tên asset (vd: fern) để chỉ vẽ loại đó."), paintTags);
        EditorGUILayout.LabelField("Pool", $"{lib.Pool(paintCategory, paintTags).Count()} asset");
        brushRadius = EditorGUILayout.Slider("Bán kính cọ (m)", brushRadius, 0.5f, 15f);
        brushCount = EditorGUILayout.IntSlider("Số đối tượng / click", brushCount, 1, 20);
        paintScale = EditorGUILayout.Vector2Field("Scale (min,max)", paintScale);
        paintSnap = EditorGUILayout.Toggle("Bám mặt đất (raycast)", paintSnap);
        profile = (Env_Build_Profile)EditorGUILayout.ObjectField("Profile (lấy root + groundY)", profile, typeof(Env_Build_Profile), false);
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Repaint();
    }

    private void OnSceneGUI(SceneView sv)
    {
        if (!paintMode || lib == null) return;
        var e = Event.current;
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        float gy = profile != null ? profile.groundY : 0f;
        Vector3 p;
        if (Physics.Raycast(ray, out var hit, 1000f)) p = hit.point;
        else { var plane = new Plane(Vector3.up, new Vector3(0, gy, 0)); if (!plane.Raycast(ray, out float t)) return; p = ray.GetPoint(t); }
        bool erase = e.control || e.command;
        Handles.color = erase ? Color.red : Color.green;
        Handles.DrawWireDisc(p, Vector3.up, brushRadius);
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) sv.Repaint();
        if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
        {
            if (erase) PaintErase(p); else PaintPlace(p);
            e.Use();
        }
    }

    private Transform PaintGroup()
    {
        string rootName = profile != null ? profile.rootName : "Env_Generated";
        var scene = EditorSceneManager.GetActiveScene();
        Transform root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName)?.transform;
        if (root == null) { var r = new GameObject(rootName); Undo.RegisterCreatedObjectUndo(r, "Env root"); root = r.transform; }
        var g2 = root.Find("Painted");
        if (g2 == null) { var g = new GameObject("Painted"); Undo.RegisterCreatedObjectUndo(g, "Env painted"); g.transform.SetParent(root, false); g2 = g.transform; }
        return g2;
    }

    /// <summary>Đặt cọ bằng code (cùng đường chạy với click chuột) - dùng cho demo/test.</summary>
    public void PaintAt(Vector3 center, Env_Category cat, string tags, float radius, int count, Vector2 scale)
    {
        if (lib == null) lib = Env_Library.Get();
        paintCategory = cat; paintTags = tags; brushRadius = radius; brushCount = count; paintScale = scale;
        PaintPlace(center);
    }

    private void PaintPlace(Vector3 center)
    {
        var pool = lib.Pool(paintCategory, paintTags).ToList();
        if (pool.Count == 0) { Log("Vẽ: không có asset trong pool."); return; }
        var group = PaintGroup();
        for (int i = 0; i < brushCount; i++)
        {
            var o = UnityEngine.Random.insideUnitCircle * brushRadius;
            var pos = new Vector2(center.x + o.x, center.z + o.y);
            float y = paintSnap ? Env_Scatter.GroundY(pos, group.parent, center.y) : center.y;
            var entry = pool[UnityEngine.Random.Range(0, pool.Count)];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, group);
            Undo.RegisterCreatedObjectUndo(go, "Env paint");
            go.transform.position = new Vector3(pos.x, y, pos.y);
            go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * UnityEngine.Random.Range(paintScale.x, paintScale.y) * UnityEngine.Random.Range(entry.scaleRange.x, entry.scaleRange.y);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private void PaintErase(Vector3 center)
    {
        var group = PaintGroup();
        var del = group.Cast<Transform>().Where(t => new Vector2(t.position.x - center.x, t.position.z - center.z).magnitude <= brushRadius).ToList();
        foreach (var t in del) Undo.DestroyObjectImmediate(t.gameObject);
        if (del.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ================================================================== Kiểm tra
    private void DrawValidate()
    {
        Header("Thư viện (từng asset)");
        if (GUILayout.Button("Kiểm tra toàn bộ thư viện"))
        {
            assetReport = lib.entries.Select(e => (e, Env_Validator.CheckEntry(lib, e))).ToList();
            Log($"Thư viện: {assetReport.Count(r => r.issues.Count > 0)}/{assetReport.Count} asset có vấn đề");
        }
        if (assetReport != null) DrawReport(assetReport);

        Header("Scene đang mở");
        if (GUILayout.Button("Thống kê scene")) sceneStats = Env_Validator.SceneStats(lib);
        if (sceneStats != null)
        {
            EditorGUILayout.LabelField("Instance từ thư viện", sceneStats.instances.ToString());
            foreach (var kv in sceneStats.count) EditorGUILayout.LabelField("  " + kv.Key, kv.Value.ToString());
            EditorGUILayout.LabelField("Renderer đang bật (toàn scene)", sceneStats.rendererCount.ToString());
            EditorGUILayout.LabelField("Đèn Point/Spot đang bật", $"{sceneStats.pointLights} (đổ bóng: {sceneStats.shadowLights})");
            if (sceneStats.shadowLights > 0) EditorGUILayout.HelpBox("Có đèn Point/Spot đổ bóng - rất tốn trên GTX 1660. Nên tắt Shadows.", MessageType.Warning);
            else if (sceneStats.pointLights > 8) EditorGUILayout.HelpBox("Hơn 8 đèn: kiểm tra số đèn chồng nhau trong tầm nhìn (Additional Lights Per Object Limit của URP).", MessageType.Warning);
            string tris = $"{sceneStats.lod0Tris:N0} / {lib.maxSceneTris:N0}";
            EditorGUILayout.LabelField("Tris LOD0 (xấu nhất)", tris);
            if (sceneStats.lod0Tris > lib.maxSceneTris) EditorGUILayout.HelpBox("Vượt ngân sách tris xấu nhất. Thực tế thấp hơn nhờ LOD + culling, nhưng nên đo bằng Env_Perf_HUD.", MessageType.Warning);
            EditorGUILayout.LabelField("Top asset theo số lượng:", EditorStyles.miniBoldLabel);
            foreach (var kv in sceneStats.perEntry.OrderByDescending(k => k.Value).Take(8)) EditorGUILayout.LabelField($"  {kv.Key}", $"×{kv.Value}");
        }
    }

    private void DrawReport(List<(Env_Entry e, List<Env_Validator.Issue> issues)> rep)
    {
        foreach (var (e, issues) in rep)
        {
            if (issues.Count == 0) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (GUILayout.Button(e.id, EditorStyles.linkLabel) && e.prefab != null) { EditorGUIUtility.PingObject(e.prefab); Selection.activeObject = e.prefab; }
            foreach (var i in issues) EditorGUILayout.LabelField((i.error ? "✖ " : "⚠ ") + i.text, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }
        if (rep.All(r => r.issues.Count == 0)) EditorGUILayout.LabelField("✔ Không có vấn đề", EditorStyles.miniLabel);
    }

    // ================================================================== Cài đặt
    private void DrawSettings()
    {
        if (libSO == null || libSO.targetObject != lib) libSO = new SerializedObject(lib);
        libSO.Update();
        var it = libSO.GetIterator(); it.NextVisible(true);
        while (it.NextVisible(false)) if (it.name != "entries") EditorGUILayout.PropertyField(it, true);
        libSO.ApplyModifiedProperties();
        Header("Liên kết");
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Chọn Env_Global_Settings trong scene"))
        {
            var g = FindFirstObjectByType<Env_Global_Settings>(FindObjectsInactive.Include);
            if (g != null) Selection.activeObject = g; else Log("Scene này chưa có Env_Global_Settings.");
        }
        if (GUILayout.Button("Chọn Env_Library")) Selection.activeObject = lib;
        EditorGUILayout.EndHorizontal();
    }
}
