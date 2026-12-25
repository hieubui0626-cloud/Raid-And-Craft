using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Character Overview: hiện chỉ số của Player. Mỗi Layer (Complex / Offence / Defence / Misc) có thể hiện ở một
/// TextMeshPro riêng (một canvas/panel riêng): điền danh sách Layer Views, mỗi phần tử = một Layer + một text.
/// Danh sách Layer Views trống thì dùng ô Stats Text cũ (tất cả Layer gộp chung một text) để scene cũ không hỏng.
/// Tab (giống Stash): gán Tab Bar thì tự dựng một hàng tab, mỗi phần tử Layer Views = một tab; chỉ panel của tab đang chọn hiện.
/// Nhiều phần tử dùng chung một text cũng được: text đó hiện Layer của tab đang chọn.
/// </summary>
public class Player_Stats_UI : MonoBehaviour
{
    [Serializable]
    private struct Layer_View
    {
        public Player_Stat_Layer layer;
        public TextMeshProUGUI text;
        [Tooltip("Tên tab (trống = tên Layer).")]
        public string tabName;
        [Tooltip("Object bật/tắt khi chọn tab (trống = chính text).")]
        public GameObject panel;
    }

    [Header("References")]
    [SerializeField] private Character_Stats player_Stats;
    [SerializeField] private Character_Equipment player_Equipment;
    [SerializeField] private Character_Level player_Level;

    [Header("Character Overview - mỗi Layer một text riêng")]
    [Tooltip("Mỗi phần tử: chọn Layer và kéo TextMeshPro của canvas/panel hiển thị Layer đó vào. " +
             "Để trống thì dùng Stats Text bên dưới (gộp mọi Layer).")]
    [SerializeField] private List<Layer_View> layerViews = new List<Layer_View>();

    [Tooltip("Bật: mỗi text có dòng tiêu đề tên Layer (ví dụ OFFENCE). Tắt nếu panel đã có tiêu đề riêng.")]
    [SerializeField] private bool showLayerTitle = true;

    [Header("Tab (giống Stash) - để trống Tab Bar = hiện mọi Layer cùng lúc như cũ")]
    [Tooltip("RectTransform chứa hàng tab (tự dựng nút, mỗi phần tử Layer Views một tab).")]
    [SerializeField] private RectTransform tabBar;
    [SerializeField, Min(40f)] private float tabMinWidth = 110f;
    [SerializeField, Min(8f)] private float tabFontSize = 18f;
    [SerializeField, Min(0f)] private float tabSpacing = 4f;
    [Tooltip("Sprite nút tab (trống = màu phẳng).")]
    [SerializeField] private Sprite tabSprite;
    [SerializeField] private Color tabOnColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    [SerializeField] private Color tabOffColor = new Color(0.08f, 0.08f, 0.08f, 1f);

    [Tooltip("Cách cũ: một text chứa mọi Layer. Chỉ dùng khi Layer Views trống.")]
    [SerializeField] private TextMeshProUGUI stats_Text;

    [Tooltip("Chacracter Overview")]
    [SerializeField] private TextMeshProUGUI CharacterName;
    [SerializeField] private TextMeshProUGUI CharacterLevel;

    [Header("Combat UI References")]
    [SerializeField] private TextMeshProUGUI Combat_UI_Text_Health;
    [SerializeField] private GameObject Combat_UI_Health_Bar;
    [SerializeField] private TextMeshProUGUI Combat_UI_Text_Mana;
    [SerializeField] private GameObject Combat_UI_Mana_Bar;

    [Tooltip("Bật để tạm ẩn các chỉ số có giá trị bằng 0.")]
    [SerializeField] private bool hideZeroStats = true;

    [Tooltip("Các stat trong danh sách này vẫn được hiển thị dù có giá trị bằng 0.")]
    [SerializeField]
    private List<Player_Stat_Type> zeroValueStatExceptions =
    new List<Player_Stat_Type>();

    // Tách "PhysicAttack" thành "Physic Attack" (không chèn khoảng trắng ở đầu chuỗi).
    private static readonly Regex CamelCaseSplitter = new Regex("(?<!^)([A-Z])", RegexOptions.Compiled);

    private readonly StringBuilder sb = new StringBuilder();

    private readonly List<Image> tabImages = new List<Image>();
    private int currentTab;
    private bool tabsBuilt;

    private bool UseTabs => tabBar != null && layerViews != null && layerViews.Count > 0;

    private void OnEnable()
    {
        if (UseTabs && !tabsBuilt) BuildTabs();

        if (player_Stats == null)
            return;

        if (player_Equipment == null)
        {
            player_Equipment =
                player_Stats.GetComponent<Character_Equipment>();
        }

        player_Stats.OnStatsChanged += Update_Overview_UI;
        player_Stats.OnStatsChanged += Update_Combat_UI;
        player_Stats.OnVitalsChanged += Update_Combat_UI;

        if (player_Equipment != null)
        {
            player_Equipment.OnEquipmentChanged +=
                HandleEquipmentChanged;
        }

        Update_Overview_UI();
        Update_Combat_UI();
    }

    private void OnDisable()
    {
        if (player_Stats != null)
        {
            player_Stats.OnStatsChanged -=
                Update_Overview_UI;

            player_Stats.OnStatsChanged -=
                Update_Combat_UI;

            player_Stats.OnVitalsChanged -=
                Update_Combat_UI;
        }

        if (player_Equipment != null)
        {
            player_Equipment.OnEquipmentChanged -=
                HandleEquipmentChanged;
        }
    }

    void Update_Combat_UI()
    {
        if (player_Stats == null) return;

        UpdateVital(Combat_UI_Text_Health, Combat_UI_Health_Bar, player_Stats.CurrentHealth, player_Stats.MaxHealth);
        UpdateVital(Combat_UI_Text_Mana, Combat_UI_Mana_Bar, player_Stats.CurrentMana, player_Stats.MaxMana);
    }

    // Thiếu text hoặc thanh nào thì bỏ qua phần đó, không lỗi; Max = 0 thì thanh về 0 thay vì chia cho 0.
    private static void UpdateVital(TextMeshProUGUI text, GameObject bar, float current, float max)
    {
        if (text != null) text.text = FormatValue((int)current);

        if (bar != null && bar.TryGetComponent(out Slider slider))
        {
            slider.value = max > 0f ? current / max : 0f;
        }
    }

    private void Update_Overview_UI()
    {
        if (player_Stats == null) return;

        if(player_Level != null)
        {
            CharacterLevel.text = "Level:" + player_Level.Level.ToString();
        }
        
        if (Save_Manager.Instance != null)
        {
            CharacterName.text = Save_Manager.Instance.CharacterName;

        }

        if (layerViews != null && layerViews.Count > 0)
        {
            if (UseTabs)
            {
                // Chỉ tab đang chọn: bật panel của nó, tắt panel các tab khác (panel dùng chung thì giữ bật).
                currentTab = Mathf.Clamp(currentTab, 0, layerViews.Count - 1);
                Layer_View active = layerViews[currentTab];
                GameObject activePanel = PanelOf(active);
                foreach (Layer_View view in layerViews)
                {
                    GameObject p = PanelOf(view);
                    if (p != null && p != activePanel) p.SetActive(false);
                }
                if (activePanel != null) activePanel.SetActive(true);

                for (int i = 0; i < tabImages.Count; i++)
                    tabImages[i].color = i == currentTab ? tabOnColor : tabOffColor;

                if (active.text != null)
                {
                    sb.Clear();
                    AppendLayer(active.layer, showLayerTitle);
                    active.text.text = sb.ToString();
                }
                return;
            }

            // Mỗi Layer một text riêng.
            foreach (Layer_View view in layerViews)
            {
                if (view.text == null) continue;

                sb.Clear();
                AppendLayer(view.layer, showLayerTitle);
                view.text.text = sb.ToString();
            }
            return;
        }

        // Cách cũ: mọi Layer gộp chung một text.
        if (stats_Text == null) return;

        sb.Clear();
        foreach (Player_Stat_Layer layer in Enum.GetValues(typeof(Player_Stat_Layer)))
        {
            if (AppendLayer(layer, true)) sb.AppendLine(); // Dòng trống giữa các Layer
        }
        
        stats_Text.text = sb.ToString();
    }

    // ------------------------------------------------------------------
    // TAB
    // ------------------------------------------------------------------

    /// <summary>Chọn tab theo thứ tự trong Layer Views (có thể gắn vào OnClick của nút tự làm).</summary>
    public void SelectTab(int index)
    {
        if (layerViews == null || layerViews.Count == 0) return;
        currentTab = Mathf.Clamp(index, 0, layerViews.Count - 1);
        Update_Overview_UI();
    }

    private static GameObject PanelOf(Layer_View view)
    {
        if (view.panel != null) return view.panel;
        return view.text != null ? view.text.gameObject : null;
    }

    private void BuildTabs()
    {
        tabsBuilt = true;

        HorizontalLayoutGroup h = tabBar.GetComponent<HorizontalLayoutGroup>();
        if (h == null) h = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = tabSpacing;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        for (int i = 0; i < layerViews.Count; i++)
        {
            int index = i;
            string label = string.IsNullOrEmpty(layerViews[i].tabName)
                ? layerViews[i].layer.ToString().ToUpper()
                : layerViews[i].tabName;

            var go = new GameObject("Tab_" + label, typeof(RectTransform));
            go.transform.SetParent(tabBar, false);
            var img = go.AddComponent<Image>();
            img.sprite = tabSprite;
            img.color = tabOffColor;
            go.AddComponent<Button>().onClick.AddListener(() => SelectTab(index));

            TextMeshProUGUI text = UI_Builder.CreateText("Label", go.transform, tabFontSize, TextAlignmentOptions.Center);
            UI_Builder.Stretch(text.rectTransform, 2f);
            text.text = label;

            var le = go.AddComponent<LayoutElement>();
            le.minWidth = tabMinWidth;
            // Không gọi text.GetPreferredValues: TMP chưa khởi tạo font khi panel còn tắt lúc Instantiate (gây NullReference).
            le.preferredWidth = Mathf.Max(tabMinWidth, label.Length * tabFontSize * 0.62f + 28f);
            tabImages.Add(img);
        }
    }

    // Thêm các dòng chỉ số của một Layer vào sb.
    // Trả về false nếu Layer không có chỉ số hiển thị.
    private bool AppendLayer(
        Player_Stat_Layer layer,
        bool withTitle)
    {
        var statsInLayer =
            player_Stats.GetStatsInLayer(layer);

        if (statsInLayer.Count == 0)
            return false;

        int layerStart = sb.Length;

        if (withTitle)
        {
            sb.AppendLine(
                $"<color=orange><b> {layer.ToString().ToUpper()} </b></color>"
            );
        }

        foreach (Player_Stat stat in statsInLayer)
        {
            if (ShouldHideStat(stat))
                continue;

            if (stat.Type == Player_Stat_Type.PhysicDamageMin)
            {
                if (AppendWeaponDamageLines(
                    Damage_Type.Physic,
                    "Physical Damage"
                ))
                {
                    continue;
                }
            }

            if (stat.Type == Player_Stat_Type.MagicDamageMin)
            {
                if (AppendWeaponDamageLines(
                    Damage_Type.Magic,
                    "Magic Damage"
                ))
                {
                    continue;
                }
            }

            string line = BuildLine(stat);

            if (line != null)
                sb.AppendLine(line);
        }

        // Nếu Layer chỉ có các stat bằng 0 thì xóa luôn cả tiêu đề Layer.
        if (sb.Length == layerStart)
            return false;

        return true;
    }

    private bool AppendWeaponDamageLines(
        Damage_Type damageType,
        string damageLabel)
    {
        if (player_Equipment == null)
            return false;

        bool hasMainWeapon =
            player_Equipment.TryGetWeaponAttack(
                Skill_Weapon_Source_Slot.MainHand,
                out Skill_Weapon_Attack mainAttack
            );

        bool hasOffWeapon =
            player_Equipment.TryGetWeaponAttack(
                Skill_Weapon_Source_Slot.OffHand,
                out Skill_Weapon_Attack offAttack
            );

        bool mainCarriesDamage =
            hasMainWeapon &&
            WeaponCarriesDamageType(
                mainAttack,
                damageType
            );

        bool offCarriesDamage =
            hasOffWeapon &&
            WeaponCarriesDamageType(
                offAttack,
                damageType
            );

        if (!mainCarriesDamage && !offCarriesDamage)
            return false;

        sb.AppendLine(
            $"  <color=#FFFFFF>{damageLabel}</color>"
        );

        if (mainCarriesDamage)
        {
            sb.AppendLine(
                BuildWeaponDamageLine(
                    "    Main Hand",
                    damageType,
                    mainAttack.ExcludedStatSource
                )
            );
        }

        if (offCarriesDamage)
        {
            sb.AppendLine(
                BuildWeaponDamageLine(
                    "    Off Hand",
                    damageType,
                    offAttack.ExcludedStatSource
                )
            );
        }

        return true;
    }

    private static bool WeaponCarriesDamageType(
    Skill_Weapon_Attack attack,
    Damage_Type damageType)
    {
        // AttackSources là cấu hình ưu tiên cao nhất.
        if (attack.AttackSources != null &&
            attack.AttackSources.Length > 0)
        {
            return Array.IndexOf(
                attack.AttackSources,
                damageType
            ) >= 0;
        }

        // Archetype được ưu tiên trước DamageTypes.
        // Điều này xử lý đúng trường hợp vũ khí được cấu hình là Magic
        // nhưng asset cũ vẫn còn damageTypes = Physic.
        if (attack.Archetype == Weapon_Attack_Archetype.Magic)
        {
            return damageType == Damage_Type.Magic;
        }

        if (attack.Archetype == Weapon_Attack_Archetype.Hybrid)
        {
            return damageType == Damage_Type.Physic || damageType == Damage_Type.Magic;
        }

        if (attack.Archetype == Weapon_Attack_Archetype.Physical)
        {
            return damageType == Damage_Type.Physic;
        }

        if (attack.DamageTypes != null &&
            attack.DamageTypes.Length > 0)
        {
            return Array.IndexOf(
                attack.DamageTypes,
                damageType
            ) >= 0;
        }

        return false;
    }

    private string BuildWeaponDamageLine(
        string label,
        Damage_Type damageType,
        object excludedSource)
    {
        Player_Stat_Type minStat =
        Combat_Formulas.GetOffenceStat(
            damageType
        );

        Player_Stat_Type maxStat =
        Combat_Formulas.GetOffenceMaxStat(
            damageType
        );

        float min =
        player_Stats.GetValueExcludingSource(
            minStat,
            excludedSource
        );

        float max =
        player_Stats.GetValueExcludingSource(
            maxStat,
            excludedSource
        );

        return DamageRangeLine(
            label,
            min,
            max
        );
    }

    private string BuildLine(Player_Stat stat)
    {
        // Stat Ailment (Chance / Duration / Effect, Damage Taken/Dealt): dạng %.
        if (Ailment_Stats.IsAilmentStat(stat.Type))
            return $"  {SplitCamelCase(stat.Type.ToString())}: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

        switch (stat.Type)
        {

            case Player_Stat_Type.PhysicDamageMin:
                return DamageRangeLine("Physic Damage", stat.Value, player_Stats.GetValue(Player_Stat_Type.PhysicDamageMax));
            case Player_Stat_Type.MagicDamageMin:
                return DamageRangeLine("Magic Damage", stat.Value, player_Stats.GetValue(Player_Stat_Type.MagicDamageMax));
            case Player_Stat_Type.PhysicDamageMax:
            case Player_Stat_Type.MagicDamageMax:
                return null; // đã hiện chung dòng Min
            
            

            case Player_Stat_Type.Strength:
                return $"  Strength: <color=Red>{FormatValue(stat.Value)}</color>";
            case Player_Stat_Type.Agility:
                return $"  Agility: <color=Green>{FormatValue(stat.Value)}</color>";
            case Player_Stat_Type.Intelligence:
                return $"  Intelligen:<color=Blue>{FormatValue(stat.Value)}</color>";
            case Player_Stat_Type.LifeRegen:
                return $"  Life Regen: <color=#FFFFFF>{FormatValue(stat.Value)}</color> per second";

            case Player_Stat_Type.ManaRegen:
                return $"  Mana Regen: <color=#FFFFFF>{FormatValue(stat.Value)}</color> per second";

            case Player_Stat_Type.ActionSpeed:
                // Dual wield: tốc độ thực tế, không phải hai vũ khí nhân dồn.
                return $"  Action Speed: <color=#FFFFFF>{FormatValue(player_Equipment != null ? player_Equipment.GetActionSpeed() : stat.Value)}</color> per second";

            case Player_Stat_Type.CriticalChance:
                return $"  Critical Chance: <color=#FFFFFF>{PerHandValue(stat, "%")}</color>";

            case Player_Stat_Type.CriticalDamage:
                return $"  Critical Damage: <color=#FFFFFF>{PerHandValue(stat, "%")}</color>";

            case Player_Stat_Type.Accuracy:
                return $"  Accuracy: <color=#FFFFFF>{PerHandValue(stat, "")}</color>";

            case Player_Stat_Type.MagicResistance:
                return $"  Magic Resistance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.FireResistance:
                return $"  Fire Resistance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.ColdResistance:
                return $"  Cold Resistance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.LightningResistance:
                return $"  Lightning Resistance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.ChaosResistance:
                return $"  Chaos Resistance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.BlockChance:
                return $"  Block Chance: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.BlockDamageReduction:
                // Hiện mức giảm thực tế khi đỡ (30% gốc + stat, kẹp trần 75%).
                return $"  Block Damage Reduction: <color=#FFFFFF>{FormatValue(Combat_Formulas.BlockReduction(stat.Value) * 100f)}%</color>";

            // Misc
            case Player_Stat_Type.ChainProjectile:
                return $"  Chain Projectile: <color=#FFFFFF>{FormatValue(stat.Value)}</color>";

            case Player_Stat_Type.AreaModifier:
                return $"  Area Modifier: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";

            case Player_Stat_Type.PhysicalConvertToFire:
                return $"  Physical Convert To Fire: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalExtraAsFire:
                return $"  Physical Extra As Fire: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalConvertToCold:
                return $"  Physical Convert To Cold: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalExtraAsCold:
                return $"  Physical Extra As Cold: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalConvertToLightning:
                return $"  Physical Convert To Lightning: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalExtraAsLightning:
                return $"  Physical Extra As Lightning: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalConvertToChaos:
                return $"  Physical Convert To Chaos: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.PhysicalExtraAsChaos:
                return $"  Physical Extra As Chaos: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicConvertToFire:
                return $"  Magic Convert To Fire: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicExtraAsFire:
                return $"  Magic Extra As Fire: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicConvertToCold:
                return $"  Magic Convert To Cold: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicExtraAsCold:
                return $"  Magic Extra As Cold: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicConvertToLightning:
                return $"  Magic Convert To Lightning: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicExtraAsLightning:
                return $"  Magic Extra As Lightning: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicConvertToChaos:
                return $"  Magic Convert To Chaos: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            case Player_Stat_Type.MagicExtraAsChaos:
                return $"  Magic Extra As Chaos: <color=#FFFFFF>{FormatValue(stat.Value)}%</color>";
            default:
                return $"  {SplitCamelCase(stat.Type.ToString())}: <color=#FFFFFF>{FormatValue(stat.Value)}</color>";
            
        }
    }

    // Dual wield: chỉ số tính riêng từng tay, hai tay khác nhau thì hiện "Main / Off".
    private string PerHandValue(Player_Stat stat, string unit)
    {
        if (player_Equipment != null &&
            player_Equipment.TryGetWeaponAttack(Skill_Weapon_Source_Slot.MainHand, out Skill_Weapon_Attack main) &&
            player_Equipment.TryGetWeaponAttack(Skill_Weapon_Source_Slot.OffHand, out Skill_Weapon_Attack off))
        {
            string mainText = FormatValue(stat.GetValueExcludingSource(main.ExcludedStatSource)) + unit;
            string offText = FormatValue(stat.GetValueExcludingSource(off.ExcludedStatSource)) + unit;
            return mainText == offText ? mainText : $"{mainText} / {offText}";
        }

        return FormatValue(stat.Value) + unit;
    }

    private static string SplitCamelCase(string input)
    {
        return CamelCaseSplitter.Replace(input, " $1");
    }

    // Số nguyên hiển thị gọn (15), số lẻ tối đa 2 chữ số thập phân (15.5).
    private static string FormatValue(float value)
    {
        return value.ToString("0.##");
    }

    private static string DamageRangeLine(string label, float a, float b)
    {
        return $"  {label}: <color=#FFFFFF>{FormatValue(Mathf.Min(a, b))} - {FormatValue(Mathf.Max(a, b))}</color>";
    }

    

    private void HandleEquipmentChanged(
        Equipment_Slot slot,
        Item_Instance oldItem,
        Item_Instance newItem)
    {
        Update_Overview_UI();
    }

    private bool ShouldHideStat(Player_Stat stat)
    {
        if (!hideZeroStats)
            return false;

        if (zeroValueStatExceptions != null &&
            zeroValueStatExceptions.Contains(stat.Type))
        {
            return false;
        }

        // Damage Min/Max được hiển thị chung trên một dòng.
        if (stat.Type == Player_Stat_Type.PhysicDamageMin)
        {
            return Mathf.Approximately(stat.Value, 0f) &&
                   Mathf.Approximately(
                       player_Stats.GetValue(
                           Player_Stat_Type.PhysicDamageMax
                       ),
                       0f
                   );
        }

        if (stat.Type == Player_Stat_Type.PhysicDamageMax)
            return true;

        if (stat.Type == Player_Stat_Type.MagicDamageMin)
        {
            return Mathf.Approximately(stat.Value, 0f) &&
                   Mathf.Approximately(
                       player_Stats.GetValue(
                           Player_Stat_Type.MagicDamageMax
                       ),
                       0f
                   );
        }

        if (stat.Type == Player_Stat_Type.MagicDamageMax)
            return true;

        return Mathf.Approximately(stat.Value, 0f);
    }
}
