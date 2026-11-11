using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

[CustomEditor(typeof(DialogueDataNPC))]
public class DialogueDataNPCEditor : Editor
{
    private const string EndOption = "Конец диалога";
    private const string PreviewLocale = "ru";
    private const int PreviewLength = 60;

    private SerializedProperty npcIdProp;
    private SerializedProperty npcNameProp;
    private SerializedProperty nodesProp;

    private StringTableCollection collection;
    private readonly List<string> nodeIds = new List<string>();
    private readonly HashSet<string> duplicateIds = new HashSet<string>();
    private List<string> checkMessages;
    private bool showLegacy;
    private GUIStyle summaryStyle;

    private void OnEnable()
    {
        npcIdProp = serializedObject.FindProperty("npcId");
        npcNameProp = serializedObject.FindProperty("_npcName");
        nodesProp = serializedObject.FindProperty("nodes");
        showLegacy = nodesProp.arraySize == 0;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        if (summaryStyle == null)
            summaryStyle = new GUIStyle(EditorStyles.miniLabel) { richText = true, wordWrap = true };

        collection = DialogueLocalizationGUI.GetDefaultCollection(npcNameProp);
        CollectNodeIds();

        EditorGUILayout.PropertyField(npcIdProp);
        EditorGUILayout.PropertyField(npcNameProp);

        if (collection == null)
            EditorGUILayout.HelpBox("Не найдена таблица локализации " + DialogueLocalizationGUI.DefaultTableName, MessageType.Warning);
        else
            EditorGUILayout.LabelField("Таблица реплик", collection.TableCollectionName, EditorStyles.miniLabel);

        EditorGUILayout.Space(6f);
        DrawToolbar();
        DrawCheckMessages();

        if (nodesProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("Узлов нет. Диалог идет по старому линейному формату. Добавь узел, чтобы сделать ветки.", MessageType.Info);
        }

        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            DrawNode(i);
        }

        if (nodesProp.arraySize > 0 && GUILayout.Button("+ Узел"))
        {
            AddNode(null);
        }

        EditorGUILayout.Space(10f);
        DrawLegacy();

        serializedObject.ApplyModifiedProperties();
    }

    private string FlagPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? string.Empty : npcIdProp.stringValue + "/"; }
    }

    private string KeyPrefix
    {
        get { return string.IsNullOrEmpty(npcIdProp.stringValue) ? target.name : npcIdProp.stringValue; }
    }

    private void Commit()
    {
        serializedObject.ApplyModifiedProperties();
        GUIUtility.ExitGUI();
    }

    // ============ Toolbar ============

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("+ Узел"))
            AddNode(null);
        if (GUILayout.Button("Развернуть все"))
            SetAllExpanded(true);
        if (GUILayout.Button("Свернуть все"))
            SetAllExpanded(false);
        if (GUILayout.Button("Проверить"))
        {
            serializedObject.ApplyModifiedProperties();
            checkMessages = RunCheck();
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawCheckMessages()
    {
        if (checkMessages == null) return;

        if (checkMessages.Count == 0)
        {
            EditorGUILayout.HelpBox("Проблем не найдено", MessageType.Info);
        }
        else
        {
            foreach (var message in checkMessages)
            {
                EditorGUILayout.HelpBox(message, MessageType.Warning);
            }
        }

        if (GUILayout.Button("Скрыть результаты проверки", EditorStyles.miniButton))
            checkMessages = null;
    }

    private void SetAllExpanded(bool expanded)
    {
        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            nodesProp.GetArrayElementAtIndex(i).isExpanded = expanded;
        }
    }

    // ============ Nodes ============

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

    private bool IsBroken(string targetId)
    {
        return !string.IsNullOrEmpty(targetId) && !nodeIds.Contains(targetId);
    }

    private void DrawNode(int index)
    {
        SerializedProperty node = nodesProp.GetArrayElementAtIndex(index);
        SerializedProperty idProp = node.FindPropertyRelative("id");
        SerializedProperty lines = node.FindPropertyRelative("lines");
        string id = idProp.stringValue;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        float foldoutWidth = index == 0 ? 54f : 16f;
        Rect foldoutRect = GUILayoutUtility.GetRect(foldoutWidth, EditorGUIUtility.singleLineHeight, GUILayout.Width(foldoutWidth));
        node.isExpanded = EditorGUI.Foldout(foldoutRect, node.isExpanded, index == 0 ? "Старт" : string.Empty, true);

        Color oldColor = GUI.color;
        if (string.IsNullOrEmpty(id) || duplicateIds.Contains(id))
            GUI.color = new Color(1f, 0.5f, 0.5f);

        EditorGUI.BeginChangeCheck();
        string newId = EditorGUILayout.DelayedTextField(id, GUILayout.Width(120f));
        if (EditorGUI.EndChangeCheck())
        {
            RenameNode(idProp, id, newId.Trim());
        }
        GUI.color = oldColor;

        GUILayout.Label(GetNodePreview(lines), EditorStyles.miniLabel, GUILayout.MinWidth(40f));
        GUILayout.FlexibleSpace();

        if (DrawMoveButtons(nodesProp, index))
            Commit();

        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f))
            && EditorUtility.DisplayDialog("Удалить узел", "Удалить узел \"" + id + "\"? Тексты останутся в таблице локализации.", "Удалить", "Отмена"))
        {
            nodesProp.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        if (duplicateIds.Contains(id))
            EditorGUILayout.LabelField("<color=#ff6666>Такой id уже есть у другого узла</color>", summaryStyle);

        DrawNodeSummary(node);

        if (node.isExpanded)
        {
            EditorGUILayout.Space(4f);
            DrawNodeBody(node, id);
        }

        EditorGUILayout.EndVertical();
    }

    private string GetNodePreview(SerializedProperty lines)
    {
        if (lines.arraySize == 0) return "(без реплик)";

        string text = DialogueLocalizationGUI.GetPreview(lines.GetArrayElementAtIndex(0).FindPropertyRelative("text"), collection, PreviewLocale);
        if (string.IsNullOrEmpty(text)) return "(пустая реплика)";

        text = text.Replace('\n', ' ');
        return text.Length > PreviewLength ? text.Substring(0, PreviewLength) + "..." : text;
    }

    private void DrawNodeSummary(SerializedProperty node)
    {
        SerializedProperty choices = node.FindPropertyRelative("choices");
        SerializedProperty branches = node.FindPropertyRelative("branches");

        for (int i = 0; i < choices.arraySize; i++)
        {
            SerializedProperty choice = choices.GetArrayElementAtIndex(i);
            string text = DialogueLocalizationGUI.GetPreview(choice.FindPropertyRelative("text"), collection, PreviewLocale);
            string condition = choice.FindPropertyRelative("conditions").arraySize > 0 ? " (с условием)" : string.Empty;
            string targetId = choice.FindPropertyRelative("targetNodeId").stringValue;

            EditorGUILayout.LabelField("    [" + Shorten(text) + "]" + condition + " → " + TargetLabel(targetId), summaryStyle);
        }

        for (int i = 0; i < branches.arraySize; i++)
        {
            string targetId = branches.GetArrayElementAtIndex(i).FindPropertyRelative("targetNodeId").stringValue;
            EditorGUILayout.LabelField("    если флаги → " + TargetLabel(targetId), summaryStyle);
        }

        string nextId = node.FindPropertyRelative("nextNodeId").stringValue;
        string prefix = choices.arraySize > 0 ? "    без доступных вариантов → " : "    → ";
        EditorGUILayout.LabelField(prefix + TargetLabel(nextId), summaryStyle);
    }

    private string TargetLabel(string targetId)
    {
        if (string.IsNullOrEmpty(targetId)) return "<i>конец</i>";
        if (IsBroken(targetId)) return "<color=#ff6666>" + targetId + " (нет узла)</color>";
        return "<b>" + targetId + "</b>";
    }

    private static string Shorten(string text)
    {
        if (string.IsNullOrEmpty(text)) return "пусто";
        text = text.Replace('\n', ' ');
        return text.Length > 30 ? text.Substring(0, 30) + "..." : text;
    }

    private void DrawNodeBody(SerializedProperty node, string nodeId)
    {
        SerializedProperty lines = node.FindPropertyRelative("lines");
        SerializedProperty choices = node.FindPropertyRelative("choices");
        SerializedProperty branches = node.FindPropertyRelative("branches");
        SerializedProperty next = node.FindPropertyRelative("nextNodeId");

        EditorGUILayout.LabelField("Реплики NPC", EditorStyles.boldLabel);
        for (int i = 0; i < lines.arraySize; i++)
        {
            DrawLine(lines, i, nodeId);
        }
        if (GUILayout.Button("+ Реплика", EditorStyles.miniButton))
        {
            ResetLine(AddElement(lines));
            Commit();
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Варианты ответа героя", EditorStyles.boldLabel);
        for (int i = 0; i < choices.arraySize; i++)
        {
            DrawChoice(choices, i, nodeId);
        }
        if (GUILayout.Button("+ Вариант ответа", EditorStyles.miniButton))
        {
            ResetChoice(AddElement(choices));
            Commit();
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Переходы по условию", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Срабатывают, если у игрока нет доступных вариантов ответа. Первый подходящий.", EditorStyles.wordWrappedMiniLabel);
        for (int i = 0; i < branches.arraySize; i++)
        {
            DrawBranch(branches, i);
        }
        if (GUILayout.Button("+ Переход по условию", EditorStyles.miniButton))
        {
            ResetBranch(AddElement(branches));
            Commit();
        }

        EditorGUILayout.Space(6f);
        next.stringValue = DrawTargetPopup("Иначе дальше", next.stringValue);
    }

    private void DrawLine(SerializedProperty lines, int index, string nodeId)
    {
        SerializedProperty line = lines.GetArrayElementAtIndex(index);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Реплика " + (index + 1), EditorStyles.miniBoldLabel);
        GUILayout.FlexibleSpace();
        if (DrawMoveButtons(lines, index))
            Commit();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            lines.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        DialogueLocalizationGUI.DrawField(line.FindPropertyRelative("text"), collection, KeyPrefix + "_" + nodeId + "_line");

        EditorGUILayout.BeginHorizontal();
        DrawSoundFields(line.FindPropertyRelative("useSound"), line.FindPropertyRelative("sound"));
        GUILayout.Label("Печать, с", EditorStyles.miniLabel, GUILayout.Width(55f));
        SerializedProperty duration = line.FindPropertyRelative("duration");
        duration.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(duration.floatValue, GUILayout.Width(40f)));
        EditorGUILayout.EndHorizontal();

        DialogueFlagGUI.DrawConditions(line.FindPropertyRelative("conditions"), "Звучит, если", FlagPrefix);
        DialogueFlagGUI.DrawEffects(line.FindPropertyRelative("effects"), "Меняет флаги", FlagPrefix);

        EditorGUILayout.EndVertical();
    }

    private void DrawChoice(SerializedProperty choices, int index, string nodeId)
    {
        SerializedProperty choice = choices.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = choice.FindPropertyRelative("targetNodeId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Вариант " + (index + 1), EditorStyles.miniBoldLabel);
        GUILayout.FlexibleSpace();
        if (DrawMoveButtons(choices, index))
            Commit();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            choices.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        DialogueLocalizationGUI.DrawField(choice.FindPropertyRelative("text"), collection, KeyPrefix + "_" + nodeId + "_choice");

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawTargetPopup("Ведет в", targetProp.stringValue);
        if (GUILayout.Button(new GUIContent("Новый узел", "Создать узел и связать с этим вариантом"), EditorStyles.miniButton, GUILayout.Width(80f)))
        {
            AddNode(targetProp);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        DrawSoundFields(choice.FindPropertyRelative("useSound"), choice.FindPropertyRelative("voiceSound"));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        DialogueFlagGUI.DrawConditions(choice.FindPropertyRelative("conditions"), "Виден, если", FlagPrefix);
        DialogueFlagGUI.DrawEffects(choice.FindPropertyRelative("effects"), "Меняет флаги", FlagPrefix);

        EditorGUILayout.EndVertical();
    }

    private void DrawBranch(SerializedProperty branches, int index)
    {
        SerializedProperty branch = branches.GetArrayElementAtIndex(index);
        SerializedProperty targetProp = branch.FindPropertyRelative("targetNodeId");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        DialogueFlagGUI.DrawConditions(branch.FindPropertyRelative("conditions"), "Если", FlagPrefix);

        EditorGUILayout.BeginHorizontal();
        targetProp.stringValue = DrawTargetPopup("Перейти в", targetProp.stringValue);
        if (DrawMoveButtons(branches, index))
            Commit();
        if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(20f)))
        {
            branches.DeleteArrayElementAtIndex(index);
            Commit();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private static void DrawSoundFields(SerializedProperty useSound, SerializedProperty sound)
    {
        useSound.boolValue = GUILayout.Toggle(useSound.boolValue, "Звук", GUILayout.Width(50f));
        if (useSound.boolValue)
            EditorGUILayout.PropertyField(sound, GUIContent.none, GUILayout.MinWidth(80f));
    }

    private string DrawTargetPopup(string label, string current)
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

    // ============ Changes ============

    private static SerializedProperty AddElement(SerializedProperty array)
    {
        array.arraySize++;
        return array.GetArrayElementAtIndex(array.arraySize - 1);
    }

    private void AddNode(SerializedProperty linkFrom)
    {
        string newId = MakeUniqueNodeId();

        SerializedProperty node = AddElement(nodesProp);
        node.FindPropertyRelative("id").stringValue = newId;
        node.FindPropertyRelative("nextNodeId").stringValue = string.Empty;
        node.FindPropertyRelative("choices").arraySize = 0;
        node.FindPropertyRelative("branches").arraySize = 0;

        SerializedProperty lines = node.FindPropertyRelative("lines");
        lines.arraySize = 1;
        ResetLine(lines.GetArrayElementAtIndex(0));

        node.isExpanded = true;

        if (linkFrom != null)
            linkFrom.stringValue = newId;

        Commit();
    }

    private string MakeUniqueNodeId()
    {
        int number = nodesProp.arraySize + 1;
        while (nodeIds.Contains("node" + number))
        {
            number++;
        }
        return "node" + number;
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
    }

    private static void ResetChoice(SerializedProperty choice)
    {
        DialogueLocalizationGUI.Clear(choice.FindPropertyRelative("text"));
        choice.FindPropertyRelative("targetNodeId").stringValue = string.Empty;
        choice.FindPropertyRelative("useSound").boolValue = false;
        choice.FindPropertyRelative("voiceSound").enumValueIndex = 0;
        choice.FindPropertyRelative("conditions").arraySize = 0;
        choice.FindPropertyRelative("effects").arraySize = 0;
    }

    private static void ResetBranch(SerializedProperty branch)
    {
        branch.FindPropertyRelative("conditions").arraySize = 0;
        branch.FindPropertyRelative("targetNodeId").stringValue = string.Empty;
    }

    // Переименование узла сразу чинит все ссылки на него
    private void RenameNode(SerializedProperty idProp, string oldId, string newId)
    {
        idProp.stringValue = newId;

        if (string.IsNullOrEmpty(oldId) || duplicateIds.Contains(oldId) || oldId == newId)
            return;

        for (int i = 0; i < nodesProp.arraySize; i++)
        {
            SerializedProperty node = nodesProp.GetArrayElementAtIndex(i);
            ReplaceTarget(node.FindPropertyRelative("nextNodeId"), oldId, newId);

            SerializedProperty choices = node.FindPropertyRelative("choices");
            for (int j = 0; j < choices.arraySize; j++)
                ReplaceTarget(choices.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), oldId, newId);

            SerializedProperty branches = node.FindPropertyRelative("branches");
            for (int j = 0; j < branches.arraySize; j++)
                ReplaceTarget(branches.GetArrayElementAtIndex(j).FindPropertyRelative("targetNodeId"), oldId, newId);
        }
    }

    private static void ReplaceTarget(SerializedProperty prop, string oldId, string newId)
    {
        if (prop.stringValue == oldId)
            prop.stringValue = newId;
    }

    // ============ Legacy ============

    private void DrawLegacy()
    {
        showLegacy = EditorGUILayout.Foldout(showLegacy, "Старый линейный формат", true);
        if (!showLegacy) return;

        if (nodesProp.arraySize > 0)
            EditorGUILayout.HelpBox("Пока есть узлы, эти поля не используются.", MessageType.None);

        EditorGUILayout.PropertyField(serializedObject.FindProperty("_lines"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("playerResponses"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("npcLineSounds"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("audioClipPlayDurations"), true);
    }

    // ============ Check ============

    private List<string> RunCheck()
    {
        var messages = new List<string>();
        var data = (DialogueDataNPC)target;

        if (!data.HasNodes)
            return messages;

        var ids = new HashSet<string>();
        foreach (var node in data.nodes)
        {
            if (node == null) continue;

            if (string.IsNullOrEmpty(node.id))
                messages.Add("Есть узел без id.");
            else if (!ids.Add(node.id))
                messages.Add("Повторяется id узла: " + node.id);
        }

        foreach (var node in data.nodes)
        {
            if (node == null) continue;
            string where = "Узел " + node.id;

            CheckTarget(messages, ids, node.nextNodeId, where + ", дальше");

            for (int i = 0; i < node.lines.Length; i++)
            {
                var line = node.lines[i];
                if (line == null) continue;
                CheckText(messages, line.text, where + ", реплика " + (i + 1));
                CheckFlags(messages, line.conditions, line.effects, where + ", реплика " + (i + 1));
            }

            for (int i = 0; i < node.choices.Length; i++)
            {
                var choice = node.choices[i];
                if (choice == null) continue;
                CheckText(messages, choice.text, where + ", вариант " + (i + 1));
                CheckTarget(messages, ids, choice.targetNodeId, where + ", вариант " + (i + 1));
                CheckFlags(messages, choice.conditions, choice.effects, where + ", вариант " + (i + 1));
            }

            for (int i = 0; i < node.branches.Length; i++)
            {
                var branch = node.branches[i];
                if (branch == null) continue;
                CheckTarget(messages, ids, branch.targetNodeId, where + ", переход " + (i + 1));
                CheckFlags(messages, branch.conditions, null, where + ", переход " + (i + 1));
            }
        }

        foreach (var id in FindUnreachable(data))
        {
            messages.Add("Узел " + id + " недостижим со старта.");
        }

        return messages;
    }

    private static void CheckTarget(List<string> messages, HashSet<string> ids, string targetId, string where)
    {
        if (!string.IsNullOrEmpty(targetId) && !ids.Contains(targetId))
            messages.Add(where + ": ссылка на несуществующий узел " + targetId);
    }

    private void CheckText(List<string> messages, LocalizedString text, string where)
    {
        if (text == null || text.IsEmpty)
        {
            messages.Add(where + ": нет текста.");
            return;
        }

        StringTableCollection textCollection = LocalizationEditorSettings.GetStringTableCollection(text.TableReference);
        if (textCollection == null)
        {
            messages.Add(where + ": таблица локализации не найдена.");
            return;
        }

        foreach (StringTable table in textCollection.StringTables)
        {
            if (string.IsNullOrEmpty(DialogueLocalizationGUI.GetText(text, table)))
                messages.Add(where + ": нет перевода (" + table.LocaleIdentifier.Code + ").");
        }
    }

    private static void CheckFlags(List<string> messages, DialogueFlagCondition[] conditions, DialogueFlagEffect[] effects, string where)
    {
        if (conditions != null)
        {
            foreach (var condition in conditions)
            {
                if (condition != null && !DialogueFlagGUI.IsKnown(condition.flag))
                    messages.Add(where + ": флага " + condition.flag + " нет в реестре.");
            }
        }

        if (effects != null)
        {
            foreach (var effect in effects)
            {
                if (effect != null && !DialogueFlagGUI.IsKnown(effect.flag))
                    messages.Add(where + ": флага " + effect.flag + " нет в реестре.");
            }
        }
    }

    private static List<string> FindUnreachable(DialogueDataNPC data)
    {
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

        var result = new List<string>();
        foreach (var node in data.nodes)
        {
            if (node != null && !string.IsNullOrEmpty(node.id) && !reached.Contains(node.id) && !result.Contains(node.id))
                result.Add(node.id);
        }
        return result;
    }
}
