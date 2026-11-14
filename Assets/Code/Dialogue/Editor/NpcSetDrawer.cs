using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization;

// Общая отрисовка и правка встреч NPC. Ей пользуются инспектор сета и окно "Сюжет".
// Методы с GUI в имени вызываются только из IMGUI
public class NpcSetDrawer
{
    public const string StayOption = "Остаться на этой встрече";

    public readonly SerializedObject serializedObject;
    public readonly SerializedProperty npcIdProp;
    public readonly SerializedProperty meetingsProp;

    public readonly List<string> meetingIds = new List<string>();
    public readonly HashSet<string> duplicateIds = new HashSet<string>();

    public NpcSetDrawer(SerializedObject serializedObject)
    {
        this.serializedObject = serializedObject;
        npcIdProp = serializedObject.FindProperty("npcId");
        meetingsProp = serializedObject.FindProperty("meetings");
    }

    public NpcDialogueSet Set
    {
        get { return (NpcDialogueSet)serializedObject.targetObject; }
    }

    public string FlagPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? string.Empty : npcIdProp.stringValue + "/"; }
    }

    // Встреча, которая будет у игрока при следующем разговоре
    public string CurrentMeetingId
    {
        get
        {
            NpcDialogueSet.Meeting current = Set.GetCurrentMeeting();
            return current != null ? current.id : null;
        }
    }

    public void Refresh()
    {
        meetingIds.Clear();
        duplicateIds.Clear();

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            string id = GetMeeting(i).FindPropertyRelative("id").stringValue;
            if (string.IsNullOrEmpty(id)) continue;

            if (meetingIds.Contains(id))
                duplicateIds.Add(id);
            else
                meetingIds.Add(id);
        }
    }

    private void Apply()
    {
        serializedObject.ApplyModifiedProperties();
        Refresh();
    }

    private void CommitGUI()
    {
        Apply();
        GUIUtility.ExitGUI();
    }

    public SerializedProperty GetMeeting(int index)
    {
        return meetingsProp.GetArrayElementAtIndex(index);
    }

    public int FindMeetingIndex(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            if (GetMeeting(i).FindPropertyRelative("id").stringValue == id)
                return i;
        }
        return -1;
    }

    public bool IsBroken(string targetId)
    {
        return !string.IsNullOrEmpty(targetId) && !meetingIds.Contains(targetId);
    }

    // branchIndex -1 значит "дальше" по умолчанию
    public SerializedProperty GetTargetProp(int meetingIndex, int branchIndex)
    {
        SerializedProperty meeting = GetMeeting(meetingIndex);
        if (branchIndex < 0)
            return meeting.FindPropertyRelative("defaultNextId");

        return meeting.FindPropertyRelative("next").GetArrayElementAtIndex(branchIndex).FindPropertyRelative("targetMeetingId");
    }

    // ============ Правки ============

    public string AddMeeting(SerializedProperty linkFrom, Vector2 position)
    {
        int number = meetingsProp.arraySize + 1;
        while (meetingIds.Contains(number.ToString()))
        {
            number++;
        }

        meetingsProp.arraySize++;
        SerializedProperty meeting = GetMeeting(meetingsProp.arraySize - 1);
        meeting.FindPropertyRelative("id").stringValue = number.ToString();
        meeting.FindPropertyRelative("dialogue").objectReferenceValue = null;
        meeting.FindPropertyRelative("next").arraySize = 0;
        meeting.FindPropertyRelative("defaultNextId").stringValue = string.Empty;
        meeting.FindPropertyRelative("editorPosition").vector2Value = position;
        meeting.FindPropertyRelative("conditions").arraySize = 0;
        meeting.FindPropertyRelative("counterConditions").arraySize = 0;
        meeting.FindPropertyRelative("waitRuns").intValue = 0;
        meeting.FindPropertyRelative("whileWaiting").enumValueIndex = (int)NpcDialogueSet.WaitingMode.Auto;
        meeting.FindPropertyRelative("reminderDialogue").objectReferenceValue = null;

        if (linkFrom != null)
            linkFrom.stringValue = number.ToString();

        Apply();
        return number.ToString();
    }

    // Разговоры встреч не удаляются, только отвязываются
    public void DeleteMeetings(List<int> indices)
    {
        if (indices == null || indices.Count == 0) return;

        var removedIds = new HashSet<string>();
        var sorted = new List<int>(indices);
        sorted.Sort();

        for (int i = sorted.Count - 1; i >= 0; i--)
        {
            int index = sorted[i];
            if (index < 0 || index >= meetingsProp.arraySize) continue;

            removedIds.Add(GetMeeting(index).FindPropertyRelative("id").stringValue);
            meetingsProp.DeleteArrayElementAtIndex(index);
        }

        for (int i = 0; i < meetingsProp.arraySize; i++)
        {
            SerializedProperty meeting = GetMeeting(i);
            ClearIfRemoved(meeting.FindPropertyRelative("defaultNextId"), removedIds);

            SerializedProperty next = meeting.FindPropertyRelative("next");
            for (int j = 0; j < next.arraySize; j++)
                ClearIfRemoved(next.GetArrayElementAtIndex(j).FindPropertyRelative("targetMeetingId"), removedIds);
        }

        Apply();
    }

    private static void ClearIfRemoved(SerializedProperty prop, HashSet<string> removedIds)
    {
        if (removedIds.Contains(prop.stringValue))
            prop.stringValue = string.Empty;
    }

    public void SetTarget(SerializedProperty targetProp, string targetId)
    {
        targetProp.stringValue = targetId ?? string.Empty;
        Apply();
    }

    public void MakeStart(int index)
    {
        if (index <= 0) return;
        meetingsProp.MoveArrayElement(index, 0);
        Apply();
    }

    public void AddBranch(int meetingIndex)
    {
        SerializedProperty next = GetMeeting(meetingIndex).FindPropertyRelative("next");
        next.arraySize++;
        SerializedProperty branch = next.GetArrayElementAtIndex(next.arraySize - 1);
        branch.FindPropertyRelative("conditions").arraySize = 0;
        branch.FindPropertyRelative("targetMeetingId").stringValue = string.Empty;
        Apply();
    }

    public void RenameMeeting(SerializedProperty idProp, string oldId, string newId)
    {
        idProp.stringValue = newId;

        if (!string.IsNullOrEmpty(oldId) && !duplicateIds.Contains(oldId) && oldId != newId)
        {
            for (int i = 0; i < meetingsProp.arraySize; i++)
            {
                SerializedProperty meeting = GetMeeting(i);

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

        Apply();
    }

    public DialogueDataNPC CreateDialogue(int meetingIndex)
    {
        SerializedProperty meeting = GetMeeting(meetingIndex);
        string meetingId = meeting.FindPropertyRelative("id").stringValue;

        DialogueDataNPC data = CreateDialogueAsset(meetingId);
        meeting.FindPropertyRelative("dialogue").objectReferenceValue = data;
        Apply();
        return data;
    }

    // Новый разговор рядом с ассетом сета, с уже заполненными npcId и именем
    private DialogueDataNPC CreateDialogueAsset(string suffix)
    {
        var set = Set;
        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(set)).Replace('\\', '/');
        string baseName = (string.IsNullOrEmpty(set.npcId) ? set.name : set.npcId) + "_" + suffix;
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + baseName + ".asset");

        var data = ScriptableObject.CreateInstance<DialogueDataNPC>();
        data.npcId = set.npcId;
        data.nodes = new[] { new DialogueNode { id = "start" } };

        // Имя NPC берем из уже привязанного разговора, чтобы не выбирать заново
        DialogueDataNPC source = FindAnyDialogue(set);
        if (source != null)
            data.npcName = new LocalizedString(source.npcName.TableReference, source.npcName.TableEntryReference);

        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        return data;
    }

    // ============ Когда встреча может начаться ============

    private void DrawAvailabilityGUI(SerializedProperty meeting)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Когда может начаться", EditorStyles.miniBoldLabel);

        DialogueFlagGUI.DrawConditions(meeting.FindPropertyRelative("conditions"), "Если флаги", FlagPrefix);
        DialogueFlagGUI.DrawCounterConditions(meeting.FindPropertyRelative("counterConditions"), "Если счетчики");

        SerializedProperty waitRuns = meeting.FindPropertyRelative("waitRuns");
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(new GUIContent("Пауза, забегов", "Сколько забегов должно пройти после прошлой встречи. 0 значит без паузы"),
            EditorStyles.miniLabel, GUILayout.Width(90f));
        waitRuns.intValue = Mathf.Max(0, EditorGUILayout.IntField(waitRuns.intValue, GUILayout.Width(40f)));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private static readonly string[] WaitingModeNames = { "Авто", "Повторять эту встречу", "Болтовня", "Свой разговор-напоминание" };

    // Что NPC говорит, когда встреча пройдена, а следующей пока нет
    private void DrawWaitingGUI(SerializedProperty meeting)
    {
        SerializedProperty mode = meeting.FindPropertyRelative("whileWaiting");
        mode.enumValueIndex = EditorGUILayout.Popup(new GUIContent("Пока следующей нет",
            "Авто: если ждем решения игрока (флаг), встреча повторяется, и он может передумать. "
            + "Если ждем забегов или история кончилась, звучит болтовня"),
            mode.enumValueIndex, WaitingModeNames);

        if (mode.enumValueIndex != (int)NpcDialogueSet.WaitingMode.Reminder) return;

        SerializedProperty reminder = meeting.FindPropertyRelative("reminderDialogue");
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Напоминание", EditorStyles.miniLabel, GUILayout.Width(80f));
        EditorGUILayout.PropertyField(reminder, GUIContent.none);
        if (reminder.objectReferenceValue == null
            && GUILayout.Button("Создать", EditorStyles.miniButton, GUILayout.Width(60f)))
        {
            reminder.objectReferenceValue = CreateDialogueAsset(meeting.FindPropertyRelative("id").stringValue + "_reminder");
            CommitGUI();
        }
        EditorGUILayout.EndHorizontal();

        if (reminder.objectReferenceValue == null)
            EditorGUILayout.LabelField("Без разговора будет болтовня", EditorStyles.miniLabel);
    }

    // ============ Реакции ============

    public void DrawReactionsGUI(System.Action<DialogueDataNPC> openDialogue)
    {
        SerializedProperty reactions = serializedObject.FindProperty("reactions");

        EditorGUILayout.LabelField("Реакции", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Разговоры вне очереди. Срабатывают первыми, когда выполнены условия. Пример: «впервые умер от босса».",
            EditorStyles.wordWrappedMiniLabel);

        for (int i = 0; i < reactions.arraySize; i++)
        {
            SerializedProperty reaction = reactions.GetArrayElementAtIndex(i);
            string reactionId = reaction.FindPropertyRelative("id").stringValue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            SerializedProperty idProp = reaction.FindPropertyRelative("id");
            idProp.stringValue = EditorGUILayout.DelayedTextField(idProp.stringValue, GUILayout.Width(110f));

            SerializedProperty dialogueProp = reaction.FindPropertyRelative("dialogue");
            EditorGUILayout.PropertyField(dialogueProp, GUIContent.none);

            var dialogue = dialogueProp.objectReferenceValue as DialogueDataNPC;
            if (dialogue != null)
            {
                if (GUILayout.Button("Открыть", EditorStyles.miniButton, GUILayout.Width(60f)))
                {
                    if (openDialogue != null) openDialogue(dialogue);
                    else Selection.activeObject = dialogue;
                }
            }
            else if (GUILayout.Button("Создать", EditorStyles.miniButton, GUILayout.Width(60f)))
            {
                dialogueProp.objectReferenceValue = CreateDialogueAsset("reaction_" + reactionId);
                CommitGUI();
            }

            if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
            {
                reactions.DeleteArrayElementAtIndex(i);
                CommitGUI();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            SerializedProperty once = reaction.FindPropertyRelative("once");
            once.boolValue = GUILayout.Toggle(once.boolValue, new GUIContent("Один раз", "Сыгранная реакция больше не повторится"), GUILayout.Width(80f));
            GUILayout.Label("Приоритет", EditorStyles.miniLabel, GUILayout.Width(60f));
            SerializedProperty priority = reaction.FindPropertyRelative("priority");
            priority.intValue = EditorGUILayout.IntField(priority.intValue, GUILayout.Width(40f));
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(reactionId) && DialogueProgress.IsReactionPlayed(Set.ProgressKey, reactionId))
                GUILayout.Label("уже сыграна", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            DialogueFlagGUI.DrawConditions(reaction.FindPropertyRelative("conditions"), "Если флаги", FlagPrefix);
            DialogueFlagGUI.DrawCounterConditions(reaction.FindPropertyRelative("counterConditions"), "Если счетчики");

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ Реакция", EditorStyles.miniButton))
        {
            reactions.arraySize++;
            SerializedProperty added = reactions.GetArrayElementAtIndex(reactions.arraySize - 1);
            added.FindPropertyRelative("id").stringValue = "reaction" + reactions.arraySize;
            added.FindPropertyRelative("dialogue").objectReferenceValue = null;
            added.FindPropertyRelative("conditions").arraySize = 0;
            added.FindPropertyRelative("counterConditions").arraySize = 0;
            added.FindPropertyRelative("priority").intValue = 0;
            added.FindPropertyRelative("once").boolValue = true;
            CommitGUI();
        }
    }

    // ============ Болтовня ============

    public void DrawBarksGUI()
    {
        SerializedProperty barks = serializedObject.FindProperty("barks");
        var collection = DialogueLocalizationGUI.GetDefaultCollection(null);
        string keyHint = (string.IsNullOrEmpty(npcIdProp.stringValue) ? Set.name : npcIdProp.stringValue) + "_bark";

        EditorGUILayout.LabelField("Болтовня", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Короткие фразы, когда нового сказать нечего. Выбирается случайная подходящая.",
            EditorStyles.wordWrappedMiniLabel);

        for (int i = 0; i < barks.arraySize; i++)
        {
            SerializedProperty bark = barks.GetArrayElementAtIndex(i);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Фраза " + (i + 1), EditorStyles.miniBoldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Печать, с", EditorStyles.miniLabel, GUILayout.Width(55f));
            SerializedProperty duration = bark.FindPropertyRelative("duration");
            duration.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(duration.floatValue, GUILayout.Width(40f)));
            if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
            {
                var keys = DialogueLocalizationSync.CollectKeys(bark);
                barks.DeleteArrayElementAtIndex(i);
                Apply();
                DialogueLocalizationSync.RemoveUnusedKeys(keys);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();

            DialogueLocalizationGUI.DrawField(bark.FindPropertyRelative("text"), collection, keyHint);
            DialogueFlagGUI.DrawConditions(bark.FindPropertyRelative("conditions"), "Если флаги", FlagPrefix);
            DialogueFlagGUI.DrawCounterConditions(bark.FindPropertyRelative("counterConditions"), "Если счетчики");

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ Фраза", EditorStyles.miniButton))
        {
            barks.arraySize++;
            SerializedProperty added = barks.GetArrayElementAtIndex(barks.arraySize - 1);
            DialogueLocalizationGUI.Clear(added.FindPropertyRelative("text"));
            added.FindPropertyRelative("duration").floatValue = 0f;
            added.FindPropertyRelative("conditions").arraySize = 0;
            added.FindPropertyRelative("counterConditions").arraySize = 0;
            CommitGUI();
        }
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

    // ============ Отрисовка ============

    public void DrawSetSettingsGUI()
    {
        EditorGUILayout.PropertyField(npcIdProp);
        if (string.IsNullOrEmpty(npcIdProp.stringValue))
            EditorGUILayout.HelpBox("npcId пустой. Прогресс будет храниться по имени ассета.", MessageType.Info);

        EditorGUILayout.PropertyField(serializedObject.FindProperty("npcTypingSound"),
            new GUIContent("Голос персонажа (звук печати)", "Во всех разговорах персонажа. Без клипа берется базовый звук NPC из настроек диалогов"), true);

        string currentId = CurrentMeetingId;

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Сейчас у игрока", string.IsNullOrEmpty(currentId) ? "-" : currentId);
        if (GUILayout.Button("Сбросить на старт", EditorStyles.miniButton, GUILayout.Width(120f)))
        {
            DialogueProgress.SetMeeting(Set.ProgressKey, string.Empty);
        }
        EditorGUILayout.EndHorizontal();
    }

    public void DrawUnreachableGUI()
    {
        foreach (var id in FindUnreachable(Set))
        {
            EditorGUILayout.HelpBox("Встреча " + id + " недостижима со старта.", MessageType.Warning);
        }
    }

    // Встреча целиком, как в инспекторе сета
    public void DrawMeetingGUI(int index, string currentId, System.Action<DialogueDataNPC> openDialogue)
    {
        SerializedProperty meeting = GetMeeting(index);
        string id = meeting.FindPropertyRelative("id").stringValue;
        bool isCurrent = !string.IsNullOrEmpty(id) && id == currentId;

        Color oldBackground = GUI.backgroundColor;
        if (isCurrent)
            GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = oldBackground;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(index == 0 ? "Старт" : string.Empty, EditorStyles.miniBoldLabel, GUILayout.Width(36f));
        DrawIdFieldGUI(meeting, 70f);
        DrawDialogueFieldGUI(index, openDialogue);

        if (DrawMoveButtonsGUI(meetingsProp, index))
            CommitGUI();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            DeleteMeetings(new List<int> { index });
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();

        if (isCurrent)
            EditorGUILayout.LabelField("Эта встреча будет при следующем разговоре", EditorStyles.miniLabel);

        DrawTransitionsGUI(index, isCurrent);

        EditorGUILayout.EndVertical();
    }

    public void DrawIdFieldGUI(SerializedProperty meeting, float width)
    {
        SerializedProperty idProp = meeting.FindPropertyRelative("id");
        string id = idProp.stringValue;

        Color oldColor = GUI.color;
        if (string.IsNullOrEmpty(id) || duplicateIds.Contains(id))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        EditorGUI.BeginChangeCheck();
        string newId = EditorGUILayout.DelayedTextField(id, GUILayout.Width(width));
        if (EditorGUI.EndChangeCheck())
            RenameMeeting(idProp, id, newId.Trim());

        GUI.color = oldColor;
    }

    // openDialogue null значит выделить ассет в Project
    public void DrawDialogueFieldGUI(int index, System.Action<DialogueDataNPC> openDialogue)
    {
        SerializedProperty dialogueProp = GetMeeting(index).FindPropertyRelative("dialogue");
        EditorGUILayout.PropertyField(dialogueProp, GUIContent.none);

        var dialogue = dialogueProp.objectReferenceValue as DialogueDataNPC;
        if (dialogue != null)
        {
            if (GUILayout.Button("Открыть", EditorStyles.miniButton, GUILayout.Width(60f)))
            {
                if (openDialogue != null)
                    openDialogue(dialogue);
                else
                    Selection.activeObject = dialogue;
            }
        }
        else if (GUILayout.Button(new GUIContent("Создать", "Создать новый разговор рядом с ассетом сета"), EditorStyles.miniButton, GUILayout.Width(60f)))
        {
            CreateDialogue(index);
            GUIUtility.ExitGUI();
        }
    }

    public void DrawTransitionsGUI(int index, bool isCurrent)
    {
        SerializedProperty meeting = GetMeeting(index);
        SerializedProperty nextProp = meeting.FindPropertyRelative("next");
        SerializedProperty defaultNextProp = meeting.FindPropertyRelative("defaultNextId");
        string id = meeting.FindPropertyRelative("id").stringValue;

        DrawAvailabilityGUI(meeting);

        for (int i = 0; i < nextProp.arraySize; i++)
        {
            DrawBranchGUI(nextProp, i);
        }

        string label = nextProp.arraySize > 0 ? "Иначе дальше" : "Дальше";
        defaultNextProp.stringValue = DrawMeetingPopupGUI(label, defaultNextProp.stringValue);

        DrawWaitingGUI(meeting);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Переход по флагам", EditorStyles.miniButton))
        {
            AddBranch(index);
            GUIUtility.ExitGUI();
        }
        if (!isCurrent && !string.IsNullOrEmpty(id)
            && GUILayout.Button(new GUIContent("Сделать текущей", "Для проверки: следующий разговор начнется с этой встречи"), EditorStyles.miniButton))
        {
            DialogueProgress.SetMeeting(Set.ProgressKey, id);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawBranchGUI(SerializedProperty nextProp, int index)
    {
        SerializedProperty branch = nextProp.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = branch.FindPropertyRelative("targetMeetingId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        DialogueFlagGUI.DrawConditions(branch.FindPropertyRelative("conditions"), "Если", FlagPrefix);

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawMeetingPopupGUI("Дальше", targetProp.stringValue);
        if (DrawMoveButtonsGUI(nextProp, index))
            CommitGUI();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            nextProp.DeleteArrayElementAtIndex(index);
            CommitGUI();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private string DrawMeetingPopupGUI(string label, string current)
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
        if (IsBroken(current))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        int newSelected = EditorGUILayout.Popup(label, selected, options.ToArray());
        GUI.color = oldColor;

        if (newSelected == selected) return current;
        if (newSelected == 0) return string.Empty;
        if (newSelected <= meetingIds.Count) return meetingIds[newSelected - 1];
        return current;
    }

    private static bool DrawMoveButtonsGUI(SerializedProperty array, int index)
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

    public static List<string> FindUnreachable(NpcDialogueSet set)
    {
        var result = new List<string>();
        if (set == null || set.meetings == null || set.meetings.Length == 0) return result;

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
