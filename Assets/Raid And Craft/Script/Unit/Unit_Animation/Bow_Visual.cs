using UnityEngine;

/// <summary>
/// Cung trên tay: dây bám tay phải lúc kéo, cánh cung cong theo dây, mũi tên hiện / ẩn và xoay từ ống tên lên cung,
/// ống tên không cắm xuống đất khi nhân vật ngã. Đặt CÙNG GameObject với Animator.
/// Đọc ba curve có sẵn trong clip Bow (tool Build Controller tự thêm tham số):
///   Bow_String_Hold  1 = dây bám tay phải, 0 = dây thả
///   Bow_Arrow        1 = có mũi tên trên tay
///   Bow_Arrow_Aim    0 = mũi tên nằm dọc ống tên, 1 = hướng về cung
/// Weapon_Animation_Switcher bật / tắt model cung (bowModel); tắt thì script này không làm gì ngoài ẩn mũi tên.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)] // sau các script chỉnh tư thế khác trong LateUpdate
[RequireComponent(typeof(Animator))]
public class Bow_Visual : MonoBehaviour
{
    public const string HoldParameter = "Bow_String_Hold";
    public const string ArrowParameter = "Bow_Arrow";
    public const string AimParameter = "Bow_Arrow_Aim";

    [Header("Cung (con của bàn tay trái)")]
    [SerializeField] private GameObject bowModel;
    [SerializeField] private Transform bow;
    [SerializeField] private Transform limbUp;
    [SerializeField] private Transform limbDown;
    [SerializeField] private Transform stringBone;
    [Tooltip("Chỗ mũi tên tì lên cung.")]
    [SerializeField] private Transform arrowRest;

    [Header("Tay phải")]
    [Tooltip("Điểm kẹp dây / đuôi tên trong bàn tay phải.")]
    [SerializeField] private Transform nock;
    [SerializeField] private Transform arrow;

    [Header("Ống tên (con của hông)")]
    [SerializeField] private Transform quiver;
    [SerializeField] private Transform quiverBottom;
    [Tooltip("Mặt đất cao hơn gốc model bao nhiêu (m).")]
    [SerializeField] private float groundOffset = 0.05f;

    [Header("Độ cong")]
    [Tooltip("Cánh cung cong bao nhiêu radian cho mỗi mét kéo dây.")]
    [SerializeField] private float flexPerMeter = 1.08f;
    [Tooltip("Tay ở xa cung hơn mức này (m) thì coi như không giữ dây (tránh dây bị kéo dài lúc chuyển động tác).")]
    [SerializeField] private float maxDraw = 0.85f;

    private static readonly int HoldHash = Animator.StringToHash(HoldParameter);
    private static readonly int ArrowHash = Animator.StringToHash(ArrowParameter);
    private static readonly int AimHash = Animator.StringToHash(AimParameter);

    private Animator animator;
    private RuntimeAnimatorController cachedController;
    private bool hasParameters;

    private Vector3 stringRest, limbUpAxis, limbDownAxis, arrowAxis, quiverRestPosition;
    private Quaternion limbUpRest, limbDownRest, quiverRestRotation;
    private float braceDistance;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (!IsComplete()) return;

        stringRest = stringBone.localPosition;
        limbUpRest = limbUp.localRotation;
        limbDownRest = limbDown.localRotation;
        braceDistance = Vector3.Distance(bow.position, stringBone.position);

        // Trục uốn trong hệ của cung: đầu cánh ngả về phía dây.
        limbUpAxis = Vector3.Cross(limbUp.localPosition, stringRest).normalized;
        limbDownAxis = Vector3.Cross(limbDown.localPosition, stringRest).normalized;

        // Mũi tên dài theo một trục của mesh, đuôi ở gốc.
        Vector3 c = arrow.GetComponent<MeshFilter>().sharedMesh.bounds.center;
        Vector3 a = new Vector3(Mathf.Abs(c.x), Mathf.Abs(c.y), Mathf.Abs(c.z));
        arrowAxis = a.x > a.y && a.x > a.z ? new Vector3(Mathf.Sign(c.x), 0f, 0f)
            : a.y > a.z ? new Vector3(0f, Mathf.Sign(c.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(c.z));

        if (quiver != null)
        {
            quiverRestPosition = quiver.localPosition;
            quiverRestRotation = quiver.localRotation;
        }
    }

    private bool IsComplete() =>
        bowModel != null && bow != null && limbUp != null && limbDown != null && stringBone != null &&
        arrowRest != null && nock != null && arrow != null;

    private void LateUpdate()
    {
        if (!IsComplete()) return;

        if (!bowModel.activeInHierarchy || !HasParameters())
        {
            if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false);
            return;
        }

        UpdateString(animator.GetFloat(HoldHash) > 0.5f);
        UpdateArrow(animator.GetFloat(ArrowHash) > 0.5f, animator.GetFloat(AimHash));
        KeepQuiverAboveGround();
    }

    private void UpdateString(bool hold)
    {
        stringBone.localPosition = stringRest;
        float flex = 0f;
        if (hold)
        {
            float draw = Vector3.Distance(nock.position, bow.position);
            if (draw <= maxDraw)
            {
                stringBone.position = nock.position;
                flex = Mathf.Max(0f, draw - braceDistance) * flexPerMeter * Mathf.Rad2Deg;
            }
        }
        limbUp.localRotation = Quaternion.AngleAxis(flex, limbUpAxis) * limbUpRest;
        limbDown.localRotation = Quaternion.AngleAxis(flex, limbDownAxis) * limbDownRest;
    }

    private void UpdateArrow(bool visible, float aim)
    {
        if (arrow.gameObject.activeSelf != visible) arrow.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 toBow = (arrowRest.position - nock.position).normalized;
        Vector3 direction = toBow;
        if (quiverBottom != null && aim < 1f)
            direction = Vector3.Slerp((quiverBottom.position - nock.position).normalized, toBow, Mathf.Clamp01(aim));

        arrow.position = nock.position;
        arrow.rotation = Quaternion.FromToRotation(arrow.rotation * arrowAxis, direction) * arrow.rotation;
    }

    // Ngã xuống: miệng ống nằm trên đất, đáy ống ngả lên vừa chạm đất.
    private void KeepQuiverAboveGround()
    {
        if (quiver == null || quiverBottom == null || !quiver.gameObject.activeInHierarchy) return;
        quiver.localPosition = quiverRestPosition;
        quiver.localRotation = quiverRestRotation;

        float ground = transform.position.y + groundOffset;
        Vector3 mouth = quiver.position;
        if (mouth.y < ground)
        {
            mouth.y = ground;
            quiver.position = mouth;
        }

        Vector3 body = quiverBottom.position - mouth;
        float lowest = ground - mouth.y; // <= 0
        if (body.y >= lowest) return;

        float length = body.magnitude;
        Vector3 flat = new Vector3(body.x, 0f, body.z);
        if (flat.sqrMagnitude < 0.0001f) flat = -transform.forward;
        float y = Mathf.Max(lowest, -length);
        Vector3 target = flat.normalized * Mathf.Sqrt(Mathf.Max(0f, length * length - y * y)) + Vector3.up * y;
        quiver.rotation = Quaternion.FromToRotation(body, target) * quiver.rotation;
    }

    private bool HasParameters()
    {
        if (animator.runtimeAnimatorController == cachedController) return hasParameters;
        cachedController = animator.runtimeAnimatorController;
        hasParameters = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.nameHash == HoldHash) hasParameters = true;
        return hasParameters;
    }
}
