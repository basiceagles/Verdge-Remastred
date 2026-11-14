using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueDataNPC))]
public class DialogueDataNPCEditor : Editor
{
    private DialogueNodeDrawer drawer;
    private List<DialogueIssue> checkIssues;
    private bool showLegacy;

    private void OnEnable()
    {
        drawer = new DialogueNodeDrawer(serializedObject);
        showLegacy = drawer.nodesProp.arraySize == 0;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        drawer.Refresh();

        if (GUILayout.Button("Открыть в окне «Сюжет»", GUILayout.Height(24f)))
        {
            DialogueGraphWindow.Open((DialogueDataNPC)target);
        }
        EditorGUILayout.Space(4f);

        drawer.DrawConversationSettingsGUI();

        EditorGUILayout.Space(6f);
        DrawToolbar();
        DrawCheckMessages();
        drawer.DrawSharedKeysWarningGUI();

        if (drawer.nodesProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("Узлов нет. Диалог идет по старому линейному формату. Добавь узел, чтобы сделать ветки.", MessageType.Info);
        }

        for (int i = 0; i < drawer.nodesProp.arraySize; i++)
        {
            drawer.DrawNodeFoldoutGUI(i);
        }

        if (drawer.nodesProp.arraySize > 0 && GUILayout.Button("+ Узел"))
        {
            AddNode();
        }

        EditorGUILayout.Space(10f);
        drawer.DrawLegacyGUI(ref showLegacy);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("+ Узел"))
            AddNode();
        if (GUILayout.Button("Развернуть все"))
            SetAllExpanded(true);
        if (GUILayout.Button("Свернуть все"))
            SetAllExpanded(false);
        if (GUILayout.Button("Проверить"))
            checkIssues = drawer.RunCheck();
        if (GUILayout.Button(new GUIContent("Почистить таблицу", "Удалить тексты редактора, на которые больше никто не ссылается")))
            drawer.CleanTable();

        EditorGUILayout.EndHorizontal();
    }

    private void AddNode()
    {
        int count = drawer.nodesProp.arraySize;
        Vector2 position = count > 0
            ? drawer.GetNode(count - 1).FindPropertyRelative("editorPosition").vector2Value + new Vector2(340f, 0f)
            : Vector2.zero;

        drawer.AddNode(null, position);
        GUIUtility.ExitGUI();
    }

    private void DrawCheckMessages()
    {
        if (checkIssues == null) return;

        if (checkIssues.Count == 0)
        {
            EditorGUILayout.HelpBox("Проблем не найдено", MessageType.Info);
        }
        else
        {
            foreach (var issue in checkIssues)
            {
                EditorGUILayout.HelpBox(issue.message, MessageType.Warning);
            }
        }

        if (GUILayout.Button("Скрыть результаты проверки", EditorStyles.miniButton))
            checkIssues = null;
    }

    private void SetAllExpanded(bool expanded)
    {
        for (int i = 0; i < drawer.nodesProp.arraySize; i++)
        {
            drawer.GetNode(i).isExpanded = expanded;
        }
    }
}
