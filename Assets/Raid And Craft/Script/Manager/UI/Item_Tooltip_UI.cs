using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Tooltip vật phẩm: tên (màu theo Tier), loại, mô tả, chỉ số Base / Affix / Influ của từng món trang bị,
/// hoặc thông tin vật phẩm xếp chồng (Rune, Skill Rune, thuốc, nguyên liệu).
/// Dùng qua Item_Tooltip_UI.Instance.Show(...) / Hide(): tự tạo khi cần, tự dựng giao diện bằng code,
/// đi theo con trỏ và luôn nằm trong màn hình. Không nhận chuột (không chặn click).
/// </summary>
public class Item_Tooltip_UI : MonoBehaviour
{
    private const float PanelWidth = 320f;
    private const float Padding = 12f;
    private const float CursorOffset = 18f;

    private const string BaseColor = "#FFFFFF";
    private const string AffixColor = "#7FB2FF";
    private const string InfluColor = "#C58BFF";
    private const string MutedColor = "#8FA8C8";

    private static Item_Tooltip_UI instance;

    /// <summary>Tooltip dùng chung, tự tạo ở lần gọi đầu tiên.</summary>
    public static Item_Tooltip_UI Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<Item_Tooltip_UI>();
            if (instance == null) instance = new GameObject("Item_Tooltip_UI").AddComponent<Item_Tooltip_UI>();
            return instance;
        }
    }

    /// <summary>Ẩn tooltip nếu nó đã được tạo (không tự tạo mới chỉ để ẩn).</summary>
    public static void HideIfExists()
    {
        if (instance != null) instance.Hide();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private Canvas canvas;
    private RectTransform panel;
    private TextMeshProUGUI text;
    private readonly StringBuilder sb = new StringBuilder();

    private bool showRanges;
    private Item_Instance shownInstance;
    private string shownFooter;
    private bool shownAlways;
    private bool shownAlt;

    private static bool AltHeld => Game_Keys.DetailHeld;

    public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;

    private void Awake()
    {
        if (instance == null) instance = this;
        Build();
        Hide();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void LateUpdate()
    {
        if (!IsVisible) return;

        // Bấm/nhả Alt khi đang rê chuột: dựng lại tooltip ngay.
        if (shownInstance != null && !shownAlways && AltHeld != shownAlt) Show(shownInstance, shownFooter, false);

        FollowCursor();
    }

    public void Hide()
    {
        shownInstance = null;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    // HIỆN
    // ------------------------------------------------------------------

    public void Show(Grid_Placement placement)
    {
        if (placement.IsEmpty) return;

        if (placement.Instance != null) Show(placement.Instance);
        else Show(placement.Item, placement.Count);
    }

    /// <summary>Tooltip của một món trang bị cụ thể (chỉ số riêng của món đó).</summary>
    public void Show(Item_Instance instanceToShow, string footer = null, bool alwaysShowRanges = false)
    {
        if (instanceToShow == null) return;

        shownInstance = instanceToShow;
        shownFooter = footer;
        shownAlways = alwaysShowRanges;
        shownAlt = AltHeld;
        showRanges = alwaysShowRanges || shownAlt;


        sb.Clear();
        AppendHeader(instanceToShow.Base, instanceToShow.Tier, instanceToShow.Base.EquipSlot != Equipment_Slot.None
            ? "Tier " + instanceToShow.Tier + "  |  " + Humanize(instanceToShow.Base.EquipSlot.ToString())
            : "Tier " + instanceToShow.Tier);

        AppendDescription(instanceToShow.Base);
        AppendWeaponInfo(instanceToShow.Base as Weapon_Data);

        // Ba khối: Base (khoảng roll theo Tier món), Affix (khoảng roll + Tier từng dòng), Influ (khoảng roll của Influ).
        if (instanceToShow.BaseModifiers.Count > 0)
        {
            AppendSection("BASE");
            AppendModifiers(instanceToShow.BaseModifiers, BaseColor, BuildBaseRanges(instanceToShow));
        }

        if (instanceToShow.AffixLines.Count > 0)
        {
            AppendSection("AFFIX");
            foreach (Affix_Line line in instanceToShow.AffixLines) AppendAffixLine(line, AffixColor);
        }

        if (instanceToShow.Influ != null)
        {
            AppendSection("INFLU");
            sb.Append("<color=").Append(InfluColor).Append('>')
              .Append(instanceToShow.Influ.Describe(
                  instanceToShow.InfluRoll,
                  instanceToShow.InfluVariantIndex))
              .Append("</color>\n");
            AppendRangeSuffix(InfluRange(instanceToShow.Influ, instanceToShow.InfluVariantIndex));
            sb.Append('\n');
        }

        if (!showRanges && (instanceToShow.BaseModifiers.Count > 0 || instanceToShow.AffixLines.Count > 0 || instanceToShow.Influ != null))
        {
            sb.Append("<size=45%>\n</size><size=75%><color=").Append(MutedColor).Append(">Hold Alt: view details</color></size>\n");
        }

        AppendRequirements(instanceToShow);
        AppendFooter(footer);
        Display();
    }

    private Character_Equipment playerEquipment;
    private readonly System.Collections.Generic.List<Requirement_Result> requirementBuffer = new System.Collections.Generic.List<Requirement_Result>();

    // Khối REQUIREMENTS: đủ thì màu thường, thiếu thì đỏ.
    private void AppendRequirements(Item_Instance inst)
    {
        if (playerEquipment == null)
        {
            Inventory inv = FindFirstObjectByType<Inventory>();
            if (inv != null) playerEquipment = inv.GetComponent<Character_Equipment>();
        }
        if (playerEquipment == null) return;

        playerEquipment.GetRequirementResults(inst, inst.Base.EquipSlot, requirementBuffer);
        if (requirementBuffer.Count == 0) return;

        AppendSection("REQUIREMENTS");
        foreach (Requirement_Result r in requirementBuffer)
        {
            string label = r.stat == Player_Stat_Type.CharacterLevel ? "Level" : Humanize(r.stat.ToString());
            sb.Append("<color=").Append(r.Met ? MutedColor : "#FF6B6B").Append('>')
              .Append(label).Append(' ').Append(Mathf.CeilToInt(r.required)).Append("</color>\n");
        }
    }

    /// <summary>Tooltip của vật phẩm xếp chồng (không có instance): Rune, Skill Rune, thuốc, nguyên liệu.</summary>
    public void Show(Item_Data item, int count, string footer = null)
    {
        if (item == null) return;
        shownInstance = null;

        sb.Clear();
        AppendHeader(item, 1, null);
        AppendDescription(item);

        if (item is Rune_Data rune)
        {
            AppendModifiers(rune.StatModifiers, AffixColor);
        }
        else if (item is Relic_Item_Data relic)
        {
            AppendRelic(relic);
        }
        else if (item is Skill_Rune_Data stone)
        {
            if (stone.Skill != null) sb.Append("Skill: <color=").Append(AffixColor).Append('>').Append(stone.Skill.displayName).Append("</color>\n");
        }
        else if (item is Blueprint_Item_Data blueprint)
        {
            if (blueprint.CraftedBase != null) sb.Append("Blueprint: <color=").Append(AffixColor).Append('>').Append(blueprint.CraftedBase.DisplayName).Append("</color>\n");
        }
        else if (item is Material_Item_Data material)
        {
            sb.Append("<color=").Append(MutedColor).Append(">Material Tier ").Append(material.RarityTier).Append("  |  ").Append(Humanize(material.Role.ToString())).Append("</color>\n");
        }
        else if (item is Restore_Potion_Data potion)
        {
            if (potion.HealthRestore > 0f) sb.Append("Restore <color=#7FE08A>").Append(potion.HealthRestore.ToString("0.#")).Append("</color> Health\n");
            if (potion.ManaRestore > 0f) sb.Append("Restore <color=#7FB2FF>").Append(potion.ManaRestore.ToString("0.#")).Append("</color> Mana\n");
        }

        if (item is Effect_Consumable_Data effectItem)
        {
            foreach (Consumable_Effect effect in effectItem.Effects)
            {
                if (effect != null) sb.Append(effect.Describe()).Append('\n');
            }
        }

        if (item is Consumable_Item_Data consumable && consumable.Family != null && consumable.Family.Cooldown > 0f)
        {
            sb.Append("Cooldown: <color=#FFD27F>").Append(consumable.Family.Cooldown.ToString("0.#")).Append("s</color> <color=")
              .Append(MutedColor).Append(">(").Append(consumable.Family.DisplayName).Append(")</color>\n");
        }

        if (item.CanStack)
        {
            sb.Append("<color=").Append(MutedColor).Append(">Stack: ").Append(count).Append('/').Append(item.MaxStack).Append("</color>\n");
        }

        AppendFooter(footer);
        Display();
    }

    /// <summary>Tooltip chữ tuỳ ý (rich text), ví dụ buff.</summary>
    public void ShowText(string richText)
    {
        if (string.IsNullOrEmpty(richText)) return;

        shownInstance = null;
        sb.Clear();
        sb.Append(richText);
        Display();
    }

    // Dòng thêm cuối tooltip (ví dụ giá trong cửa hàng). Rich text được.
    private void AppendFooter(string footer)
    {
        if (string.IsNullOrEmpty(footer)) return;

        sb.Append('\n').Append(footer).Append('\n');
    }

    private void Display()
    {
        text.text = sb.ToString().TrimEnd();

        canvas.gameObject.SetActive(true);

        // Cần biết kích thước thật của bảng để đặt vị trí đúng ngay frame đầu.
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        FollowCursor();
    }

    // ------------------------------------------------------------------
    // NỘI DUNG
    // ------------------------------------------------------------------

    private void AppendHeader(Item_Data item, int tier, string subtitle)
    {
        sb.Append("<size=130%><b><color=").Append(TierColor(tier)).Append('>').Append(item.DisplayName).Append("</color></b></size>\n");
        if (!string.IsNullOrEmpty(subtitle)) sb.Append("<color=").Append(MutedColor).Append('>').Append(subtitle).Append("</color>\n");
    }

    // Relic: dòng khó (đỏ) và dòng thưởng (vàng) của từng modifier, giống HUD giữ Tab.
    private void AppendRelic(Relic_Item_Data relic)
    {
        var hard = new List<string>();
        var reward = new List<string>();
        foreach (Scene_Rule_Modifier m in relic.Modifiers)
            if (m != null) m.GetEffectLines(hard, reward, 1f);

        foreach (string line in hard) sb.Append("<color=#FF7A6B>").Append(line).Append("</color>\n");
        foreach (string line in reward) sb.Append("<color=#F2C94C>").Append(line).Append("</color>\n");
        sb.Append("<color=#8FA3BF><size=80%>Consumed when starting a new run.</size></color>\n");
    }

    private void AppendDescription(Item_Data item)
    {
        if (string.IsNullOrWhiteSpace(item.Description)) return;

        sb.Append("<color=#B8B8B8><i>").Append(item.Description.Trim()).Append("</i></color>\n");
    }

    private void AppendWeaponInfo(Weapon_Data weapon)
    {
        if (weapon == null || weapon.IsShield()) return;

        Damage_Type[] types = weapon.BaseDamageTypes;
        sb.Append("Damage: <color=#FFD27F>");
        for (int i = 0; i < types.Length; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(types[i]);
        }
        sb.Append("</color>");
        if (!Mathf.Approximately(weapon.damageMultiplier, 1f)) sb.Append("  x").Append(weapon.damageMultiplier.ToString("0.##"));
        sb.Append('\n');

        Weapon_Attack_Mode mode = weapon.EffectiveAttackMode;
        sb.Append("Attack: <color=#FFD27F>").Append(mode).Append("</color>  ")
          .Append(weapon.AttackRange.ToString("0.#")).Append(" m\n");
    }

    // Flat: "+5 Stat" | PercentAdd: "+10% Stat" (giá trị x100) | PercentMult: "x1.1 Stat".
    // Một dòng Affix: có Format thì hiện MỘT dòng theo mẫu ({0}, {1}... là giá trị từng chỉ số), không thì mỗi chỉ số một dòng.
    // Sau dòng: khoảng roll (xám nhỏ) và Tier của dòng.
    private void AppendAffixLine(Affix_Line line, string color)
    {
        var ranges = new List<string>(line.Modifiers.Count);
        for (int i = 0; i < line.Modifiers.Count; i++)
        {
            ranges.Add(i < line.MinRolls.Count && i < line.MaxRolls.Count
                ? RangeText(line.MinRolls[i], line.MaxRolls[i], line.Modifiers[i].modifierType)
                : null);
        }

        string tierText = " <size=80%><color=" + MutedColor + ">T" + Mathf.Max(1, line.tier) + "</color></size>";

        if (string.IsNullOrEmpty(line.format))
        {
            AppendModifiers(line.Modifiers, color, ranges, tierText);
            return;
        }

        string text = line.format;
        for (int i = 0; i < line.Modifiers.Count; i++)
        {
            Stat_Modifier_Entry m = line.Modifiers[i];
            string value = m.modifierType == Player_Stat_Modifier_Type.Flat
                ? m.value.ToString("0.##")
                : (m.value * 100f).ToString("0.##") + "%";
            text = text.Replace("{" + i + "}", value);
        }

        sb.Append("<color=").Append(color).Append('>').Append(text).Append("</color>");
        AppendRangeSuffix(JoinRanges(ranges));
        sb.Append(tierText).Append('\n');
    }

    private void AppendSection(string title)
    {
        // Dòng trống nhỏ trước mỗi khối (trừ khối đầu).
        if (sb.Length > 0) sb.Append("<size=45%>\n</size>");
        sb.Append("<size=75%><color=").Append(MutedColor).Append('>').Append(title).Append("</color></size>\n");
    }

    // Khoảng roll: Flat "a-b"; phần trăm nhân 100 và thêm "%".
    private static string RangeText(float min, float max, Player_Stat_Modifier_Type type)
    {
        if (Mathf.Approximately(min, max) && Mathf.Approximately(min, 0f)) return null;

        if (type == Player_Stat_Modifier_Type.Flat) return min.ToString("0.##") + "-" + max.ToString("0.##");
        if (type == Player_Stat_Modifier_Type.PercentMult) return min.ToString("0.##") + "-" + max.ToString("0.##");
        return (min * 100f).ToString("0.##") + "-" + (max * 100f).ToString("0.##") + "%";
    }

    private static string JoinRanges(List<string> ranges)
    {
        var parts = new List<string>();
        foreach (string r in ranges)
        {
            if (!string.IsNullOrEmpty(r)) parts.Add(r);
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private void AppendRangeSuffix(string range)
    {
        if (!showRanges || string.IsNullOrEmpty(range)) return;
        sb.Append(" <size=80%><color=").Append(MutedColor).Append(">(").Append(range).Append(")</color></size>");
    }

    private static readonly Regex NumberToken = new Regex(@"-?\d+(?:[.,]\d+)?%?");

    // Giới hạn của Influ: so mô tả ở Min Roll và Max Roll, số nào khác nhau thì thành "min-max".
    // Không cần Influ_Data tự khai báo; mô tả đổi theo giá trị roll là đủ.
    private static string InfluRange(Influ_Data influ, int variantIndex)
    {
        MatchCollection lo = NumberToken.Matches(influ.Describe(influ.MinRoll, variantIndex));
        MatchCollection hi = NumberToken.Matches(influ.Describe(influ.MaxRoll, variantIndex));
        if (lo.Count != hi.Count) return null;

        var parts = new List<string>();
        for (int i = 0; i < lo.Count; i++)
        {
            string a = lo[i].Value, b = hi[i].Value;
            if (a == b) continue;

            if (a.EndsWith("%") && b.EndsWith("%")) a = a.TrimEnd('%');
            parts.Add(a + "-" + b);
        }

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    // Khoảng roll Base của từng chỉ số (cùng thứ tự BaseModifiers) theo Tier món; null nếu chỉ số đó không roll.
    private static List<string> BuildBaseRanges(Item_Instance instance)
    {
        var result = new List<string>(instance.BaseModifiers.Count);
        var asset = instance.Base as Equippable_Item_Data;

        foreach (Stat_Modifier_Entry m in instance.BaseModifiers)
        {
            string text = null;
            if (asset != null)
            {
                foreach (Equippable_Item_Data.Base_Roll_Line line in asset.BaseRolls)
                {
                    if (line.stat != m.stat || line.modifierType != m.modifierType) continue;

                    if (Roll_Rules.TryGetTierRange(line.ranges, instance.Tier, out float min, out float max))
                    {
                        text = RangeText(min, max, m.modifierType);
                    }
                    break;
                }
            }
            result.Add(text);
        }

        return result;
    }

    // Nhiều dòng chỉ số: cặp Min/Max sát thương (cùng loại, cùng Flat) gộp thành MỘT dòng "Adds 8 to 12 Physic Damage".
    // ranges (tuỳ chọn): khoảng roll cùng thứ tự modifiers, thêm sau mỗi dòng. suffix: chữ thêm cuối dòng (Tier).
    private void AppendModifiers(IEnumerable<Stat_Modifier_Entry> modifiers, string color, IList<string> ranges = null, string suffix = null)
    {
        var list = new List<Stat_Modifier_Entry>(modifiers);
        var used = new bool[list.Count];

        for (int i = 0; i < list.Count; i++)
        {
            if (used[i]) continue;

            Stat_Modifier_Entry m = list[i];
            if (m.modifierType == Player_Stat_Modifier_Type.Flat && TryGetDamagePair(m.stat, out Player_Stat_Type minStat, out Player_Stat_Type maxStat))
            {
                int minIndex = FindFlat(list, used, minStat);
                int maxIndex = FindFlat(list, used, maxStat);

                if (minIndex >= 0 && maxIndex >= 0)
                {
                    used[minIndex] = true;
                    used[maxIndex] = true;

                    string label = Humanize(minStat.ToString().Replace("Min", string.Empty));
                    sb.Append("<color=").Append(color).Append(">Adds ")
                      .Append(list[minIndex].value.ToString("0.##")).Append(" to ")
                      .Append(list[maxIndex].value.ToString("0.##")).Append(' ').Append(label)
                      .Append("</color>");

                    string minRange = RangeAt(ranges, minIndex);
                    string maxRange = RangeAt(ranges, maxIndex);
                    if (minRange != null && maxRange != null) AppendRangeSuffix(minRange + " to " + maxRange);
                    sb.Append(suffix).Append('\n');
                    continue;
                }
            }

            used[i] = true;
            AppendModifier(m, color, RangeAt(ranges, i), suffix);
        }
    }

    private static int FindFlat(List<Stat_Modifier_Entry> list, bool[] used, Player_Stat_Type stat)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (!used[i] && list[i].stat == stat && list[i].modifierType == Player_Stat_Modifier_Type.Flat) return i;
        }

        return -1;
    }

    private static bool TryGetDamagePair(Player_Stat_Type stat, out Player_Stat_Type min, out Player_Stat_Type max)
    {
        switch (stat)
        {
            case Player_Stat_Type.PhysicDamageMin:
            case Player_Stat_Type.PhysicDamageMax:
                min = Player_Stat_Type.PhysicDamageMin;
                max = Player_Stat_Type.PhysicDamageMax;
                return true;
            case Player_Stat_Type.MagicDamageMin:
            case Player_Stat_Type.MagicDamageMax:
                min = Player_Stat_Type.MagicDamageMin;
                max = Player_Stat_Type.MagicDamageMax;
                return true;
            default:
                min = max = stat;
                return false;
        }
    }

    private static string RangeAt(IList<string> ranges, int index)
    {
        return ranges != null && index >= 0 && index < ranges.Count ? ranges[index] : null;
    }

    private void AppendModifier(Stat_Modifier_Entry m, string color, string range = null, string suffix = null)
    {
        string stat = Humanize(m.stat.ToString());
        string line;

        switch (m.modifierType)
        {
            case Player_Stat_Modifier_Type.PercentAdd:
                line = Signed(m.value * 100f) + "% " + stat;
                break;
            case Player_Stat_Modifier_Type.PercentMult:
                line = "x" + (1f + m.value).ToString("0.##") + " " + stat;
                break;
            default:
                line = Signed(m.value) + " " + stat;
                break;
        }

        sb.Append("<color=").Append(color).Append('>').Append(line).Append("</color>");
        AppendRangeSuffix(range);
        sb.Append(suffix).Append('\n');
    }

    private static string Signed(float value)
    {
        return (value >= 0f ? "+" : "") + value.ToString("0.##");
    }

    // "PhysicDamage" -> "Physic Damage".
    private static string Humanize(string name)
    {
        return Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
    }

    private static string TierColor(int tier)
    {
        switch (tier)
        {
            case 1: return "#FFFFFF";
            case 2: return "#7FB2FF";
            case 3: return "#C58BFF";
            case 4: return "#FFB347";
            default: return "#FF6B6B";
        }
    }

    // ------------------------------------------------------------------
    // VỊ TRÍ
    // ------------------------------------------------------------------

    // Góc trên-trái của bảng đặt chếch dưới-phải con trỏ; không đủ chỗ thì lật sang trái/lên trên.
    private void FollowCursor()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 cursor = mouse.position.ReadValue();
        float scale = canvas.scaleFactor;
        float width = panel.rect.width * scale;
        float height = panel.rect.height * scale;

        bool flipX = cursor.x + CursorOffset + width > Screen.width;
        bool flipY = cursor.y - CursorOffset - height < 0f;

        panel.pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
        panel.position = new Vector2(
            cursor.x + (flipX ? -CursorOffset : CursorOffset),
            cursor.y + (flipY ? CursorOffset : -CursorOffset));
    }

    // ------------------------------------------------------------------
    // DỰNG GIAO DIỆN
    // ------------------------------------------------------------------

    private void Build()
    {
        canvas = UI_Builder.CreateTooltip("Item_Tooltip_Canvas", transform, 115, PanelWidth, Padding, out panel, out text); // Trên Inventory/Skill tooltip (110), dưới vật phẩm đang cầm (120).
    }
}
