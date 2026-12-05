using System.Collections.Generic;
using UnityEngine;

public class Ladder : MonoBehaviour
{
    [Header("Climb")]
    [SerializeField, Min(0f)] private float climbUpSpeed = 4f;
    [SerializeField, Min(0f)] private float climbDownSpeed = 5f;
    [SerializeField, Min(0f), Tooltip("How far above the top of the ladder the feet go before the player climbs out.")]
    private float topExitMargin = 0.2f;

    [Header("Push Off")]
    [SerializeField, Min(0f), Tooltip("Push toward where the camera looks. Used on jump and when climbing out at the top.")]
    private float pushForce = 8f;
    [SerializeField, Min(0f)] private float pushUpForce = 6f;
    [SerializeField, Tooltip("Turn the sprint on right after the push and give at least sprint speed.")]
    private bool giveSprint = true;
    [SerializeField, Tooltip("After the push the player keeps at least the speed they had when grabbing the ladder.")]
    private bool keepEntrySpeed = true;
    [SerializeField, Min(0f), Tooltip("Seconds before the player can grab a ladder again after leaving one.")]
    private float regrabCooldown = 0.3f;

    // Player looks ladders up here on contact instead of calling GetComponent.
    private static readonly Dictionary<Collider, Ladder> ladders = new Dictionary<Collider, Ladder>();

    private Collider[] colliders;

    public float ClimbUpSpeed => climbUpSpeed;
    public float ClimbDownSpeed => climbDownSpeed;
    public float PushForce => pushForce;
    public float PushUpForce => pushUpForce;
    public bool GiveSprint => giveSprint;
    public bool KeepEntrySpeed => keepEntrySpeed;
    public float RegrabCooldown => regrabCooldown;

    public float TopY
    {
        get
        {
            float top = transform.position.y;
            bool found = false;
            foreach (Collider col in colliders)
            {
                if (col != null && col.enabled && !col.isTrigger)
                {
                    top = found ? Mathf.Max(top, col.bounds.max.y) : col.bounds.max.y;
                    found = true;
                }
            }
            // Feet must clear the top, otherwise the push hits the wall behind the ladder.
            return top + topExitMargin;
        }
    }

    private void Awake()
    {
        colliders = GetComponents<Collider>();
    }

    private void OnEnable()
    {
        foreach (Collider col in colliders)
        {
            if (col != null)
            {
                ladders[col] = this;
            }
        }
    }

    private void OnDisable()
    {
        foreach (Collider col in colliders)
        {
            // No null check here: a destroyed collider still has to leave the dictionary.
            if (ladders.TryGetValue(col, out Ladder owner) && owner == this)
            {
                ladders.Remove(col);
            }
        }
    }

    public static bool TryGetLadder(Collider col, out Ladder ladder)
    {
        return ladders.TryGetValue(col, out ladder) && ladder != null && ladder.isActiveAndEnabled;
    }
}
