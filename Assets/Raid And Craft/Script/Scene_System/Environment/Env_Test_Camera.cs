using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Camera góc ARPG cho scene thử môi trường. WASD di chuyển, cuộn chuột zoom, T = tự chạy vòng quanh map (đo FPS ổn định).
/// </summary>
public class Env_Test_Camera : MonoBehaviour
{
    public Vector3 pivot = Vector3.zero;
    [Range(30f, 80f)] public float pitch = 55f;
    public float yaw = 45f;
    public float distance = 16f;
    public Vector2 distanceRange = new Vector2(8f, 30f);
    public float moveSpeed = 8f;
    public float tourRadius = 7f;
    public float tourSpeed = 0.15f;
    public bool autoTour = true;

    private float tourT;

    private void LateUpdate()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (kb != null)
        {
            if (kb.tKey.wasPressedThisFrame) autoTour = !autoTour;
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += fwd;
            if (kb.sKey.isPressed) move -= fwd;
            if (kb.dKey.isPressed) move += right;
            if (kb.aKey.isPressed) move -= right;
            if (move.sqrMagnitude > 0f) { autoTour = false; pivot += move.normalized * moveSpeed * Time.deltaTime; }
        }
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1.5f, distanceRange.x, distanceRange.y);
        }

        if (autoTour)
        {
            tourT += Time.deltaTime * tourSpeed;
            pivot = new Vector3(Mathf.Cos(tourT) * tourRadius, 0f, Mathf.Sin(tourT * 1.3f) * tourRadius);
        }

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(pivot - rot * Vector3.forward * distance, rot);
    }
}
