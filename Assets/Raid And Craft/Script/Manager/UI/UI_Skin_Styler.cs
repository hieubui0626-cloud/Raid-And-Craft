using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn UI_Skin lên một cây UI theo tên đối tượng (Close, Tab*, Cell, Panel, Box, nút bấm...).
/// Chỉ đổi Image chưa có sprite riêng (hoặc còn dùng sprite mặc định của Unity); icon vật phẩm/kỹ năng không bị đụng.
/// Chạy được cả lúc chạy game (UI dựng bằng code) lẫn trong Editor (ghi vào scene/prefab).
/// </summary>
public static class UI_Skin_Styler
{
    private static bool IsPlaceholder(Sprite s)
    {
        if (s == null) return true;
        string n = s.name;
        return n == "UISprite" || n == "Background" || n == "InputFieldBackground" || n == "Knob";
    }

    private static bool Skip(string n)
    {
        return n.Contains("Hit") || n.Contains("Hover") || n.Contains("Drop") || n.Contains("Icon") || n.Contains("Selected")
            || n.Contains("Fill") || n.Contains("Dim") || n.Contains("Blocker") || n.Contains("Mark") || n.Contains("Plus")
            || n.Contains("Handle") || n.Contains("Scrollbar");
    }

    private static void Put(Image im, Sprite s, bool whiteRgb = true)
    {
        if (s == null) return;
        im.sprite = s;
        im.type = s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        im.pixelsPerUnitMultiplier = 1f;
        if (whiteRgb) im.color = new Color(1f, 1f, 1f, im.color.a);
    }

    /// <summary>Trả về số Image đã đổi.</summary>
    public static int Apply(Transform root)
    {
        var skin = UI_Skin.Current;
        if (skin == null || root == null) return 0;
        int changed = 0;
        bool tooltip = root.name.Contains("Tooltip");
        foreach (var im in root.GetComponentsInChildren<Image>(true))
        {
            if (!IsPlaceholder(im.sprite)) continue;
            string n = im.name;
            if (Skip(n) || im.color.a < 0.03f) continue;
            if (im.sprite != null && (im.sprite == skin.panelFrame)) continue;

            var btn = im.GetComponent<Button>();
            if (btn != null && (n == "Close" || n.EndsWith("Close") || n == "Delete"))
            {
                Put(im, skin.closeNormal);
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { highlightedSprite = skin.closeHover, pressedSprite = skin.closePressed, selectedSprite = skin.closeHover, disabledSprite = skin.closeNormal };
                foreach (var t in im.GetComponentsInChildren<TMP_Text>(true)) t.enabled = false;
            }
            else if (btn != null && n.StartsWith("Tab")) Put(im, skin.tabOn);
            else if (btn != null)
            {
                Put(im, skin.buttonNormal, n != "Row"); // "Row" (Craft) tự tô màu trạng thái chọn nên giữ màu
                foreach (var t in im.GetComponentsInChildren<TMP_Text>(true)) t.color = skin.textPrimary;
            }
            else if (n == "Cell") { Put(im, skin.cell); im.color = Color.white; }
            else if (n == "Panel" || n == "Box") Put(im, tooltip || im.transform.parent != null && im.transform.parent.name.Contains("Tooltip") ? skin.tooltipBg : skin.panelFrame);
            else if (n == "Preview_Panel" || n == "Grid_Scroll") Put(im, skin.panelInset);
            else if (n == "Name_Input") Put(im, skin.inputField);
            else continue;
            changed++;
        }
        return changed;
    }
}
