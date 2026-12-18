using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector cho RAC/Env/Lit_Moss và RAC/Env/Foliage_Wind.
/// Vẽ thuộc tính mặc định rồi tự bật/tắt keyword URP theo texture đã gán
/// (_NORMALMAP, _METALLICSPECGLOSSMAP, _OCCLUSIONMAP, _ALPHATEST_ON...) để không phải chỉnh tay.
/// </summary>
public class Env_Lit_Shader_GUI : ShaderGUI
{
    public override void OnGUI(MaterialEditor editor, MaterialProperty[] props)
    {
        EditorGUI.BeginChangeCheck();
        base.OnGUI(editor, props);
        bool changed = EditorGUI.EndChangeCheck();

        foreach (Object t in editor.targets)
        {
            if (t is Material m) SyncKeywords(m);
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Mask (R = Metal, G = AO, A = Smoothness): tool RAC/Environment/Megascans Importer tự ghép từ ORM hoặc Roughness/AO rời.\n" +
            "Gió, rêu, ánh xuyên lá: chỉnh ở component Env_Global_Settings trong scene.", MessageType.Info);

        if (changed) editor.PropertiesChanged();
    }

    public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
    {
        base.AssignNewShaderToMaterial(material, oldShader, newShader);
        SyncKeywords(material);
    }

    /// <summary>Đồng bộ keyword theo texture/thuộc tính. Gọi được từ tool khác.</summary>
    public static void SyncKeywords(Material m)
    {
        SetKw(m, "_NORMALMAP", m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null);
        bool mask = m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null;
        SetKw(m, "_METALLICSPECGLOSSMAP", mask);
        SetKw(m, "_OCCLUSIONMAP", m.HasProperty("_OcclusionMap") && m.GetTexture("_OcclusionMap") != null);
        bool clip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f;
        SetKw(m, "_ALPHATEST_ON", clip);
        SetKw(m, "_RECEIVE_SHADOWS_OFF", m.HasProperty("_ReceiveShadows") && m.GetFloat("_ReceiveShadows") < 0.5f);
        SetKw(m, "_SPECULARHIGHLIGHTS_OFF", m.HasProperty("_SpecularHighlights") && m.GetFloat("_SpecularHighlights") < 0.5f);
        SetKw(m, "_ENVIRONMENTREFLECTIONS_OFF", m.HasProperty("_EnvironmentReflections") && m.GetFloat("_EnvironmentReflections") < 0.5f);
        m.enableInstancing = true;
    }

    private static void SetKw(Material m, string kw, bool on)
    {
        if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw);
    }
}
