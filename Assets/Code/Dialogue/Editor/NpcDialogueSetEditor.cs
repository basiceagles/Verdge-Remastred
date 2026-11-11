using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization;

[CustomEditor(typeof(NpcDialogueSet))]
public class NpcDialogueSetEditor : Editor
{
    private const string StayOption = "Остаться на этой встрече";

    private SerializedProperty npcIdProp;
    private SerializedProperty meetingsProp;

    private readonly List<string> meetingIds = new List<string>();
    private readonly HashSet<string> duplicateIds = new HashSet<string>();

    private void OnEnable()
    {
        npcIdProp = serializedObject.FindProperty("npcId");
        meetingsProp = serializedObject.FindProperty("meetings");
        DialogueProgress.Changed += Repaint;
    }

    private void OnDisable()
    {
        DialogueProgress.Changed -= Repaint;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        CollectMeetingIds();

        var set = (NpcDialogueSet)target;

        EditorGUILayout.PropertyField(npcIdProp);
        if (string.IsNullOrEmpty(npcIdProp.stringValue))
            EditorGUILayout.HelpBox("npcId пустой. Прогресс будет храниться по имени ассета.", MessageType.Info);

        NpcDialogueSet.Meeting current = set.GetCurrentMeeting();
        string currentId = current != null ? current.id : null;

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Сейчас у игрока", string.IsNullOrEmpty(currentId) ? "-" : currentId);
        if (GUILayout.Button("Сбросить на старт", EditorStyles.miniButton, GUILayout.Width(120f)))
        {
            DialogueProgress.SetMeeting(set.ProgressKey, string.Empty);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6f);

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            DrawMeeting(i, currentId);
        }

        if (GUILayout.Button("+ Встреча"))
        {
            AddMeeting();
        }

        foreach (var id in FindUnreachable(set))
        {
            EditorGUILayout.HelpBox("Встреча " + id + " недостижима со старта.", MessageType.Warning);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void Commit()
    {
        serializedObject.ApplyModifiedProperties();
        GUIUtility.ExitGUI();
    }

    private void CollectMeetingIds()
    {
        meetingIds.Clear();
        duplicateIds.Clear();

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            string id = meetingsProp.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
            if (string.IsNullOrEmpty(id)) continue;

            if (meetingIds.Contains(id))
                duplicateIds.Add(id);
            else
                meetingIds.Add(id);
        }
    }

    private void DrawMeeting(int index, string currentId)
    {
        SerializedProperty meeting = meetingsProp.GetArrayElementAtIndex(index);
        SerializedProperty idProp = meeting.FindPropertyRelative("id");
        SerializedProperty dialogueProp = meeting.FindPropertyRelative("dialogue");
        SerializedProperty nextProp = meeting.FindPropertyRelative("next");
        SerializedProperty defaultNextProp = meeting.FindPropertyRelative("defaultNextId");
        string id = idProp.stringValue;
        bool isCurrent = !string.IsNullOrEmpty(id) && id == currentId;

        Color oldBackground = GUI.backgroundColor;
        if (isCurrent)
            GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = oldBackground;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(index == 0 ? "Старт" : string.Empty, EditorStyles.miniBoldLabel, GUILayout.Width(36f));

        Color oldColor = GUI.color;
        if (string.IsNullOrEmpty(id) || duplicateIds.Contains(id))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        EditorGUI.BeginChangeCheck();
        string newId = EditorGUILayout.DelayedTextField(id, GUILayout.Width(70f));
        if (EditorGUI.EndChangeCheck())
        {
            RenameMeeting(idProp, id, newId.Trim());
        }
        GUI.color = oldColor;

        EditorGUILayout.PropertyField(dialogueProp, GUIContent.none);

        if (dialogueProp.objectReferenceValue != null)
        {
            if (GUILayout.Button("Открыть", EditorStyles.miniButton, GUILayout.Width(60f)))
            {
                Selection.activeObject = dialogueProp.objectReferenceValue;
            }
        }
        else if (GUILayout.Button(new GUIContent("Создать", "Создать новый разговор рядом с этим ассетом"), EditorStyles.miniButton, GUILayout.Width(60f)))
        {
            CreateDialogue(dialogueProp, id);
        }

        if (DrawMoveButtons(meetingsProp, index))
            Commit();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            meetingsProp.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        if (isCurrent)
            EditorGUILayout.LabelField("Эта встреча будет при следующем разговоре", EditorStyles.miniLabel);

        for (int i = 0; i < nextProp.arraySize; i++)
        {
            DrawBranch(nextProp, i);
        }

        EditorGUILayout.BeginHorizontal();
        string label = nextProp.arraySize > 0 ? "Иначе дальше" : "Дальше";
        defaultNextProp.stringValue = DrawMeetingPopup(label, defaultNextProp.stringValue);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Переход по флагам", EditorStyles.miniButton))
        {
            nextProp.arraySize++;
            SerializedProperty branch = nextProp.GetArrayElementAtIndex(nextProp.arraySize - 1);
            branch.FindPropertyRelative("conditions").arraySize = 0;
            branch.FindPropertyRelative("targetMeetingId").stringValue = string.Empty;
            Commit();
        }
        if (!isCurrent && !string.IsNullOrEmpty(id)
            && GUILayout.Button(new GUIContent("Сделать текущей", "Для проверки: следующий разговор начнется с этой встречи"), EditorStyles.miniButton))
        {
            DialogueProgress.SetMeeting(((NpcDialogueSet)target).ProgressKey, id);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawBranch(SerializedProperty nextProp, int index)
    {
        SerializedProperty branch = nextProp.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = branch.FindPropertyRelative("targetMeetingId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        DialogueFlagGUI.DrawConditions(branch.FindPropertyRelative("conditions"), "Если", FlagPrefix);

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawMeetingPopup("Дальше", targetProp.stringValue);
        if (DrawMoveButtons(nextProp, index))
            Commit();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            nextProp.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private string FlagPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? string.Empty : npcIdProp.stringValue + "/"; }
    }

    private string DrawMeetingPopup(string label, string current)
    {
        var options = new List<string> { StayOption };
        options.AddRange(meetingIds);

        int selected = 0;
        if (!string.IsNullOrEmpty(current))
        {
            selected = meetingIds.IndexOf(current) + 1;
            if (selected == 0)
            {
                options.Add("Нет встречи: " + current);
                selected = options.Count - 1;
            }
        }

        Color oldColor = GUI.color;
        if (!string.IsNullOrEmpty(current) && !meetingIds.Contains(current))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        int newSelected = EditorGUILayout.Popup(label, selected, options.ToArray());
        GUI.color = oldColor;

        if (newSelected == selected) return current;
        if (newSelected == 0) return string.Empty;
        if (newSelected <= meetingIds.Count) return meetingIds[newSelected - 1];
        return current;
    }

    private static bool DrawMoveButtons(SerializedProperty array, int index)
    {
        GUI.enabled = index > 0;
        bool moved = false;
        if (GUILayout.Button("↑", EditorStyles.miniButtonLeft, GUILayout.Width(22f)))
        {
            array.MoveArrayElement(index, index - 1);
            moved = true;
        }

        GUI.enabled = index < array.arraySize - 1;
        if (GUILayout.Button("↓", EditorStyles.miniButtonRight, GUILayout.Width(22f)))
        {
            array.MoveArrayElement(index, index + 1);
            moved = true;
        }

        GUI.enabled = true;
        return moved;
    }

    private void AddMeeting()
    {
        int number = meetingsProp.arraySize + 1;
        while (meetingIds.Contains(number.ToString()))
        {
            number++;
        }

        meetingsProp.arraySize++;
        SerializedProperty meeting = meetingsProp.GetArrayElementAtIndex(meetingsProp.arraySize - 1);
        meeting.FindPropertyRelative("id").stringValue = number.ToString();
        meeting.FindPropertyRelative("dialogue").objectReferenceValue = null;
        meeting.FindPropertyRelative("next").arraySize = 0;
        meeting.FindPropertyRelative("defaultNextId").stringValue = string.Empty;

        Commit();
    }

    private void RenameMeeting(SerializedProperty idProp, string oldId, string newId)
    {
        idProp.stringValue = newId;

        if (string.IsNullOrEmpty(oldId) || duplicateIds.Contains(oldId) || oldId == newId)
            return;

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            SerializedProperty meeting = meetingsProp.GetArrayElementAtIndex(i);

            SerializedProperty defaultNext = meeting.FindPropertyRelative("defaultNextId");
            if (defaultNext.stringValue == oldId)
                defaultNext.stringValue = newId;

            SerializedProperty next = meeting.FindPropertyRelative("next");
            for (int j = 0; j < next.arraySize; j++)
            {
                SerializedProperty targetProp = next.GetArrayElementAtIndex(j).FindPropertyRelative("targetMeetingId");
                if (targetProp.stringValue == oldId)
                    targetProp.stringValue = newId;
            }
        }
    }

    private void CreateDialogue(SerializedProperty dialogueProp, string meetingId)
    {
        var set = (NpcDialogueSet)target;
        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(set)).Replace('\\', '/');
        string baseName = (string.IsNullOrEmpty(set.npcId) ? set.name : set.npcId) + "_" + meetingId;
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + baseName + ".asset");

        var data = CreateInstance<DialogueDataNPC>();
        data.npcId = set.npcId;
        data.nodes = new[] { new DialogueNode { id = "start" } };

        // Имя NPC берем из уже привязанного разговора, чтобы не выбирать заново
        DialogueDataNPC source = FindAnyDialogue(set);
        if (source != null)
            data.npcName = new LocalizedString(source.npcName.TableReference, source.npcName.TableEntryReference);

        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();

        dialogueProp.objectReferenceValue = data;
        Commit();
    }

    private static DialogueDataNPC FindAnyDialogue(NpcDialogueSet set)
    {
        if (set.meetings == null) return null;

        foreach (var meeting in set.meetings)
        {
            if (meeting != null && meeting.dialogue != null)
                return meeting.dialogue;
        }
        return null;
    }

    private static List<string> FindUnreachable(NpcDialogueSet set)
    {
        var result = new List<string>();
        if (set.meetings == null || set.meetings.Length == 0) return result;

        var reached = new HashSet<string>();
        var queue = new Queue<NpcDialogueSet.Meeting>();
        queue.Enqueue(set.meetings[0]);

        while (queue.Count > 0)
        {
            NpcDialogueSet.Meeting meeting = queue.Dequeue();
            if (meeting == null || string.IsNullOrEmpty(meeting.id) || !reached.Add(meeting.id)) continue;

            queue.Enqueue(set.FindMeeting(meeting.defaultNextId));
            if (meeting.next == null) continue;

            foreach (var branch in meeting.next)
            {
                if (branch != null) queue.Enqueue(set.FindMeeting(branch.targetMeetingId));
            }
        }

        foreach (var meeting in set.meetings)
        {
            if (meeting != null && !string.IsNullOrEmpty(meeting.id) && !reached.Contains(meeting.id) && !result.Contains(meeting.id))
                result.Add(meeting.id);
        }
        return result;
    }
}
