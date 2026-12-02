using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Một "thẻ hành động" của Influ. Thêm hành động mới: tạo class con [Serializable] trong thư mục Actions,
/// Inspector tự thấy trong nút chọn, không cần sửa Effect_Influ_Data hay Character_Influ_Handler.
///
/// roll = hệ số chất lượng của dòng Influ (roll từ nguyên liệu, thường 0..1). Action tự nhân roll vào giá trị của nó.
/// </summary>
[Serializable]
public abstract class Influ_Action
{
    [Tooltip("Ô trang bị mà khối này có hiệu lực. Trống = mọi ô. Nhẫn: thêm cả Ring_R và Ring_L.\n" +
             "Influ gắn được lên món nếu ÍT NHẤT MỘT khối hợp ô của món; chỉ các khối hợp ô mới chạy và hiện trong tooltip.")]
    public List<Equipment_Slot> allowedSlots = new List<Equipment_Slot>();

    /// <summary>Slot None (không rõ ô, ví dụ debug) = luôn cho phép.</summary>
    public bool Allows_Slot(Equipment_Slot slot) =>
        slot == Equipment_Slot.None || allowedSlots == null || allowedSlots.Count == 0 || allowedSlots.Contains(slot);

    /// <summary>Rule On_Equip: chạy lúc mặc món.</summary>
    public virtual void Apply(Influ_Context context, float roll, object source) { }

    /// <summary>Rule On_Equip: chạy lúc tháo món (source giống lúc Apply).</summary>
    public virtual void Remove(Influ_Context context, float roll, object source) { }

    /// <summary>Rule sự kiện (On_Hit, On_Kill...): chạy mỗi lần trigger đạt điều kiện.</summary>
    public virtual void Execute(in Influ_Event_Context context, float roll) { }

    /// <summary>Mô tả tiếng Anh dạng động từ, ví dụ "cast Fire Phoenix", "+20% all Damage".</summary>
    public abstract string Describe(float roll);
}

/// <summary>Hàm định dạng chữ dùng chung cho Influ (mọi chữ hiển thị là tiếng Anh).</summary>
public static class Influ_Text
{
    public static string Percent(float value) => (value * 100f).ToString("0.##") + "%";

    public static string Number(float value) => value.ToString("0.##");

    public static string Modifier_Value(Player_Stat_Modifier_Type type, float value)
    {
        bool positive = value >= 0f;
        float abs = Math.Abs(value);

        switch (type)
        {
            case Player_Stat_Modifier_Type.PercentAdd:
                return (positive ? "increase " : "reduce ") + Percent(abs);
            case Player_Stat_Modifier_Type.PercentMult:
                return "x" + (1f + value).ToString("0.##");
            default:
                return (positive ? "add " : "reduce ") + Number(abs);
        }
    }

    /// <summary>Viết hoa chữ cái đầu, dùng cho dòng tooltip đứng riêng.</summary>
    public static string Capitalize(string text) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0]) + text.Substring(1);

    /// <summary>"PhysicDamageMin" -> "Physic Damage Min".</summary>
    public static string Humanize(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;

        var builder = new StringBuilder(value.Length + 8);
        builder.Append(value[0]);
        for (int i = 1; i < value.Length; i++)
        {
            if (char.IsUpper(value[i]) && !char.IsUpper(value[i - 1])) builder.Append(' ');
            builder.Append(value[i] == '_' ? ' ' : value[i]);
        }

        return builder.ToString();
    }
}
