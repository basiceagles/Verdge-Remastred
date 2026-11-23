using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

public class DialogueGraphView : GraphView, IEdgeConnectorListener
{
    private const float ColumnWidth = 380f;
    private const float RowHeight = 240f;

    private DialogueNodeDrawer drawer;
    private readonly List<DialogueGraphNode> graphNodes = new List<DialogueGraphNode>();
    private string searchQuery = string.Empty;
    private bool isRebuilding;

    // Индекс выбранного узла или -1
    public event Action<int> NodeSelected;
    // Данные поменялись, окну нужно перестроить граф и панель
    public event Action DataChanged;

    public DialogueGraphView()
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
        serializeGraphElements = SerializeElements;
        canPasteSerializedData = data => !string.IsNullOrEmpty(data);
        unserializeAndPaste = PasteElements;
    }

    public void Load(DialogueNodeDrawer newDrawer)
    {
        drawer = newDrawer;
        Rebuild();
    }

    // ============ Построение ============

    public void Rebuild()
    {
        isRebuilding = true;

        var selectedIds = new List<string>();
        foreach (var element in selection)
        {
            if (element is DialogueGraphNode selectedNode)
                selectedIds.Add(selectedNode.nodeId);
        }

        ClearSelection();
        foreach (var edge in edges.ToList())
            RemoveElement(edge);
        foreach (var node in graphNodes)
            RemoveElement(node);
        graphNodes.Clear();

        if (drawer != null)
        {
            drawer.serializedObject.Update();
            drawer.Refresh();

            for (int i = 0; i < drawer.nodesProp.arraySize; i++)
            {
                var node = new DialogueGraphNode(drawer, i, this);
                AddElement(node);
                graphNodes.Add(node);
            }

            foreach (var node in graphNodes)
            {
                foreach (var port in node.outputPorts)
                {
                    var data = (DialoguePortData)port.userData;
                    DialogueGraphNode target = FindNode(data.targetId);
                    if (target != null)
                        AddElement(port.ConnectTo(target.inputPort));
                }
            }

            foreach (var id in selectedIds)
            {
                DialogueGraphNode node = FindNode(id);
                if (node != null)
                    AddToSelection(node);
            }
        }

        ApplySearch(searchQuery);
        isRebuilding = false;
        NotifySelection();
    }

    public DialogueGraphNode FindNode(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var node in graphNodes)
        {
            if (node.nodeId == id)
                return node;
        }
        return null;
    }

    public void FrameNode(string id)
    {
        DialogueGraphNode node = FindNode(id);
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

    // Раскладывает узлы по слоям от стартового, недостижимые уходят в последний столбец
    public void AutoLayout()
    {
        if (drawer == null || drawer.nodesProp.arraySize == 0) return;

        drawer.serializedObject.Update();
        var data = drawer.Data;
        var depth = new Dictionary<string, int>();
        var order = new List<string>();
        var queue = new Queue<string>();

        string startId = data.nodes[0] != null ? data.nodes[0].id : null;
        if (!string.IsNullOrEmpty(startId))
        {
            depth[startId] = 0;
            queue.Enqueue(startId);
        }

        while (queue.Count > 0)
        {
            string id = queue.Dequeue();
            order.Add(id);
            DialogueNode node = data.FindNode(id);
            if (node == null) continue;

            foreach (var targetId in GetTargets(node))
            {
                if (string.IsNullOrEmpty(targetId) || depth.ContainsKey(targetId) || data.FindNode(targetId) == null) continue;
                depth[targetId] = depth[id] + 1;
                queue.Enqueue(targetId);
            }
        }

        int maxDepth = 0;
        foreach (var value in depth.Values)
            maxDepth = Mathf.Max(maxDepth, value);

        var rows = new Dictionary<int, int>();
        for (int i = 0; i < drawer.nodesProp.arraySize; i++)
        {
            SerializedProperty node = drawer.GetNode(i);
            string id = node.FindPropertyRelative("id").stringValue;
            int column = !string.IsNullOrEmpty(id) && depth.TryGetValue(id, out int d) ? d : maxDepth + 1;

            rows.TryGetValue(column, out int row);
            rows[column] = row + 1;

            node.FindPropertyRelative("editorPosition").vector2Value = new Vector2(column * ColumnWidth, row * RowHeight);
        }

        drawer.serializedObject.ApplyModifiedProperties();
        DataChanged?.Invoke();
    }

    private static IEnumerable<string> GetTargets(DialogueNode node)
    {
        if (node.choices != null)
        {
            foreach (var choice in node.choices)
            {
                if (choice != null) yield return choice.targetNodeId;
            }
        }

        if (node.branches != null)
        {
            foreach (var branch in node.branches)
            {
                if (branch != null) yield return branch.targetNodeId;
            }
        }

        yield return node.nextNodeId;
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

        DialogueGraphNode single = null;
        int count = 0;
        foreach (var element in selection)
        {
            if (element is DialogueGraphNode node)
            {
                single = node;
                count++;
            }
        }

        NodeSelected?.Invoke(count == 1 ? single.nodeIndex : -1);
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
        if (!(edge.input.node is DialogueGraphNode target)) return;

        drawer.SetTarget(drawer.GetTargetProp(data.nodeIndex, data.kind, data.index), target.nodeId);
        DataChanged?.Invoke();
    }

    // Стрелку отпустили в пустом месте: создаем там узел и сразу связываем
    public void OnDropOutsidePort(Edge edge, Vector2 position)
    {
        if (drawer == null || edge.output == null) return;
        if (!(edge.output.userData is DialoguePortData data)) return;

        Vector2 local = contentViewContainer.WorldToLocal(position);
        drawer.AddNode(drawer.GetTargetProp(data.nodeIndex, data.kind, data.index), local);
        DataChanged?.Invoke();
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (drawer == null) return change;

        if (change.movedElements != null)
        {
            foreach (var element in change.movedElements)
            {
                if (element is DialogueGraphNode node)
                    drawer.GetNode(node.nodeIndex).FindPropertyRelative("editorPosition").vector2Value = node.GetPosition().position;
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
        var nodeIndices = new List<int>();
        foreach (var element in elements)
        {
            if (element is DialogueGraphNode node)
                nodeIndices.Add(node.nodeIndex);
        }

        if (nodeIndices.Count > 0 && !EditorUtility.DisplayDialog("Удаление узлов",
            "Удалить узлов: " + nodeIndices.Count + "? Их тексты тоже уйдут из таблицы локализации.", "Удалить", "Отмена"))
        {
            return false;
        }

        // Сначала стрелки, пока индексы узлов еще верные
        foreach (var element in elements)
        {
            if (!(element is Edge edge) || !(edge.output?.userData is DialoguePortData data)) continue;
            if (nodeIndices.Contains(data.nodeIndex)) continue;

            drawer.GetTargetProp(data.nodeIndex, data.kind, data.index).stringValue = string.Empty;
        }
        drawer.serializedObject.ApplyModifiedProperties();

        if (nodeIndices.Count > 0)
            drawer.DeleteNodes(nodeIndices);

        DataChanged?.Invoke();
        return true;
    }

    // ============ Меню и копирование ============

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        if (drawer != null)
        {
            if (evt.target is GraphView)
            {
                Vector2 position = contentViewContainer.WorldToLocal(evt.mousePosition);
                evt.menu.AppendAction("Создать узел", action => CreateNode(position));
                evt.menu.AppendAction("Выстроить", action => AutoLayout());
                evt.menu.AppendSeparator();
            }
            else if (evt.target is DialogueGraphNode node)
            {
                int index = node.nodeIndex;
                evt.menu.AppendAction("Добавить вариант ответа", action =>
                {
                    drawer.AddChoice(index);
                    DataChanged?.Invoke();
                });
                evt.menu.AppendAction("Сделать стартовым", action =>
                {
                    drawer.MakeStart(index);
                    DataChanged?.Invoke();
                }, index == 0 ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendSeparator();
            }
        }

        base.BuildContextualMenu(evt);
    }

    public void CreateNode(Vector2 position)
    {
        if (drawer == null) return;

        string id = drawer.AddNode(null, position);
        DataChanged?.Invoke();
        schedule.Execute(() => FrameNode(id));
    }

    private string SerializeElements(IEnumerable<GraphElement> elements)
    {
        var ids = new List<string>();
        foreach (var element in elements)
        {
            if (element is DialogueGraphNode node && !string.IsNullOrEmpty(node.nodeId))
                ids.Add(node.nodeId);
        }
        return string.Join("\n", ids);
    }

    // Копии получают свои тексты, правка копии не трогает оригинал
    private void PasteElements(string operationName, string data)
    {
        if (drawer == null || string.IsNullOrEmpty(data)) return;

        foreach (var id in data.Split('\n'))
        {
            drawer.serializedObject.Update();
            drawer.Refresh();

            int index = drawer.FindNodeIndex(id);
            if (index >= 0)
                drawer.DuplicateNode(index, new Vector2(40f, 40f));
        }

        DataChanged?.Invoke();
    }
}
