using UnityEngine;

/// <summary>
/// Rương Stash đặt trong Town (cần Collider để bấm trúng). Click chuột trái: Player đi tới, đủ gần thì mở Stash_Panel.
/// </summary>
[DisallowMultipleComponent]
public class Stash_Object : MonoBehaviour, IWorld_Interactable
{
    [Tooltip("Khoảng cách (mét) tối đa để mở Stash. Đi xa hơn (cộng thêm một chút) thì panel tự đóng.")]
    [SerializeField, Min(0.5f)] private float interactRange = 2.5f;

    public Vector3 Position => transform.position;
    public float InteractRange => interactRange;

    public void Interact(World_Item_Picker interactor)
    {
        if (interactor == null) return;

        Stash_Panel panel = Stash_Panel.Instance;
        if (panel == null)
        {
            Debug.LogWarning($"[{nameof(Stash_Object)}] Scene chưa có Stash_Panel (gắn lên Canvas, gán Stash Panel).", this);
            return;
        }

        panel.Open(this, interactor.transform);
    }
}
