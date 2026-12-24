using UnityEngine;

/// <summary>Giữ hiệu ứng thời tiết (mưa) luôn nằm trên vùng camera đang nhìn. Particle dùng Simulation Space = World nên hạt đã rơi không bị kéo theo.</summary>
[DisallowMultipleComponent]
public class Env_Camera_Follow_FX : MonoBehaviour
{
    [Tooltip("Khoảng cách từ camera tới điểm đang nhìn (m), đo theo hướng camera.")]
    [SerializeField] private float focusDistance = 14f;
    [Tooltip("Độ cao phát hạt so với điểm đang nhìn (m).")]
    [SerializeField] private float height = 10f;

    private Transform cam;

    private void LateUpdate()
    {
        if (cam == null)
        {
            Camera main = Camera.main;
            if (main == null) return;
            cam = main.transform;
        }
        transform.position = cam.position + cam.forward * focusDistance + Vector3.up * height;
    }
}
