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
    private PlayerController pc;
    private bool isActive = false;
    private bool isPriority = false; 
    private bool wasGrapplingActive = false;
    private bool wasSwingingActive = false;
    private static List<HookTracker> allTrackers = new List<HookTracker>();
    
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
            cam = camComponent?.transform;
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
            return;
        
        float radiusSqr = activationRadius * activationRadius;
        isActive = (transform.position - player.position).sqrMagnitude <= radiusSqr;

        if (isActive && camComponent != null)
        {
            Vector3 viewportPoint = camComponent.WorldToViewportPoint(transform.position);
            bool onScreen = viewportPoint.z > 0 && viewportPoint.x >= 0 && viewportPoint.x <= 1 && viewportPoint.y >= 0 && viewportPoint.y <= 1;

            if (!onScreen)
            {
                isActive = false;
            }
            else
            {
                Vector3 dirToTarget = transform.position - cam.position;
                float distSqr = dirToTarget.sqrMagnitude;
                if (distSqr > 0.01f)
                {
                    float dist = Mathf.Sqrt(distSqr);
                    if (Physics.Raycast(cam.position, dirToTarget / dist, out RaycastHit hit, dist - 0.1f))
                    {
                        if (hit.transform != player && !hit.transform.IsChildOf(player))
                        {
                            isActive = false;
                        }
                    }
                }
            }
        }

        if (IsAnyHookActive())
        {
            if (hookTarget.activeSelf) hookTarget.SetActive(false);
            isPriority = false;
            return;
        }

        UpdatePriority();

        if (hookTarget.activeSelf != isPriority)
        {
            hookTarget.SetActive(isPriority);
        }
    }
    
    private bool IsAnyHookActive()
    {
        if (pc != null)
        {
            return pc.isGrappling || pc.isSwinging;
        }
        return false;
    }
    
    private void UpdatePriority()
    {
        if (cam == null || !isActive)
        {
            isPriority = false;
            return;
        }
        
        List<HookTracker> activeTrackers = new List<HookTracker>();
        foreach (var tracker in allTrackers)
        {
            if (tracker != null && tracker.isActive)
            {
                activeTrackers.Add(tracker);
            }
        }
        
        if (activeTrackers.Count == 0)
        {
            isPriority = false;
            return;
        }
        
        HookTracker bestTracker = null;
        float bestDot = -1f; 
        
        foreach (var tracker in activeTrackers)
        {
            Vector3 dirToTarget = (tracker.transform.position - cam.position).normalized;
            float dot = Vector3.Dot(cam.forward, dirToTarget);
            
            if (dot > bestDot)
            {
                bestDot = dot;
                bestTracker = tracker;
            }
        }
        
        isPriority = (bestTracker == this);
    }
    
    private void LateUpdate()
    {
        if (isPriority && hookTarget != null)
        {
            OverrideHookPoints();
            ForceHookFunctionality();
        }
    }
    
    private void OverrideHookPoints()
    {
        Vector3 targetPosition = hookTarget.transform.position;
        
        if (pc != null)
        {
            if (pc.isGrappling)
            {
                pc.SetGrapplePoint(targetPosition);
            }
            else if (pc.isSwinging)
            {
                pc.SetSwingPoint(targetPosition);
            }
        }
    }
    
    private void ForceHookFunctionality()
    {
        if (pc != null)
        {
            bool isGrappling = pc.isGrappling;
            if (isGrappling && !wasGrapplingActive)
            {
                pc.ForceActivatePulling();
                pc.activeGrappling = true;
            }
            wasGrapplingActive = isGrappling;

            bool isSwinging = pc.isSwinging;
            if (isSwinging && !wasSwingingActive)
            {
                pc.ForceActivateSwinging();
                pc.activeGrappling = true;
            }
            wasSwingingActive = isSwinging;
        }
    }
    
    public static HookTracker GetPriorityTracker()
    {
        foreach (var tracker in allTrackers)
        {
            if (tracker != null && tracker.isPriority && tracker.isActive)
                return tracker;
        }
        return null;
    }

    public Vector3 GetTargetPosition()
    {
        return hookTarget != null ? hookTarget.transform.position : transform.position;
    }

}
