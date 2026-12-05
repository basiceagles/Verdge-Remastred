using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A waypoint node for pathfinding/movement. Waypoints connect to the closest
/// other waypoint within <see cref="connectionRadius"/>. Connections are built
/// automatically and visualised with gizmos in the editor.
/// </summary>
[DisallowMultipleComponent]
public class Waypoint : MonoBehaviour
{
    [Header("Connection")]
    [Tooltip("Radius within which this waypoint looks for its closest neighbour.")]
    [SerializeField, Min(0f)] private float connectionRadius = 12f;

    [Tooltip("Maximum number of connections this waypoint can have (0 = unlimited). " +
             "Defaults to 2 so each waypoint links to its predecessor and successor, " +
             "forming a chain.")]
    [SerializeField, Min(0)] private int maxConnections = 2;

    [Header("End")]
    [Tooltip("If true, Rush despawns when reaching this waypoint and fires the Rush reached-end event.")]
    [SerializeField] private bool end = false;

    [Header("Debug")]
    [SerializeField] private Color gizmoColor = Color.green;
    [SerializeField] private float gizmoSize = 0.25f;

    /// <summary>Waypoints this node is connected to.</summary>
    public readonly List<Waypoint> connections = new List<Waypoint>();

    private bool connectionsBuilt;

    public float ConnectionRadius => connectionRadius;

    /// <summary>True if this waypoint is an end point: Rush despawns here.</summary>
    public bool IsEnd => end;

    /// <summary>
    /// Sets whether this waypoint should act as an end point for Rush.
    /// </summary>
    public void SetEnd(bool value)
    {
        end = value;
    }

    private void Awake()
    {
        RebuildConnections();
    }

    private void OnValidate()
    {
        // Keep connections up to date while editing in the inspector.
        connectionsBuilt = false;
        RebuildConnections();
        connectionsBuilt = true;
    }

    /// <summary>
    /// Rebuilds the connection list by finding the closest waypoints within
    /// <see cref="connectionRadius"/>.
    /// </summary>
    /// <summary>
    /// Rebuilds connections for every Waypoint in the scene.
    /// Call this when the level layout changes (e.g. when Rush spawns).
    /// </summary>
    public static void RebuildAllConnections()
    {
        Waypoint[] all = FindObjectsByType<Waypoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (all == null || all.Length <= 1) return;

        // Clear every connection list first so stale links from previous
        // rebuilds (or from earlier levels) cannot survive.
        foreach (Waypoint wp in all)
        {
            if (wp != null)
            {
                wp.connections.Clear();
            }
        }

        // Build the graph globally instead of waypoint-by-waypoint. Doing it
        // per waypoint caused later rebuilds to delete connections that earlier
        // waypoints had created, leaving gaps in the chain.
        foreach (Waypoint wp in all)
        {
            if (wp == null) continue;

            List<(Waypoint wp, float dist)> candidates = new List<(Waypoint, float)>();
            foreach (Waypoint other in all)
            {
                if (other == null || other == wp) continue;
                float dist = Vector3.Distance(wp.transform.position, other.transform.position);
                candidates.Add((other, dist));
            }

            candidates.Sort((a, b) => a.dist.CompareTo(b.dist));

            int limit = wp.maxConnections > 0
                ? Mathf.Min(wp.maxConnections, candidates.Count)
                : candidates.Count;

            bool connectedAny = false;
            for (int i = 0; i < limit; i++)
            {
                if (candidates[i].dist > wp.connectionRadius) break;

                Waypoint other = candidates[i].wp;
                if (!wp.connections.Contains(other))
                {
                    wp.connections.Add(other);
                    connectedAny = true;
                }
                if (!other.connections.Contains(wp))
                {
                    other.connections.Add(wp);
                }
            }

            // Fallback: keep the network connected even when nothing falls
            // inside the configured radius.
            if (!connectedAny && candidates.Count > 0)
            {
                int fallbackCount = Mathf.Min(2, candidates.Count);
                for (int i = 0; i < fallbackCount; i++)
                {
                    Waypoint other = candidates[i].wp;
                    if (!wp.connections.Contains(other))
                    {
                        wp.connections.Add(other);
                    }
                    if (!other.connections.Contains(wp))
                    {
                        other.connections.Add(wp);
                    }
                }
            }
        }
    }

    [ContextMenu("Rebuild Connections")]
    public void RebuildConnections()
    {
        // Remove this node from every other waypoint's connection list first,
        // so stale links from a previous rebuild don't linger.
        Waypoint[] all = FindObjectsByType<Waypoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (all != null)
        {
            foreach (Waypoint other in all)
            {
                if (other != null && other != this)
                {
                    other.connections.Remove(this);
                }
            }
        }

        connections.Clear();

        if (all == null || all.Length <= 1) return;

        // Collect candidates within radius, sorted by distance.
        List<(Waypoint wp, float dist)> candidates = new List<(Waypoint, float)>();
        foreach (Waypoint other in all)
        {
            if (other == this || other == null) continue;
            float dist = Vector3.Distance(transform.position, other.transform.position);
            // Allow coincident (zero-distance) waypoints, such as a level's End
            // and the next level's Start, so they can form a continuous chain.
            if (other != this)
            {
                candidates.Add((other, dist));
            }
        }

        candidates.Sort((a, b) => a.dist.CompareTo(b.dist));

        // Primary: connect to the closest waypoints within the configured radius.
        int limit = maxConnections > 0 ? Mathf.Min(maxConnections, candidates.Count) : candidates.Count;
        bool connectedAny = false;
        for (int i = 0; i < limit; i++)
        {
            if (candidates[i].dist > connectionRadius) break;
            Waypoint other = candidates[i].wp;
            if (!connections.Contains(other))
            {
                connections.Add(other);
                connectedAny = true;
            }
            // Make the connection bidirectional so the network is traversable.
            if (!other.connections.Contains(this))
            {
                other.connections.Add(this);
            }
        }

        // Fallback: if nothing was within radius (e.g. level boundaries are
        // spaced further apart), connect to the two closest neighbours so the
        // network never disconnects and forms a chain.
        if (!connectedAny && candidates.Count > 0)
        {
            int fallbackCount = Mathf.Min(2, candidates.Count);
            for (int i = 0; i < fallbackCount; i++)
            {
                Waypoint other = candidates[i].wp;
                if (!connections.Contains(other))
                {
                    connections.Add(other);
                }
                if (!other.connections.Contains(this))
                {
                    other.connections.Add(this);
                }
            }
        }

        connectionsBuilt = true;
    }

    /// <summary>
    /// Returns the closest connected waypoint, or null if none.
    /// </summary>
    public Waypoint GetClosestConnection()
    {
        Waypoint closest = null;
        float best = float.MaxValue;
        foreach (Waypoint wp in connections)
        {
            if (wp == null) continue;
            float d = Vector3.Distance(transform.position, wp.transform.position);
            if (d < best)
            {
                best = d;
                closest = wp;
            }
        }
        return closest;
    }

    /// <summary>
    /// Returns the closest connected waypoint that is closer to the given target.
    /// Useful for pathing toward a destination.
    /// </summary>
    public Waypoint GetNextTowards(Vector3 target)
    {
        Waypoint best = null;
        float bestDist = Vector3.Distance(transform.position, target);
        foreach (Waypoint wp in connections)
        {
            if (wp == null) continue;
            float d = Vector3.Distance(wp.transform.position, target);
            if (d < bestDist)
            {
                bestDist = d;
                best = wp;
            }
        }
        return best;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        // Lazily build connections in the editor so gizmos are always up to
        // date, even before Awake/OnValidate has run.
        if (!connectionsBuilt)
        {
            RebuildConnections();
        }

        Gizmos.color = gizmoColor;
        Gizmos.DrawSphere(transform.position, gizmoSize);

        // Draw a line to every connected waypoint.
        foreach (Waypoint wp in connections)
        {
            if (wp == null) continue;
            Gizmos.color = gizmoColor;
            Gizmos.DrawLine(transform.position, wp.transform.position);
        }

        // Draw the connection radius.
        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.15f);
        Gizmos.DrawWireSphere(transform.position, connectionRadius);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.position, gizmoSize * 1.5f);
        foreach (Waypoint wp in connections)
        {
            if (wp == null) continue;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, wp.transform.position);
        }
    }
#endif
}
