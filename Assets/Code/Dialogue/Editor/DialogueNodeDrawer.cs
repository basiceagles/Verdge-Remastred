using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

public struct DialogueIssue
{
    public string message;
    public string nodeId;
}

public enum DialoguePortKind
{
    Choice,
    Branch,
    Next
}

// Общая отрисовка и правка узлов разговора. Ей пользуются инспектор и окно "Сюжет".
// Методы с GUI в имени вызываются только из IMGUI, остальные можно звать откуда угодно
public class DialogueNodeDrawer
{
    public const string EndOption = "Конец диалога";
    private const int PreviewLength = 60;

    private static readonly string[] AnimationModeNames = { "Как было", "Клип", "Стоять как в мире" };

    public readonly SerializedObject serializedObject;
    public readonly SerializedProperty npcIdProp;
    public readonly SerializedProperty npcNameProp;
    public readonly SerializedProperty nodesProp;

    public readonly List<string> nodeIds = new List<string>();
    public readonly HashSet<string> duplicateIds = new HashSet<string>();

    public string previewLocale = "ru";

    private HashSet<long> sharedKeys = new HashSet<long>();
    private GUIStyle summaryStyle;

    public DialogueNodeDrawer(SerializedObject serializedObject)
    {
        this.serializedObject = serializedObject;
        npcIdProp = serializedObject.FindProperty("npcId");
        npcNameProp = serializedObject.FindProperty("_npcName");
        nodesProp = serializedObject.FindProperty("nodes");
        RefreshSharedKeys();
    }

    public DialogueDataNPC Data
    {
        get { return (DialogueDataNPC)serializedObject.targetObject; }
    }

    public StringTableCollection Collection { get; private set; }

    public string FlagPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? string.Empty : npcIdProp.stringValue + "/"; }
    }

    private string KeyPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? Data.name : npcIdProp.stringValue; }
    }

    private GUIStyle SummaryStyle
    {
        get
        {
            if (summaryStyle == null)
                summaryStyle = new GUIStyle(EditorStyles.miniLabel) { richText = true, wordWrap = true };
            return summaryStyle;
        }
    }

    // Вызывать в начале каждой отрисовки и перед правками
    public void Refresh()
    {
        Collection = DialogueLocalizationGUI.GetDefaultCollection(npcNameProp);
        CollectNodeIds();
    }

    private void Apply()
    {
        serializedObject.ApplyModifiedProperties();
        CollectNodeIds();
    }

    // ============ Разговор целиком ============

    public void DrawConversationSettingsGUI()
    {
        EditorGUILayout.PropertyField(npcIdProp);
        EditorGUILayout.PropertyField(npcNameProp);

        SerializedProperty defaultAnimation = serializedObject.FindProperty("defaultAnimation");
        EditorGUILayout.PropertyField(defaultAnimation, new GUIContent("Анимация по умолчанию",
            "Играет весь разговор, пока реплика не сменит ее. Пусто значит персонаж выглядит как в мире"));
        DrawLegacyClipWarning(defaultAnimation);

        EditorGUILayout.LabelField("Звук печати NPC задается у персонажа, базовый в настройках диалогов. У отдельной реплики его можно заменить.",
            EditorStyles.wordWrappedMiniLabel);
        DrawOldVoiceGUI();

        if (Collection == null)
            EditorGUILayout.HelpBox("Не найдена таблица локализации " + DialogueLocalizationGUI.DefaultTableName, MessageType.Warning);
        else
            EditorGUILayout.LabelField("Таблица реплик", Collection.TableCollectionName, EditorStyles.miniLabel);
    }

    // Старая настройка голоса у разговора. Показываем, только если она задана, чтобы ее можно было убрать
    private void DrawOldVoiceGUI()
    {
        SerializedProperty voice = serializedObject.FindProperty("npcTypingSound");
        if (voice.FindPropertyRelative("clip").objectReferenceValue == null) return;

        EditorGUILayout.HelpBox("У этого разговора задан свой голос NPC (старая настройка). "
            + "Он действует, только если у персонажа голоса нет.", MessageType.Info);
        EditorGUILayout.PropertyField(voice, new GUIContent("Голос разговора"), true);

        if (GUILayout.Button("Убрать голос разговора", EditorStyles.miniButton))
        {
            voice.FindPropertyRelative("clip").objectReferenceValue = null;
            CommitGUI();
        }
    }

    public void DrawLegacyGUI(ref bool show)
    {
        show = EditorGUILayout.Foldout(show, "Старый линейный формат", true);
        if (!show) return;

        if (nodesProp.arraySize > 0)
            EditorGUILayout.HelpBox("Пока есть узлы, эти поля не используются.", MessageType.None);

        EditorGUILayout.PropertyField(serializedObject.FindProperty("_lines"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("playerResponses"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("npcLineSounds"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("audioClipPlayDurations"), true);
    }

    public void CleanTable()
    {
        serializedObject.ApplyModifiedProperties();

        var orphans = DialogueLocalizationSync.FindOrphanKeys(Collection);
        if (orphans.Count == 0)
        {
            EditorUtility.DisplayDialog("Чистка таблицы", "Неиспользуемых текстов не найдено.", "Ок");
            return;
        }

        if (EditorUtility.DisplayDialog("Чистка таблицы",
            "Найдено неиспользуемых текстов: " + orphans.Count + ". Удалить их из таблицы " + Collection.TableCollectionName + "?",
            "Удалить", "Отмена"))
        {
            DialogueLocalizationSync.RemoveUnusedKeys(orphans);
        }
    }

    public void RefreshSharedKeys()
    {
        sharedKeys = DialogueLocalizationSync.FindSharedKeys(Data);
    }

    public void DrawSharedKeysWarningGUI()
    {
        if (sharedKeys.Count == 0) return;

        EditorGUILayout.HelpBox("У этого разговора есть тексты, общие с другим разговором или повторенные внутри него. "
            + "Правка такого текста изменит его во всех местах. Так бывает после копирования ассета.", MessageType.Warning);

        if (GUILayout.Button("Сделать тексты независимыми"))
        {
            MakeSharedTextsIndependent();
            GUIUtility.ExitGUI();
        }
    }

    private void MakeSharedTextsIndependent()
    {
        serializedObject.ApplyModifiedProperties();

        var seen = new HashSet<long>();
        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            SerializedProperty node = nodesProp.GetArrayElementAtIndex(i);
            string nodeId = node.FindPropertyRelative("id").stringValue;

            foreach (var locProp in DialogueLocalizationSync.FindLocalizedStrings(node))
            {
                StringTableCollection textCollection = DialogueLocalizationGUI.GetCollection(locProp, Collection);
                if (textCollection == null) continue;

                long id = DialogueLocalizationGUI.ResolveKeyId(locProp, textCollection);
                if (id == 0) continue;

                // Первое вхождение внутри разговора оставляем, если ключ не общий с другим ассетом
                bool sharedOutside = sharedKeys.Contains(id) && !seen.Contains(id) && IsUsedByOtherDialogue(id);
                if (seen.Contains(id) || sharedOutside)
                    DialogueLocalizationSync.MakeIndependent(locProp, Collection, KeyPrefix + "_" + nodeId);

                seen.Add(id);
            }
        }

        serializedObject.ApplyModifiedProperties();
        RefreshSharedKeys();
    }

    private bool IsUsedByOtherDialogue(long id)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
        {
            var other = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid));
            if (other == null || other == Data) continue;

            foreach (var key in DialogueLocalizationSync.CollectNodeKeys(other))
            {
                if (key.id == id) return true;
            }
        }
        return false;
    }

    // ============ Узлы: данные ============

    private void CollectNodeIds()
    {
        nodeIds.Clear();
        duplicateIds.Clear();

        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            string id = nodesProp.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
            if (string.IsNullOrEmpty(id)) continue;

            if (nodeIds.Contains(id))
                duplicateIds.Add(id);
            else
                nodeIds.Add(id);
        }
    }

    public bool IsBroken(string targetId)
    {
        return !string.IsNullOrEmpty(targetId) && !nodeIds.Contains(targetId);
    }

    public SerializedProperty GetNode(int index)
    {
        return nodesProp.GetArrayElementAtIndex(index);
    }

    public int FindNodeIndex(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;

        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            if (nodesProp.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id)
                return i;
        }
        return -1;
    }

    public SerializedProperty GetTargetProp(int nodeIndex, DialoguePortKind kind, int index)
    {
        SerializedProperty node = GetNode(nodeIndex);
        switch (kind)
        {
            case DialoguePortKind.Choice:
                return node.FindPropertyRelative("choices").GetArrayElementAtIndex(index).FindPropertyRelative("targetNodeId");
            case DialoguePortKind.Branch:
                return node.FindPropertyRelative("branches").GetArrayElementAtIndex(index).FindPropertyRelative("targetNodeId");
            default:
                return node.FindPropertyRelative("nextNodeId");
        }
    }

    public string GetText(SerializedProperty locProp)
    {
        return DialogueLocalizationGUI.GetPreview(locProp, Collection, previewLocale);
    }

    public string GetNodePreview(SerializedProperty lines)
    {
        if (lines.arraySize == 0) return "(без реплик)";

        string text = GetText(lines.GetArrayElementAtIndex(0).FindPropertyRelative("text"));
        if (string.IsNullOrEmpty(text)) return "(пустая реплика)";

        return Shorten(text, PreviewLength);
    }

    public static string Shorten(string text, int length)
    {
        if (string.IsNullOrEmpty(text)) return "пусто";
        text = text.Replace('\n', ' ');
        return text.Length > length ? text.Substring(0, length) + "..." : text;
    }

    // ============ Узлы: правки ============

    public string AddNode(SerializedProperty linkFrom, Vector2 position)
    {
        string newId = MakeUniqueId("node" + (nodesProp.arraySize + 1));

        SerializedProperty node = AddElement(nodesProp);
        node.FindPropertyRelative("id").stringValue = newId;
        node.FindPropertyRelative("nextNodeId").stringValue = string.Empty;
        node.FindPropertyRelative("choices").arraySize = 0;
        node.FindPropertyRelative("branches").arraySize = 0;
        node.FindPropertyRelative("editorPosition").vector2Value = position;

        SerializedProperty lines = node.FindPropertyRelative("lines");
        lines.arraySize = 1;
        ResetLine(lines.GetArrayElementAtIndex(0));

        node.isExpanded = true;

        if (linkFrom != null)
            linkFrom.stringValue = newId;

        Apply();
        return newId;
    }

    public int DuplicateNode(int index, Vector2 offset)
    {
        string sourceId = GetNode(index).FindPropertyRelative("id").stringValue;

        nodesProp.InsertArrayElementAtIndex(index);
        SerializedProperty copy = nodesProp.GetArrayElementAtIndex(index + 1);

        string newId = MakeUniqueId(string.IsNullOrEmpty(sourceId) ? "node" : sourceId + "_copy");
        copy.FindPropertyRelative("id").stringValue = newId;
        SerializedProperty position = copy.FindPropertyRelative("editorPosition");
        position.vector2Value += offset;
        copy.isExpanded = true;
        Apply();

        foreach (var locProp in DialogueLocalizationSync.FindLocalizedStrings(copy))
        {
            DialogueLocalizationSync.MakeIndependent(locProp, Collection, KeyPrefix + "_" + newId);
        }

        Apply();
        return index + 1;
    }

    // Удаляет узлы, их тексты из таблицы и ссылки на них
    public void DeleteNodes(List<int> indices)
    {
        if (indices == null || indices.Count == 0) return;

        var keys = new List<DialogueLocalizationSync.KeyRef>();
        var removedIds = new HashSet<string>();
        var sorted = new List<int>(indices);
        sorted.Sort();

        for (int i = sorted.Count - 1; i >= 0; i--)
        {
            int index = sorted[i];
            if (index < 0 || index >= nodesProp.arraySize) continue;

            SerializedProperty node = GetNode(index);
            keys.AddRange(DialogueLocalizationSync.CollectKeys(node));
            removedIds.Add(node.FindPropertyRelative("id").stringValue);
            nodesProp.DeleteArrayElementAtIndex(index);
        }

        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            SerializedProperty node = GetNode(i);
            ClearTargetIfRemoved(node.FindPropertyRelative("nextNodeId"), removedIds);

            SerializedProperty choices = node.FindPropertyRelative("choices");
            for (int j = 0; j < choices.arraySize; j++)
                ClearTargetIfRemoved(choices.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), removedIds);

            SerializedProperty branches = node.FindPropertyRelative("branches");
            for (int j = 0; j < branches.arraySize; j++)
                ClearTargetIfRemoved(branches.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), removedIds);
        }

        Apply();
        DialogueLocalizationSync.RemoveUnusedKeys(keys);
    }

    private static void ClearTargetIfRemoved(SerializedProperty prop, HashSet<string> removedIds)
    {
        if (removedIds.Contains(prop.stringValue))
            prop.stringValue = string.Empty;
    }

    // Удаляет реплику или вариант вместе с текстами
    public void DeleteElementWithTexts(SerializedProperty array, int index)
    {
        var keys = DialogueLocalizationSync.CollectKeys(array.GetArrayElementAtIndex(index));

        array.DeleteArrayElementAtIndex(index);
        Apply();

        DialogueLocalizationSync.RemoveUnusedKeys(keys);
    }

    public void SetTarget(SerializedProperty targetProp, string targetId)
    {
        targetProp.stringValue = targetId ?? string.Empty;
        Apply();
    }

    public void SetNodePosition(int index, Vector2 position)
    {
        GetNode(index).FindPropertyRelative("editorPosition").vector2Value = position;
        serializedObject.ApplyModifiedProperties();
    }

    public void MakeStart(int index)
    {
        if (index <= 0) return;
        nodesProp.MoveArrayElement(index, 0);
        Apply();
    }

    public void AddChoice(int nodeIndex)
    {
        ResetChoice(AddElement(GetNode(nodeIndex).FindPropertyRelative("choices")));
        Apply();
    }

    // Переименование узла сразу чинит все ссылки на него
    public void RenameNode(SerializedProperty idProp, string oldId, string newId)
    {
        idProp.stringValue = newId;

        if (!string.IsNullOrEmpty(oldId) && !duplicateIds.Contains(oldId) && oldId != newId)
        {
            for (int i = 0; i < nodesProp.arraySize; i++)
            {
                SerializedProperty node = GetNode(i);
                ReplaceTarget(node.FindPropertyRelative("nextNodeId"), oldId, newId);

                SerializedProperty choices = node.FindPropertyRelative("choices");
                for (int j = 0; j < choices.arraySize; j++)
                    ReplaceTarget(choices.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), oldId, newId);

                SerializedProperty branches = node.FindPropertyRelative("branches");
                for (int j = 0; j < branches.arraySize; j++)
                    ReplaceTarget(branches.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), oldId, newId);
            }
        }

        Apply();
    }

    private static void ReplaceTarget(SerializedProperty prop, string oldId, string newId)
    {
        if (prop.stringValue == oldId)
            prop.stringValue = newId;
    }

    public string MakeUniqueId(string baseId)
    {
        string id = baseId;
        int number = 2;
        while (nodeIds.Contains(id))
        {
            id = baseId + "_" + number;
            number++;
        }
        return id;
    }

    private static SerializedProperty AddElement(SerializedProperty array)
    {
        array.arraySize++;
        return array.GetArrayElementAtIndex(array.arraySize - 1);
    }

    // Новый элемент массива копирует предыдущий, поэтому чистим все, иначе тексты будут общими
    private static void ResetLine(SerializedProperty line)
    {
        DialogueLocalizationGUI.Clear(line.FindPropertyRelative("text"));
        line.FindPropertyRelative("useSound").boolValue = false;
        line.FindPropertyRelative("sound").enumValueIndex = 0;
        line.FindPropertyRelative("duration").floatValue = 0f;
        line.FindPropertyRelative("conditions").arraySize = 0;
        line.FindPropertyRelative("effects").arraySize = 0;
        line.FindPropertyRelative("animationMode").enumValueIndex = (int)DialogueAnimationMode.Keep;
        line.FindPropertyRelative("animation").objectReferenceValue = null;
        line.FindPropertyRelative("typingClipOverride").objectReferenceValue = null;
    }

    private static void ResetChoice(SerializedProperty choice)
    {
        DialogueLocalizationGUI.Clear(choice.FindPropertyRelative("text"));
        choice.FindPropertyRelative("targetNodeId").stringValue = string.Empty;
        choice.FindPropertyRelative("useSound").boolValue = false;
        choice.FindPropertyRelative("voiceSound").enumValueIndex = 0;
        choice.FindPropertyRelative("conditions").arraySize = 0;
        choice.FindPropertyRelative("effects").arraySize = 0;
        choice.FindPropertyRelative("showAsLine").boolValue = true;
        choice.FindPropertyRelative("duration").floatValue = 0f;
        choice.FindPropertyRelative("typingClipOverride").objectReferenceValue = null;
    }

    private static void ResetBranch(SerializedProperty branch)
    {
        branch.FindPropertyRelative("conditions").arraySize = 0;
        branch.FindPropertyRelative("targetNodeId").stringValue = string.Empty;
    }

    // ============ Узлы: отрисовка ============

    // Свернутый узел для инспектора
    public void DrawNodeFoldoutGUI(int index)
    {
        SerializedProperty node = GetNode(index);
        SerializedProperty lines = node.FindPropertyRelative("lines");
        string id = node.FindPropertyRelative("id").stringValue;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        float foldoutWidth = index == 0 ? 54f : 16f;
        Rect foldoutRect = GUILayoutUtility.GetRect(foldoutWidth, EditorGUIUtility.singleLineHeight, GUILayout.Width(foldoutWidth));
        node.isExpanded = EditorGUI.Foldout(foldoutRect, node.isExpanded, index == 0 ? "Старт" : string.Empty, true);

        DrawIdFieldGUI(node, 120f);

        GUILayout.Label(GetNodePreview(lines), EditorStyles.miniLabel, GUILayout.MinWidth(40f));
        GUILayout.FlexibleSpace();

        if (DrawMoveButtonsGUI(nodesProp, index))
            CommitGUI();

        DrawNodeActionsGUI(index);
        EditorGUILayout.EndHorizontal();

        if (duplicateIds.Contains(id))
            EditorGUILayout.LabelField("<color=#ff6666>Такой id уже есть у другого узла</color>", SummaryStyle);

        DrawNodeSummaryGUI(node);

        if (node.isExpanded)
        {
            EditorGUILayout.Space(4f);
            DrawNodeBodyGUI(index);
        }

        EditorGUILayout.EndVertical();
    }

    public void DrawIdFieldGUI(SerializedProperty node, float width)
    {
        SerializedProperty idProp = node.FindPropertyRelative("id");
        string id = idProp.stringValue;

        Color oldColor = GUI.color;
        if (string.IsNullOrEmpty(id) || duplicateIds.Contains(id))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        EditorGUI.BeginChangeCheck();
        string newId = EditorGUILayout.DelayedTextField(id, GUILayout.Width(width));
        if (EditorGUI.EndChangeCheck())
            RenameNode(idProp, id, newId.Trim());

        GUI.color = oldColor;
    }

    public void DrawNodeActionsGUI(int index)
    {
        string id = GetNode(index).FindPropertyRelative("id").stringValue;

        if (GUILayout.Button(new GUIContent("⧉", "Дублировать узел вместе с текстами"), EditorStyles.miniButton, GUILayout.Width(22f)))
        {
            DuplicateNode(index, new Vector2(40f, 40f));
            GUIUtility.ExitGUI();
        }

        if (GUILayout.Button(new GUIContent("x", "Удалить узел"), EditorStyles.miniButton, GUILayout.Width(20f))
            && EditorUtility.DisplayDialog("Удалить узел", "Удалить узел \"" + id + "\" вместе с его текстами в таблице локализации?", "Удалить", "Отмена"))
        {
            DeleteNodes(new List<int> { index });
            GUIUtility.ExitGUI();
        }
    }

    private void DrawNodeSummaryGUI(SerializedProperty node)
    {
        SerializedProperty choices = node.FindPropertyRelative("choices");
        SerializedProperty branches = node.FindPropertyRelative("branches");

        for (int i = 0; i < choices.arraySize; i++)
        {
            SerializedProperty choice = choices.GetArrayElementAtIndex(i);
            string text = GetText(choice.FindPropertyRelative("text"));
            string condition = choice.FindPropertyRelative("conditions").arraySize > 0 ? " (с условием)" : string.Empty;
            string targetId = choice.FindPropertyRelative("targetNodeId").stringValue;

            EditorGUILayout.LabelField("    [" + Shorten(text, 30) + "]" + condition + " → " + TargetLabel(targetId), SummaryStyle);
        }

        for (int i = 0; i < branches.arraySize; i++)
        {
            string targetId = branches.GetArrayElementAtIndex(i).FindPropertyRelative("targetNodeId").stringValue;
            EditorGUILayout.LabelField("    если флаги → " + TargetLabel(targetId), SummaryStyle);
        }

        string nextId = node.FindPropertyRelative("nextNodeId").stringValue;
        string prefix = choices.arraySize > 0 ? "    без доступных вариантов → " : "    → ";
        EditorGUILayout.LabelField(prefix + TargetLabel(nextId), SummaryStyle);
    }

    private string TargetLabel(string targetId)
    {
        if (string.IsNullOrEmpty(targetId)) return "<i>конец</i>";
        if (IsBroken(targetId)) return "<color=#ff6666>" + targetId + " (нет узла)</color>";
        return "<b>" + targetId + "</b>";
    }

    public void DrawNodeBodyGUI(int index)
    {
        SerializedProperty node = GetNode(index);
        string nodeId = node.FindPropertyRelative("id").stringValue;
        SerializedProperty lines = node.FindPropertyRelative("lines");
        SerializedProperty choices = node.FindPropertyRelative("choices");
        SerializedProperty branches = node.FindPropertyRelative("branches");
        SerializedProperty next = node.FindPropertyRelative("nextNodeId");

        EditorGUILayout.LabelField("Реплики NPC", EditorStyles.boldLabel);
        for (int i = 0; i < lines.arraySize; i++)
        {
            DrawLineGUI(lines, i, nodeId);
        }
        if (GUILayout.Button("+ Реплика", EditorStyles.miniButton))
        {
            ResetLine(AddElement(lines));
            CommitGUI();
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Варианты ответа героя", EditorStyles.boldLabel);
        for (int i = 0; i < choices.arraySize; i++)
        {
            DrawChoiceGUI(choices, i, nodeId);
        }
        if (GUILayout.Button("+ Вариант ответа", EditorStyles.miniButton))
        {
            ResetChoice(AddElement(choices));
            CommitGUI();
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Переходы по условию", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Срабатывают, если у игрока нет доступных вариантов ответа. Первый подходящий.", EditorStyles.wordWrappedMiniLabel);
        for (int i = 0; i < branches.arraySize; i++)
        {
            DrawBranchGUI(branches, i);
        }
        if (GUILayout.Button("+ Переход по условию", EditorStyles.miniButton))
        {
            ResetBranch(AddElement(branches));
            CommitGUI();
        }

        EditorGUILayout.Space(6f);
        next.stringValue = DrawTargetPopupGUI("Иначе дальше", next.stringValue);
    }

    private void CommitGUI()
    {
        Apply();
        GUIUtility.ExitGUI();
    }

    private void DrawLineGUI(SerializedProperty lines, int index, string nodeId)
    {
        SerializedProperty line = lines.GetArrayElementAtIndex(index);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Реплика " + (index + 1), EditorStyles.miniBoldLabel);
        GUILayout.FlexibleSpace();
        if (DrawMoveButtonsGUI(lines, index))
            CommitGUI();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            DeleteElementWithTexts(lines, index);
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();

        DialogueLocalizationGUI.DrawField(line.FindPropertyRelative("text"), Collection, KeyPrefix + "_" + nodeId + "_line");

        EditorGUILayout.BeginHorizontal();
        DrawSoundFieldsGUI(line.FindPropertyRelative("useSound"), line.FindPropertyRelative("sound"));
        GUILayout.Label("Печать, с", EditorStyles.miniLabel, GUILayout.Width(55f));
        SerializedProperty duration = line.FindPropertyRelative("duration");
        duration.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(duration.floatValue, GUILayout.Width(40f)));
        EditorGUILayout.EndHorizontal();

        DrawLineAnimationGUI(line);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(new GUIContent("Звук печати", "Свой клип для этой реплики. Пусто значит голос NPC"), EditorStyles.miniLabel, GUILayout.Width(80f));
        EditorGUILayout.PropertyField(line.FindPropertyRelative("typingClipOverride"), GUIContent.none);
        EditorGUILayout.EndHorizontal();

        DialogueFlagGUI.DrawConditions(line.FindPropertyRelative("conditions"), "Звучит, если", FlagPrefix);
        DialogueFlagGUI.DrawEffects(line.FindPropertyRelative("effects"), "Меняет флаги", FlagPrefix);

        EditorGUILayout.EndVertical();
    }

    private void DrawChoiceGUI(SerializedProperty choices, int index, string nodeId)
    {
        SerializedProperty choice = choices.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = choice.FindPropertyRelative("targetNodeId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Вариант " + (index + 1), EditorStyles.miniBoldLabel);
        GUILayout.FlexibleSpace();
        if (DrawMoveButtonsGUI(choices, index))
            CommitGUI();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            DeleteElementWithTexts(choices, index);
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();

        DialogueLocalizationGUI.DrawField(choice.FindPropertyRelative("text"), Collection, KeyPrefix + "_" + nodeId + "_choice");

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawTargetPopupGUI("Ведет в", targetProp.stringValue);
        if (GUILayout.Button(new GUIContent("Новый узел", "Создать узел и связать с этим вариантом"), EditorStyles.miniButton, GUILayout.Width(80f)))
        {
            Vector2 position = choices.serializedObject.FindProperty(choices.propertyPath.Replace(".choices", ".editorPosition")).vector2Value;
            AddNode(targetProp, position + new Vector2(340f, 0f));
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        DrawSoundFieldsGUI(choice.FindPropertyRelative("useSound"), choice.FindPropertyRelative("voiceSound"));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        SerializedProperty showAsLine = choice.FindPropertyRelative("showAsLine");
        showAsLine.boolValue = GUILayout.Toggle(showAsLine.boolValue,
            new GUIContent("Показать репликой", "После выбора герой произносит этот текст в окне диалога, с печатью и голосом героя"),
            GUILayout.Width(130f));
        if (showAsLine.boolValue)
        {
            GUILayout.Label("Печать, с", EditorStyles.miniLabel, GUILayout.Width(55f));
            SerializedProperty choiceDuration = choice.FindPropertyRelative("duration");
            choiceDuration.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(choiceDuration.floatValue, GUILayout.Width(40f)));
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (showAsLine.boolValue)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Звук печати", "Свой клип для этой фразы героя. Пусто значит базовый звук героя"), EditorStyles.miniLabel, GUILayout.Width(80f));
            EditorGUILayout.PropertyField(choice.FindPropertyRelative("typingClipOverride"), GUIContent.none);
            EditorGUILayout.EndHorizontal();
        }

        DialogueFlagGUI.DrawConditions(choice.FindPropertyRelative("conditions"), "Виден, если", FlagPrefix);
        DialogueFlagGUI.DrawEffects(choice.FindPropertyRelative("effects"), "Меняет флаги", FlagPrefix);

        EditorGUILayout.EndVertical();
    }

    private void DrawBranchGUI(SerializedProperty branches, int index)
    {
        SerializedProperty branch = branches.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = branch.FindPropertyRelative("targetNodeId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        DialogueFlagGUI.DrawConditions(branch.FindPropertyRelative("conditions"), "Если", FlagPrefix);

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawTargetPopupGUI("Перейти в", targetProp.stringValue);
        if (DrawMoveButtonsGUI(branches, index))
            CommitGUI();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            branches.DeleteArrayElementAtIndex(index);
            CommitGUI();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private static void DrawLineAnimationGUI(SerializedProperty line)
    {
        SerializedProperty mode = line.FindPropertyRelative("animationMode");
        SerializedProperty clip = line.FindPropertyRelative("animation");

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Анимация", EditorStyles.miniLabel, GUILayout.Width(60f));
        mode.enumValueIndex = EditorGUILayout.Popup(mode.enumValueIndex, AnimationModeNames, GUILayout.Width(130f));

        if (mode.enumValueIndex == (int)DialogueAnimationMode.Clip)
            EditorGUILayout.PropertyField(clip, GUIContent.none);
        else
            GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (mode.enumValueIndex == (int)DialogueAnimationMode.Clip)
        {
            if (clip.objectReferenceValue == null)
                EditorGUILayout.LabelField("Клип не выбран, анимация не сменится", EditorStyles.miniLabel);
            DrawLegacyClipWarning(clip);
        }
    }

    private static void DrawLegacyClipWarning(SerializedProperty clipProp)
    {
        var clip = clipProp.objectReferenceValue as AnimationClip;
        if (clip != null && clip.legacy)
            EditorGUILayout.HelpBox("Клип помечен как Legacy и в диалоге играть не будет.", MessageType.Warning);
    }

    private static void DrawSoundFieldsGUI(SerializedProperty useSound, SerializedProperty sound)
    {
        useSound.boolValue = GUILayout.Toggle(useSound.boolValue, "Звук", GUILayout.Width(50f));
        if (useSound.boolValue)
            EditorGUILayout.PropertyField(sound, GUIContent.none, GUILayout.MinWidth(80f));
    }

    private string DrawTargetPopupGUI(string label, string current)
    {
        var options = new List<string> { EndOption };
        options.AddRange(nodeIds);

        int selected = 0;
        if (!string.IsNullOrEmpty(current))
        {
            selected = nodeIds.IndexOf(current) + 1;
            if (selected == 0)
            {
                options.Add("Нет узла: " + current);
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
        if (newSelected <= nodeIds.Count) return nodeIds[newSelected - 1];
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

    // ============ Проверка ============

    public List<DialogueIssue> RunCheck()
    {
        serializedObject.ApplyModifiedProperties();

        var issues = new List<DialogueIssue>();
        var data = Data;
        if (!data.HasNodes) return issues;

        var ids = new HashSet<string>();
        foreach (var node in data.nodes)
        {
            if (node == null) continue;

            if (string.IsNullOrEmpty(node.id))
                AddIssue(issues, "Есть узел без id.", null);
            else if (!ids.Add(node.id))
                AddIssue(issues, "Повторяется id узла: " + node.id, node.id);
        }

        foreach (var node in data.nodes)
        {
            if (node == null) continue;
            string where = "Узел " + node.id;

            CheckTarget(issues, ids, node.nextNodeId, where + ", дальше", node.id);

            for (int i = 0; i < node.lines.Length; i++)
            {
                var line = node.lines[i];
                if (line == null) continue;
                CheckText(issues, line.text, where + ", реплика " + (i + 1), node.id);
                CheckFlags(issues, line.conditions, line.effects, where + ", реплика " + (i + 1), node.id);
            }

            for (int i = 0; i < node.choices.Length; i++)
            {
                var choice = node.choices[i];
                if (choice == null) continue;
                CheckText(issues, choice.text, where + ", вариант " + (i + 1), node.id);
                CheckTarget(issues, ids, choice.targetNodeId, where + ", вариант " + (i + 1), node.id);
                CheckFlags(issues, choice.conditions, choice.effects, where + ", вариант " + (i + 1), node.id);
            }

            for (int i = 0; i < node.branches.Length; i++)
            {
                var branch = node.branches[i];
                if (branch == null) continue;
                CheckTarget(issues, ids, branch.targetNodeId, where + ", переход " + (i + 1), node.id);
                CheckFlags(issues, branch.conditions, null, where + ", переход " + (i + 1), node.id);
            }
        }

        foreach (var id in FindUnreachable(data))
        {
            AddIssue(issues, "Узел " + id + " недостижим со старта.", id);
        }

        return issues;
    }

    private static void AddIssue(List<DialogueIssue> issues, string message, string nodeId)
    {
        issues.Add(new DialogueIssue { message = message, nodeId = nodeId });
    }

    private static void CheckTarget(List<DialogueIssue> issues, HashSet<string> ids, string targetId, string where, string nodeId)
    {
        if (!string.IsNullOrEmpty(targetId) && !ids.Contains(targetId))
            AddIssue(issues, where + ": ссылка на несуществующий узел " + targetId, nodeId);
    }

    private static void CheckText(List<DialogueIssue> issues, LocalizedString text, string where, string nodeId)
    {
        if (text == null || text.IsEmpty)
        {
            AddIssue(issues, where + ": нет текста.", nodeId);
            return;
        }

        StringTableCollection textCollection = LocalizationEditorSettings.GetStringTableCollection(text.TableReference);
        if (textCollection == null)
        {
            AddIssue(issues, where + ": таблица локализации не найдена.", nodeId);
            return;
        }

        foreach (StringTable table in textCollection.StringTables)
        {
            if (string.IsNullOrEmpty(DialogueLocalizationGUI.GetText(text, table)))
                AddIssue(issues, where + ": нет перевода (" + table.LocaleIdentifier.Code + ").", nodeId);
        }
    }

    private static void CheckFlags(List<DialogueIssue> issues, DialogueFlagCondition[] conditions, DialogueFlagEffect[] effects, string where, string nodeId)
    {
        if (conditions != null)
        {
            foreach (var condition in conditions)
            {
                if (condition != null && !DialogueFlagGUI.IsKnown(condition.flag))
                    AddIssue(issues, where + ": флага " + condition.flag + " нет в реестре.", nodeId);
            }
        }

        if (effects != null)
        {
            foreach (var effect in effects)
            {
                if (effect != null && !DialogueFlagGUI.IsKnown(effect.flag))
                    AddIssue(issues, where + ": флага " + effect.flag + " нет в реестре.", nodeId);
            }
        }
    }

    public static List<string> FindUnreachable(DialogueDataNPC data)
    {
        var result = new List<string>();
        if (data == null || !data.HasNodes) return result;

        var reached = new HashSet<string>();
        var queue = new Queue<DialogueNode>();
        queue.Enqueue(data.nodes[0]);

        while (queue.Count > 0)
        {
            DialogueNode node = queue.Dequeue();
            if (node == null || string.IsNullOrEmpty(node.id) || !reached.Add(node.id)) continue;

            queue.Enqueue(data.FindNode(node.nextNodeId));
            foreach (var choice in node.choices)
            {
                if (choice != null) queue.Enqueue(data.FindNode(choice.targetNodeId));
            }
            foreach (var branch in node.branches)
            {
                if (branch != null) queue.Enqueue(data.FindNode(branch.targetNodeId));
            }
        }

        foreach (var node in data.nodes)
        {
            if (node != null && !string.IsNullOrEmpty(node.id) && !reached.Contains(node.id) && !result.Contains(node.id))
                result.Add(node.id);
        }
        return result;
    }
}
