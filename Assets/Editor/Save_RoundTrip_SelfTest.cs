#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Menu "RAC/Tools/Self Test/Save Round Trip": Item_Instance → save → JSON → tải lại, so sánh Tier/Affix/Influ/roll/variant.</summary>
public static class Save_RoundTrip_SelfTest
{
    [MenuItem("RAC/Tools/Self Test/Save Round Trip")]
    public static void Run()
    {
        Item_Database items = FindAsset<Item_Database>();
        Influ_Database influs = FindAsset<Influ_Database>();
        if (items == null || influs == null) { Debug.LogError("[SaveTest] Thiếu Item_Database hoặc Influ_Database."); return; }

        Item_Data baseItem = null;
        foreach (Item_Data d in items.Items) if (d is Equippable_Item_Data) { baseItem = d; break; }
        Influ_Data influ = null;
        foreach (Influ_Data i in influs.Influs) if (i != null) { influ = i; break; }
        if (baseItem == null) { Debug.LogError("[SaveTest] Không có Equippable trong Item_Database."); return; }

        int fail = 0;
        for (int variant = -1; variant <= 2; variant++)
        {
            var src = new Item_Instance(baseItem);
            src.Tier = 2;
            if (influ != null) src.SetInflu(influ, 0.73f, variant);

            string json = JsonUtility.ToJson(Save_Codec.ToSave(src));
            Item_Instance back = Save_Codec.FromSave(JsonUtility.FromJson<Item_Instance_Save>(json), items, influs);

            bool ok = back != null && back.Tier == src.Tier && back.AffixLines.Count == src.AffixLines.Count
                && back.Influ == src.Influ && Mathf.Approximately(back.InfluRoll, src.InfluRoll)
                && back.InfluVariantIndex == src.InfluVariantIndex;
            if (!ok) { fail++; Debug.LogError($"[SaveTest] LỆCH ở variant {variant}: {json}"); }
        }

        // Save cũ (không có influVariantIndex) phải nhận -1.
        var legacy = JsonUtility.FromJson<Item_Instance_Save>("{\"itemId\":\"x\",\"tier\":1}");
        if (legacy.influVariantIndex != -1) { fail++; Debug.LogError("[SaveTest] Save cũ không mặc định -1."); }

        if (fail == 0) Debug.Log("[SaveTest] OK: round trip khớp, save cũ vẫn đọc được.");
    }

    private static T FindAsset<T>() where T : Object
    {
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }
}
#endif
