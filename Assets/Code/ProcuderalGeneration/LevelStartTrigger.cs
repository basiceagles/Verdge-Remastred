using UnityEngine;

/// <summary>
/// Placed at the start of a level. When the player enters it, notifies the
/// EnemyManager which level index the player has reached.
/// </summary>
[DisallowMultipleComponent]
public class LevelStartTrigger : MonoBehaviour
{
    [Tooltip("Index of this level inside LevelGenerator.generatedLevels.")]
    public int levelIndex;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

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
}
