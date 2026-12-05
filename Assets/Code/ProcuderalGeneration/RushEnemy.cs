using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rush enemy that moves along a list of waypoint transforms (the generated
/// levels). Rotates to face its movement direction.
/// </summary>
public class RushEnemy : MonoBehaviour
{
    /// <summary>Fired when a Rush reaches an end waypoint and despawns.</summary>
    public static event Action OnRushReachedEnd;

    /// <summary>Set by SafeZone triggers. While true, the player cannot be killed.</summary>
    public static bool PlayerInSafeZone;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float speed = 8f;
    [SerializeField, Min(0.1f)] private float sprintSpeed = 12f;
    [SerializeField, Min(0.1f)] private float rotationSpeed = 10f;
    [SerializeField, Min(0.01f)] private float waypointReachDistance = 0.5f;

    [Header("Kill")]
    [Tooltip("Distance at which Rush kills the player.")]
    [SerializeField, Min(0.1f)] private float killRadius = 1.5f;

    [Tooltip("Lateral (left/right) distance the player must exceed to dodge Rush.")]
    [SerializeField, Min(0f)] private float dodgeThreshold = 1.5f;

    [Tooltip("Tag used to find the player.")]
    [SerializeField] private string playerTag = "Player";

    private Transform playerTransform;
    private bool killed;

    private readonly List<Transform> waypoints = new List<Transform>();
    private int currentIndex;
    private int direction = 1;
    private bool moving;

    /// <summary>
    /// Overrides the rush and sprint speeds at runtime (e.g. from EnemyManager).
    /// </summary>
    public void SetSpeeds(float newSpeed, float newSprintSpeed)
    {
        if (newSpeed > 0f) speed = newSpeed;
        if (newSprintSpeed > 0f) sprintSpeed = newSprintSpeed;
    }

    public void SetWaypoints(List<Transform> points)
    {
        waypoints.Clear();
        if (points != null)
        {
            waypoints.AddRange(points);
        }

        currentIndex = 0;
        direction = 1;
        moving = waypoints.Count > 0;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        // Draw the rush enemy's forward direction (front) in the editor.
        Gizmos.color = Color.red;
        Vector3 start = transform.position;
        Vector3 end = start + transform.forward * 2f;
        Gizmos.DrawLine(start, end);
        Gizmos.DrawSphere(end, 0.15f);

        // Draw a small arrow head.
        Vector3 right = transform.right * 0.3f;
        Vector3 back = transform.forward * -0.4f;
        Gizmos.DrawLine(end, end + back + right);
        Gizmos.DrawLine(end, end + back - right);

        // Draw the current waypoint target if moving.
        if (moving && currentIndex < waypoints.Count && waypoints[currentIndex] != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, waypoints[currentIndex].position);
            Gizmos.DrawSphere(waypoints[currentIndex].position, 0.2f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.5f);
    }
#endif

    private void Awake()
    {
        GameObject player = GameObject.FindGameObjectWithTag(playerTag);
        if (player != null) playerTransform = player.transform;
    }

    private void Update()
    {
        // Kill check: if Rush catches the player (not in a safe zone and not
        // dodged sideways), the player is dead.
        if (!killed && !PlayerInSafeZone && playerTransform != null)
        {
            Vector3 toPlayer = playerTransform.position - transform.position;
            float dist = toPlayer.magnitude;
            // Lateral (left/right) offset: how far the player is off the Rush's
            // forward axis. Moving sideways beyond the threshold avoids the kill.
            Vector3 local = transform.InverseTransformPoint(playerTransform.position);
            float lateral = Mathf.Abs(local.x);
            if (dist <= killRadius && lateral <= dodgeThreshold)
            {
                killed = true;
                Debug.Log("Player is dead (caught by Rush).", this);
            }
        }

        if (!moving || currentIndex < 0 || currentIndex >= waypoints.Count) return;

        Transform target = waypoints[currentIndex];
        if (target == null)
        {
            currentIndex++;
            return;
        }

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude <= waypointReachDistance * waypointReachDistance)
        {
            // If this waypoint is marked as an end point, despawn Rush and
            // fire the reached-end event for other systems to react.
            Waypoint wp = null;
            foreach (Waypoint candidate in target.GetComponentsInChildren<Waypoint>())
            {
                if (candidate != null && candidate.IsEnd)
                {
                    wp = candidate;
                    break;
                }
            }
            if (wp != null)
            {
                OnRushReachedEnd?.Invoke();
                Destroy(gameObject);
                return;
            }

            currentIndex += direction;
            if (currentIndex < 0 || currentIndex >= waypoints.Count)
            {
                moving = false;
            }
            return;
        }

        // Rotate toward movement direction.
        if (toTarget.sqrMagnitude > 0.0001f)
        {
            Quaternion desired = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desired, rotationSpeed * Time.deltaTime);
        }

        // Use sprint speed while the player is in a safe zone, otherwise the
        // normal rush speed.
        float currentSpeed = PlayerInSafeZone ? sprintSpeed : speed;

        // Move forward.
        transform.position = Vector3.MoveTowards(transform.position, target.position, currentSpeed * Time.deltaTime);
    }
}
