using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns the Rush enemy and the safe room based on the player's current level.
/// Wire references in the inspector; the manager auto-finds the LevelGenerator.
/// </summary>
public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance;

    [Header("References")]
    [SerializeField] private LevelGenerator levelGenerator;

    [Header("Rush")]
    [Tooltip("Prefab spawned as the Rush enemy.")]
    [SerializeField] private GameObject rushPrefab;

    [Tooltip("Chance (0-100) that a Rush spawns when conditions are met.")]
    [SerializeField, Range(0f, 100f)] private float rushSpawnChance = 100f;

    [Tooltip("Rush spawns this many levels behind the player.")]
    [SerializeField, Min(1)] private int rushBehindOffset = 4;

    [Header("Rush Movement")]
    [Tooltip("Normal movement speed of the Rush enemy.")]
    [SerializeField, Min(0.1f)] private float rushSpeed = 8f;

    [Tooltip("Sprint speed used when the player reaches a safe zone.")]
    [SerializeField, Min(0.1f)] private float rushSprintSpeed = 12f;

    private bool rushSpawned;

    private void Awake()
    {
        Instance = this;
        if (levelGenerator == null)
        {
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
        }
    }

    private void OnEnable()
    {
        RushEnemy.OnRushReachedEnd += OnRushDespawned;
    }

    private void OnDisable()
    {
        RushEnemy.OnRushReachedEnd -= OnRushDespawned;
    }

    private void OnRushDespawned()
    {
        // A Rush despawned (reached an end waypoint), so a new one may spawn later.
        rushSpawned = false;
    }

    public void OnPlayerReachedLevel(int playerLevel)
    {
        if (levelGenerator == null || levelGenerator.generatedLevels == null) return;
        int count = levelGenerator.generatedLevels.Count;
        if (count == 0) return;

        playerLevel = Mathf.Clamp(playerLevel, 0, count - 1);

        // --- Rush enemy (spawn once per active Rush) ---
        if (!rushSpawned && playerLevel >= rushBehindOffset)
        {
            // Roll the spawn chance; only spawn if it passes.
            if (Random.Range(0f, 100f) <= rushSpawnChance)
            {
                int rushIndex = Mathf.Clamp(playerLevel - rushBehindOffset, 0, count - 1);
                GameObject rushLevel = levelGenerator.generatedLevels[rushIndex];
                if (rushLevel != null && rushPrefab != null)
                {
                    // Rebuild waypoint connections so Rush follows the current layout.
                    Waypoint.RebuildAllConnections();

                    GameObject rush = Instantiate(rushPrefab, rushLevel.transform.position, Quaternion.identity);
                    RushEnemy rushEnemy = rush.GetComponent<RushEnemy>();
                    if (rushEnemy != null)
                    {
                        rushEnemy.SetSpeeds(rushSpeed, rushSprintSpeed);

                        var waypoints = new List<Transform>();
                        int end = Mathf.Min(playerLevel, count - 1);
                        for (int i = rushIndex; i <= end; i++)
                        {
                            if (levelGenerator.generatedLevels[i] != null)
                            {
                                waypoints.Add(levelGenerator.generatedLevels[i].transform);
                            }
                        }
                        rushEnemy.SetWaypoints(waypoints);
                    }
                    rushSpawned = true;
                }
            }
        }

        // Safe room is now placed during level generation (see LevelGenerator),
        // not at runtime, so there is nothing to do here.
    }
}
