#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SteamAchievements))]
public class SteamAchievementsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        SteamAchievements targetScript = (SteamAchievements)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Achievement Debug", EditorStyles.boldLabel);

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to use the debug buttons.", MessageType.Info);
            return;
        }

        if (targetScript.achievements == null || targetScript.achievements.Count == 0)
        {
            EditorGUILayout.HelpBox("No achievements added yet.", MessageType.Warning);
            return;
        }

        if (!Steamworks.SteamClient.IsValid)
        {
            EditorGUILayout.HelpBox("Steam is not initialized. Debug buttons are disabled.", MessageType.Warning);
        }

        GUI.enabled = Steamworks.SteamClient.IsValid;

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Unlock All"))
        {
            targetScript.UnlockAll();
        }
        if (GUILayout.Button("Clear All"))
        {
            targetScript.ClearAll();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        for (int i = 0; i < targetScript.achievements.Count; i++)
        {
            AchievementDefinition def = targetScript.achievements[i];
            if (def == null) continue;

            EditorGUILayout.BeginHorizontal();

            bool unlocked = false;
            if (Steamworks.SteamClient.IsValid)
            {
                unlocked = new Steamworks.Data.Achievement(def.steamID).State;
            }

            string status = unlocked ? "[UNLOCKED]" : "[locked]";
            EditorGUILayout.LabelField($"{def.displayName}  {status}  ({def.steamID})");

            if (GUILayout.Button("Unlock", GUILayout.Width(60)))
            {
                targetScript.UnlockBySteamID(def.steamID);
            }

            if (GUILayout.Button("Clear", GUILayout.Width(60)))
            {
                targetScript.ClearBySteamID(def.steamID);
            }

            EditorGUILayout.EndHorizontal();
        }

        GUI.enabled = true;
    }
}

#endif
