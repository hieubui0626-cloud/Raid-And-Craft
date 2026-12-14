#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bước 2a của Tiêu chuẩn cân bằng: ghi vũ khí từ Weight Map (Balance_Standard.weapons) vào Craft_Catalog.weapons.
/// Ghi: loại (Kind), số tay, lớp (Weapon Class), sát thương T1 (Physic/Magic theo x, vũ khí lai có cả hai), tốc độ, chỉ số đặc trưng.
/// GIỮ NGUYÊN của dòng có sẵn: nguyên liệu, Coin, mẫu (template), kích thước lưới.
/// Vũ khí mới mượn các thứ đó từ dòng "templateKey". Sau khi ghi, bấm "Sinh / cập nhật asset" trên Craft_Catalog.
/// Có Undo (Ctrl+Z).
/// </summary>
public static class Balance_Weapon_Writer
{
    // Đoán loại và dòng mẫu theo key khi Weapon_Map_Entry để trống.
    private static readonly Dictionary<string, (Weapon_Kind kind, string template)> KnownKeys =
        new Dictionary<string, (Weapon_Kind, string)>
        {
            { "crossbow", (Weapon_Kind.Crossbow, "bow") },
            { "bow", (Weapon_Kind.Bow, "bow") },
            { "wrist_bow", (Weapon_Kind.Wrist_Bow, "bow") },
            { "wand", (Weapon_Kind.Wand, "wand") },
            { "staff", (Weapon_Kind.Staff, "staff") },
            { "gauntlet", (Weapon_Kind.Gauntlet, "dagger") },
            { "darts", (Weapon_Kind.Darts, "dagger") },
            { "sword", (Weapon_Kind.Sword, "sword") },
            { "dagger", (Weapon_Kind.Dagger, "dagger") },
            { "blade", (Weapon_Kind.Blade, "saber") },
            { "mace", (Weapon_Kind.Mace, "mace") },
            { "axe", (Weapon_Kind.Axe, "axe") },
            { "scepter", (Weapon_Kind.Scepter, "mace") },
        };

    private static readonly HashSet<Player_Stat_Type> WholeNumberStats = new HashSet<Player_Stat_Type>
    {
        Player_Stat_Type.Accuracy, Player_Stat_Type.Evade, Player_Stat_Type.Armor,
        Player_Stat_Type.MaxHealth, Player_Stat_Type.MaxMana, Player_Stat_Type.ChainProjectile,
    };

    public static Weapon_Kind KindOf(Balance_Standard.Weapon_Map_Entry e)
    {
        if (e.kind != Weapon_Kind.Unclassified) return e.kind;
        return e.key != null && KnownKeys.TryGetValue(e.key, out var k) ? k.kind : Weapon_Kind.Other;
    }

    private static string TemplateKeyOf(Balance_Standard.Weapon_Map_Entry e)
    {
        if (!string.IsNullOrEmpty(e.templateKey)) return e.templateKey;
        return e.key != null && KnownKeys.TryGetValue(e.key, out var k) ? k.template : null;
    }

    private static Craft_Catalog.Weapon_Row FindRow(Craft_Catalog catalog, string key)
    {
        if (catalog == null || catalog.weapons == null || string.IsNullOrEmpty(key)) return null;
        foreach (var w in catalog.weapons)
            if (w != null && w.key == key) return w;
        return null;
    }

    /// <summary>
    /// Key của dòng Catalog cho một bản (1 tay / 2 tay). Món chỉ có 1 bản: dùng đúng key.
    /// Món có cả hai: bản trùng số tay của dòng cũ giữ key (để món cũ trong save không đổi), bản kia thêm Variant _1H / _2H (quy chuẩn tên).
    /// Chưa có dòng cũ: bản 1 tay giữ key, bản 2 tay thêm _2H.
    /// </summary>
    public static string FindRowKey(Craft_Catalog catalog, Balance_Standard.Weapon_Map_Entry e, bool twoHand)
    {
        if (e.hands != Balance_Standard.Hand_Options.Both) return e.key;

        Craft_Catalog.Weapon_Row existing = FindRow(catalog, e.key);
        bool baseIsTwoHand = existing != null && existing.hand == Weapon_Hand_Type.TwoHand;
        if (twoHand == baseIsTwoHand) return e.key;
        return e.key + (twoHand ? "_2H" : "_1H");
    }

    private static IEnumerable<bool> Variants(Balance_Standard.Hand_Options h)
    {
        if (h == Balance_Standard.Hand_Options.OneHand || h == Balance_Standard.Hand_Options.Both) yield return false;
        if (h == Balance_Standard.Hand_Options.TwoHand || h == Balance_Standard.Hand_Options.Both) yield return true;
    }

    private static Weapon_Attack_Mode ModeOf(Balance_Standard.Attack_Mode m)
    {
        switch (m)
        {
            case Balance_Standard.Attack_Mode.Ranged: return Weapon_Attack_Mode.Ranged;
            case Balance_Standard.Attack_Mode.Hybrid: return Weapon_Attack_Mode.Hybrid;
            default: return Weapon_Attack_Mode.Melee;
        }
    }

    public static void Write(Balance_Standard standard, Craft_Catalog catalog, bool removeMissing)
    {
        if (standard == null || catalog == null) return;

        // Gom kế hoạch trước để hỏi xác nhận
        var planned = new List<(Balance_Standard.Weapon_Map_Entry e, bool twoHand, string key, bool isNew)>();
        var keep = new HashSet<string>();
        foreach (var e in standard.weapons)
        {
            if (e == null || string.IsNullOrEmpty(e.key)) continue;
            foreach (bool twoHand in Variants(e.hands))
            {
                string key = FindRowKey(catalog, e, twoHand);
                planned.Add((e, twoHand, key, FindRow(catalog, key) == null));
                keep.Add(key);
            }
        }

        var missing = new List<string>();
        foreach (var w in catalog.weapons)
            if (w != null && !keep.Contains(w.key)) missing.Add(w.key);

        var summary = new StringBuilder();
        summary.AppendLine($"Cập nhật {planned.FindAll(p => !p.isNew).Count} dòng, thêm {planned.FindAll(p => p.isNew).Count} dòng mới.");
        foreach (var p in planned) if (p.isNew) summary.AppendLine($"  + {p.key}");
        if (missing.Count > 0)
            summary.AppendLine((removeMissing ? "Xoá: " : "Không có trên map (giữ nguyên): ") + string.Join(", ", missing));
        summary.AppendLine("\nGiữ nguyên nguyên liệu, Coin, mẫu, kích thước của dòng có sẵn. Có Undo.");

        if (!EditorUtility.DisplayDialog("Ghi vũ khí vào Craft_Catalog", summary.ToString(), "Ghi", "Huỷ")) return;

        Undo.RecordObject(catalog, "Balance Standard: ghi vũ khí");
        var log = new StringBuilder();

        foreach (var p in planned)
        {
            var e = p.e;
            var r = Balance_Math.Weapon(standard, e, 1, p.twoHand);

            Craft_Catalog.Weapon_Row row = FindRow(catalog, p.key);
            if (row == null)
            {
                row = new Craft_Catalog.Weapon_Row { key = p.key };
                Craft_Catalog.Weapon_Row source = FindRow(catalog, TemplateKeyOf(e)) ?? FindRow(catalog, e.key);
                if (source != null)
                {
                    row.materials = new List<Craft_Catalog.Material_Count>(source.materials);
                    row.coin = source.coin;
                    row.template = source.template;
                    row.gridSize = source.gridSize;
                }
                else log.AppendLine($"- {p.key}: không có dòng mẫu, nhớ điền nguyên liệu.");
                row.gridSize = p.twoHand ? new Vector2Int(2, 4) : new Vector2Int(1, 3);
                catalog.weapons.Add(row);
            }

            bool hasBothVariants = e.hands == Balance_Standard.Hand_Options.Both;
            row.displayName = hasBothVariants && p.key != e.key
                ? $"{e.displayName} ({(p.twoHand ? "2H" : "1H")})"
                : e.displayName;
            row.kind = KindOf(e);
            row.hand = p.twoHand ? Weapon_Hand_Type.TwoHand : Weapon_Hand_Type.OneHand;
            row.attackMode = ModeOf(r.mode);
            row.weaponClass = Weapon_Data.DeriveClass(row.attackMode, p.twoHand, r.magicHit > r.physicalHit);
            if (r.mode == Balance_Standard.Attack_Mode.Hybrid)
            {
                // Đòn chính = cận (tầm với), đòn phụ = xa ngắn (tầm Weight Map).
                row.range = (float)System.Math.Round(standard.meleeReach.y + (p.twoHand ? standard.twoHandReachBonus : 0f), 2);
                row.rangedRange = (float)System.Math.Round(r.range, 2);
            }
            else
            {
                row.range = (float)System.Math.Round(r.range, 2);
                row.rangedRange = 0f;
            }
            row.attackSpeed = (float)System.Math.Round(r.attacksPerSecond, 3);

            // Sát thương: loại chính = loại nhiều hơn; vũ khí lai ghi thêm loại còn lại (bỏ nếu < 5% đòn).
            float low = standard.minMaxPairLowFactor, high = 2f - low;
            bool magicMain = r.magicHit > r.physicalHit;
            float main = magicMain ? r.magicHit : r.physicalHit;
            float second = magicMain ? r.physicalHit : r.magicHit;
            if (second < 0.05f * r.avgHit) second = 0f;

            row.magic = magicMain;
            row.damageMinT1 = Round2(main * low);
            row.damageMaxT1 = Round2(main * high);
            row.secondaryDamageMinT1 = Round2(second * low);
            row.secondaryDamageMaxT1 = Round2(second * high);

            // Chỉ số đặc trưng (giá trị T1). Phẳng: theo hệ số Tier chính (S); %: theo hệ số đặc trưng (Q).
            row.signatureStats = new List<Craft_Catalog.Stat_Row>();
            var merged = new Dictionary<(Player_Stat_Type, Player_Stat_Modifier_Type), float>();
            var order = new List<(Player_Stat_Type, Player_Stat_Modifier_Type)>();
            foreach (var s in r.signature)
            {
                var k = (s.stat, s.type);
                if (!merged.ContainsKey(k)) { merged[k] = 0f; order.Add(k); }
                merged[k] += s.value;
            }
            foreach (var k in order)
            {
                bool scales = Balance_Math.TryGetUnit(standard, k.Item1, k.Item2, out var unit) && unit.scalesWithTier;
                bool whole = WholeNumberStats.Contains(k.Item1) && k.Item2 == Player_Stat_Modifier_Type.Flat;
                row.signatureStats.Add(new Craft_Catalog.Stat_Row(k.Item1, whole ? Mathf.Round(merged[k]) : Round3(merged[k]),
                    signature: !scales, wholeNumber: whole, modifierType: k.Item2));
            }
        }

        if (removeMissing)
            catalog.weapons.RemoveAll(w => w != null && missing.Contains(w.key));

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        string msg = $"Đã ghi {planned.Count} dòng vũ khí.\nBấm 'Sinh / cập nhật asset' trên Craft_Catalog để tạo/cập nhật vũ khí trong game.";
        if (log.Length > 0) msg += "\n\n" + log;
        EditorUtility.DisplayDialog("Balance Standard", msg, "OK");
        Selection.activeObject = catalog;
    }

    private static float Round2(float v) => (float)System.Math.Round(v, 2);
    private static float Round3(float v) => (float)System.Math.Round(v, 3);
}
#endif
