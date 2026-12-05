using System.Collections.Generic;
using UnityEngine;

public class HookTracker : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float activationRadius = 10f;
    [SerializeField] private GameObject hookTarget;

    private Transform player;
    private Transform cam;
    private Camera camComponent;
    // Grapple and swing both live in PlayerController (section 4. HOOK & ROPE SYSTEMS).
    private PlayerController pc;
    private bool isActive = false;
    private bool isPriority = false;
    private bool wasGrapplingActive = false;
    private bool wasSwingingActive = false;
    private static readonly List<HookTracker> allTrackers = new List<HookTracker>();

    private void Awake()
    {
        if (!allTrackers.Contains(this))
        {
            allTrackers.Add(this);
        }
    }

    private void OnDestroy()
    {
        allTrackers.Remove(this);
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            camComponent = Camera.main;
            cam = camComponent != null ? camComponent.transform : null;
            pc = playerObj.GetComponent<PlayerController>();
        }
        if (hookTarget != null)
        {
            hookTarget.SetActive(false);
        }
    }

    private void Update()
    {
        if (player == null || hookTarget == null)
        {
            return;
        }

        isActive = (transform.position - player.position).sqrMagnitude <= activationRadius * activationRadius
            && IsVisibleFromCamera();

        if (IsAnyHookActive())
        {
            isPriority = false;
        }
        else
        {
            UpdatePriority();
        }

        if (hookTarget.activeSelf != isPriority)
        {
            hookTarget.SetActive(isPriority);
        }
    }

    // On screen and not hidden behind level geometry. Triggers, the player and the
    // hook's own colliders never block the view: the hook's trigger box used to be hit
    // by this ray, so the point was never shown.
    private bool IsVisibleFromCamera()
    {
        if (camComponent == null || cam == null)
        {
            return false;
        }

        Vector3 viewportPoint = camComponent.WorldToViewportPoint(transform.position);
        bool onScreen = viewportPoint.z > 0 && viewportPoint.x >= 0 && viewportPoint.x <= 1 && viewportPoint.y >= 0 && viewportPoint.y <= 1;
        if (!onScreen)
        {
            return false;
        }

        Vector3 dirToTarget = transform.position - cam.position;
        float dist = dirToTarget.magnitude;
        if (dist <= 0.1f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(cam.position, dirToTarget / dist, dist - 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (!hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(transform))
            {
                return false;
            }
        }
        return true;
    }

    private bool IsAnyHookActive()
    {
        return pc != null && (pc.IsGrapplingActive() || pc.IsSwinging());
    }

    private void UpdatePriority()
    {
        if (cam == null || !isActive)
        {
            isPriority = false;
            return;
        }

        HookTracker bestTracker = null;
        float bestDot = -1f;
        foreach (HookTracker tracker in allTrackers)
        {
            if (tracker == null || !tracker.isActive)
            {
                continue;
            }

            float dot = Vector3.Dot(cam.forward, (tracker.transform.position - cam.position).normalized);
            if (dot > bestDot)
            {
                bestDot = dot;
                bestTracker = tracker;
            }
        }

        isPriority = bestTracker == this;
    }

    private void LateUpdate()
    {
        if (!isPriority || hookTarget == null || pc == null)
        {
            return;
        }

        OverrideHookPoints();
        ForceHookFunctionality();
    }

    private void OverrideHookPoints()
    {
        Vector3 targetPosition = hookTarget.transform.position;
        if (pc.IsGrapplingActive())
        {
            pc.SetGrapplePoint(targetPosition);
        }
        if (pc.IsSwinging())
        {
            pc.SetSwingPoint(targetPosition);
        }
    }

    private void ForceHookFunctionality()
    {
        bool isGrappling = pc.IsGrapplingActive();
        if (isGrappling && !wasGrapplingActive)
        {
            pc.ForceActivatePulling();
        }
        wasGrapplingActive = isGrappling;

        bool isSwinging = pc.IsSwinging();
        if (isSwinging && !wasSwingingActive)
        {
            pc.ForceActivateSwinging();
        }
        wasSwingingActive = isSwinging;
    }

    public static HookTracker GetPriorityTracker()
    {
        foreach (HookTracker tracker in allTrackers)
        {
            if (tracker != null && tracker.isPriority && tracker.isActive)
            {
                return tracker;
            }
        }
        return null;
    }

    public Vector3 GetTargetPosition()
    {
        return hookTarget != null ? hookTarget.transform.position : transform.position;
    }
}
