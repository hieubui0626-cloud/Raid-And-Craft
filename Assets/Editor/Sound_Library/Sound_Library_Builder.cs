using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dựng thư viện âm: đọc mọi clip trong Original, nướng thêm bản đổi cao độ (WAV) cho các nhóm hợp combat,
/// rồi phân tích (độ dài, độ sáng, tỉ lệ âm trầm) và ghi vào Sound_Library.asset.
/// Bản đổi cao độ = resample (trầm hơn thì dài hơn, như băng chạy chậm), không đổi bản gốc.
/// Chạy lại an toàn: file WAV đã có thì bỏ qua (đổi danh sách Semitones / Pitched Groups rồi chạy lại để thêm).
/// </summary>
public static class Sound_Library_Builder
{
    public const string Root = "Assets/Raid And Craft/Audio/Library";
    public const string LibraryPath = Root + "/Sound_Library.asset";
    private const string OriginalDir = Root + "/Kenney_Impact/Original";
    private const string PitchedDir = Root + "/Kenney_Impact/Pitched";
    private const string ForgedDir = Root + "/Forged"; // Combat_SFX_Forge (không nướng thêm cao độ)

    // Các mức cao độ nướng sẵn (bán cung). 0 = bản gốc, không nướng.
    private static readonly int[] Semitones = { -12, -7, -4, 3 };

    // Chỉ nướng bản đổi cao độ cho nhóm hợp combat (thuỷ tinh / thiếc giữ bản gốc).
    private static readonly string[] PitchedGroups =
    {
        "impactPunch", "impactSoft", "impactMetal", "impactPlate", "impactMining",
        "impactWood_heavy", "impactBell", "impactPlank", "impactGeneric",
    };

    [MenuItem("RAC/Audio/Build Sound Library")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(PitchedDir)) AssetDatabase.CreateFolder(Root + "/Kenney_Impact", "Pitched");

        List<AudioClip> originals = LoadClips(OriginalDir);
        int baked = 0;
        foreach (AudioClip clip in originals)
        {
            if (!PitchedGroups.Any(g => clip.name.StartsWith(g))) continue;
            float[] mono = ReadMono(clip);
            if (mono == null) continue;

            foreach (int st in Semitones)
            {
                string path = $"{PitchedDir}/{clip.name}_{Suffix(st)}.wav";
                if (File.Exists(path)) continue;
                WriteWav(path, Resample(mono, Mathf.Pow(2f, st / 12f)), clip.frequency);
                baked++;
            }
        }

        AssetDatabase.Refresh();
        ConfigureImport(PitchedDir);
        ConfigureImport(OriginalDir);
        if (AssetDatabase.IsValidFolder(ForgedDir)) ConfigureImport(ForgedDir);

        var library = AssetDatabase.LoadAssetAtPath<Sound_Library>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<Sound_Library>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        library.entries.Clear();
        IEnumerable<AudioClip> all = LoadClips(OriginalDir).Concat(LoadClips(PitchedDir));
        if (AssetDatabase.IsValidFolder(ForgedDir)) all = all.Concat(LoadClips(ForgedDir));
        foreach (AudioClip clip in all)
            library.entries.Add(Analyze(clip));
        library.entries = library.entries.OrderBy(e => e.group).ThenBy(e => e.semitones).ThenBy(e => e.clip.name).ToList();

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Sound_Library] {library.entries.Count} âm ({baked} bản đổi cao độ mới) -> {LibraryPath}");
    }

    // ------------------------------------------------------------------

    private static string Suffix(int st) => st < 0 ? "m" + (-st) : "p" + st;

    private static List<AudioClip> LoadClips(string dir) =>
        AssetDatabase.FindAssets("t:AudioClip", new[] { dir })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == dir)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
            .Where(c => c != null)
            .ToList();

    // Âm ngắn: giải nén lúc load (đọc được sample để phân tích, phát không trễ).
    private static void ConfigureImport(string dir)
    {
        foreach (string path in AssetDatabase.FindAssets("t:AudioClip", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) continue;
            AudioImporterSampleSettings s = imp.defaultSampleSettings;
            bool dirty = false;
            if (s.loadType != AudioClipLoadType.DecompressOnLoad) { s.loadType = AudioClipLoadType.DecompressOnLoad; dirty = true; }
            if (s.compressionFormat != AudioCompressionFormat.Vorbis) { s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f; dirty = true; }
            if (!imp.forceToMono) { imp.forceToMono = true; dirty = true; }
            if (dirty) { imp.defaultSampleSettings = s; imp.SaveAndReimport(); }
        }
    }

    private static float[] ReadMono(AudioClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        var imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp != null && imp.defaultSampleSettings.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            AudioImporterSampleSettings s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        clip.LoadAudioData();
        int ch = clip.channels;
        var data = new float[clip.samples * ch];
        if (!clip.GetData(data, 0)) return null;
        var mono = new float[clip.samples];
        for (int i = 0; i < mono.Length; i++)
        {
            float v = 0f;
            for (int c = 0; c < ch; c++) v += data[i * ch + c];
            mono[i] = v / ch;
        }
        return mono;
    }

    // ratio < 1 = trầm hơn (dài hơn). Nội suy tuyến tính, đủ cho âm va chạm ngắn.
    private static float[] Resample(float[] src, float ratio)
    {
        int n = Mathf.Max(1, Mathf.FloorToInt(src.Length / ratio));
        var dst = new float[n];
        for (int i = 0; i < n; i++)
        {
            float pos = i * ratio;
            int a = Mathf.Min((int)pos, src.Length - 1);
            int b = Mathf.Min(a + 1, src.Length - 1);
            dst[i] = Mathf.Lerp(src[a], src[b], pos - a);
        }
        // Tắt dần 5 ms cuối cho khỏi lách tách
        int fade = Mathf.Min(n, 220);
        for (int i = 0; i < fade; i++) dst[n - 1 - i] *= i / (float)fade;
        return dst;
    }

    private static void WriteWav(string assetPath, float[] samples, int rate)
    {
        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        using (var w = new BinaryWriter(File.Create(full)))
        {
            int dataBytes = samples.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + dataBytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);
            w.Write((short)1);          // PCM
            w.Write((short)1);          // mono
            w.Write(rate);
            w.Write(rate * 2);          // byte rate
            w.Write((short)2);          // block align
            w.Write((short)16);         // bits
            w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            w.Write(dataBytes);
            foreach (float s in samples) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(s, -1f, 1f) * 32767f));
        }
    }

    private static Sound_Library.Entry Analyze(AudioClip clip)
    {
        var e = new Sound_Library.Entry { clip = clip, group = GroupOf(clip.name), semitones = SemitonesOf(clip.name), length = clip.length };
        float[] mono = ReadMono(clip);
        if (mono == null || mono.Length == 0) return e;

        double sum2 = 0, low2 = 0;
        int zc = 0;
        float prev = 0f, lp = 0f;
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * 250f / clip.frequency);
        foreach (float v in mono)
        {
            sum2 += v * v;
            if ((v >= 0f) != (prev >= 0f)) zc++;
            prev = v;
            lp += a * (v - lp);
            low2 += lp * lp;
        }
        e.rms = (float)System.Math.Sqrt(sum2 / mono.Length);
        e.zeroCrossRate = zc / Mathf.Max(0.01f, clip.length);
        e.lowShare = sum2 > 0 ? (float)(low2 / sum2) : 0f;
        return e;
    }

    // impactPunch_heavy_003_m7 -> "Punch heavy"; impactMining_002 -> "Mining"
    private static string GroupOf(string name)
    {
        string n = name.StartsWith("impact") ? name.Substring(6) : name;
        string[] parts = n.Split('_');
        var words = new List<string> { parts[0] };
        if (parts.Length > 1 && !char.IsDigit(parts[1][0])) words.Add(parts[1]);
        return string.Join(" ", words);
    }

    private static int SemitonesOf(string name)
    {
        string last = name.Substring(name.LastIndexOf('_') + 1);
        if (last.Length > 1 && (last[0] == 'm' || last[0] == 'p') && int.TryParse(last.Substring(1), out int v))
            return last[0] == 'm' ? -v : v;
        return 0;
    }
}
