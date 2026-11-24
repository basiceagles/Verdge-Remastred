using UnityEngine;

/// <summary>
/// Stores metadata about a generated level. Attached to every spawned level so
/// other systems (e.g. EnemyManager) can query its type without parsing names.
/// </summary>
public class LevelInfo : MonoBehaviour
{
    public LevelGenerator.LevelType levelType = LevelGenerator.LevelType.Standard;
}
