using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Đuôi của Sơn Lâm Thiên Vương: trườn ra, giơ lên (có vùng báo trước), đập xuống rồi NẰM LẠI làm tường chắn chia đôi sàn.
/// Nằm xuống thì chặn đường (NavMeshObstacle carve) và chặn đạn (layer Obstacle). Chóp đuôi luôn chừa lối đi.
/// Boss gọi Slam / Lift; sát thương do boss tính.
/// </summary>
public class Serpent_Tail : MonoBehaviour
{
    private const int Pieces = 9;
    private const float RaisedPitch = 22f;
    private const float WallHeight = 1.8f; // cao hơn nòng súng của Player (1.5 m) để chặn được đạn

    private Transform pivot;
    private Transform visual;
    private BoxCollider wall;
    private NavMeshObstacle obstacle;
    private float halfWidth;

    public bool IsDown { get; private set; }
    public Tail_Placement Placement { get; private set; }

    public static Serpent_Tail Create(Transform parent, Material material, float width)
    {
        var go = new GameObject("Serpent_Tail") { layer = LayerMask.NameToLayer("Obstacle") };
        go.transform.SetParent(parent, false);
        var tail = go.AddComponent<Serpent_Tail>();
        tail.halfWidth = width * 0.5f;
        tail.pivot = new GameObject("Pivot").transform;
        tail.pivot.SetParent(go.transform, false);
        tail.visual = new GameObject("Visual").transform;
        tail.visual.SetParent(tail.pivot, false);
        // Dài 1 đơn vị theo Z, kéo dãn theo chiều dài thật lúc đặt.
        for (int i = 0; i < Pieces; i++)
        {
            float k = (i + 0.5f) / Pieces, w = width * Mathf.Lerp(1f, 0.35f, k);
            Serpent_Blockout.Shape(PrimitiveType.Cube, "Tail_" + i, tail.visual, new Vector3(0f, w * 0.4f, k), Vector3.zero,
                                   new Vector3(w, w * 0.8f, 1.05f / Pieces), material);
        }

        tail.wall = go.AddComponent<BoxCollider>();
        tail.obstacle = go.AddComponent<NavMeshObstacle>();
        tail.obstacle.shape = NavMeshObstacleShape.Box;
        tail.obstacle.carving = true;
        tail.obstacle.carveOnlyStationary = false;
        tail.SetWall(false);
        tail.visual.gameObject.SetActive(false);
        return tail;
    }

    private void SetWall(bool on)
    {
        wall.enabled = on;
        obstacle.enabled = on;
        IsDown = on;
    }

    /// <summary>Trườn ra và giơ lên trong raiseTime, đập xuống trong 0.16 giây. Chưa chặn đường: gọi Block sau khi đã hất người ra.</summary>
    public IEnumerator Slam(Tail_Placement placement, Vector3 center, float raiseTime)
    {
        Placement = placement;
        transform.SetPositionAndRotation(center + placement.origin, Quaternion.LookRotation(placement.direction));
        var size = new Vector3(halfWidth * 2f, WallHeight, placement.length);
        var middle = new Vector3(0f, WallHeight * 0.5f, placement.length * 0.5f);
        wall.size = size;
        wall.center = middle;
        obstacle.size = size;
        obstacle.center = middle;

        visual.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, raiseTime))
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.6f));
            Pose(placement.length * Mathf.Lerp(0.15f, 1f, k), RaisedPitch * k);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.16f)
        {
            Pose(placement.length, RaisedPitch * (1f - t * t));
            yield return null;
        }
        Pose(placement.length, 0f);
    }

    public void Block() => SetWall(true);

    public IEnumerator Lift(float time)
    {
        if (!visual.gameObject.activeSelf) yield break;
        SetWall(false);
        float length = Placement.length;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, time))
        {
            Pose(Mathf.Lerp(length, length * 0.1f, t * t), 12f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        visual.gameObject.SetActive(false);
    }

    private void Pose(float length, float pitch)
    {
        visual.localScale = new Vector3(1f, 1f, length);
        pivot.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
    }
}
