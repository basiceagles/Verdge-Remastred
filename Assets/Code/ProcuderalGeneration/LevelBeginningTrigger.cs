using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Placed at the beginning of a level. Fires configurable events when the
/// player enters, and notifies the EnemyManager so it can roll chances and
/// spawn a Rush (and/or a safe room).
/// </summary>
[DisallowMultipleComponent]
public class LevelBeginningTrigger : MonoBehaviour
{
    [Tooltip("Index of this level inside LevelGenerator.generatedLevels. " +
             "Leave -1 to resolve automatically from the parent LevelInfo.")]
    [SerializeField] private int levelIndex = -1;

    [Tooltip("Tag that identifies the player.")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("If true, notifies the EnemyManager to check chances and spawn a Rush.")]
    [SerializeField] private bool notifyEnemyManager = true;

    [Header("Events")]
    [Tooltip("Fired when the player enters this trigger. Hook up any extra logic here.")]
    public UnityEvent onTriggered;

    private bool triggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered) return;
        if (!other.CompareTag(playerTag)) return;

        triggered = true;

        ResolveLevelIndex();

        if (notifyEnemyManager)
        {
            EnemyManager manager = EnemyManager.Instance;
            if (manager == null)
            {
                manager = FindFirstObjectByType<EnemyManager>();
            }
            if (manager != null)
            {
                manager.OnPlayerReachedLevel(levelIndex);
            }
        }

        onTriggered?.Invoke();
    }

    private void ResolveLevelIndex()
    {
        if (levelIndex >= 0) return;

        // Try to find the index from the parent level's position in the
        // LevelGenerator's generatedLevels list.
        LevelGenerator generator = FindFirstObjectByType<LevelGenerator>();
        if (generator == null || generator.generatedLevels == null) return;

        Transform levelRoot = transform;
        while (levelRoot.parent != null && levelRoot.GetComponent<LevelInfo>() == null)
        {
            levelRoot = levelRoot.parent;
        }

        int idx = generator.generatedLevels.IndexOf(levelRoot.gameObject);
        if (idx >= 0)
        {
            levelIndex = idx;
        }
        else
        {
            // Fall back: search all generated levels for the one containing this trigger.
            for (int i = 0; i < generator.generatedLevels.Count; i++)
            {
                GameObject go = generator.generatedLevels[i];
                if (go != null && (go == gameObject || transform.IsChildOf(go.transform)))
                {
                    levelIndex = i;
                    return;
                }
            }
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0f, 0.35f);
        Collider col = GetComponent<Collider>();
        if (col is BoxCollider box)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }
        else
        {
            Gizmos.DrawSphere(transform.position, 0.5f);
        }
    }
}
