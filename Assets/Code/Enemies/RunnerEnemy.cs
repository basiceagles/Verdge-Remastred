using System.Collections.Generic;
using UnityEngine;

public class RunnerEnemy : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 3f;
    public float searchRadius = 5f;
    public string waypointTag = "Waypoint";
    public string endWaypointName = "WaypointEnd";

    [Header("Debug")]
    public bool showGizmos = true;
    public Color gizmoColor = Color.red;

    public Transform currentWaypoint;
    public Transform previousWaypoint;
    public bool isMoving = false;

    private List<Transform> visitedWaypoints = new List<Transform>();

    void Start()
    {
        Invoke(nameof(FindNextWaypoint), 0.1f);
    }

    void Update()
    {
        if (currentWaypoint != null && isMoving)
        {
            MoveTowardsWaypoint();
        }
    }

    void FindNextWaypoint()
    {
        Collider[] collidersInRange = Physics.OverlapSphere(transform.position, searchRadius);
        Transform closestWaypoint = null;
        float closestDistance = Mathf.Infinity;

        foreach (Collider collider in collidersInRange)
        {
            if (collider.CompareTag(waypointTag))
            {
                Transform waypoint = collider.transform;
                float distance = Vector3.Distance(transform.position, waypoint.position);

                if (waypoint == currentWaypoint || waypoint == previousWaypoint)
                    continue;

                if (visitedWaypoints.Contains(waypoint))
                    continue;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestWaypoint = waypoint;
                }
            }
        }

        if (closestWaypoint != null)
        {
            if (currentWaypoint != null)
            {
                previousWaypoint = currentWaypoint;
                visitedWaypoints.Add(previousWaypoint);
            }

            currentWaypoint = closestWaypoint;
            isMoving = true;
            Debug.Log("Moving to waypoint: " + currentWaypoint.name);
        }
        else
        {
            Debug.LogWarning("No waypoints found in radius!");
            isMoving = false;
        }
    }

    void MoveTowardsWaypoint()
    {
        Vector3 direction = (currentWaypoint.position - transform.position).normalized;
        transform.position += direction * moveSpeed * Time.deltaTime;

        if (direction != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 5f);
        }

        float distanceToWaypoint = Vector3.Distance(transform.position, currentWaypoint.position);
        if (distanceToWaypoint < 0.5f)
        {
            OnReachedWaypoint();
        }
    }

    void OnReachedWaypoint()
    {
        Debug.Log("Reached waypoint: " + currentWaypoint.name);

        if (currentWaypoint.name == endWaypointName)
        {
            DestroyEnemy();
        }
        else
        {
            FindNextWaypoint();
        }
    }

    void DestroyEnemy()
    {
        Debug.Log("Reached end waypoint. Destroying enemy.");
        Destroy(gameObject);
    }

    public void SetWaypoint(Transform waypoint)
    {
        if (currentWaypoint != null)
        {
            previousWaypoint = currentWaypoint;
            visitedWaypoints.Add(previousWaypoint);
        }
        currentWaypoint = waypoint;
        isMoving = true;
    }

    public void ClearVisitedWaypoints()
    {
        visitedWaypoints.Clear();
        previousWaypoint = null;
    }

    void OnDrawGizmos()
    {
        if (!showGizmos) return;

        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, searchRadius);

        if (currentWaypoint != null && isMoving)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, currentWaypoint.position);
        }

        if (previousWaypoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, previousWaypoint.position);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;

        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.3f);
        Gizmos.DrawSphere(transform.position, searchRadius);

        Gizmos.color = Color.red;
        foreach (Transform visited in visitedWaypoints)
        {
            if (visited != null)
            {
                Gizmos.DrawWireCube(visited.position, Vector3.one * 0.3f);
            }
        }
    }
}
