using UnityEngine;
using System.Collections.Generic;

public class OcclusionSystem : MonoBehaviour
{
    [Header("Occlusion Settings")]
    public LayerMask occlusionLayers = -1;
    public float maxDistance = 50f;

    private List<Transform> occludedObjects = new List<Transform>();
    private float maxDistSqr;
    private Transform _cachedTransform;

    private void OnEnable()
    {
        // Cache transform reference
        _cachedTransform = transform;
        maxDistSqr = maxDistance * maxDistance;

        // At start: find all objects in the specified layers and disable them
        FindAndDisableObjectsInLayers();
    }

    private void OnDisable()
    {
        // Clear references when disabled
        occludedObjects.Clear();
    }

    private void FindAndDisableObjectsInLayers()
    {
        occludedObjects.Clear();

        // Use sphere overlap with layer mask to find all objects in specified layers
        // This finds colliders within the layers defined in occlusionLayers
        var colliders = Physics.OverlapSphere(_cachedTransform.position, maxDistance, occlusionLayers);

        foreach (var col in colliders)
        {
            var obj = col.gameObject;
            if (obj != null)
            {
                // Disable the whole gameobject at start
                obj.SetActive(false);

                // Add transform to tracking list if not already present
                if (!occludedObjects.Contains(obj.transform))
                {
                    occludedObjects.Add(obj.transform);
                }
            }
        }
    }

    private void Update()
    {
        UpdateOcclusion();
    }

    private void UpdateOcclusion()
    {
        if (occludedObjects == null || occludedObjects.Count == 0) return;

        for (int i = occludedObjects.Count - 1; i >= 0; i--)
        {
            Transform t = occludedObjects[i];
            if (t == null)
            {
                occludedObjects.RemoveAt(i);
                continue;
            }

            // Calculate squared distance to avoid sqrt
            float distSqr = (_cachedTransform.position - t.position).sqrMagnitude;

            if (distSqr > maxDistSqr)
            {
                // Outside range - disable whole gameobject
                if (t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                }
                occludedObjects.RemoveAt(i);
            }
            else
            {
                // Inside range - enable whole gameobject
                if (!t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(true);
                }
            }
        }
    }
}