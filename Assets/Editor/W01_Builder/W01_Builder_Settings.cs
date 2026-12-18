using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Tuỳ chọn của W_0-1 Builder (lưu trong W01_Data). Kéo cây lớn / tre của bạn vào đây rồi bấm lại bước 3.</summary>
public class W01_Builder_Settings : ScriptableObject
{
    const string Path = W01_Scene_Builder.DataDir + "/W01_Builder_Settings.asset";

    [Tooltip("Cây lớn tán rộng (đa, cây rừng) cho các đảo cây. Trống = dùng tạm gốc Ficus + cọ của pack Tropical.")]
    public List<GameObject> bigTrees = new List<GameObject>();
    [Tooltip("Bụi tre đặt quanh đảo cây.")]
    public List<GameObject> bamboo = new List<GameObject>();
    [Tooltip("Bật nếu vách đá quay lưng vào lối đi.")]
    public bool flipCliffs = false;
    [Tooltip("Bật nếu miếu / tháp canh / vách đều quay ngược 180° (khác quy ước trục FBX).")]
    public bool flipFront = false;
    public int seed = 7;

    public static W01_Builder_Settings Get()
    {
        var s = AssetDatabase.LoadAssetAtPath<W01_Builder_Settings>(Path);
        if (s != null) return s;
        s = CreateInstance<W01_Builder_Settings>();
        Env_Library.EnsureFolder(W01_Scene_Builder.DataDir);
        AssetDatabase.CreateAsset(s, Path);
        AssetDatabase.SaveAssets();
        return s;
    }
}
