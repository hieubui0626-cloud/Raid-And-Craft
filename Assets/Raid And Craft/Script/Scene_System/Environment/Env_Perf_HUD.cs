using Unity.Profiling;
using UnityEngine;

/// <summary>
/// HUD đo hiệu năng cho scene thử môi trường: FPS (trung bình + 1% thấp), Batches, SetPass, Tris, Verts.
/// Màu xanh = trong ngân sách GTX 1660 (>= 60 FPS mục tiêu, tối thiểu 30; <= 600k tris; <= 1000 batches), vàng = sát, đỏ = vượt.
/// Số Batches/Tris chỉ có trong Editor và Development Build (ProfilerRecorder).
/// </summary>
public class Env_Perf_HUD : MonoBehaviour
{
    public int trisBudget = 600000;
    public int batchesBudget = 1000;
    public float fpsTarget = 60f;
    public float fpsMin = 30f;
    public string presetLabelSource = "";

    private ProfilerRecorder batches, setPass, tris, verts;
    private readonly float[] frameTimes = new float[240];
    private int frameIndex, frameCount;
    private GUIStyle style;
    private Env_Global_Settings env;

    private void OnEnable()
    {
        batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
        env = FindFirstObjectByType<Env_Global_Settings>();
    }

    private void OnDisable()
    {
        batches.Dispose(); setPass.Dispose(); tris.Dispose(); verts.Dispose();
    }

    private void Update()
    {
        frameTimes[frameIndex] = Time.unscaledDeltaTime;
        frameIndex = (frameIndex + 1) % frameTimes.Length;
        frameCount = Mathf.Min(frameCount + 1, frameTimes.Length);
    }

    private void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
        }

        float sum = 0f, worst = 0f;
        var sorted = new float[frameCount];
        for (int i = 0; i < frameCount; i++) { sum += frameTimes[i]; sorted[i] = frameTimes[i]; }
        System.Array.Sort(sorted);
        int idx = Mathf.Clamp(Mathf.FloorToInt(frameCount * 0.99f), 0, Mathf.Max(0, frameCount - 1));
        if (frameCount > 0) worst = sorted[idx];
        float avgFps = frameCount > 0 ? frameCount / sum : 0f;
        float lowFps = worst > 0f ? 1f / worst : 0f;

        string fpsCol = avgFps >= fpsTarget ? "lime" : avgFps >= fpsMin ? "yellow" : "red";
        string lowCol = lowFps >= fpsMin ? "lime" : "red";

        string text = $"<b>FPS</b> <color={fpsCol}>{avgFps:0}</color>   1% low <color={lowCol}>{lowFps:0}</color>   ({1000f * (frameCount > 0 ? sum / frameCount : 0f):0.0} ms)\n";
        long b = batches.Valid ? batches.LastValue : 0, t = tris.Valid ? tris.LastValue : 0;
        long sp = setPass.Valid ? setPass.LastValue : 0, vt = verts.Valid ? verts.LastValue : 0;
#if UNITY_EDITOR
        // ProfilerRecorder trả 0 trong Editor khi Profiler không chạy -> lấy số của cửa sổ Stats
        if (b == 0 && t == 0)
        {
            b = UnityEditor.UnityStats.batches; t = UnityEditor.UnityStats.triangles;
            sp = UnityEditor.UnityStats.setPassCalls; vt = UnityEditor.UnityStats.vertices;
        }
#endif
        if (b > 0 || t > 0)
        {
            text += $"<b>Batches</b> <color={Col(b, batchesBudget)}>{b}</color> / {batchesBudget}   SetPass {sp}\n";
            text += $"<b>Tris</b> <color={Col(t, trisBudget)}>{t / 1000f:0}k</color> / {trisBudget / 1000}k   Verts {vt / 1000f:0}k\n";
        }
        else
        {
            text += "Batches/Tris: chỉ có trong Editor hoặc Development Build\n";
        }
        if (env != null) text += $"Preset: <b>{env.preset}</b> (F10 đổi)   WASD di chuyển, cuộn = zoom, T = tự chạy";

        GUI.color = new Color(0, 0, 0, 0.6f);
        GUI.DrawTexture(new Rect(8, 8, 560, 96), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 12, 560, 96), text, style);
    }

    private static string Col(long v, int budget) => v <= budget * 0.8f ? "lime" : v <= budget ? "yellow" : "red";
}
