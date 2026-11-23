using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

// Окно "Сюжет": персонажи, граф встреч и граф разговора в одном месте
public class DialogueGraphWindow : EditorWindow
{
    private const float SideWidth = 250f;
    private const float InspectorWidth = 380f;
    private const double RebuildDelay = 0.3d;

    private enum Mode
    {
        Meetings,
        Conversation
    }

    [SerializeField] private DialogueDataNPC data;
    [SerializeField] private NpcDialogueSet set;
    [SerializeField] private Mode mode = Mode.Conversation;
    [SerializeField] private string previewLocale = "ru";

    private SerializedObject serializedData;
    private DialogueNodeDrawer drawer;
    private SerializedObject serializedSet;
    private NpcSetDrawer setDrawer;
    private readonly DialogueSidePanel sidePanel = new DialogueSidePanel();

    private DialogueGraphView dialogueGraph;
    private MeetingGraphView meetingGraph;
    private IMGUIContainer sideContainer;
    private IMGUIContainer inspector;
    private ToolbarButton setCrumb;
    private Label crumbSeparator;
    private Label dialogueCrumb;
    private ToolbarMenu localeMenu;
    private ToolbarButton addButton;
    private ToolbarSearchField searchField;
    private VisualElement issuesPanel;
    private Label issuesHeader;
    private ScrollView issuesList;

    private int selectedNode = -1;
    private int selectedMeeting = -1;
    private bool showLegacy;
    private bool rebuildScheduled;
    private double delayedRebuildAt = -1d;
    private Vector2 inspectorScroll;

    [MenuItem("Window/Сюжет")]
    private static void OpenFromMenu()
    {
        GetWindow<DialogueGraphWindow>().titleContent = new GUIContent("Сюжет");
    }

    public static void Open(DialogueDataNPC dialogue)
    {
        var window = GetWindow<DialogueGraphWindow>();
        window.titleContent = new GUIContent("Сюжет");
        window.ShowConversation(dialogue, FindSetFor(dialogue));
    }

    public static void OpenSet(NpcDialogueSet npcSet)
    {
        var window = GetWindow<DialogueGraphWindow>();
        window.titleContent = new GUIContent("Сюжет");
        window.ShowMeetings(npcSet);
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        Object asset = EditorUtility.InstanceIDToObject(instanceId);

        if (asset is DialogueDataNPC dialogue)
        {
            Open(dialogue);
            return true;
        }

        if (asset is NpcDialogueSet npcSet)
        {
            OpenSet(npcSet);
            return true;
        }

        return false;
    }

    private static NpcDialogueSet FindSetFor(DialogueDataNPC dialogue)
    {
        if (dialogue == null) return null;

        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
        {
            var candidate = AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(AssetDatabase.GUIDToAssetPath(guid));
            if (candidate == null || candidate.meetings == null) continue;

            foreach (var meeting in candidate.meetings)
            {
                if (meeting != null && meeting.dialogue == dialogue)
                    return candidate;
            }
        }
        return null;
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed += ScheduleRebuild;
        ObjectChangeEvents.changesPublished += OnChangesPublished;
        EditorApplication.update += OnEditorUpdate;
        DialogueProgress.Changed += ScheduleRebuild;
        EditorApplication.projectChanged += OnProjectChanged;
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= ScheduleRebuild;
        ObjectChangeEvents.changesPublished -= OnChangesPublished;
        EditorApplication.update -= OnEditorUpdate;
        DialogueProgress.Changed -= ScheduleRebuild;
        EditorApplication.projectChanged -= OnProjectChanged;
    }

    // ============ Разметка ============

    private void CreateGUI()
    {
        rootVisualElement.Add(BuildToolbar());

        var outer = new TwoPaneSplitView(0, SideWidth, TwoPaneSplitViewOrientation.Horizontal);
        outer.style.flexGrow = 1f;

        sideContainer = new IMGUIContainer(sidePanel.Draw);
        sideContainer.style.flexGrow = 1f;
        outer.Add(sideContainer);

        var inner = new TwoPaneSplitView(1, InspectorWidth, TwoPaneSplitViewOrientation.Horizontal);

        var graphHost = new VisualElement();
        graphHost.style.flexGrow = 1f;

        dialogueGraph = new DialogueGraphView();
        dialogueGraph.NodeSelected += index => { selectedNode = index; RepaintInspector(); };
        dialogueGraph.DataChanged += ScheduleRebuild;
        graphHost.Add(dialogueGraph);

        meetingGraph = new MeetingGraphView();
        meetingGraph.NodeSelected += index => { selectedMeeting = index; RepaintInspector(); };
        meetingGraph.DataChanged += ScheduleRebuild;
        meetingGraph.OpenDialogueRequested += OpenMeetingDialogue;
        graphHost.Add(meetingGraph);

        inner.Add(graphHost);

        inspector = new IMGUIContainer(DrawInspector);
        inspector.style.flexGrow = 1f;
        inner.Add(inspector);

        outer.Add(inner);
        rootVisualElement.Add(outer);
        rootVisualElement.Add(BuildIssuesPanel());

        sidePanel.SetClicked += ShowMeetings;
        sidePanel.MeetingClicked += (npcSet, index) =>
        {
            ShowMeetings(npcSet);
            OpenMeetingDialogue(index);
        };
        sidePanel.UsageClicked += OnUsageClicked;
        sidePanel.DialogueClicked += dialogue => ShowConversation(dialogue, null);
        sidePanel.RefreshSets();

        if (mode == Mode.Meetings && set != null)
            ShowMeetings(set);
        else
            ShowConversation(data, set);
    }

    private Toolbar BuildToolbar()
    {
        var toolbar = new Toolbar();

        setCrumb = new ToolbarButton(() => ShowMeetings(set));
        toolbar.Add(setCrumb);
        crumbSeparator = new Label("›") { style = { unityTextAlign = TextAnchor.MiddleCenter, marginLeft = 2f, marginRight = 2f } };
        toolbar.Add(crumbSeparator);
        dialogueCrumb = new Label { style = { unityTextAlign = TextAnchor.MiddleLeft, unityFontStyleAndWeight = FontStyle.Bold, marginRight = 8f } };
        toolbar.Add(dialogueCrumb);

        localeMenu = new ToolbarMenu();
        toolbar.Add(localeMenu);

        addButton = new ToolbarButton(AddInActiveGraph);
        toolbar.Add(addButton);
        toolbar.Add(new ToolbarButton(() => { if (mode == Mode.Meetings) meetingGraph.AutoLayout(); else dialogueGraph.AutoLayout(); }) { text = "Выстроить" });
        toolbar.Add(new ToolbarButton(() => { if (mode == Mode.Meetings) meetingGraph.FrameAll(); else dialogueGraph.FrameAll(); }) { text = "Показать все" });
        toolbar.Add(new ToolbarButton(RunCheck) { text = "Проверить" });
        toolbar.Add(new ToolbarButton(StartPlaytest) { text = "▶ Прогон" });
        toolbar.Add(new ToolbarButton(DialogueSettingsEditor.SelectOrCreate) { text = "Настройки" });

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1f;
        toolbar.Add(spacer);

        searchField = new ToolbarSearchField();
        searchField.style.width = 200f;
        searchField.RegisterValueChangedCallback(evt =>
        {
            dialogueGraph.ApplySearch(evt.newValue);
            meetingGraph.ApplySearch(evt.newValue);
        });
        toolbar.Add(searchField);

        return toolbar;
    }

    private VisualElement BuildIssuesPanel()
    {
        issuesPanel = new VisualElement();
        issuesPanel.style.maxHeight = 140f;
        issuesPanel.style.borderTopWidth = 1f;
        issuesPanel.style.borderTopColor = new Color(0.1f, 0.1f, 0.1f);
        issuesPanel.style.display = DisplayStyle.None;

        var header = new VisualElement();
        header.style.flexDirection = FlexDirection.Row;
        issuesHeader = new Label();
        issuesHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
        issuesHeader.style.flexGrow = 1f;
        issuesHeader.style.marginLeft = 4f;
        header.Add(issuesHeader);
        header.Add(new Button(() => issuesPanel.style.display = DisplayStyle.None) { text = "Скрыть" });
        issuesPanel.Add(header);

        issuesList = new ScrollView();
        issuesPanel.Add(issuesList);
        return issuesPanel;
    }

    private void UpdateChrome()
    {
        bool hasSet = set != null;
        setCrumb.text = hasSet ? set.name : "Без персонажа";
        setCrumb.SetEnabled(hasSet);

        if (mode == Mode.Meetings)
        {
            crumbSeparator.style.display = DisplayStyle.None;
            dialogueCrumb.text = "встречи";
            addButton.text = "+ Встреча";
        }
        else
        {
            crumbSeparator.style.display = DisplayStyle.Flex;
            dialogueCrumb.text = data != null ? data.name : "разговор не выбран";
            addButton.text = "+ Узел";
        }

        dialogueGraph.style.display = mode == Mode.Conversation ? DisplayStyle.Flex : DisplayStyle.None;
        meetingGraph.style.display = mode == Mode.Meetings ? DisplayStyle.Flex : DisplayStyle.None;

        RefreshLocaleMenu();
        sidePanel.selectedSet = set;
        sidePanel.selectedMeeting = mode == Mode.Conversation ? FindMeetingIndex(data) : -1;
        sidePanel.selectedDialogue = mode == Mode.Conversation && set == null ? data : null;
        sideContainer.MarkDirtyRepaint();
    }

    private void RefreshLocaleMenu()
    {
        localeMenu.menu.MenuItems().Clear();
        localeMenu.text = "Язык: " + previewLocale;

        var collection = DialogueLocalizationGUI.GetDefaultCollection(null);
        if (collection == null) return;

        foreach (StringTable table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            localeMenu.menu.AppendAction(code, action =>
            {
                previewLocale = code;
                ApplyLocale();
                ScheduleRebuild();
                localeMenu.text = "Язык: " + code;
            }, action => previewLocale == code ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
        }
    }

    private void ApplyLocale()
    {
        if (drawer != null)
            drawer.previewLocale = previewLocale;
        meetingGraph.previewLocale = previewLocale;
    }

    // ============ Переключение ============

    private void ShowMeetings(NpcDialogueSet npcSet)
    {
        if (npcSet == null) return;

        set = npcSet;
        mode = Mode.Meetings;
        selectedMeeting = -1;
        if (dialogueGraph == null) return;

        serializedSet = new SerializedObject(set);
        setDrawer = new NpcSetDrawer(serializedSet);
        setDrawer.Refresh();
        sidePanel.Expand(set);
        issuesPanel.style.display = DisplayStyle.None;

        ApplyLocale();
        meetingGraph.Load(setDrawer);

        if (setDrawer.meetingsProp.arraySize > 1 && AllMeetingPositionsEmpty())
            meetingGraph.AutoLayout();

        meetingGraph.schedule.Execute(() => meetingGraph.FrameAll()).StartingIn(50);
        UpdateChrome();
        RepaintInspector();
    }

    private void ShowConversation(DialogueDataNPC dialogue, NpcDialogueSet ownerSet)
    {
        data = dialogue;
        set = ownerSet;
        mode = Mode.Conversation;
        selectedNode = -1;
        if (dialogueGraph == null) return;

        issuesPanel.style.display = DisplayStyle.None;

        if (set != null)
        {
            serializedSet = new SerializedObject(set);
            setDrawer = new NpcSetDrawer(serializedSet);
            sidePanel.Expand(set);
        }

        if (data == null)
        {
            serializedData = null;
            drawer = null;
            dialogueGraph.Load(null);
            UpdateChrome();
            RepaintInspector();
            return;
        }

        serializedData = new SerializedObject(data);
        drawer = new DialogueNodeDrawer(serializedData);
        drawer.Refresh();
        showLegacy = drawer.nodesProp.arraySize == 0;
        ApplyLocale();

        dialogueGraph.Load(drawer);

        // У старых разговоров позиций нет, раскладываем сами
        if (drawer.nodesProp.arraySize > 1 && AllNodePositionsEmpty())
            dialogueGraph.AutoLayout();

        dialogueGraph.schedule.Execute(() => dialogueGraph.FrameAll()).StartingIn(50);
        UpdateChrome();
        RepaintInspector();
    }

    private void OpenMeetingDialogue(int meetingIndex)
    {
        if (set == null || set.meetings == null || meetingIndex < 0 || meetingIndex >= set.meetings.Length) return;

        DialogueDataNPC dialogue = set.meetings[meetingIndex].dialogue;
        if (dialogue == null)
        {
            selectedMeeting = meetingIndex;
            meetingGraph.FrameNode(set.meetings[meetingIndex].id);
            RepaintInspector();
            return;
        }

        ShowConversation(dialogue, set);
    }

    private int FindMeetingIndex(DialogueDataNPC dialogue)
    {
        if (set == null || set.meetings == null || dialogue == null) return -1;

        for (int i = 0; i < set.meetings.Length; i++)
        {
            if (set.meetings[i] != null && set.meetings[i].dialogue == dialogue)
                return i;
        }
        return -1;
    }

    private bool AllNodePositionsEmpty()
    {
        for (int i = 0; i < drawer.nodesProp.arraySize; i++)
        {
            if (drawer.GetNode(i).FindPropertyRelative("editorPosition").vector2Value != Vector2.zero)
                return false;
        }
        return true;
    }

    private bool AllMeetingPositionsEmpty()
    {
        for (int i = 0; i < setDrawer.meetingsProp.arraySize; i++)
        {
            if (setDrawer.GetMeeting(i).FindPropertyRelative("editorPosition").vector2Value != Vector2.zero)
                return false;
        }
        return true;
    }

    private void AddInActiveGraph()
    {
        if (mode == Mode.Meetings)
            meetingGraph.CreateMeeting(meetingGraph.GetViewCenter());
        else
            dialogueGraph.CreateNode(dialogueGraph.GetViewCenter());
    }

    private void OnUsageClicked(DialogueFlagUsage usage)
    {
        if (usage.isEventString || usage.asset == null)
        {
            if (usage.asset != null)
                EditorGUIUtility.PingObject(usage.asset);
            return;
        }

        if (usage.asset is DialogueDataNPC dialogue)
        {
            ShowConversation(dialogue, FindSetFor(dialogue));
            string id = usage.elementId;
            dialogueGraph.schedule.Execute(() => dialogueGraph.FrameNode(id)).StartingIn(100);
        }
        else if (usage.asset is NpcDialogueSet npcSet)
        {
            ShowMeetings(npcSet);
            string id = usage.elementId;
            meetingGraph.schedule.Execute(() => meetingGraph.FrameNode(id)).StartingIn(100);
        }
        else
        {
            // Объект в сцене, префаб или закрытая сцена
            Selection.activeObject = usage.asset;
            EditorGUIUtility.PingObject(usage.asset);
        }
    }

    // ============ Обновление ============

    private void OnProjectChanged()
    {
        sidePanel.RefreshSets();
        ScheduleRebuild();
    }

    private void OnChangesPublished(ref ObjectChangeEventStream stream)
    {
        for (int i = 0; i < stream.length; i++)
        {
            if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties) continue;

            stream.GetChangeAssetObjectPropertiesEvent(i, out var args);
            Object changed = EditorUtility.InstanceIDToObject(args.instanceId);

            // Тексты живут в таблицах, поэтому их правки тоже обновляют превью
            if (changed is DialogueDataNPC || changed is NpcDialogueSet || changed is DialogueFlagRegistry
                || changed is LocalizationTable || changed is SharedTableData)
            {
                ScheduleDelayedRebuild();
                return;
            }
        }
    }

    private void ScheduleRebuild()
    {
        if (rebuildScheduled) return;

        rebuildScheduled = true;
        EditorApplication.delayCall += DoRebuild;
    }

    // Для правок извне, например набора текста: граф перестраивается, когда правки на миг затихнут
    private void ScheduleDelayedRebuild()
    {
        delayedRebuildAt = EditorApplication.timeSinceStartup + RebuildDelay;
    }

    private void OnEditorUpdate()
    {
        if (delayedRebuildAt < 0d || EditorApplication.timeSinceStartup < delayedRebuildAt) return;

        delayedRebuildAt = -1d;
        ScheduleRebuild();
    }

    private void DoRebuild()
    {
        rebuildScheduled = false;
        delayedRebuildAt = -1d;
        if (dialogueGraph == null) return;

        // Разговор могли добавить в набор встреч или убрать из него
        sidePanel.RefreshSets();

        // Ассеты могли удалить, пока окно было открыто
        if (set == null)
        {
            serializedSet = null;
            setDrawer = null;
        }

        if (mode == Mode.Meetings)
        {
            if (setDrawer == null || serializedSet.targetObject == null)
            {
                ShowConversation(null, null);
                return;
            }
            meetingGraph.Rebuild();
        }
        else
        {
            if (data == null || serializedData == null || serializedData.targetObject == null)
            {
                ShowConversation(null, set);
                return;
            }
            dialogueGraph.Rebuild();
        }

        UpdateChrome();
        RepaintInspector();
    }

    private void RepaintInspector()
    {
        if (inspector != null)
            inspector.MarkDirtyRepaint();
    }

    // ============ Проверка и прогон ============

    private void RunCheck()
    {
        var issues = new List<DialogueIssue>();

        if (mode == Mode.Conversation && drawer != null)
            issues = drawer.RunCheck();
        else if (mode == Mode.Meetings && setDrawer != null)
            issues = CheckMeetings();

        issuesList.Clear();
        issuesHeader.text = issues.Count == 0 ? "Проблем не найдено" : "Проблемы: " + issues.Count;

        foreach (var issue in issues)
        {
            string id = issue.nodeId;
            var row = new Label("⚠ " + issue.message);
            row.style.marginLeft = 6f;
            row.style.color = DialogueGraphNode.ConditionColor;
            if (!string.IsNullOrEmpty(id))
            {
                row.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (mode == Mode.Meetings)
                        meetingGraph.FrameNode(id);
                    else
                        dialogueGraph.FrameNode(id);
                });
            }
            issuesList.Add(row);
        }

        issuesPanel.style.display = DisplayStyle.Flex;
    }

    private List<DialogueIssue> CheckMeetings()
    {
        serializedSet.ApplyModifiedProperties();
        var issues = new List<DialogueIssue>();
        var ids = new HashSet<string>();

        foreach (var meeting in set.meetings)
        {
            if (meeting == null) continue;

            if (string.IsNullOrEmpty(meeting.id))
                issues.Add(new DialogueIssue { message = "Есть встреча без id." });
            else if (!ids.Add(meeting.id))
                issues.Add(new DialogueIssue { message = "Повторяется id встречи: " + meeting.id, nodeId = meeting.id });

            if (meeting.dialogue == null)
                issues.Add(new DialogueIssue { message = "Встреча " + meeting.id + ": разговор не выбран.", nodeId = meeting.id });
        }

        foreach (var meeting in set.meetings)
        {
            if (meeting == null) continue;

            if (!string.IsNullOrEmpty(meeting.defaultNextId) && set.FindMeeting(meeting.defaultNextId) == null)
                issues.Add(new DialogueIssue { message = "Встреча " + meeting.id + ": ссылка на несуществующую встречу " + meeting.defaultNextId, nodeId = meeting.id });

            if (meeting.next == null) continue;
            foreach (var branch in meeting.next)
            {
                if (branch == null) continue;

                if (!string.IsNullOrEmpty(branch.targetMeetingId) && set.FindMeeting(branch.targetMeetingId) == null)
                    issues.Add(new DialogueIssue { message = "Встреча " + meeting.id + ": ссылка на несуществующую встречу " + branch.targetMeetingId, nodeId = meeting.id });

                foreach (var condition in branch.conditions)
                {
                    if (condition != null && !DialogueFlagGUI.IsKnown(condition.flag))
                        issues.Add(new DialogueIssue { message = "Встреча " + meeting.id + ": флага " + condition.flag + " нет в реестре.", nodeId = meeting.id });
                }
            }
        }

        foreach (var id in NpcSetDrawer.FindUnreachable(set))
            issues.Add(new DialogueIssue { message = "Встреча " + id + " недостижима со старта.", nodeId = id });

        return issues;
    }

    private void StartPlaytest()
    {
        DialogueDataNPC target = data;

        if (mode == Mode.Meetings && set != null && set.meetings != null)
        {
            int index = selectedMeeting >= 0 ? selectedMeeting : System.Array.IndexOf(set.meetings, set.GetCurrentMeeting());
            target = index >= 0 && index < set.meetings.Length ? set.meetings[index].dialogue : null;
        }

        if (target == null)
        {
            EditorUtility.DisplayDialog("Прогон", "Выбери разговор или встречу с разговором.", "Ок");
            return;
        }

        if (target.HasNodes == false)
        {
            EditorUtility.DisplayDialog("Прогон", "Прогон работает только для разговоров с узлами.", "Ок");
            return;
        }

        DialoguePlaytestWindow.Open(target, previewLocale, nodeId =>
        {
            if (mode == Mode.Conversation && data == target)
                dialogueGraph.FrameNode(nodeId);
        });
    }

    // ============ Правая панель ============

    private void DrawInspector()
    {
        DialogueFlagGUI.maxWidthOverride = inspector.layout.width - 30f;
        try
        {
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);

            if (mode == Mode.Meetings)
                DrawMeetingsInspector();
            else
                DrawConversationInspector();

            EditorGUILayout.EndScrollView();
        }
        finally
        {
            DialogueFlagGUI.maxWidthOverride = 0f;
        }
    }

    private void DrawMeetingsInspector()
    {
        if (setDrawer == null || serializedSet.targetObject == null)
        {
            EditorGUILayout.HelpBox("Выбери персонажа слева.", MessageType.Info);
            return;
        }

        serializedSet.Update();
        setDrawer.Refresh();

        if (selectedMeeting >= setDrawer.meetingsProp.arraySize)
            selectedMeeting = -1;

        if (selectedMeeting < 0)
        {
            EditorGUILayout.LabelField("Персонаж", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Выбери встречу на графе, чтобы править ее. Двойной клик откроет разговор.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4f);
            setDrawer.DrawSetSettingsGUI();
            setDrawer.DrawUnreachableGUI();

            EditorGUILayout.Space(10f);
            setDrawer.DrawReactionsGUI(dialogue => ShowConversation(dialogue, set));
            EditorGUILayout.Space(10f);
            setDrawer.DrawBarksGUI();
        }
        else
        {
            SerializedProperty meeting = setDrawer.GetMeeting(selectedMeeting);
            string id = meeting.FindPropertyRelative("id").stringValue;
            string currentId = setDrawer.CurrentMeetingId;

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Встреча", EditorStyles.boldLabel, GUILayout.Width(56f));
            setDrawer.DrawIdFieldGUI(meeting, 120f);
            GUILayout.FlexibleSpace();

            if (selectedMeeting == 0)
            {
                GUILayout.Label("Старт", EditorStyles.miniBoldLabel);
            }
            else if (GUILayout.Button("Сделать стартовой", EditorStyles.miniButton))
            {
                setDrawer.MakeStart(selectedMeeting);
                selectedMeeting = 0;
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button(new GUIContent("x", "Удалить встречу"), EditorStyles.miniButton, GUILayout.Width(20f))
                && EditorUtility.DisplayDialog("Удаление встречи", "Удалить встречу " + id + "? Разговор останется в проекте.", "Удалить", "Отмена"))
            {
                setDrawer.DeleteMeetings(new List<int> { selectedMeeting });
                selectedMeeting = -1;
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(id) && id == currentId)
                EditorGUILayout.LabelField("Эта встреча будет у игрока следующей", EditorStyles.miniLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Разговор", GUILayout.Width(60f));
            setDrawer.DrawDialogueFieldGUI(selectedMeeting, dialogue => ShowConversation(dialogue, set));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Что дальше", EditorStyles.boldLabel);
            setDrawer.DrawTransitionsGUI(selectedMeeting, id == currentId);
        }

        serializedSet.ApplyModifiedProperties();
    }

    private void DrawConversationInspector()
    {
        if (drawer == null || serializedData == null || serializedData.targetObject == null)
        {
            EditorGUILayout.HelpBox("Выбери персонажа или встречу слева, или открой разговор двойным кликом в окне Project.", MessageType.Info);
            return;
        }

        serializedData.Update();
        drawer.Refresh();

        if (selectedNode >= drawer.nodesProp.arraySize)
            selectedNode = -1;

        if (selectedNode >= 0)
            DrawSelectedNode();
        else
            DrawConversationSettings();

        serializedData.ApplyModifiedProperties();
    }

    private void DrawSelectedNode()
    {
        SerializedProperty node = drawer.GetNode(selectedNode);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Узел", EditorStyles.boldLabel, GUILayout.Width(36f));
        drawer.DrawIdFieldGUI(node, 160f);
        GUILayout.FlexibleSpace();

        if (selectedNode == 0)
        {
            GUILayout.Label("Старт", EditorStyles.miniBoldLabel);
        }
        else if (GUILayout.Button("Сделать стартовым", EditorStyles.miniButton))
        {
            drawer.MakeStart(selectedNode);
            selectedNode = 0;
            GUIUtility.ExitGUI();
        }

        drawer.DrawNodeActionsGUI(selectedNode);
        EditorGUILayout.EndHorizontal();

        if (drawer.duplicateIds.Contains(node.FindPropertyRelative("id").stringValue))
            EditorGUILayout.HelpBox("Такой id уже есть у другого узла.", MessageType.Error);

        EditorGUILayout.Space(4f);
        drawer.DrawNodeBodyGUI(selectedNode);
    }

    private void DrawConversationSettings()
    {
        EditorGUILayout.LabelField("Разговор", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Выбери узел на графе, чтобы править реплики и варианты ответа.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(4f);

        drawer.DrawConversationSettingsGUI();
        drawer.DrawSharedKeysWarningGUI();

        EditorGUILayout.Space(6f);
        if (GUILayout.Button(new GUIContent("Почистить таблицу", "Удалить тексты редактора, на которые больше никто не ссылается")))
            drawer.CleanTable();

        EditorGUILayout.Space(10f);
        drawer.DrawLegacyGUI(ref showLegacy);
    }
}
