using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance { get; private set; }

    [Header("Runner Settings")]
    public GameObject runnerPrefab;
    public GameObject runnerSpawnPoint;
    public float runnerSpeed = 3f;
    public float runnerRushSpeed = 6f;
    public float runnerSearchRadius = 5f;

    private GameObject spawnedRunnerGameobject;
    private RunnerEnemy runnerEnemy;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    public void SpawnRunner()
    {
        if (runnerPrefab != null && runnerSpawnPoint != null)
        {
            Transform spawnpointTransform = runnerSpawnPoint.transform;
            spawnedRunnerGameobject = Instantiate(runnerPrefab, spawnpointTransform.position, spawnpointTransform.rotation);

            runnerEnemy = spawnedRunnerGameobject.GetComponent<RunnerEnemy>();
            if (runnerEnemy != null)
            {
                runnerEnemy.moveSpeed = runnerSpeed;
                runnerEnemy.searchRadius = runnerSearchRadius;
            }
        }
        else if (runnerPrefab == null)
        {
            Debug.LogWarning("[EnemyManager] Runner prefab is not assigned!");
        }
    }

    public void SpeedUpRunner()
    {
        if (runnerEnemy != null)
        {
            runnerEnemy.moveSpeed = runnerRushSpeed;
        }
    }
}
