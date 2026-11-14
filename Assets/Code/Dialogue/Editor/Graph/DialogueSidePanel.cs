using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Левая панель окна "Сюжет": персонажи со встречами и реестр флагов
public class DialogueSidePanel
{
    private static readonly string[] Tabs = { "Персонажи", "Флаги" };
    private static readonly Color SelectedColor = new Color(0.45f, 0.65f, 1f);

    private readonly List<NpcDialogueSet> sets = new List<NpcDialogueSet>();
    private readonly HashSet<NpcDialogueSet> expanded = new HashSet<NpcDialogueSet>();
    // Разговоры, которые не входят ни в один набор встреч
    private readonly List<DialogueDataNPC> looseDialogues = new List<DialogueDataNPC>();
    private bool showLoose = true;

    private int tab;
    private string search = string.Empty;
    private Vector2 scroll;

    private string selectedFlag;
    private string renameText = string.Empty;
    private List<DialogueFlagUsage> usages;

    public NpcDialogueSet selectedSet;
    public int selectedMeeting = -1;
    public DialogueDataNPC selectedDialogue;

    public event Action<DialogueDataNPC> DialogueClicked;

    public event Action<NpcDialogueSet> SetClicked;
    public event Action<NpcDialogueSet, int> MeetingClicked;
    public event Action<DialogueFlagUsage> UsageClicked;

    public void RefreshSets()
    {
        sets.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(AssetDatabase.GUIDToAssetPath(guid));
            if (set != null)
                sets.Add(set);
        }
        sets.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));

        var used = new HashSet<DialogueDataNPC>();
        foreach (var set in sets)
        {
            if (set.meetings == null) continue;
            foreach (var meeting in set.meetings)
            {
                if (meeting != null && meeting.dialogue != null)
                    used.Add(meeting.dialogue);
            }
        }

        looseDialogues.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
        {
            var dialogue = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid));
            if (dialogue != null && !used.Contains(dialogue))
                looseDialogues.Add(dialogue);
        }
        looseDialogues.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
    }

    public void Expand(NpcDialogueSet set)
    {
        if (set != null)
            expanded.Add(set);
    }

    public void Draw()
    {
        int newTab = GUILayout.Toolbar(tab, Tabs);
        if (newTab != tab)
        {
            tab = newTab;
            search = string.Empty;
            GUI.FocusControl(null);
        }

        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
        string lower = search.Trim().ToLowerInvariant();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (tab == 0)
            DrawCharacters(lower);
        else
            DrawFlags(lower);
        EditorGUILayout.EndScrollView();
    }

    // ============ Персонажи ============

    private void DrawCharacters(string lower)
    {
        foreach (var set in sets)
        {
            if (set == null) continue;
            if (lower.Length > 0 && !set.name.ToLowerInvariant().Contains(lower)
                && !(set.npcId ?? string.Empty).ToLowerInvariant().Contains(lower))
                continue;

            DrawSet(set);
        }

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("+ Персонаж"))
            CreateSet();

        DrawLooseDialogues(lower);
    }

    private void DrawLooseDialogues(string lower)
    {
        if (looseDialogues.Count == 0) return;

        EditorGUILayout.Space(10f);
        showLoose = EditorGUILayout.Foldout(showLoose, "Разговоры без персонажа (" + looseDialogues.Count + ")", true);
        if (!showLoose) return;

        EditorGUILayout.LabelField("Их запускают по-старому, через npcId. Чтобы были встречи и голос персонажа, добавь разговор в набор встреч.",
            EditorStyles.wordWrappedMiniLabel);

        Color oldColor = GUI.backgroundColor;
        foreach (var dialogue in looseDialogues)
        {
            if (dialogue == null) continue;
            if (lower.Length > 0 && !dialogue.name.ToLowerInvariant().Contains(lower)
                && !(dialogue.npcId ?? string.Empty).ToLowerInvariant().Contains(lower))
                continue;

            if (dialogue == selectedDialogue)
                GUI.backgroundColor = SelectedColor;
            if (GUILayout.Button(dialogue.name, EditorStyles.miniButton))
                DialogueClicked?.Invoke(dialogue);
            GUI.backgroundColor = oldColor;
        }
    }

    private void DrawSet(NpcDialogueSet set)
    {
        bool isOpen = expanded.Contains(set);

        EditorGUILayout.BeginHorizontal();
        bool newOpen = EditorGUILayout.Foldout(isOpen, GUIContent.none, true);
        if (newOpen != isOpen)
        {
            if (newOpen) expanded.Add(set);
            else expanded.Remove(set);
        }

        Color oldColor = GUI.backgroundColor;
        if (set == selectedSet && selectedMeeting < 0)
            GUI.backgroundColor = SelectedColor;
        if (GUILayout.Button(set.name, EditorStyles.miniButton))
        {
            expanded.Add(set);
            SetClicked?.Invoke(set);
        }
        GUI.backgroundColor = oldColor;
        EditorGUILayout.EndHorizontal();

        if (!newOpen || set.meetings == null) return;

        NpcDialogueSet.Meeting current = set.GetCurrentMeeting();
        for (int i = 0; i < set.meetings.Length; i++)
        {
            var meeting = set.meetings[i];
            if (meeting == null) continue;

            string marker = meeting == current ? "● " : "   ";
            string dialogueName = meeting.dialogue != null ? meeting.dialogue.name : "нет разговора";

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(18f);

            if (set == selectedSet && selectedMeeting == i)
                GUI.backgroundColor = SelectedColor;
            if (GUILayout.Button(new GUIContent(marker + meeting.id + "   " + dialogueName,
                meeting == current ? "Эта встреча будет у игрока следующей" : string.Empty), EditorStyles.miniButton))
            {
                MeetingClicked?.Invoke(set, i);
            }
            GUI.backgroundColor = oldColor;

            EditorGUILayout.EndHorizontal();
        }
    }

    private void CreateSet()
    {
        string path = EditorUtility.SaveFilePanelInProject("Новый персонаж", "NewNpc", "asset",
            "Где сохранить набор встреч персонажа", "Assets/Dialogues");
        if (string.IsNullOrEmpty(path)) return;

        var set = ScriptableObject.CreateInstance<NpcDialogueSet>();
        set.npcId = Path.GetFileNameWithoutExtension(path);
        set.meetings = new[] { new NpcDialogueSet.Meeting { id = "1" } };

        AssetDatabase.CreateAsset(set, path);
        AssetDatabase.SaveAssets();

        RefreshSets();
        expanded.Add(set);
        SetClicked?.Invoke(set);
        GUIUtility.ExitGUI();
    }

    // ============ Флаги ============

    private void DrawFlags(string lower)
    {
        DialogueFlagRegistry registry = DialogueFlagGUI.Registry;
        if (registry == null)
            EditorGUILayout.HelpBox("Реестра флагов еще нет. Он создастся с первым флагом.", MessageType.Info);

        foreach (string flag in DialogueFlagGUI.GetRegistryFlags())
        {
            if (lower.Length > 0 && !flag.ToLowerInvariant().Contains(lower)) continue;

            Color oldColor = GUI.backgroundColor;
            if (flag == selectedFlag)
                GUI.backgroundColor = SelectedColor;

            if (GUILayout.Button(new GUIContent(flag, GetDescription(flag)), EditorStyles.miniButton))
            {
                selectedFlag = flag;
                renameText = flag;
                usages = null;
                GUI.FocusControl(null);
            }
            GUI.backgroundColor = oldColor;
        }

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("+ Флаг"))
        {
            Vector2 screenPos = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            DialogueNewFlagWindow.Open(screenPos, string.Empty, name =>
            {
                DialogueFlagGUI.AddToRegistry(name);
                selectedFlag = name;
                renameText = name;
                usages = null;
            });
        }

        if (!string.IsNullOrEmpty(selectedFlag) && registry != null && registry.Contains(selectedFlag))
            DrawFlagDetails(registry);
    }

    private void DrawFlagDetails(DialogueFlagRegistry registry)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField(selectedFlag, EditorStyles.boldLabel);

        DialogueFlagRegistry.Flag entry = registry.flags.Find(f => f != null && f.name == selectedFlag);
        if (entry != null)
        {
            EditorGUILayout.LabelField("Описание", EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            string description = EditorGUILayout.TextArea(entry.description ?? string.Empty, EditorStyles.textArea, GUILayout.MinHeight(36f));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(registry, "Edit Flag Description");
                entry.description = description;
                EditorUtility.SetDirty(registry);
            }
        }

        EditorGUILayout.BeginHorizontal();
        renameText = EditorGUILayout.TextField(renameText);
        GUI.enabled = !string.IsNullOrEmpty(renameText.Trim()) && renameText.Trim() != selectedFlag;
        if (GUILayout.Button("Переименовать", EditorStyles.miniButton, GUILayout.Width(100f)))
            RenameSelected(registry);
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Где используется", EditorStyles.miniButton))
            usages = DialogueFlagUsages.Find(selectedFlag);
        if (GUILayout.Button("Удалить из реестра", EditorStyles.miniButton))
            DeleteSelected(registry);
        EditorGUILayout.EndHorizontal();

        DrawUsages();
    }

    private void DrawUsages()
    {
        if (usages == null) return;

        if (usages.Count == 0)
        {
            EditorGUILayout.LabelField("Нигде не используется", EditorStyles.miniLabel);
            return;
        }

        foreach (var usage in usages)
        {
            var content = new GUIContent((usage.isEventString ? "⚠ " : "→ ") + usage.description);
            if (GUILayout.Button(content, EditorStyles.wordWrappedMiniLabel))
                UsageClicked?.Invoke(usage);
        }
    }

    private void RenameSelected(DialogueFlagRegistry registry)
    {
        string newName = renameText.Trim();
        if (registry.Contains(newName))
        {
            EditorUtility.DisplayDialog("Переименование", "Флаг " + newName + " уже есть в реестре.", "Ок");
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Переименование", "Флаги переименовываются только вне Play Mode.", "Ок");
            return;
        }

        var found = DialogueFlagUsages.Find(selectedFlag);
        int eventStrings = found.FindAll(u => u.isEventString).Count;
        List<string> closedScenes = DialogueFlagUsages.FindClosedScenesWithFlag(selectedFlag);

        string message = "Переименовать " + selectedFlag + " в " + newName + "?\nНайдено мест: " + (found.Count - eventStrings) + ".";
        if (closedScenes.Count > 0)
            message += "\n\nЭти закрытые сцены будут открыты в фоне, исправлены и сохранены:\n" + string.Join("\n", closedScenes);
        if (eventStrings > 0)
            message += "\n\nСтрок в UnityEvent (SetDialogueFlag): " + eventStrings + ". Их нужно поменять вручную.";

        if (!EditorUtility.DisplayDialog("Переименование флага", message, "Переименовать", "Отмена")) return;

        DialogueFlagUsages.Rename(selectedFlag, newName);
        selectedFlag = newName;
        usages = DialogueFlagUsages.Find(newName);
        GUIUtility.ExitGUI();
    }

    private void DeleteSelected(DialogueFlagRegistry registry)
    {
        var found = DialogueFlagUsages.Find(selectedFlag);
        string message = found.Count > 0
            ? "Флаг " + selectedFlag + " еще используется в " + found.Count + " местах. Там он останется и будет подсвечен желтым. Удалить из реестра?"
            : "Удалить флаг " + selectedFlag + " из реестра?";

        if (!EditorUtility.DisplayDialog("Удаление флага", message, "Удалить", "Отмена")) return;

        Undo.RecordObject(registry, "Remove Dialogue Flag");
        registry.flags.RemoveAll(f => f != null && f.name == selectedFlag);
        EditorUtility.SetDirty(registry);
        AssetDatabase.SaveAssets();

        selectedFlag = null;
        usages = null;
        GUIUtility.ExitGUI();
    }

    private static string GetDescription(string flag)
    {
        DialogueFlagRegistry registry = DialogueFlagGUI.Registry;
        if (registry == null) return string.Empty;

        DialogueFlagRegistry.Flag entry = registry.flags.Find(f => f != null && f.name == flag);
        return entry != null ? entry.description : string.Empty;
    }
}
