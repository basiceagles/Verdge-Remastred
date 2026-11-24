using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Collects every GameObject on the configured occlusion layers at start (and
/// whenever levels regenerate), disables them, and then enables only the ones
/// within <see cref="maxDistance"/> of this transform each frame.
/// </summary>
public class OcclusionSystem : MonoBehaviour
{
    [Header("Occlusion Settings")]
    [Tooltip("Layers considered for occlusion. Objects on these layers are hidden when far away.")]
    public LayerMask occlusionLayers = -1;

    [Tooltip("Radius (in world units) within which occluded objects are shown.")]
    public float maxDistance = 50f;

    [Tooltip("How often (in seconds) to re-scan the scene for newly loaded levels. 0 = only at start/regeneration.")]
    public float rescanInterval = 5f;

    private readonly List<Transform> occludedObjects = new List<Transform>();
    private readonly HashSet<Transform> tracked = new HashSet<Transform>();

    private float maxDistSqr;
    private Transform cachedTransform;
    private float rescanTimer;

    private void OnEnable()
    {
        cachedTransform = transform;
        maxDistSqr = maxDistance * maxDistance;
        rescanTimer = rescanInterval;

        // Re-collect whenever the level generator regenerates levels so the
        // newly spawned objects are tracked and hidden until in range.
        LevelGenerator.RestartGenerationEvent += OnLevelsRegenerated;

        // Levels are generated in LevelGenerator.Start, which runs after this
        // OnEnable. Collect them on the next frame so they actually exist.
        StartCoroutine(CollectAfterLevelsGenerated());
    }

    private System.Collections.IEnumerator CollectAfterLevelsGenerated()
    {
        // Wait until the end of the frame so LevelGenerator.Start has run.
        yield return null;
        CollectAllOccludedObjects();
        DisableAll();
        ApplyOcclusion();

        // Also re-collect a second time shortly after, in case generation was
        // delayed or levels were added during the first frame.
        yield return new WaitForSeconds(0.5f);
        CollectAllOccludedObjects();
        DisableAll();
        ApplyOcclusion();
    }

    private void OnDisable()
    {
        LevelGenerator.RestartGenerationEvent -= OnLevelsRegenerated;
        occludedObjects.Clear();
        tracked.Clear();
    }

    private void OnLevelsRegenerated()
    {
        CollectAllOccludedObjects();
        DisableAll();
    }

    /// <summary>
    /// Finds every GameObject in the loaded scenes whose layer is part of
    /// <see cref="occlusionLayers"/> and adds it to the tracking list.
    /// </summary>
    private void CollectAllOccludedObjects()
    {
        // Gather all root objects from every loaded scene (including inactive).
        List<GameObject> roots = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            roots.AddRange(scene.GetRootGameObjects());
        }

        // Also include DontDestroyOnLoad objects.
        // (No public API; skip — they are rarely occlusion targets.)

        foreach (GameObject root in roots)
        {
            CollectRecursive(root.transform);
        }

        Debug.Log($"OcclusionSystem: collected {occludedObjects.Count} occluded objects.", this);
    }

    private void CollectRecursive(Transform t)
    {
        if (t == null) return;

        // Skip this occlusion system and its ancestors to avoid hiding itself.
        if (t == cachedTransform || t.IsChildOf(cachedTransform) || cachedTransform.IsChildOf(t))
        {
            // Still recurse into siblings/children that are not ancestors.
        }
        else
        {
            if (((1 << t.gameObject.layer) & occlusionLayers.value) != 0)
            {
                if (tracked.Add(t))
                {
                    occludedObjects.Add(t);
                }
            }
        }

        for (int i = 0; i < t.childCount; i++)
        {
            CollectRecursive(t.GetChild(i));
        }
    }

    private void DisableAll()
    {
        for (int i = 0; i < occludedObjects.Count; i++)
        {
            Transform t = occludedObjects[i];
            if (t != null && t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(false);
            }
        }
    }

    private void Update()
    {
        if (occludedObjects == null || occludedObjects.Count == 0) return;

        // Periodically re-scan for newly loaded levels (in case the event was
        // missed or levels were loaded without triggering regeneration).
        if (rescanInterval > 0f)
        {
            rescanTimer -= Time.deltaTime;
            if (rescanTimer <= 0f)
            {
                rescanTimer = rescanInterval;
                CollectAllOccludedObjects();
                // Newly collected objects are already disabled by Collect? No —
                // disable them now.
                DisableAll();
            }
        }

        ApplyOcclusion();
    }

    private void ApplyOcclusion()
    {
        Vector3 pos = cachedTransform != null ? cachedTransform.position : transform.position;

        for (int i = occludedObjects.Count - 1; i >= 0; i--)
        {
            Transform t = occludedObjects[i];
            if (t == null)
            {
                occludedObjects.RemoveAt(i);
                tracked.Remove(t);
                continue;
            }

            float distSqr = (pos - t.position).sqrMagnitude;

            if (distSqr > maxDistSqr)
            {
                if (t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                }
            }
            else
            {
                if (!t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(true);
                }
            }
        }
    }
}
