using UnityEngine;

/// <summary>
/// Hướng quét của một đòn cận chiến (Arc Sweep, thử nghiệm). Damage_Effect hỏi ở đây lúc ra đòn.
///   Line: đoạn thẳng Start → End trong hệ toạ độ nhân vật (X trái/phải -1..1, Y gần/xa 0..1 theo tầm đánh).
///         Lấy từ dòng Action của Unit_Animation_Set (Use Sweep Path), lật X khi Mirror hoặc biến thể B.
///   Không có Set / không bật: dùng Sweep Order của Skill_Delivery như trước.
/// </summary>
public struct Melee_Sweep_Path
{
    public float duration;
    /// <summary>Chờ bao lâu (giây, trước Action Speed) từ lúc ra đòn tới lúc bắt đầu quét: khớp đoạn vung tay của clip.</summary>
    public float delay;
    public bool useLine;
    public Vector2 start;
    public Vector2 end;
    public Melee_Sweep_Order order;

    public static Melee_Sweep_Path Resolve(Skill_Context context, Skill_Delivery d)
    {
        var path = new Melee_Sweep_Path { duration = d.sweepDuration, order = d.sweepOrder };
        if (context.IsTriggered) return path; // cast do Influ kích hoạt: không có animation riêng

        Skill_Animation_Driver driver = context.Caster.GetComponentInChildren<Skill_Animation_Driver>();
        Unit_Animation_Set set = driver != null ? driver.AnimationSet : null;
        if (set == null) return path;

        Unit_Action_Clip action = set.FindAction(context.Caster.ResolveAnimation(context.Skill));
        if (action == null) return path;

        // Thời gian của dòn Action tính theo clip: chia Base Speed giống state trong Animator.
        float clipSpeed = Mathf.Max(0.05f, action.baseSpeed);
        if (action.sweepDuration > 0f) path.duration = action.sweepDuration / clipSpeed;
        path.delay = action.sweepDelay / clipSpeed;

        bool flip = action.mirror ^ (action.alternate && driver.CurrentVariant == 1);
        if (action.useSweepPath)
        {
            path.useLine = true;
            path.start = action.sweepStart;
            path.end = action.sweepEnd;
            if (flip)
            {
                path.start.x = -path.start.x;
                path.end.x = -path.end.x;
            }
        }
        else if (flip)
        {
            if (path.order == Melee_Sweep_Order.Left_To_Right) path.order = Melee_Sweep_Order.Right_To_Left;
            else if (path.order == Melee_Sweep_Order.Right_To_Left) path.order = Melee_Sweep_Order.Left_To_Right;
        }
        return path;
    }

    /// <summary>Tiến độ quét (0..1) lúc cạnh quét đi qua vị trí cục bộ (x trái/phải, y gần/xa, đã chia tầm đánh).</summary>
    public float LineProgress(Vector2 local)
    {
        Vector2 ab = end - start;
        float len2 = ab.sqrMagnitude;
        if (len2 < 0.0001f) return 0f;
        return Mathf.Clamp01(Vector2.Dot(local - start, ab) / len2);
    }
}
