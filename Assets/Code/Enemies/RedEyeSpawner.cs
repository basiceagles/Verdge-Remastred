using System.Collections.Generic;
using UnityEngine;

public class RandomSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private GameObject objectPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private int maxObjectsToSpawn = 5;
    [SerializeField] private bool spawnOnStart = true;
    [SerializeField] [Range(0, 100)] private float spawnChance = 100f;

    [Header("Advanced Settings")]
    [SerializeField] private bool parentToSpawnPoint = true;
    [SerializeField] private bool avoidOverlappingSpawns = true;

    private List<GameObject> spawnedObjects = new List<GameObject>();

    void Awake()
    {
        if (spawnOnStart)
        {
            SpawnObjects();
        }
    }

    /// <summary>
    /// Spawns random objects on spawn points
    /// </summary>
    public void SpawnObjects()
    {
        if (objectPrefab == null)
        {
            Debug.LogWarning("Object prefab is not assigned!");
            return;
        }

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("No spawn points assigned!");
            return;
        }

        int actualSpawnCount = Mathf.Min(maxObjectsToSpawn, spawnPoints.Length);
        List<Transform> availableSpawnPoints = new List<Transform>(spawnPoints);

        for (int i = 0; i < actualSpawnCount; i++)
        {
            if (availableSpawnPoints.Count == 0) break;

            float randomValue = Random.Range(0f, 100f);
            if (randomValue > spawnChance)
            {
                continue;
            }

            int randomIndex = Random.Range(0, availableSpawnPoints.Count);
            Transform spawnPoint = availableSpawnPoints[randomIndex];

            if (spawnPoint != null)
            {
                GameObject spawnedObject = Instantiate(
                    objectPrefab,
                    spawnPoint.position,
                    spawnPoint.rotation
                );

                if (parentToSpawnPoint)
                {
                    spawnedObject.transform.SetParent(spawnPoint);
                }

                spawnedObjects.Add(spawnedObject);
            }

            if (avoidOverlappingSpawns)
            {
                availableSpawnPoints.RemoveAt(randomIndex);
            }
        }

        Debug.Log($"Spawned {spawnedObjects.Count} objects (Chance: {spawnChance}%)");
    }

    public void SpawnObjects(GameObject customPrefab, int customMaxObjects)
    {
        objectPrefab = customPrefab;
        maxObjectsToSpawn = customMaxObjects;
        SpawnObjects();
    }

    public void SpawnObjects(GameObject customPrefab, int customMaxObjects, float customSpawnChance)
    {
        objectPrefab = customPrefab;
        maxObjectsToSpawn = customMaxObjects;
        spawnChance = customSpawnChance;
        SpawnObjects();
    }

    public void SetSpawnChance(float chance)
    {
        spawnChance = Mathf.Clamp(chance, 0f, 100f);
    }

    public float GetSpawnChance()
    {
        return spawnChance;
    }
}
