using UnityEngine;

/// <summary>
/// Vùng an toàn trong Scene không phải Town (ví dụ trại nghỉ giữa map). Cần Collider bật Is Trigger;
/// Player (có Player_Save) đứng trong vùng thì dùng được Craft/Forge (phím N) và Stash như ở Town.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Safe_Zone : MonoBehaviour
{
    private bool playerInside;

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (playerInside || other.GetComponentInParent<Player_Save>() == null) return;
        playerInside = true;
        Safe_Area.Enter();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!playerInside || other.GetComponentInParent<Player_Save>() == null) return;
        playerInside = false;
        Safe_Area.Exit();
    }

    private void OnDisable()
    {
        if (!playerInside) return;
        playerInside = false;
        Safe_Area.Exit();
    }
}
