/// <summary>
/// Khi nào một Influ_Rule chạy.
/// QUY TẮC: không đổi số của mục đã có (asset lưu theo số), chỉ thêm mục mới ở CUỐI.
/// </summary>
public enum Influ_Trigger_Type
{
    /// <summary>Luôn có hiệu lực khi đang mặc (buff kiểu "instance"): Apply lúc mặc, Remove lúc tháo.</summary>
    On_Equip = 0,

    /// <summary>Đòn của chủ nhân trúng và gây sát thương.</summary>
    On_Hit = 1,

    /// <summary>Đòn của chủ nhân trúng và là chí mạng.</summary>
    On_Critical = 2,

    /// <summary>Đòn của chủ nhân hạ gục mục tiêu.</summary>
    On_Kill = 3,

    /// <summary>Chủ nhân bị đòn trúng và mất máu.</summary>
    On_Take_Hit = 4,
}
