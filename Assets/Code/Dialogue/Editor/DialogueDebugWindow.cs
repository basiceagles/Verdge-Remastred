using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class DialogueDebugWindow : EditorWindow
{
    private readonly List<NpcDialogueSet> sets = new List<NpcDialogueSet>();
    private readonly List<string> flagList = new List<string>();
    private string newFlag = string.Empty;
    private Vector2 scroll;

    [MenuItem("Window/Dialogue Debug")]
    private static void Open()
    {
        GetWindow<DialogueDebugWindow>("Dialogue Debug");
    }

    private void OnEnable()
    {
        DialogueProgress.Changed += Repaint;
        EditorApplication.projectChanged += RefreshSets;
        RefreshSets();
    }

    private void OnDisable()
    {
        DialogueProgress.Changed -= Repaint;
        EditorApplication.projectChanged -= RefreshSets;
    }

    private void RefreshSets()
    {
        sets.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(AssetDatabase.GUIDToAssetPath(guid));
            if (set != null)
                sets.Add(set);
        }
        Repaint();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("Вне Play Mode правки сразу пишутся в PlayerPrefs и будут действовать при следующем запуске.", MessageType.Info);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        DrawFlags();
        EditorGUILayout.Space(10f);
        DrawCounters();
        EditorGUILayout.Space(10f);
        DrawMeetings();

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("Сбросить весь прогресс диалогов")
            && EditorUtility.DisplayDialog("Сброс", "Удалить все флаги и прогресс встреч?", "Сбросить", "Отмена"))
        {
            DialogueProgress.ResetAll();
        }
    }

    private void DrawFlags()
    {
        EditorGUILayout.LabelField("Флаги игрока", EditorStyles.boldLabel);

        // Флаги из реестра плюс те, что реально стоят у игрока
        flagList.Clear();
        flagList.AddRange(DialogueFlagGUI.GetRegistryFlags());
        foreach (string flag in DialogueProgress.GetAllFlags())
        {
            if (!flagList.Contains(flag))
                flagList.Add(flag);
        }
        flagList.Sort(StringComparer.Ordinal);

        if (flagList.Count == 0)
            EditorGUILayout.LabelField("Флагов пока нет", EditorStyles.miniLabel);

        foreach (string flag in flagList)
        {
            bool has = DialogueProgress.HasFlag(flag);
            string label = DialogueFlagGUI.IsKnown(flag) ? flag : flag + "  (нет в реестре)";

            bool newHas = EditorGUILayout.ToggleLeft(label, has);
            if (newHas != has)
            {
                if (newHas)
                    DialogueProgress.SetFlag(flag);
                else
                    DialogueProgress.RemoveFlag(flag);
                GUIUtility.ExitGUI();
            }
        }

        EditorGUILayout.BeginHorizontal();
        newFlag = EditorGUILayout.TextField(newFlag);
        GUI.enabled = !string.IsNullOrEmpty(newFlag.Trim());
        if (GUILayout.Button("Поставить", GUILayout.Width(80f)))
        {
            DialogueProgress.SetFlag(newFlag.Trim());
            newFlag = string.Empty;
            GUI.FocusControl(null);
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();
    }

    private void DrawCounters()
    {
        EditorGUILayout.LabelField("Счетчики игрока", EditorStyles.boldLabel);

        // Счетчики из реестра плюс те, что реально есть у игрока
        var names = DialogueFlagGUI.GetRegistryCounters();
        foreach (var pair in DialogueProgress.GetAllCounters())
        {
            if (!names.Contains(pair.Key))
                names.Add(pair.Key);
        }
        names.Sort(StringComparer.Ordinal);

        foreach (string counter in names)
        {
            int value = DialogueProgress.GetCounter(counter);

            EditorGUILayout.BeginHorizontal();
            int newValue = EditorGUILayout.IntField(counter, value);
            if (GUILayout.Button("+1", EditorStyles.miniButton, GUILayout.Width(30f)))
                newValue = value + 1;
            EditorGUILayout.EndHorizontal();

            if (newValue != value)
            {
                DialogueProgress.SetCounter(counter, newValue);
                GUIUtility.ExitGUI();
            }
        }
    }

    private void DrawMeetings()
    {
        EditorGUILayout.LabelField("Встречи с NPC", EditorStyles.boldLabel);

        if (sets.Count == 0)
            EditorGUILayout.LabelField("Нет ни одного NpcDialogueSet", EditorStyles.miniLabel);

        foreach (var set in sets)
        {
            if (set == null || set.meetings == null || set.meetings.Length == 0) continue;

            var ids = new List<string>();
            foreach (var meeting in set.meetings)
            {
                ids.Add(meeting != null && !string.IsNullOrEmpty(meeting.id) ? meeting.id : "?");
            }

            NpcDialogueSet.Meeting current = set.GetCurrentMeeting();
            int selected = Mathf.Max(0, Array.IndexOf(set.meetings, current));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(set.name, EditorStyles.label, GUILayout.Width(180f)))
                EditorGUIUtility.PingObject(set);

            int newSelected = EditorGUILayout.Popup(selected, ids.ToArray());
            if (newSelected != selected && set.meetings[newSelected] != null)
            {
                DialogueProgress.SetMeeting(set.ProgressKey, set.meetings[newSelected].id);
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
