using UnityEngine;

/// <summary>Chỗ đuôi nằm trên sàn: gốc ở mép vòng thân, chỉ vào trong.</summary>
public struct Tail_Placement
{
    public Vector3 origin;
    public Vector3 direction;
    public float length;

    /// <summary>Khoảng cách ngang từ p tới trục đuôi (dương = bên phải hướng đuôi).</summary>
    public float Side(Vector3 p) => Vector3.Dot(p - origin, new Vector3(direction.z, 0f, -direction.x));

    /// <summary>Quãng dọc theo đuôi, 0 = gốc.</summary>
    public float Along(Vector3 p) => Vector3.Dot(p - origin, direction);
}

/// <summary>Phép tính vị trí của trận Sơn Lâm Thiên Vương. Mọi điểm tính theo tâm sàn (0,0,0), góc 0 = +X, 90 = +Z.</summary>
public static class Serpent_Geometry
{
    public static Vector3 OnCircle(float angle, float radius)
    {
        float a = angle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
    }

    public static float AngleOf(Vector3 p) => Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;

    /// <summary>Quãng từ một điểm trong vòng tới mép vòng theo hướng cho trước.</summary>
    public static float ExitDistance(Vector3 from, Vector3 direction, float radius)
    {
        float b = from.x * direction.x + from.z * direction.z;
        float c = from.x * from.x + from.z * from.z - radius * radius;
        return -b + Mathf.Sqrt(Mathf.Max(0f, b * b - c));
    }

    /// <summary>
    /// Chọn chỗ hạ đuôi để dồn Player vào phần sàn NHỎ: đuôi nằm lệch tâm về phía Player, cách Player một quãng để còn kịp né,
    /// luôn chừa lối ở chóp đuôi. avoidAngle: phía đầu rắn đang đứng (đuôi không mọc ra từ đó).
    /// </summary>
    public static Tail_Placement PickTail(Vector3 player, float radius, float gap, float offset, float avoidAngle, float previousAngle)
    {
        player.y = 0f;
        var best = new Tail_Placement();
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < 24; i++)
        {
            float angle = i * 15f;
            Vector3 origin = OnCircle(angle, radius);
            for (int side = -1; side <= 1; side += 2)
            {
                // Trục đuôi cách tâm đúng "offset": hướng = về tâm, xoay đi một góc.
                float tilt = Mathf.Asin(Mathf.Clamp(offset / radius, 0f, 0.95f)) * side;
                Vector3 inward = -origin / radius;
                float cos = Mathf.Cos(tilt), sin = Mathf.Sin(tilt);
                var direction = new Vector3(inward.x * cos - inward.z * sin, 0f, inward.x * sin + inward.z * cos);
                var p = new Tail_Placement { origin = origin, direction = direction };
                p.length = ExitDistance(origin + direction * 0.01f, direction, radius) - gap;

                float centre = p.Side(Vector3.zero), mine = p.Side(player), distance = Mathf.Abs(mine);
                float score = centre * mine < 0f ? 4f : 0f;       // Player ở bên không chứa tâm = phần nhỏ
                score -= Mathf.Abs(distance - 2.4f) * 0.8f;       // sát người nhưng không đè ngay lên đầu
                score -= Mathf.Abs(Mathf.DeltaAngle(angle, avoidAngle)) < 40f ? 3f : 0f;
                score -= Mathf.Abs(Mathf.DeltaAngle(angle, previousAngle)) < 30f ? 2f : 0f;
                score += Random.value;
                if (score <= bestScore) continue;
                bestScore = score;
                best = p;
            }
        }
        return best;
    }
}
