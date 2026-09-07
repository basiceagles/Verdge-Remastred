using System.Collections.Generic;
using UnityEngine;

public class LevelGenerator : MonoBehaviour
{
    public static LevelGenerator Instance { get; private set; }

    [Header("Level Prefabs")]
    public GameObject startRoomPrefab;
    public GameObject endRoomPrefab;

    [Header("Level Arrays")]
    public List<GameObject> easyLevels = new List<GameObject>();
    public List<GameObject> closedLevels = new List<GameObject>();
    public GameObject startClosedRoom;
    public GameObject endClosedRoom;

    [Header("Runner Prefabs")]
    public GameObject runnerStartPrefab;
    public GameObject runnerEndPrefab;

    [Header("Spawn Chances")]
    [Range(0, 100)]
    public int easyChance = 25;
    [Range(0, 100)]
    public int closedChance = 25;
    [Range(0, 100)]
    public int runnerStartChance = 25;

    [Header("Cycle Requirements")]
    public int easyCycleRequired = 0;
    public int mediumCycleRequired = 3;
    public int hardCycleRequired = 5;
    public int closedCycleRequired = 0;

    [Header("Generation Settings")]
    public int numberOfLevels = 4;
    public bool generateOnStart = true;
    public int cycle = 0;
    public int maxClosedRooms = 3;

    [Header("Runner Settings")]
    public int runnerMinRooms = 2;
    public int runnerMaxRooms = 4;

    [Header("Dynamic Batching Optimization")]
    public bool enableDynamicBatching = true;
    public bool enableGPUInstancing = true;
    public bool useSharedMaterials = true;
    public Material overrideMaterial;

    [Header("Generated Levels")]
    public List<GameObject> generatedLevels = new List<GameObject>();

    private bool isInClosedSection = false;
    private int closedRoomsSpawned = 0;
    private int currentLevelIndex = 0;

    private bool isInRunnerSection = false;
    private int runnerRoomsSpawned = 0;
    private int runnerRoomsRequired = 0;
    private bool hasSpawnedStartClosedRoom = false;

    private Dictionary<string, Material> materialCache = new Dictionary<string, Material>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    private void Start()
    {
        InitializeBatchingSettings();

        if (generateOnStart)
        {
            GenerateLevels();
        }
    }

    private void InitializeBatchingSettings()
    {
        if (enableGPUInstancing)
        {
            Debug.Log("GPU Instancing optimization enabled");
        }
    }

    public void GenerateLevels()
    {
        ClearGeneratedLevels();

        if (startRoomPrefab == null || endRoomPrefab == null)
        {
            Debug.LogError("Missing required prefabs!");
            return;
        }

        isInClosedSection = false;
        isInRunnerSection = false;
        closedRoomsSpawned = 0;
        runnerRoomsSpawned = 0;
        runnerRoomsRequired = 0;
        hasSpawnedStartClosedRoom = false;
        currentLevelIndex = 0;

        GameObject startRoom = startRoomPrefab;
        startRoom.name = "StartRoom";

        if (enableDynamicBatching)
        {
            OptimizeForBatching(startRoom);
        }

        if (!generatedLevels.Contains(startRoom))
        {
            generatedLevels.Add(startRoom);
        }

        Transform previousEndPoint = FindEndPoint(startRoom);
        Vector3 currentSpawnPosition = previousEndPoint.position;

        for (int i = 0; i < numberOfLevels; i++)
        {
            currentLevelIndex = i;

            GameObject randomLevelPrefab = GetRandomLevelPrefab();

            if (randomLevelPrefab == null)
            {
                Debug.LogWarning("No suitable level prefab found, skipping level generation.");
                break;
            }

            Transform levelStartPoint = FindStartPoint(randomLevelPrefab);
            Vector3 spawnPosition = currentSpawnPosition - levelStartPoint.localPosition;

            GameObject level = Instantiate(randomLevelPrefab, spawnPosition, Quaternion.identity);
            level.name = $"Level_{i + 1}";

            if (enableDynamicBatching)
            {
                OptimizeForBatching(level);
            }

            generatedLevels.Add(level);
            currentSpawnPosition = FindEndPoint(level).position;
        }

        if (isInClosedSection)
        {
            SpawnEndClosedRoom(ref currentSpawnPosition);
        }

        if (isInRunnerSection)
        {
            SpawnRunnerEndRoom(ref currentSpawnPosition);
        }

        GameObject endRoomPrefabInstance = Instantiate(endRoomPrefab, Vector3.zero, Quaternion.identity);
        endRoomPrefabInstance.name = "EndRoom";

        if (enableDynamicBatching)
        {
            OptimizeForBatching(endRoomPrefabInstance);
        }

        Transform endRoomStart = FindStartPoint(endRoomPrefabInstance);
        Vector3 endRoomPosition = currentSpawnPosition - endRoomStart.localPosition;
        endRoomPrefabInstance.transform.position = endRoomPosition;

        generatedLevels.Add(endRoomPrefabInstance);

        Debug.Log($"Generated {generatedLevels.Count - 1} levels: Using existing StartRoom + {numberOfLevels} levels + EndRoom");

        if (enableDynamicBatching)
        {
            LogBatchingStatistics();
        }
    }

    private void OptimizeForBatching(GameObject level)
    {
        if (level == null) return;

        MeshRenderer[] renderers = level.GetComponentsInChildren<MeshRenderer>(true);
        int optimizedCount = 0;

        foreach (MeshRenderer renderer in renderers)
        {
            if (renderer == null) continue;

            if (renderer.transform.lossyScale != Vector3.one)
            {
                Debug.LogWarning($"Non-uniform scale on {renderer.name} may prevent batching: {renderer.transform.lossyScale}");
            }

            if (useSharedMaterials && renderer.sharedMaterial != null)
            {
                string materialKey = renderer.sharedMaterial.name;

                if (overrideMaterial != null)
                {
                    renderer.sharedMaterial = overrideMaterial;
                    materialKey = "OverrideMaterial";
                }

                if (!materialCache.ContainsKey(materialKey))
                {
                    materialCache[materialKey] = renderer.sharedMaterial;
                }
                else
                {
                    renderer.sharedMaterial = materialCache[materialKey];
                }

                if (enableGPUInstancing)
                {
                    renderer.sharedMaterial.enableInstancing = true;
                }
            }

            MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                int vertexCount = meshFilter.sharedMesh.vertexCount;
                if (vertexCount > 300)
                {
                    Debug.LogWarning($"Mesh {meshFilter.sharedMesh.name} has {vertexCount} vertices (>300), may not batch dynamically");
                }
            }

            optimizedCount++;
        }

        if (optimizedCount > 0)
        {
            Debug.Log($"Optimized {optimizedCount} renderers in {level.name} for batching");
        }
    }

    private void LogBatchingStatistics()
    {
        int totalRenderers = 0;
        int batchedRenderers = 0;
        Dictionary<string, int> materialUsage = new Dictionary<string, int>();

        foreach (GameObject level in generatedLevels)
        {
            if (level == null) continue;

            MeshRenderer[] renderers = level.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer == null) continue;

                totalRenderers++;

                if (renderer.sharedMaterial != null)
                {
                    string matName = renderer.sharedMaterial.name;
                    if (materialUsage.ContainsKey(matName))
                    {
                        materialUsage[matName]++;
                    }
                    else
                    {
                        materialUsage[matName] = 1;
                    }

                    if (useSharedMaterials && materialUsage[matName] > 1)
                    {
                        batchedRenderers++;
                    }
                }
            }
        }

        Debug.Log($"Batching Statistics: {batchedRenderers}/{totalRenderers} renderers optimized for batching");
        Debug.Log($"Material usage: {materialUsage.Count} unique materials");
    }

    private GameObject GetRandomLevelPrefab()
    {
        if (isInRunnerSection)
        {
            return GetRunnerRoomPrefab();
        }

        if (isInClosedSection)
        {
            return GetClosedRoomPrefab();
        }

        List<string> availableTypes = new List<string>();
        List<int> weights = new List<int>();

        if (cycle >= easyCycleRequired && easyLevels.Count > 0)
        {
            availableTypes.Add("Easy");
            weights.Add(easyChance);
        }

        if (cycle >= closedCycleRequired && closedLevels.Count > 0 && startClosedRoom != null && endClosedRoom != null)
        {
            availableTypes.Add("Closed");
            weights.Add(closedChance);
        }

        if (availableTypes.Count == 0)
        {
            Debug.LogError("No available level types!");
            return null;
        }

        string selectedType = GetWeightedRandomType(availableTypes, weights);

        if (selectedType == "Closed")
        {
            return StartClosedSection();
        }

        return GetRandomLevelFromType(selectedType);
    }

    private string GetWeightedRandomType(List<string> types, List<int> weights)
    {
        int totalWeight = 0;
        foreach (int weight in weights)
        {
            totalWeight += weight;
        }

        if (totalWeight == 0)
        {
            return types[Random.Range(0, types.Count)];
        }

        int randomValue = Random.Range(0, totalWeight);
        int currentWeight = 0;

        for (int i = 0; i < types.Count; i++)
        {
            currentWeight += weights[i];
            if (randomValue < currentWeight)
            {
                return types[i];
            }
        }

        return types[0];
    }

    private GameObject GetRandomLevelFromType(string type)
    {
        List<GameObject> levelList = null;

        switch (type)
        {
            case "Easy":
                levelList = easyLevels;
                break;
        }

        if (levelList == null || levelList.Count == 0)
        {
            Debug.LogError($"No levels available in {type} category!");
            if (easyLevels.Count > 0) return easyLevels[0];
            return null;
        }

        return levelList[Random.Range(0, levelList.Count)];
    }

    private GameObject StartClosedSection()
    {
        int remainingLevels = numberOfLevels - currentLevelIndex;

        if (remainingLevels <= 1)
        {
            Debug.Log("Cannot start closed section on last level, falling back to easy level");
            return GetRandomLevelFromType("Easy");
        }

        int availableClosedRooms = Mathf.Min(maxClosedRooms, remainingLevels - 1);

        if (availableClosedRooms <= 0)
        {
            Debug.Log("Not enough space for closed section, falling back to easy level");
            return GetRandomLevelFromType("Easy");
        }

        isInClosedSection = true;
        closedRoomsSpawned = 0;
        hasSpawnedStartClosedRoom = false;

        Debug.Log($"Starting closed section at level {currentLevelIndex + 1}, will spawn up to {availableClosedRooms} closed rooms");

        hasSpawnedStartClosedRoom = true;
        return startClosedRoom;
    }

    private GameObject GetClosedRoomPrefab()
    {
        if (hasSpawnedStartClosedRoom && ShouldStartRunnerSection())
        {
            return StartRunnerSection();
        }

        closedRoomsSpawned++;

        int remainingLevels = numberOfLevels - currentLevelIndex;
        bool shouldEnd = closedRoomsSpawned >= maxClosedRooms || remainingLevels <= 1;

        if (shouldEnd)
        {
            Debug.Log($"Ending closed section after {closedRoomsSpawned} rooms, remaining levels: {remainingLevels}");
            isInClosedSection = false;
            hasSpawnedStartClosedRoom = false;
            return endClosedRoom;
        }

        if (closedLevels.Count > 0)
        {
            return closedLevels[Random.Range(0, closedLevels.Count)];
        }
        else
        {
            Debug.Log("No closed levels available, ending closed section");
            isInClosedSection = false;
            hasSpawnedStartClosedRoom = false;
            return endClosedRoom;
        }
    }

    private bool ShouldStartRunnerSection()
    {
        if (runnerStartPrefab == null || runnerEndPrefab == null)
        {
            return false;
        }

        if (!isInClosedSection)
        {
            return false;
        }

        int remainingLevels = numberOfLevels - currentLevelIndex;
        int requiredSpace = runnerMinRooms + 2;

        if (remainingLevels < requiredSpace)
        {
            return false;
        }

        int levelsUsed = currentLevelIndex;
        int maxAllowedForRunner = maxClosedRooms - 1;

        if (levelsUsed >= maxAllowedForRunner)
        {
            return false;
        }

        return Random.Range(0, 100) < runnerStartChance;
    }

    private GameObject StartRunnerSection()
    {
        isInRunnerSection = true;
        runnerRoomsSpawned = 0;
        runnerRoomsRequired = Random.Range(runnerMinRooms, runnerMaxRooms + 1);

        Debug.Log($"Starting runner section at level {currentLevelIndex + 1}, will spawn {runnerRoomsRequired} closed rooms before end");

        return runnerStartPrefab;
    }

    private GameObject GetRunnerRoomPrefab()
    {
        runnerRoomsSpawned++;

        if (runnerRoomsSpawned > runnerRoomsRequired)
        {
            Debug.Log($"Ending runner section after {runnerRoomsSpawned - 1} closed rooms");
            isInRunnerSection = false;
            return runnerEndPrefab;
        }

        if (closedLevels.Count > 0)
        {
            return closedLevels[Random.Range(0, closedLevels.Count)];
        }
        else
        {
            Debug.Log("No closed levels available, ending runner section early");
            isInRunnerSection = false;
            return runnerEndPrefab;
        }
    }

    private void SpawnEndClosedRoom(ref Vector3 currentSpawnPosition)
    {
        if (endClosedRoom != null)
        {
            Transform endRoomStart = FindStartPoint(endClosedRoom);
            Vector3 spawnPosition = currentSpawnPosition - endRoomStart.localPosition;
            GameObject level = Instantiate(endClosedRoom, spawnPosition, Quaternion.identity);
            level.name = $"Level_ClosedEnd_{currentLevelIndex}";

            if (enableDynamicBatching)
            {
                OptimizeForBatching(level);
            }

            generatedLevels.Add(level);
            currentSpawnPosition = FindEndPoint(level).position;
        }

        isInClosedSection = false;
        hasSpawnedStartClosedRoom = false;
    }

    private void SpawnRunnerEndRoom(ref Vector3 currentSpawnPosition)
    {
        if (runnerEndPrefab != null)
        {
            Transform endRoomStart = FindStartPoint(runnerEndPrefab);
            Vector3 spawnPosition = currentSpawnPosition - endRoomStart.localPosition;
            GameObject level = Instantiate(runnerEndPrefab, spawnPosition, Quaternion.identity);
            level.name = $"Level_RunnerEnd_{currentLevelIndex}";

            if (enableDynamicBatching)
            {
                OptimizeForBatching(level);
            }

            generatedLevels.Add(level);
            currentSpawnPosition = FindEndPoint(level).position;
        }

        isInRunnerSection = false;
    }

    public void RestartGeneration()
    {
        GameObject currentEndRoom = null;
        foreach (GameObject level in generatedLevels)
        {
            if (level != null && level.name == "EndRoom")
            {
                currentEndRoom = level;
                break;
            }
        }

        if (currentEndRoom == null)
        {
            Debug.LogError("No EndRoom found to restart from!");
            return;
        }

        ClearGeneratedLevels(keepEndRoom: true);

        currentEndRoom.name = "StartRoom";
        startRoomPrefab = currentEndRoom;

        GenerateLevels();
    }

    public void GenerateLevelsSimple()
    {
        ClearGeneratedLevels();

        if (startRoomPrefab == null || endRoomPrefab == null)
        {
            Debug.LogError("Missing required prefabs!");
            return;
        }

        isInClosedSection = false;
        isInRunnerSection = false;
        closedRoomsSpawned = 0;
        runnerRoomsSpawned = 0;
        runnerRoomsRequired = 0;
        hasSpawnedStartClosedRoom = false;
        currentLevelIndex = 0;

        GameObject currentLevel = startRoomPrefab;
        currentLevel.name = "StartRoom";

        if (enableDynamicBatching)
        {
            OptimizeForBatching(currentLevel);
        }

        if (!generatedLevels.Contains(currentLevel))
        {
            generatedLevels.Add(currentLevel);
        }

        for (int i = 0; i < numberOfLevels; i++)
        {
            currentLevelIndex = i;
            GameObject randomPrefab = GetRandomLevelPrefab();

            if (randomPrefab == null)
            {
                Debug.LogWarning("No suitable level prefab found, skipping level generation.");
                break;
            }

            Transform currentEnd = FindEndPoint(currentLevel);
            Transform newLevelStart = FindStartPoint(randomPrefab);
            Vector3 spawnPosition = currentEnd.position - newLevelStart.localPosition;

            GameObject newLevel = Instantiate(randomPrefab, spawnPosition, Quaternion.identity);
            newLevel.name = $"Level_{i + 1}";

            if (enableDynamicBatching)
            {
                OptimizeForBatching(newLevel);
            }

            generatedLevels.Add(newLevel);
            currentLevel = newLevel;
        }

        if (isInClosedSection)
        {
            Transform lastEnd = FindEndPoint(currentLevel);
            if (endClosedRoom != null)
            {
                Transform endRoomStart = FindStartPoint(endClosedRoom);
                Vector3 closedEndPosition = lastEnd.position - endRoomStart.localPosition;
                GameObject closedEnd = Instantiate(endClosedRoom, closedEndPosition, Quaternion.identity);
                closedEnd.name = "Level_ClosedEnd_Final";

                if (enableDynamicBatching)
                {
                    OptimizeForBatching(closedEnd);
                }

                generatedLevels.Add(closedEnd);
                currentLevel = closedEnd;
            }
        }

        if (isInRunnerSection)
        {
            Transform lastEnd = FindEndPoint(currentLevel);
            if (runnerEndPrefab != null)
            {
                Transform runnerEndStart = FindStartPoint(runnerEndPrefab);
                Vector3 runnerEndPosition = lastEnd.position - runnerEndStart.localPosition;
                GameObject runnerEnd = Instantiate(runnerEndPrefab, runnerEndPosition, Quaternion.identity);
                runnerEnd.name = "Level_RunnerEnd_Final";

                if (enableDynamicBatching)
                {
                    OptimizeForBatching(runnerEnd);
                }

                generatedLevels.Add(runnerEnd);
                currentLevel = runnerEnd;
            }
        }

        Transform finalEnd = FindEndPoint(currentLevel);
        GameObject finalEndRoom = Instantiate(endRoomPrefab, Vector3.zero, Quaternion.identity);
        finalEndRoom.name = "EndRoom";

        if (enableDynamicBatching)
        {
            OptimizeForBatching(finalEndRoom);
        }

        Transform endRoomStartPoint = FindStartPoint(finalEndRoom);
        Vector3 finalEndRoomPosition = finalEnd.position - endRoomStartPoint.localPosition;
        finalEndRoom.transform.position = finalEndRoomPosition;

        generatedLevels.Add(finalEndRoom);

        Debug.Log($"Generated {generatedLevels.Count - 1} levels: Using existing StartRoom + {numberOfLevels} levels + EndRoom");

        if (enableDynamicBatching)
        {
            LogBatchingStatistics();
        }
    }

    private Transform FindStartPoint(GameObject levelObject)
    {
        Transform startPoint = FindChildByName(levelObject.transform, "Start");

        if (startPoint == null)
        {
            Debug.LogError($"No 'Start' GameObject found in {levelObject.name}!");
            return levelObject.transform;
        }
        return startPoint;
    }

    private Transform FindEndPoint(GameObject levelObject)
    {
        Transform endPoint = FindChildByName(levelObject.transform, "End");

        if (endPoint == null)
        {
            Debug.LogError($"No 'End' GameObject found in {levelObject.name}!");
            return levelObject.transform;
        }
        return endPoint;
    }

    private Transform FindChildByName(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name.ToLower() == name.ToLower())
            {
                return child;
            }

            Transform found = FindChildByName(child, name);
            if (found != null)
                return found;
        }
        return null;
    }

    public void ClearLevels()
    {
        ClearGeneratedLevels();
        materialCache.Clear();
    }

    private void ClearGeneratedLevels(bool keepEndRoom = false)
    {
        List<GameObject> levelsToDestroy = new List<GameObject>();
        List<GameObject> levelsToKeep = new List<GameObject>();

        foreach (GameObject level in generatedLevels)
        {
            if (level != null)
            {
                bool shouldKeep = (level == startRoomPrefab) || (keepEndRoom && level.name == "EndRoom");

                if (shouldKeep)
                {
                    levelsToKeep.Add(level);
                }
                else
                {
                    levelsToDestroy.Add(level);
                }
            }
        }

        generatedLevels = levelsToKeep;

        foreach (GameObject level in levelsToDestroy)
        {
            if (level != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(level);
                }
                else
                {
                    DestroyImmediate(level);
                }
            }
        }
    }

    [ContextMenu("Generate Levels Now")]
    private void GenerateLevelsEditor()
    {
        GenerateLevels();
    }

    [ContextMenu("Generate Levels Simple")]
    private void GenerateLevelsSimpleEditor()
    {
        GenerateLevelsSimple();
    }

    [ContextMenu("Clear All Levels")]
    private void ClearLevelsEditor()
    {
        ClearLevels();
    }

    [ContextMenu("Restart Generation")]
    private void RestartGenerationEditor()
    {
        RestartGeneration();
    }

    [ContextMenu("Log Batching Statistics")]
    private void LogBatchingStatisticsEditor()
    {
        LogBatchingStatistics();
    }
}
