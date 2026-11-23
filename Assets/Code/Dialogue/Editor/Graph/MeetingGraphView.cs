using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

// Граф встреч NPC: какая встреча за какой идет и при каких флагах
public class MeetingGraphView : GraphView, IEdgeConnectorListener
{
    private const float ColumnWidth = 360f;
    private const float RowHeight = 220f;

    private NpcSetDrawer drawer;
    private readonly List<MeetingGraphNode> graphNodes = new List<MeetingGraphNode>();
    private string searchQuery = string.Empty;
    private bool isRebuilding;

    public string previewLocale = "ru";

    public event Action<int> NodeSelected;
    public event Action DataChanged;
    public event Action<int> OpenDialogueRequested;

    public MeetingGraphView()
    {
        style.flexGrow = 1f;

        SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
        this.AddManipulator(new ContentDragger());
        this.AddManipulator(new SelectionDragger());
        this.AddManipulator(new RectangleSelector());

        var grid = new GridBackground();
        Insert(0, grid);
        grid.StretchToParentSize();

        var miniMap = new MiniMap { anchored = true };
        miniMap.SetPosition(new Rect(10f, 10f, 180f, 120f));
        Add(miniMap);

        graphViewChanged = OnGraphViewChanged;
        canPasteSerializedData = data => false;
    }

    public void Load(NpcSetDrawer newDrawer)
    {
        drawer = newDrawer;
        Rebuild();
    }

    public void Rebuild()
    {
        isRebuilding = true;

        var selectedIds = new List<string>();
        foreach (var element in selection)
        {
            if (element is MeetingGraphNode selectedNode)
                selectedIds.Add(selectedNode.meetingId);
        }

        ClearSelection();
        foreach (var edge in edges.ToList())
            RemoveElement(edge);
        foreach (var node in graphNodes)
            RemoveElement(node);
        graphNodes.Clear();

        if (drawer != null && drawer.serializedObject.targetObject != null)
        {
            drawer.serializedObject.Update();
            drawer.Refresh();
            string currentId = drawer.CurrentMeetingId;

            for (int i = 0; i < drawer.meetingsProp.arraySize; i++)
            {
                var node = new MeetingGraphNode(drawer, i, IsCurrent(i, currentId), previewLocale, this);
                int index = i;
                node.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.clickCount == 2)
                        OpenDialogueRequested?.Invoke(index);
                });
                AddElement(node);
                graphNodes.Add(node);
            }

            foreach (var node in graphNodes)
            {
                foreach (var port in node.outputPorts)
                {
                    var data = (DialoguePortData)port.userData;
                    MeetingGraphNode target = FindNode(data.targetId);
                    if (target != null)
                        AddElement(port.ConnectTo(target.inputPort));
                }
            }

            foreach (var id in selectedIds)
            {
                MeetingGraphNode node = FindNode(id);
                if (node != null)
                    AddToSelection(node);
            }
        }

        ApplySearch(searchQuery);
        isRebuilding = false;
        NotifySelection();
    }

    private bool IsCurrent(int index, string currentId)
    {
        string id = drawer.GetMeeting(index).FindPropertyRelative("id").stringValue;
        return !string.IsNullOrEmpty(id) && id == currentId;
    }

    public MeetingGraphNode FindNode(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var node in graphNodes)
        {
            if (node.meetingId == id)
                return node;
        }
        return null;
    }

    public void FrameNode(string id)
    {
        MeetingGraphNode node = FindNode(id);
        if (node == null) return;

        ClearSelection();
        AddToSelection(node);
        FrameSelection();
    }

    public void ApplySearch(string query)
    {
        searchQuery = query ?? string.Empty;
        string lower = searchQuery.Trim().ToLowerInvariant();

        foreach (var node in graphNodes)
        {
            bool match = lower.Length == 0 || node.searchText.Contains(lower);
            node.style.opacity = match ? 1f : 0.25f;
        }
    }

    public Vector2 GetViewCenter()
    {
        Vector2 world = this.LocalToWorld(new Vector2(layout.width * 0.5f, layout.height * 0.5f));
        return contentViewContainer.WorldToLocal(world);
    }

    public void CreateMeeting(Vector2 position)
    {
        if (drawer == null) return;

        string id = drawer.AddMeeting(null, position);
        DataChanged?.Invoke();
        schedule.Execute(() => FrameNode(id));
    }

    public void AutoLayout()
    {
        if (drawer == null || drawer.meetingsProp.arraySize == 0) return;

        drawer.serializedObject.Update();
        var set = drawer.Set;
        var depth = new Dictionary<string, int>();
        var queue = new Queue<string>();

        string startId = set.meetings[0] != null ? set.meetings[0].id : null;
        if (!string.IsNullOrEmpty(startId))
        {
            depth[startId] = 0;
            queue.Enqueue(startId);
        }

        while (queue.Count > 0)
        {
            string id = queue.Dequeue();
            NpcDialogueSet.Meeting meeting = set.FindMeeting(id);
            if (meeting == null) continue;

            var targets = new List<string>();
            if (meeting.next != null)
            {
                foreach (var branch in meeting.next)
                {
                    if (branch != null) targets.Add(branch.targetMeetingId);
                }
            }
            targets.Add(meeting.defaultNextId);

            foreach (var targetId in targets)
            {
                if (string.IsNullOrEmpty(targetId) || depth.ContainsKey(targetId) || set.FindMeeting(targetId) == null) continue;
                depth[targetId] = depth[id] + 1;
                queue.Enqueue(targetId);
            }
        }

        int maxDepth = 0;
        foreach (var value in depth.Values)
            maxDepth = Mathf.Max(maxDepth, value);

        var rows = new Dictionary<int, int>();
        for (int i = 0; i < drawer.meetingsProp.arraySize; i++)
        {
            SerializedProperty meeting = drawer.GetMeeting(i);
            string id = meeting.FindPropertyRelative("id").stringValue;
            int column = !string.IsNullOrEmpty(id) && depth.TryGetValue(id, out int d) ? d : maxDepth + 1;

            rows.TryGetValue(column, out int row);
            rows[column] = row + 1;

            meeting.FindPropertyRelative("editorPosition").vector2Value = new Vector2(column * ColumnWidth, row * RowHeight);
        }

        drawer.serializedObject.ApplyModifiedProperties();
        DataChanged?.Invoke();
    }

    // ============ Выделение ============

    public override void AddToSelection(ISelectable selectable)
    {
        base.AddToSelection(selectable);
        NotifySelection();
    }

    public override void RemoveFromSelection(ISelectable selectable)
    {
        base.RemoveFromSelection(selectable);
        NotifySelection();
    }

    public override void ClearSelection()
    {
        base.ClearSelection();
        NotifySelection();
    }

    private void NotifySelection()
    {
        if (isRebuilding) return;

        MeetingGraphNode single = null;
        int count = 0;
        foreach (var element in selection)
        {
            if (element is MeetingGraphNode node)
            {
                single = node;
                count++;
            }
        }

        NodeSelected?.Invoke(count == 1 ? single.meetingIndex : -1);
    }

    // ============ Связи ============

    public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
    {
        var result = new List<Port>();
        foreach (var port in ports.ToList())
        {
            if (port.direction != startPort.direction)
                result.Add(port);
        }
        return result;
    }

    public void OnDrop(GraphView graphView, Edge edge)
    {
        if (drawer == null || edge.output == null || edge.input == null) return;
        if (!(edge.output.userData is DialoguePortData data)) return;
        if (!(edge.input.node is MeetingGraphNode target)) return;

        drawer.SetTarget(drawer.GetTargetProp(data.nodeIndex, data.index), target.meetingId);
        DataChanged?.Invoke();
    }

    public void OnDropOutsidePort(Edge edge, Vector2 position)
    {
        if (drawer == null || edge.output == null) return;
        if (!(edge.output.userData is DialoguePortData data)) return;

        drawer.AddMeeting(drawer.GetTargetProp(data.nodeIndex, data.index), contentViewContainer.WorldToLocal(position));
        DataChanged?.Invoke();
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (drawer == null) return change;

        if (change.movedElements != null)
        {
            foreach (var element in change.movedElements)
            {
                if (element is MeetingGraphNode node)
                    drawer.GetMeeting(node.meetingIndex).FindPropertyRelative("editorPosition").vector2Value = node.GetPosition().position;
            }
            drawer.serializedObject.ApplyModifiedProperties();
        }

        if (change.edgesToCreate != null && change.edgesToCreate.Count > 0)
        {
            foreach (var edge in change.edgesToCreate)
                OnDrop(this, edge);
            change.edgesToCreate.Clear();
        }

        if (change.elementsToRemove != null && change.elementsToRemove.Count > 0)
        {
            if (!RemoveElements(change.elementsToRemove))
                change.elementsToRemove.Clear();
        }

        return change;
    }

    private bool RemoveElements(List<GraphElement> elements)
    {
        var indices = new List<int>();
        foreach (var element in elements)
        {
            if (element is MeetingGraphNode node)
                indices.Add(node.meetingIndex);
        }

        if (indices.Count > 0 && !EditorUtility.DisplayDialog("Удаление встреч",
            "Удалить встреч: " + indices.Count + "? Их разговоры останутся в проекте, просто отвяжутся.", "Удалить", "Отмена"))
        {
            return false;
        }

        foreach (var element in elements)
        {
            if (!(element is Edge edge) || !(edge.output?.userData is DialoguePortData data)) continue;
            if (indices.Contains(data.nodeIndex)) continue;

            drawer.GetTargetProp(data.nodeIndex, data.index).stringValue = string.Empty;
        }
        drawer.serializedObject.ApplyModifiedProperties();

        if (indices.Count > 0)
            drawer.DeleteMeetings(indices);

        DataChanged?.Invoke();
        return true;
    }

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        if (drawer != null)
        {
            if (evt.target is GraphView)
            {
                Vector2 position = contentViewContainer.WorldToLocal(evt.mousePosition);
                evt.menu.AppendAction("Создать встречу", action => CreateMeeting(position));
                evt.menu.AppendAction("Выстроить", action => AutoLayout());
                evt.menu.AppendSeparator();
            }
            else if (evt.target is MeetingGraphNode node)
            {
                int index = node.meetingIndex;
                string id = node.meetingId;

                evt.menu.AppendAction("Открыть разговор", action => OpenDialogueRequested?.Invoke(index));
                evt.menu.AppendAction("Добавить переход по флагам", action =>
                {
                    drawer.AddBranch(index);
                    DataChanged?.Invoke();
                });
                evt.menu.AppendAction("Сделать стартовой", action =>
                {
                    drawer.MakeStart(index);
                    DataChanged?.Invoke();
                }, index == 0 ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendAction("Сделать текущей у игрока", action =>
                {
                    DialogueProgress.SetMeeting(drawer.Set.ProgressKey, id);
                    DataChanged?.Invoke();
                }, string.IsNullOrEmpty(id) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendSeparator();
            }
        }

        base.BuildContextualMenu(evt);
    }
}
