using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Material suối chảy (shader RAC/River Flow) và texture nhiễu lặp được của nó.
/// W01_V61_Builder gọi khi tạo scene; Scene đã có sẵn thì chạy menu RAC/Environment/Nâng cấp suối (Scene đang mở).
/// Material đã có thì giữ nguyên thông số đã chỉnh tay.
/// </summary>
public static class W01_River_Builder
{
    const string Root = "Assets/Raid And Craft/Visual/Environment";

    [MenuItem("RAC/Environment/Nâng cấp suối (Scene đang mở)")]
    static void ApplyToOpenScene()
    {
        var river = GameObject.Find("River");
        var renderer = river != null ? river.GetComponent<MeshRenderer>() : null;
        if (renderer == null) { Debug.LogError("[W01_River_Builder] Scene không có object 'River'."); return; }
        Undo.RecordObject(renderer, "River material");
        renderer.sharedMaterial = GetOrCreateMaterial();
        EditorSceneManager.MarkSceneDirty(river.scene);
    }

    public static Material GetOrCreateMaterial()
    {
        string path = Root + "/Shaders/M_River_Flow.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("RAC/River Flow"));
        mat.SetTexture("_NoiseTex", NoiseTexture());
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static Texture2D NoiseTexture()
    {
        const int size = 256;
        string path = Root + "/Shaders/T_River_Noise.png";
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size, e = 1f / size;
                // R, G = độ dốc của mặt sóng; B = nhiễu cho bọt.
                float dx = Fbm(u + e, v, 4, 0) - Fbm(u - e, v, 4, 0);
                float dy = Fbm(u, v + e, 4, 0) - Fbm(u, v - e, 4, 0);
                tex.SetPixel(x, y, new Color(Mathf.Clamp01(0.5f + dx * 9f), Mathf.Clamp01(0.5f + dy * 9f),
                                             Mathf.Clamp01((Fbm(u, v, 8, 31) - 0.5f) * 1.8f + 0.5f)));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Value noise lặp kín mép: chu kỳ lưới là số nguyên trên mỗi octave.
    static float Fbm(float u, float v, int period, int seed)
    {
        float sum = 0f, amp = 0.55f;
        for (int o = 0; o < 4; o++, period *= 2, amp *= 0.5f)
        {
            float x = Mathf.Repeat(u, 1f) * period, y = Mathf.Repeat(v, 1f) * period;
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            x0 %= period; y0 %= period;
            sum += amp * Mathf.Lerp(Mathf.Lerp(Rand(x0, y0, seed + o), Rand(x1, y0, seed + o), fx),
                                    Mathf.Lerp(Rand(x0, y1, seed + o), Rand(x1, y1, seed + o), fx), fy);
        }
        return sum;
    }

    static float Rand(int x, int y, int seed)
    {
        float s = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 43758.5453f;
        return s - Mathf.Floor(s);
    }
}
