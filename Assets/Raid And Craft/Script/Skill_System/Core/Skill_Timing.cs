using System;
using UnityEngine;

/// <summary>
/// Thời gian và khoá của các giai đoạn thi triển (trường con của Skill_Data.timing).
/// Mặc định mọi thời gian = 0 nên skill cũ chạy tức thời y như trước, không phải cấu hình lại.
/// </summary>
[Serializable]
public class Skill_Timing
{
    [Header("Thời gian")]
    [Tooltip("Gồng (giây) từ lúc bấm tới lúc hiệu ứng chạy. 0 = chạy ngay.")]
    [Min(0f)] public float windupTime;

    [Tooltip("Bật: hiệu ứng chạy khi animation gửi Animation Event 'Skill_Fire' (khớp đúng khoảnh khắc vung kiếm). " +
             "Windup Time lúc này là thời gian chờ tối đa; hết giờ mà chưa có event thì vẫn chạy. Cần Skill_Animation_Driver.")]
    public bool fireOnAnimationEvent;

    [Tooltip("Khựng lại (giây) sau khi hiệu ứng chạy xong (và sau khi kéo dài xong nếu có).")]
    [Min(0f)] public float recoveryTime;

    [Tooltip("Bật: Windup và Recovery rút ngắn theo ActionSpeed (ActionSpeed 2 = nhanh gấp đôi; gốc = 1).")]
    public bool scaleWithActionSpeed = true;

    [Header("Khoá theo giai đoạn")]
    public Skill_Lock windupLock = Skill_Lock.Movement | Skill_Lock.Rotation | Skill_Lock.Casting;
    [Tooltip("Giai đoạn kéo dài (Channeling). Bỏ 'Movement' nếu muốn vừa đi vừa dùng; bỏ 'Casting' nếu cho phép bấm skill khác để huỷ.")]
    public Skill_Lock channelLock = Skill_Lock.Movement | Skill_Lock.Rotation | Skill_Lock.Casting;
    public Skill_Lock recoveryLock = Skill_Lock.Movement | Skill_Lock.Casting;

    [Header("Di chuyển khi thi triển")]
    [Tooltip("Bật: Player/Enemy vẫn di chuyển được trong MỌI giai đoạn của skill này (bỏ qua khoá 'Movement' ở trên). " +
             "Khoá Rotation/Casting vẫn giữ nguyên.")]
    public bool allowMovement;

    [Tooltip("% giảm tốc độ di chuyển khi vừa di chuyển vừa thi triển skill này (30 = chậm 30%). Chỉ dùng khi Allow Movement bật.")]
    [Range(0f, 100f)] public float movementSpeedPenalty = 30f;

    [Tooltip("Chỉ Player, chỉ khi Allow Movement bật: trong lúc Channeling, Player TỰ ĐI theo con trỏ chuột khi con trỏ ra ngoài " +
             "vùng Follow Dead Zone (không cần click). Con trỏ trong vùng = đứng yên kênh.\n" +
             "Tắt (mặc định): kiểu Click Point, click chuột trái/phải để đặt điểm đến cố định, chuột rảnh để ngắm (đi lùi, đi ngang được).")]
    public bool followCursorWhileChanneling;

    [Tooltip("Bán kính (m) quanh Player mà con trỏ nằm trong đó thì Player đứng yên.")]
    [Min(0f)] public float followDeadZone = 2.5f;

    [Tooltip("Quãng (m) ngoài Dead Zone để tốc độ tăng dần từ 0 lên tối đa (mượt hơn khi con trỏ vừa ra khỏi vùng). 0 = chạy hết tốc ngay.")]
    [Min(0f)] public float followRampDistance = 1.5f;

    [Header("Ngắt")]
    [Tooltip("Cho phép bị ngắt bởi hiệu ứng bên ngoài (choáng, đẩy lùi...) qua Skill_Caster.TryInterrupt(). " +
             "Chết và đổi skill luôn ngắt được, bất kể ô này.")]
    public bool interruptible = true;
}
