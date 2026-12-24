#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Gan UI Kit (UI_Skin) len cac Image UI dang co trong prefab Player / Scene de xem thu.
// Chi doi sprite, loai Image (Sliced/Simple) va mau; Button close + nut thuong duoc bat SpriteSwap.
// Hoan tac: git checkout 2 prefab (Player.prefab, Scene.prefab).
public static class UI_Kit_Apply
{
    const string SkinPath = "Assets/Raid And Craft/in-game Activities/UI/Kit/Resources/UI_Skin.asset";
    static readonly string[] Targets =
    {
        "Assets/Raid And Craft/in-game Activities/Unit/Player/Player.prefab",
        "Assets/Raid And Craft/in-game Activities/Scene/Scene.prefab",
    };

    [MenuItem("Tools/UI/Apply UI Kit To Player+Scene Prefabs")]
    public static void ApplyMenu() { Debug.Log(Apply()); }

    static string PathOf(Transform t)
    {
        var s = t.name;
        for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }

    static void Set(UnityEngine.UI.Image im, Sprite s, Color? color = null)
    {
        im.sprite = s;
        im.type = s != null && s.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        if (color.HasValue) im.color = color.Value;
        im.pixelsPerUnitMultiplier = 1f;
    }

    static readonly string[] SceneTargets =
    {
        "Assets/Scenes/Boots_Scene/Main_Menu.unity",
        "Assets/Scenes/Boots_Scene/Character_Scene.unity",
    };
    static readonly string[] PrefabTargets =
    {
        "Assets/Raid And Craft/in-game Activities/UI/Character_Panel/Add_Character_Panel_Element.prefab",
        "Assets/Raid And Craft/in-game Activities/UI/Character_Panel/Character_Panel_Element.prefab",
        "Assets/Raid And Craft/in-game Activities/UI/Character_Panel/Create_Character_Panel.prefab",
    };

    static void SetObj(SerializedObject so, string prop, Object v) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; }
    static void SetCol(SerializedObject so, string prop, Color c) { var p = so.FindProperty(prop); if (p != null) p.colorValue = c; }

    [MenuItem("Tools/UI/Apply UI Kit To Menus + Inventory/Stash/Stats")]
    public static void ApplyMore() { Debug.Log(ApplyExtras()); }

    // Main Menu, Character scene, prefab Character_Panel + sprite/mau serialized cua Inventory/Stash/Stats trong Player.prefab.
    public static string ApplyExtras()
    {
        var skin = AssetDatabase.LoadAssetAtPath<UI_Skin>(SkinPath);
        if (skin == null) return "Khong thay UI_Skin.asset";
        var sb = new StringBuilder();
        foreach (var path in SceneTargets)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            int n = 0;
            foreach (var go in scene.GetRootGameObjects()) foreach (var c in go.GetComponentsInChildren<Canvas>(true)) if (c.isRootCanvas) { n += UI_Skin_Styler.Apply(c.transform); EditorUtility.SetDirty(c); }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            sb.AppendLine($"{path}: {n} Image");
        }
        foreach (var path in PrefabTargets)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            int n = UI_Skin_Styler.Apply(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
            sb.AppendLine($"{path}: {n} Image");
        }
        var player = PrefabUtility.LoadPrefabContents(Targets[0]);
        try
        {
            var white = Color.white; var tabOff = new Color(0.55f, 0.58f, 0.68f, 1f);
            foreach (var mb in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string tn = mb.GetType().Name;
                if (tn != "Inventory_UI" && tn != "Special_Stash_UI" && tn != "Player_Stats_UI") continue;
                var so = new SerializedObject(mb);
                if (tn == "Inventory_UI")
                {
                    SetObj(so, "cellSprite", skin.cell); SetObj(so, "itemBackSprite", skin.itemBack); SetObj(so, "hoverSprite", skin.cellHover);
                    SetObj(so, "dropOkSprite", skin.cellDropOk); SetObj(so, "dropBadSprite", skin.cellDropBad);
                    SetCol(so, "cellColor", white); SetCol(so, "itemBackColor", white); SetCol(so, "hoverColor", white); SetCol(so, "dropOkColor", white); SetCol(so, "dropBadColor", white);
                }
                else if (tn == "Special_Stash_UI")
                {
                    SetObj(so, "cellSprite", skin.cell); SetCol(so, "cellColor", white); SetObj(so, "tabSprite", skin.tabOn);
                    SetCol(so, "tabOnColor", white); SetCol(so, "tabOffColor", tabOff); SetCol(so, "subTabOnColor", white); SetCol(so, "subTabOffColor", tabOff);
                }
                else
                {
                    SetObj(so, "tabSprite", skin.tabOn); SetCol(so, "tabOnColor", white); SetCol(so, "tabOffColor", tabOff);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                sb.AppendLine("serialized: " + tn);
            }
            PrefabUtility.SaveAsPrefabAsset(player, Targets[0]);
        }
        finally { PrefabUtility.UnloadPrefabContents(player); }
        AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    // Character Overview dang 4 cot canh nhau -> 4 the (Complex/Offence/Defence/Misc) trong mot o, chi hien the dang chon.
    [MenuItem("Tools/UI/Character Overview - bat che do 4 the")]
    public static void OverviewTabsMenu() { Debug.Log(ApplyOverviewTabs()); }

    public static string ApplyOverviewTabs()
    {
        var skin = AssetDatabase.LoadAssetAtPath<UI_Skin>(SkinPath);
        var root = PrefabUtility.LoadPrefabContents(Targets[0]);
        var sb = new StringBuilder();
        try
        {
            MonoBehaviour stats = null;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null && mb.GetType().Name == "Player_Stats_UI") { stats = mb; break; }
            if (stats == null) return "Khong thay Player_Stats_UI";
            var so = new SerializedObject(stats);
            var lv = so.FindProperty("layerViews");
            if (lv.arraySize == 0) return "layerViews trong";
            Transform firstCol = (lv.GetArrayElementAtIndex(0).FindPropertyRelative("text").objectReferenceValue as Component).transform.parent;
            Transform overview = firstCol.parent;

            var tabBarT = overview.Find("Overview_TabBar") as RectTransform;
            if (tabBarT == null)
            {
                var go = new GameObject("Overview_TabBar", typeof(RectTransform)); go.transform.SetParent(overview, false);
                tabBarT = (RectTransform)go.transform;
            }
            tabBarT.anchorMin = tabBarT.anchorMax = new Vector2(0.5f, 0.5f); tabBarT.pivot = new Vector2(0.5f, 0.5f);
            tabBarT.sizeDelta = new Vector2(700f, 50f); tabBarT.anchoredPosition = new Vector2(-200f, 295f);

            const float ColW = 700f, ColH = 700f, ColX = -200f; // rong hon hang 4 the (4x160+khoang cach ~ 652) mot chut, can trai nhu cu
            for (int i = 0; i < lv.arraySize; i++)
            {
                var e = lv.GetArrayElementAtIndex(i);
                var text = (e.FindPropertyRelative("text").objectReferenceValue as Component);
                var detail = (RectTransform)text.transform; var col = (RectTransform)detail.parent;
                e.FindPropertyRelative("panel").objectReferenceValue = col.gameObject;
                string[] names = { "Complex", "Offence", "Defence", "Misc" };
                e.FindPropertyRelative("tabName").stringValue = names[Mathf.Min(i, 3)];

                col.sizeDelta = new Vector2(ColW, ColH); col.anchoredPosition = new Vector2(ColX, -88.13f);
                detail.anchorMin = new Vector2(0f, 1f); detail.anchorMax = new Vector2(1f, 1f); detail.pivot = new Vector2(0.5f, 1f);
                detail.sizeDelta = new Vector2(-44f, 1500f); detail.anchoredPosition = new Vector2(-12f, 0f);
                var tmpText = text as TMPro.TMP_Text;
                if (tmpText != null) { tmpText.margin = new Vector4(10f, 6f, 10f, 0f); EditorUtility.SetDirty(tmpText); } // margin cu am (-43) de cot hep
                var sbar = col.Find("Scrollbar") as RectTransform;
                if (sbar != null) { sbar.anchoredPosition = new Vector2(ColW * 0.5f - 12f, 0f); sbar.sizeDelta = new Vector2(20f, ColH); }
                EditorUtility.SetDirty(col);
            }
            so.FindProperty("tabBar").objectReferenceValue = tabBarT;
            var tmin = so.FindProperty("tabMinWidth"); if (tmin != null) tmin.floatValue = 160f;
            if (skin != null) { var ts = so.FindProperty("tabSprite"); if (ts != null) ts.objectReferenceValue = skin.tabOn; }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Targets[0]);
            sb.AppendLine("Overview tab mode: " + lv.arraySize + " the, tabBar=" + tabBarT.name);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    public static string Apply()
    {
        var skin = AssetDatabase.LoadAssetAtPath<UI_Skin>(SkinPath);
        if (skin == null) return "Khong thay UI_Skin.asset - chay Tools/UI/Build UI Kit truoc.";
        var counts = new SortedDictionary<string, int>();
        var sb = new StringBuilder();
        foreach (var path in Targets)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var im in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (im.sprite == null) continue;
                    // Da gan kit tu lan truoc: chi dong bo chu tren nut.
                    if (im.sprite == skin.closeNormal) { foreach (var t in im.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.enabled = false; counts["Close(text)"] = counts.TryGetValue("Close(text)", out var c0) ? c0 + 1 : 1; continue; }
                    if (im.sprite == skin.buttonNormal) { foreach (var t in im.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.color = skin.textPrimary; counts["Button(text)"] = counts.TryGetValue("Button(text)", out var c1) ? c1 + 1 : 1; continue; }
                    string sn = im.sprite.name, nm = im.name, full = PathOf(im.transform);
                    var btn = im.GetComponent<Button>();
                    var white = Color.white;
                    var keepAlpha = new Color(1, 1, 1, im.color.a);
                    string role = null;
                    if (sn != "UISprite" && sn != "Background" && sn != "InputFieldBackground" && sn != "Quick_Slot_10" && sn != "Inventory_Pannel" && sn != "Inventory_Pannel_1" && sn != "Map") continue;

                    if (btn != null && nm.EndsWith("Close"))
                    {
                        role = "Close"; Set(im, skin.closeNormal, white);
                        btn.transition = Selectable.Transition.SpriteSwap;
                        btn.spriteState = new SpriteState { highlightedSprite = skin.closeHover, pressedSprite = skin.closePressed, selectedSprite = skin.closeHover, disabledSprite = skin.closeNormal };
                    }
                    else if (btn != null && sn == "UISprite")
                    {
                        role = "Button"; Set(im, skin.buttonNormal, white);
                        btn.transition = Selectable.Transition.SpriteSwap;
                        btn.spriteState = new SpriteState { highlightedSprite = skin.buttonHover, pressedSprite = skin.buttonPressed, selectedSprite = skin.buttonHover, disabledSprite = skin.buttonDisabled };
                    }
                    else if (sn == "Quick_Slot_10") { role = "Slot"; Set(im, skin.slotNormal, white); }
                    else if (sn == "Map" && full.Contains("Player_Combat_Button")) { role = "Slot"; Set(im, skin.slotNormal, white); }
                    else if (sn == "Map" && (full.Contains("Player_Control_UI_Button") || full.Contains("Scene_Control_UI_Button")))
                    {
                        role = "Button"; Set(im, skin.buttonNormal, white);
                        if (btn != null)
                        {
                            btn.transition = Selectable.Transition.SpriteSwap;
                            btn.spriteState = new SpriteState { highlightedSprite = skin.buttonHover, pressedSprite = skin.buttonPressed, selectedSprite = skin.buttonHover, disabledSprite = skin.buttonDisabled };
                        }
                    }
                    else if (sn == "Map") continue;
                    else if (sn == "UISprite" && (nm == "Fill" || nm == "Expieriance_Fill")) { role = "BarFill"; Set(im, skin.barFill); }
                    else if (nm == "Handle") { role = "ScrollHandle"; Set(im, skin.scrollHandle, white); }
                    else if (nm == "Scrollbar") { role = "ScrollTrack"; Set(im, skin.scrollTrack, white); }
                    else if (sn == "Background" && nm != "Mark" && (full.Contains("Heath_Bar") || full.Contains("Character_EXP"))) { role = "BarBg"; Set(im, skin.barBg, white); }
                    else if (sn == "Inventory_Pannel" || sn == "Inventory_Pannel_1") { role = "PanelFrame"; Set(im, skin.panelFrame, white); }
                    else if (sn == "InputFieldBackground") { role = "PanelFrame"; Set(im, skin.panelFrame, white); }
                    else if (sn == "Background" && nm != "Mark") { role = "PanelInset"; Set(im, skin.panelInset, keepAlpha); }
                    else continue;

                    // Chu tren nut: close da co dau X trong sprite -> tat chu X cu; nut thuong -> chu sang cho de doc.
                    if (role == "Close") foreach (var t in im.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.enabled = false;
                    else if (role == "Button") foreach (var t in im.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.color = skin.textPrimary;

                    counts[role] = counts.TryGetValue(role, out var c) ? c + 1 : 1;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        foreach (var kv in counts) sb.AppendLine($"{kv.Key}: {kv.Value}");
        return sb.ToString();
    }
}
#endif
