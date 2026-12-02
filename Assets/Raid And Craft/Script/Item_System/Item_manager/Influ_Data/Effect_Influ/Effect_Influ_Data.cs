using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Influ TỔNG QUÁT: ghép từ các Influ_Rule (Trigger + Condition + Action) ngay trong Inspector.
/// Influ mới = tạo asset mới và ghép thẻ, KHÔNG cần viết class mới.
///
/// Mỗi khối Action có Allowed Slots riêng: cùng một Influ có thể cho hiệu ứng khác nhau theo ô của món.
/// Ví dụ Saint Force: khối "all Damage" (MainHand, Ring_R, Ring_L, Amulet) + khối "all Defence" (Body, Head, Gloves, Boots).
/// - Forge: Influ gắn được nếu ÍT NHẤT MỘT khối hợp ô của món (Craft_Filter / Craft_Service kiểm tra qua CanApplyTo).
/// - Mặc: chỉ các khối hợp ô mới chạy. Tooltip: chỉ hiện các khối hợp ô.
///
/// Tooltip: Description để trống = tự sinh từ rule. Có chữ = hiện chữ đó; dùng {rule0}, {rule1}... để chèn
/// mô tả tự sinh của từng rule (đã tính roll, chỉ gồm các khối hợp ô; rule không khối nào hợp thì thành rỗng).
/// </summary>
[CreateAssetMenu(
    menuName = "Raid And Craft/Influ/Effect Influ",
    fileName = "Effect_Influ_Data")]
public sealed class Effect_Influ_Data : Influ_Data
{
    [Header("Luật (Trigger -> Condition -> Action)")]
    [SerializeField] private List<Influ_Rule> rules = new List<Influ_Rule>();

    public IReadOnlyList<Influ_Rule> Rules => rules;

    /// <summary>Gắn được lên món ở ô này nếu ít nhất một khối Action (của bất kỳ rule nào) hợp ô.</summary>
    public override bool CanApplyTo(Equipment_Slot slot)
    {
        foreach (Influ_Rule rule in rules)
        {
            if (rule != null && rule.Has_Action_For(slot)) return true;
        }

        return false;
    }

    private bool Has_Event_Rules_For(Equipment_Slot slot)
    {
        foreach (Influ_Rule rule in rules)
        {
            if (rule != null && !rule.Is_Passive && rule.Has_Action_For(slot)) return true;
        }

        return false;
    }

    public override void Apply(Influ_Context context, float roll, int variantIndex, object source)
    {
        if (context.Stats == null) return;

        foreach (Influ_Rule rule in rules)
        {
            if (rule == null || !rule.Is_Passive || rule.actions == null) continue;

            foreach (Influ_Action action in rule.actions)
            {
                if (action != null && action.Allows_Slot(context.Slot)) action.Apply(context, roll, source);
            }
        }

        if (Has_Event_Rules_For(context.Slot))
        {
            Character_Influ_Handler.Get_Or_Add(context.Stats).Register(this, roll, source, context.Slot);
        }
    }

    // Gỡ theo source nên gọi mọi khối, không cần biết ô (khối chưa từng Apply thì gỡ cũng không sao).
    public override void Remove(Influ_Context context, float roll, int variantIndex, object source)
    {
        if (context.Stats == null) return;

        foreach (Influ_Rule rule in rules)
        {
            if (rule == null || !rule.Is_Passive || rule.actions == null) continue;

            foreach (Influ_Action action in rule.actions)
            {
                action?.Remove(context, roll, source);
            }
        }

        var handler = context.Stats.GetComponent<Character_Influ_Handler>();
        if (handler != null) handler.Unregister(source);
    }

    public override string Describe(float roll, int variantIndex)
    {
        return Describe(roll, variantIndex, Equipment_Slot.None);
    }

    public override string Describe(float roll, int variantIndex, Equipment_Slot slot)
    {
        string text = Description;

        if (string.IsNullOrWhiteSpace(text))
        {
            var builder = new StringBuilder(DisplayName);
            foreach (Influ_Rule rule in rules)
            {
                if (rule == null) continue;

                string line = rule.Describe(roll, slot);
                if (!string.IsNullOrEmpty(line)) builder.Append('\n').Append(Influ_Text.Capitalize(line));
            }

            return builder.ToString();
        }

        for (int i = 0; i < rules.Count; i++)
        {
            if (rules[i] != null) text = text.Replace("{rule" + i + "}", rules[i].Describe(roll, slot));
        }

        return DisplayName + "\n" + FormatDescription(text, roll);
    }

#if UNITY_EDITOR
    // Bấm "+" trên List [SerializeReference] có thể làm 2 phần tử dùng CHUNG một object (sửa cái này đổi luôn cái kia).
    // Tách ra thành bản sao độc lập.
    private void OnValidate()
    {
        var seen = new HashSet<object>();
        foreach (Influ_Rule rule in rules)
        {
            if (rule == null) continue;
            Make_Unique(rule.actions, seen);
            Make_Unique(rule.conditions, seen);
        }
    }

    private static void Make_Unique<T>(List<T> list, HashSet<object> seen) where T : class
    {
        if (list == null) return;

        for (int i = 0; i < list.Count; i++)
        {
            T item = list[i];
            if (item == null) continue;

            if (!seen.Add(item))
            {
                list[i] = (T)JsonUtility.FromJson(JsonUtility.ToJson(item), item.GetType());
            }
        }
    }
#endif
}
