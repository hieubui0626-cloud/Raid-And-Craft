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

    [Tooltip("Kiểu đi theo con trỏ khi Follow Cursor While Channeling bật:\n" +
             "Destination Ramp (cũ): con trỏ như điểm đến, Dead Zone lớn + tăng tốc dần theo khoảng cách.\n" +
             "Direction Leash (mới): con trỏ chỉ là HƯỚNG (dây dắt). Player luôn đi hết tốc theo hướng Player -> con trỏ, " +
             "không bao giờ 'tới nơi'; chỉ dừng khi con trỏ nằm trong Leash Dead Zone nhỏ.\n" +
             "Cursor Anchor (mới): lúc bắt đầu kênh, vị trí chuột trên màn hình thành ĐIỂM NEO. Hướng đi = hướng chuột lệch khỏi điểm neo " +
             "(kéo chuột lùi = đi lùi, kéo ngang = đi ngang), mặt LUÔN nhìn con trỏ. Tốc độ lấy từ Player.\n" +
             "Mouse Drag (mới): Player đi theo CHUYỂN ĐỘNG của chuột (vị trí chuột so với khung trước): rê chuột hướng nào đi hướng đó, " +
             "chuột đứng yên = dừng. Mặt luôn nhìn con trỏ (đi lùi/ngang được). Rê nhanh = đi nhanh, tối đa = tốc độ Player.")]
    public Follow_Cursor_Mode followMode = Follow_Cursor_Mode.Destination_Ramp;

    [Tooltip("Direction Leash: bán kính (m) quanh Player, con trỏ nằm trong đó thì đứng yên (tránh xoay giật khi chuột đè lên Player).")]
    [Min(0f)] public float leashDeadZone = 0.5f;

    [Tooltip("Direction Leash: tốc độ bẻ hướng (độ/giây). 0 = đổi hướng tức thì. ~540-900 cho cảm giác 'lái' mượt.")]
    [Min(0f)] public float leashTurnSpeed = 720f;

    [Tooltip("Direction Leash: nhân thêm vào tốc độ (đã trừ Movement Speed Penalty). 1 = giữ nguyên.")]
    [Min(0f)] public float leashSpeedMultiplier = 1f;

    [Tooltip("Cursor Anchor: chuột lệch khỏi điểm neo dưới mức này (pixel, theo màn hình 1080p) thì đứng yên.")]
    [Min(0f)] public float anchorDeadZonePixels = 15f;

    [Tooltip("Cursor Anchor: chuột lệch xa hơn mức này (pixel 1080p) thì điểm neo bị kéo theo chuột, " +
             "nên đổi hướng chỉ cần lệch chuột một đoạn ngắn về phía muốn đi.")]
    [Min(1f)] public float anchorMaxRadiusPixels = 120f;

    [Tooltip("Cursor Anchor: tốc độ (pixel/giây) điểm neo tự trôi về chỗ chuột. 0 = neo đứng yên (giữ chuột lệch = đi mãi). " +
             ">0 = dừng chuột một lúc thì Player tự dừng.")]
    [Min(0f)] public float anchorRecenterSpeed = 0f;

    [Tooltip("Mouse Drag: tốc độ rê chuột (pixel/giây, 1080p) để Player đạt tốc độ tối đa. Rê chậm hơn = đi chậm hơn.")]
    [Min(1f)] public float dragFullSpeedPixels = 500f;

    [Tooltip("Mouse Drag: rê chậm hơn mức này (pixel/giây, 1080p) coi như chuột đứng yên => dừng.")]
    [Min(0f)] public float dragDeadPixels = 40f;

    [Tooltip("Mouse Drag: thời gian làm mượt chuyển động chuột (giây). Lớn = mượt, trễ hơn; 0 = thô.")]
    [Min(0f)] public float dragSmoothing = 0.08f;

    [Header("Ngắt")]
    [Tooltip("Cho phép bị ngắt bởi hiệu ứng bên ngoài (choáng, đẩy lùi...) qua Skill_Caster.TryInterrupt(). " +
             "Chết và đổi skill luôn ngắt được, bất kể ô này.")]
    public bool interruptible = true;
}

/// <summary>Kiểu đi theo con trỏ khi Channeling (Skill_Timing.followMode).</summary>
public enum Follow_Cursor_Mode
{
    Destination_Ramp = 0,
    Direction_Leash = 1,
    Cursor_Anchor = 2,
    Mouse_Drag = 3,
}
