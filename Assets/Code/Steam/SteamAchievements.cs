using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class AchievementDefinition
{
    [Tooltip("Friendly name used in code. Example: SteamAchievements.Unlock(\"FirstBlood\").")]
    public string displayName;

    [Tooltip("Steamworks API name for this achievement (from the Steamworks dashboard).")]
    public string steamID;

    [Tooltip("Optional description, shown in the inspector only.")]
    public string description;
}

public class SteamAchievements : MonoBehaviour
{
    public static SteamAchievements Instance { get; private set; }

    [Header("Steam")]
    [Tooltip("App ID from the Steamworks dashboard.")]
    public uint appID = 4187280;

    [Tooltip("Initialize Steam automatically in Start(). Disable if another object already does it.")]
    public bool autoInit = true;

    [Header("Achievements")]
    [Tooltip("Every achievement in the game. The Steamworks API name is what Steam actually uses; displayName is what you call it with in code.")]
    public List<AchievementDefinition> achievements = new List<AchievementDefinition>();

    private Dictionary<string, AchievementDefinition> byDisplayName;
    private Dictionary<string, AchievementDefinition> bySteamID;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        RebuildLookups();
    }

    private void Start()
    {
        if (autoInit && SteamIntegration.Instance == null && !Steamworks.SteamClient.IsValid)
        {
            try
            {
                Steamworks.SteamClient.Init(appID);
            }
            catch (Exception e)
            {
                Debug.LogError("SteamAchievements: Steam init failed. " + e.Message);
            }
        }
    }

    private void Update()
    {
        if (SteamIntegration.Instance != null) return;
        if (Steamworks.SteamClient.IsValid)
        {
            Steamworks.SteamClient.RunCallbacks();
        }
    }

    private void OnApplicationQuit()
    {
        if (SteamIntegration.Instance != null) return;
        if (Steamworks.SteamClient.IsValid)
        {
            Steamworks.SteamClient.Shutdown();
        }
    }

    // ---------------- LOOKUP ----------------

    private void RebuildLookups()
    {
        if (byDisplayName == null) byDisplayName = new Dictionary<string, AchievementDefinition>();
        if (bySteamID == null) bySteamID = new Dictionary<string, AchievementDefinition>();

        byDisplayName.Clear();
        bySteamID.Clear();

        foreach (AchievementDefinition def in achievements)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.steamID)) continue;

            if (!string.IsNullOrWhiteSpace(def.displayName) && !byDisplayName.ContainsKey(def.displayName))
            {
                byDisplayName[def.displayName] = def;
            }

            if (!bySteamID.ContainsKey(def.steamID))
            {
                bySteamID[def.steamID] = def;
            }
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying) return;
        RebuildLookups();
    }

    private static bool TryGetDefinition(string nameOrID, out AchievementDefinition def)
    {
        def = null;

        if (Instance == null)
        {
            Debug.LogError("SteamAchievements: Instance not found in scene. Add the SteamAchievements object to your scene.");
            return false;
        }

        if (!string.IsNullOrEmpty(nameOrID) && Instance.byDisplayName != null && Instance.byDisplayName.TryGetValue(nameOrID, out def))
        {
            return true;
        }

        if (Instance.bySteamID != null && Instance.bySteamID.TryGetValue(nameOrID, out def))
        {
            return true;
        }

        Debug.LogWarning($"SteamAchievements: No achievement registered with name or ID '{nameOrID}'.");
        return false;
    }

    private static bool IsSteamReady(out AchievementDefinition def, string nameOrID)
    {
        if (!TryGetDefinition(nameOrID, out def)) return false;

        if (!Steamworks.SteamClient.IsValid)
        {
            Debug.LogWarning($"SteamAchievements: Steam is not initialized, cannot modify '{def.displayName}'.");
            return false;
        }

        return true;
    }

    // ---------------- PUBLIC API (use this everywhere) ----------------

    /// <summary>
    /// Unlock an achievement by its display name or Steam ID. No-op if already unlocked.
    /// </summary>
    public static void Unlock(string nameOrID)
    {
        if (!IsSteamReady(out AchievementDefinition def, nameOrID)) return;

        var achievement = new Steamworks.Data.Achievement(def.steamID);

        if (achievement.State)
        {
            Debug.Log($"SteamAchievements: '{def.displayName}' is already unlocked.");
            return;
        }

        achievement.Trigger();
        Debug.Log($"SteamAchievements: Unlocked '{def.displayName}' ({def.steamID}).");
    }

    /// <summary>
    /// Force-unlock an achievement by its display name or Steam ID, even if already unlocked.
    /// </summary>
    public static void ForceUnlock(string nameOrID)
    {
        if (!IsSteamReady(out AchievementDefinition def, nameOrID)) return;

        var achievement = new Steamworks.Data.Achievement(def.steamID);
        achievement.Trigger();
        Debug.Log($"SteamAchievements: Forced unlock '{def.displayName}' ({def.steamID}).");
    }

    /// <summary>
    /// Reset an achievement to locked by its display name or Steam ID.
    /// </summary>
    public static void Clear(string nameOrID)
    {
        if (!IsSteamReady(out AchievementDefinition def, nameOrID)) return;

        var achievement = new Steamworks.Data.Achievement(def.steamID);
        achievement.Clear();
        Debug.Log($"SteamAchievements: Cleared '{def.displayName}' ({def.steamID}).");
    }

    /// <summary>
    /// Check if an achievement is unlocked by its display name or Steam ID.
    /// </summary>
    public static bool IsUnlocked(string nameOrID)
    {
        if (!TryGetDefinition(nameOrID, out AchievementDefinition def)) return false;
        if (!Steamworks.SteamClient.IsValid) return false;

        return new Steamworks.Data.Achievement(def.steamID).State;
    }

    // ---------------- DEBUG HELPERS (used by the inspector buttons) ----------------

    public void UnlockBySteamID(string steamID)
    {
        ForceUnlock(steamID);
    }

    public void ClearBySteamID(string steamID)
    {
        Clear(steamID);
    }

    public void UnlockAll()
    {
        foreach (AchievementDefinition def in achievements)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.steamID)) continue;
            new Steamworks.Data.Achievement(def.steamID).Trigger();
        }

        Debug.Log("SteamAchievements: All achievements unlocked.");
    }

    public void ClearAll()
    {
        foreach (AchievementDefinition def in achievements)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.steamID)) continue;
            new Steamworks.Data.Achievement(def.steamID).Clear();
        }

        Debug.Log("SteamAchievements: All achievements cleared.");
    }
}
