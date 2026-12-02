using System;

/// <summary>
/// Điều kiện phụ của một Influ_Rule (ngoài Chance và Internal Cooldown đã có sẵn trên rule).
/// Thêm điều kiện mới: tạo class con [Serializable] trong thư mục Conditions, Inspector tự thấy trong nút chọn.
/// </summary>
[Serializable]
public abstract class Influ_Condition
{
    public abstract bool Check(in Influ_Event_Context context);

    /// <summary>Đoạn mô tả tiếng Anh, ví dụ "while below 50% Life". Trả về rỗng nếu không muốn hiện.</summary>
    public virtual string Describe() => string.Empty;
}
