using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

[CustomEditor(typeof(DialogueStarterByName))]
public class DialogueStarterByNameEditor : Editor
{
    private DialogueDataNPC[] allDialogueData;
    private string[] npcNames;
    private int selectedIndex = -1;

    private void OnEnable()
    {
        LoadDialogueData();
    }

    private void LoadDialogueData()
    {
        allDialogueData = Resources.FindObjectsOfTypeAll<DialogueDataNPC>();

        if (allDialogueData == null || allDialogueData.Length == 0)
        {
            npcNames = new string[] { "No DialogueDataNPC found" };
            return;
        }

        npcNames = new string[allDialogueData.Length];
        string currentNpcId = serializedObject.FindProperty("npcId").stringValue;

        selectedIndex = -1;

        for (int i = 0; i < allDialogueData.Length; i++)
        {
            if (allDialogueData[i] != null)
            {
                string displayName = string.IsNullOrEmpty(allDialogueData[i].npcId)
                    ? allDialogueData[i].name
                    : allDialogueData[i].npcId;

                npcNames[i] = $"{displayName}  ({allDialogueData[i].name})";

                if (allDialogueData[i].npcId == currentNpcId)
                    selectedIndex = i;
            }
            else
            {
                npcNames[i] = "Missing";
            }
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Dialogue NPC Setup", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        DrawDefaultInspector();

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Quick Select", EditorStyles.boldLabel);

        if (allDialogueData == null || allDialogueData.Length == 0)
        {
            EditorGUILayout.HelpBox("No DialogueDataNPC assets found in the project.", MessageType.Info);
            if (GUILayout.Button("Refresh"))
                LoadDialogueData();
            serializedObject.ApplyModifiedProperties();
            return;
        }

        int newIndex = EditorGUILayout.Popup("Dialogue Data", selectedIndex, npcNames);

        if (newIndex != selectedIndex && newIndex >= 0 && newIndex < allDialogueData.Length)
        {
            selectedIndex = newIndex;
            DialogueDataNPC selected = allDialogueData[selectedIndex];
            if (selected != null)
            {
                Undo.RecordObject(target, "Select Dialogue Data");
                serializedObject.FindProperty("npcId").stringValue = selected.npcId;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        if (selectedIndex >= 0 && selectedIndex < allDialogueData.Length && allDialogueData[selectedIndex] != null)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Selected:", allDialogueData[selectedIndex].name);

            string npcId = allDialogueData[selectedIndex].npcId;
            int lineCount = allDialogueData[selectedIndex].lines != null ? allDialogueData[selectedIndex].lines.Length : 0;

            EditorGUILayout.LabelField("NPC ID", npcId);
            EditorGUILayout.LabelField("Lines", lineCount.ToString());
        }

        EditorGUILayout.Space(4);
        if (GUILayout.Button("Refresh"))
            LoadDialogueData();

        serializedObject.ApplyModifiedProperties();
    }
}
