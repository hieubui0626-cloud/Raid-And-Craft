/// <summary>
/// Các loại Ailment (Q4). QUY TẮC: không đổi số của mục đã có, chỉ thêm ở CUỐI.
/// </summary>
public enum Ailment_Type
{
    Bleed = 0,  // Physic: DoT, cộng dồn stack (có trần), mỗi stack thời gian riêng
    Burn = 1,   // Fire: DoT, chỉ bản MẠNH NHẤT có hiệu lực
    Poison = 2, // Chaos: nổ một lần sau một khoảng thời gian, cộng dồn stack (có trần), KHÔNG tính là hit
    Chill = 3,  // Cold: giảm MovementSpeed + ActionSpeed
    Freeze = 4, // Cold: đứng yên, không cast (đòn lạnh đủ lớn so với MaxHealth), có miễn nhiễm ngắn sau đó
    Shock = 5,  // Lightning: mục tiêu nhận thêm % sát thương
    Arcane = 6, // Magic: mục tiêu gây ít sát thương hơn
}

/// <summary>Cách một Ailment vận hành (Ailment_Controller xử lý theo loại này).</summary>
public enum Ailment_Kind
{
    DamageOverTime = 0, // Bleed, Burn
    DelayedBurst = 1,   // Poison
    StatDebuff = 2,     // Chill, Shock, Arcane
    Control = 3,        // Freeze
}

/// <summary>Khi đã có Ailment cùng loại trên mục tiêu.</summary>
public enum Ailment_Stack_Mode
{
    Stack = 0,     // Thêm stack mới (tới Max Stacks; đầy thì bỏ stack yếu nhất / sắp hết nhất)
    Strongest = 1, // Chỉ giữ bản mạnh nhất: bản mới mạnh hơn hoặc bằng thì thay, yếu hơn thì bỏ qua
}
