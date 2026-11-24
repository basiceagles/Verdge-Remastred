using UnityEngine;

/// <summary>
/// A trigger volume in which the player is safe from Rush. Add to a GameObject
/// with a Collider set to Is Trigger.
/// </summary>
[DisallowMultipleComponent]
public class SafeZone : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            RushEnemy.PlayerInSafeZone = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            RushEnemy.PlayerInSafeZone = false;
        }
    }
}
