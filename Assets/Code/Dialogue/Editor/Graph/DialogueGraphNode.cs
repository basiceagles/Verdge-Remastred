using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

public class DialoguePortData
{
    public int nodeIndex;
    public DialoguePortKind kind;
    public int index;
    public string targetId;
}

// Порт со своим обработчиком стрелок, чтобы ловить отпускание стрелки в пустом месте
public class DialoguePort : Port
{
    protected DialoguePort(Orientation orientation, Direction direction, Capacity capacity, System.Type type)
        : base(orientation, direction, capacity, type)
    {
    }

    public static DialoguePort Create(Direction direction, Capacity capacity, IEdgeConnectorListener listener)
    {
        var port = new DialoguePort(Orientation.Horizontal, direction, capacity, typeof(bool));
        port.m_EdgeConnector = new EdgeConnector<Edge>(listener);
        port.AddManipulator(port.m_EdgeConnector);
        return port;
    }
}

public class DialogueGraphNode : Node
{
    public static readonly Color ConditionColor = new Color(1f, 0.82f, 0.3f);
    public static readonly Color EffectColor = new Color(0.55f, 0.9f, 0.55f);
    public static readonly Color AnimationColor = new Color(0.55f, 0.8f, 1f);
    public static readonly Color BrokenColor = new Color(1f, 0.45f, 0.45f);
    private static readonly Color StartColor = new Color(0.35f, 0.75f, 0.45f);

    public readonly int nodeIndex;
    public readonly string nodeId;
    public readonly Port inputPort;
    public readonly List<Port> outputPorts = new List<Port>();
    public readonly string searchText;

    public DialogueGraphNode(DialogueNodeDrawer drawer, int index, IEdgeConnectorListener listener)
    {
        nodeIndex = index;

        SerializedProperty node = drawer.GetNode(index);
        nodeId = node.FindPropertyRelative("id").stringValue;
        title = string.IsNullOrEmpty(nodeId) ? "(без id)" : nodeId;

        style.minWidth = 220f;
        style.maxWidth = 320f;

        if (string.IsNullOrEmpty(nodeId) || drawer.duplicateIds.Contains(nodeId))
            titleContainer.style.backgroundColor = new Color(0.5f, 0.15f, 0.15f);

        if (index == 0)
        {
            var badge = new Label("Старт");
            badge.style.color = StartColor;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.marginRight = 6f;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleContainer.Insert(1, badge);
        }

        inputPort = DialoguePort.Create(Direction.Input, Port.Capacity.Multi, listener);
        inputPort.portName = string.Empty;
        inputContainer.Add(inputPort);

        var search = new StringBuilder(nodeId);
        AddLines(drawer, node.FindPropertyRelative("lines"), search);
        AddOutputs(drawer, node, listener, search);
        searchText = search.ToString().ToLowerInvariant();

        RefreshExpandedState();
        RefreshPorts();

        Vector2 position = node.FindPropertyRelative("editorPosition").vector2Value;
        SetPosition(new Rect(position, Vector2.zero));
    }

    private void AddLines(DialogueNodeDrawer drawer, SerializedProperty lines, StringBuilder search)
    {
        var body = new VisualElement();
        body.style.paddingLeft = 6f;
        body.style.paddingRight = 6f;
        body.style.paddingTop = 4f;
        body.style.paddingBottom = 4f;

        if (lines.arraySize == 0)
            body.Add(MakeLabel("(без реплик)", Color.gray));

        for (int i = 0; i < lines.arraySize; i++)
        {
            SerializedProperty line = lines.GetArrayElementAtIndex(i);
            SerializedProperty text = line.FindPropertyRelative("text");
            AppendAllLocales(drawer, text, search);

            var mode = (DialogueAnimationMode)line.FindPropertyRelative("animationMode").enumValueIndex;
            if (mode == DialogueAnimationMode.Clip)
            {
                Object clip = line.FindPropertyRelative("animation").objectReferenceValue;
                body.Add(MakeLabel("▶ " + (clip != null ? clip.name : "клип не выбран"), AnimationColor));
            }
            else if (mode == DialogueAnimationMode.Clear)
            {
                body.Add(MakeLabel("▶ стоять как в мире", AnimationColor));
            }

            string conditions = FlagsText(line.FindPropertyRelative("conditions"), true);
            if (conditions.Length > 0)
                body.Add(MakeLabel("если " + conditions, ConditionColor));

            string value = drawer.GetText(text);
            var textLabel = MakeLabel("«" + DialogueNodeDrawer.Shorten(value, 120) + "»", Color.white);
            textLabel.style.whiteSpace = WhiteSpace.Normal;
            textLabel.style.marginBottom = 2f;
            body.Add(textLabel);

            string effects = FlagsText(line.FindPropertyRelative("effects"), false);
            if (effects.Length > 0)
                body.Add(MakeLabel(effects, EffectColor));
        }

        extensionContainer.Add(body);
    }

    private void AddOutputs(DialogueNodeDrawer drawer, SerializedProperty node, IEdgeConnectorListener listener, StringBuilder search)
    {
        SerializedProperty choices = node.FindPropertyRelative("choices");
        for (int i = 0; i < choices.arraySize; i++)
        {
            SerializedProperty choice = choices.GetArrayElementAtIndex(i);
            SerializedProperty text = choice.FindPropertyRelative("text");
            AppendAllLocales(drawer, text, search);

            Port port = AddOutput(drawer, DialoguePortKind.Choice, i, choice.FindPropertyRelative("targetNodeId").stringValue,
                DialogueNodeDrawer.Shorten(drawer.GetText(text), 34), listener);

            string conditions = FlagsText(choice.FindPropertyRelative("conditions"), true);
            if (conditions.Length > 0)
            {
                port.portColor = ConditionColor;
                port.Add(MakeLabel("если " + conditions, ConditionColor));
            }

            string effects = FlagsText(choice.FindPropertyRelative("effects"), false);
            if (effects.Length > 0)
                port.Add(MakeLabel(effects, EffectColor));

            if (choice.FindPropertyRelative("showAsLine").boolValue)
                port.Add(MakeLabel("репликой", Color.gray));
        }

        SerializedProperty branches = node.FindPropertyRelative("branches");
        for (int i = 0; i < branches.arraySize; i++)
        {
            SerializedProperty branch = branches.GetArrayElementAtIndex(i);
            string conditions = FlagsText(branch.FindPropertyRelative("conditions"), true);
            Port port = AddOutput(drawer, DialoguePortKind.Branch, i, branch.FindPropertyRelative("targetNodeId").stringValue,
                "если " + (conditions.Length > 0 ? conditions : "(без условий)"), listener);
            port.portColor = ConditionColor;
        }

        string nextLabel = choices.arraySize > 0 || branches.arraySize > 0 ? "иначе дальше" : "дальше";
        AddOutput(drawer, DialoguePortKind.Next, 0, node.FindPropertyRelative("nextNodeId").stringValue, nextLabel, listener);
    }

    private Port AddOutput(DialogueNodeDrawer drawer, DialoguePortKind kind, int index, string targetId, string label, IEdgeConnectorListener listener)
    {
        Port port = DialoguePort.Create(Direction.Output, Port.Capacity.Single, listener);
        port.portName = label;
        port.userData = new DialoguePortData { nodeIndex = nodeIndex, kind = kind, index = index, targetId = targetId };

        if (drawer.IsBroken(targetId))
            port.Add(MakeLabel("нет узла " + targetId, BrokenColor));

        outputContainer.Add(port);
        outputPorts.Add(port);
        return port;
    }

    private static Label MakeLabel(string text, Color color)
    {
        var label = new Label(text);
        label.style.color = color;
        label.style.fontSize = 11;
        return label;
    }

    private static string FlagsText(SerializedProperty array, bool isCondition)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty item = array.GetArrayElementAtIndex(i);
            string flag = item.FindPropertyRelative("flag").stringValue;
            if (string.IsNullOrEmpty(flag)) continue;

            bool on = item.FindPropertyRelative(isCondition ? "mustHave" : "set").boolValue;
            if (builder.Length > 0) builder.Append(", ");

            if (isCondition)
                builder.Append(on ? flag : "нет " + flag);
            else
                builder.Append(on ? "+" : "-").Append(flag);
        }
        return builder.ToString();
    }

    private static void AppendAllLocales(DialogueNodeDrawer drawer, SerializedProperty locProp, StringBuilder search)
    {
        StringTableCollection collection = DialogueLocalizationGUI.GetCollection(locProp, drawer.Collection);
        if (collection == null) return;

        long keyId = DialogueLocalizationGUI.ResolveKeyId(locProp, collection);
        if (keyId == 0) return;

        foreach (StringTable table in collection.StringTables)
        {
            search.Append(' ').Append(DialogueLocalizationGUI.GetValue(table, keyId));
        }
    }
}
