using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

public class MeetingGraphNode : Node
{
    private static readonly Color StartColor = new Color(0.35f, 0.75f, 0.45f);
    private static readonly Color CurrentColor = new Color(0.25f, 0.45f, 0.3f);

    public readonly int meetingIndex;
    public readonly string meetingId;
    public readonly DialogueDataNPC dialogue;
    public readonly Port inputPort;
    public readonly List<Port> outputPorts = new List<Port>();
    public readonly string searchText;

    public MeetingGraphNode(NpcSetDrawer drawer, int index, bool isCurrent, string locale, IEdgeConnectorListener listener)
    {
        meetingIndex = index;

        SerializedProperty meeting = drawer.GetMeeting(index);
        meetingId = meeting.FindPropertyRelative("id").stringValue;
        dialogue = meeting.FindPropertyRelative("dialogue").objectReferenceValue as DialogueDataNPC;
        title = "Встреча " + (string.IsNullOrEmpty(meetingId) ? "(без id)" : meetingId);

        style.minWidth = 220f;
        style.maxWidth = 300f;

        if (string.IsNullOrEmpty(meetingId) || drawer.duplicateIds.Contains(meetingId))
            titleContainer.style.backgroundColor = new Color(0.5f, 0.15f, 0.15f);
        else if (isCurrent)
            titleContainer.style.backgroundColor = CurrentColor;

        if (index == 0)
            titleContainer.Insert(1, MakeBadge("Старт", StartColor));
        if (isCurrent)
            titleContainer.Insert(1, MakeBadge("● сейчас", DialogueGraphNode.EffectColor));

        inputPort = DialoguePort.Create(Direction.Input, Port.Capacity.Multi, listener);
        inputPort.portName = string.Empty;
        inputContainer.Add(inputPort);

        var search = new StringBuilder(meetingId);
        var body = new VisualElement();
        body.style.paddingLeft = 6f;
        body.style.paddingRight = 6f;
        body.style.paddingTop = 4f;
        body.style.paddingBottom = 4f;

        if (dialogue == null)
        {
            body.Add(MakeLabel("Разговор не выбран", DialogueGraphNode.BrokenColor));
        }
        else
        {
            search.Append(' ').Append(dialogue.name);
            var nameLabel = MakeLabel(dialogue.name, Color.white);
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            body.Add(nameLabel);

            string preview = GetFirstLine(dialogue, locale);
            if (!string.IsNullOrEmpty(preview))
            {
                search.Append(' ').Append(preview);
                var previewLabel = MakeLabel("«" + DialogueNodeDrawer.Shorten(preview, 100) + "»", new Color(0.8f, 0.8f, 0.8f));
                previewLabel.style.whiteSpace = WhiteSpace.Normal;
                body.Add(previewLabel);
            }

            body.Add(MakeLabel("Двойной клик откроет разговор", Color.gray));
        }

        AddAvailability(meeting, body, search);
        extensionContainer.Add(body);

        AddOutputs(drawer, meeting, listener);
        searchText = search.ToString().ToLowerInvariant();

        RefreshExpandedState();
        RefreshPorts();

        SetPosition(new Rect(meeting.FindPropertyRelative("editorPosition").vector2Value, Vector2.zero));
    }

    private void AddOutputs(NpcSetDrawer drawer, SerializedProperty meeting, IEdgeConnectorListener listener)
    {
        SerializedProperty next = meeting.FindPropertyRelative("next");
        for (int i = 0; i < next.arraySize; i++)
        {
            SerializedProperty branch = next.GetArrayElementAtIndex(i);
            string conditions = ConditionsText(branch.FindPropertyRelative("conditions"));
            Port port = AddOutput(drawer, DialoguePortKind.Branch, i, branch.FindPropertyRelative("targetMeetingId").stringValue,
                "если " + (conditions.Length > 0 ? conditions : "(без условий)"), listener);
            port.portColor = DialogueGraphNode.ConditionColor;
        }

        string label = next.arraySize > 0 ? "иначе дальше" : "дальше";
        AddOutput(drawer, DialoguePortKind.Next, -1, meeting.FindPropertyRelative("defaultNextId").stringValue, label, listener);
    }

    private Port AddOutput(NpcSetDrawer drawer, DialoguePortKind kind, int index, string targetId, string label, IEdgeConnectorListener listener)
    {
        Port port = DialoguePort.Create(Direction.Output, Port.Capacity.Single, listener);
        port.portName = label;
        port.userData = new DialoguePortData { nodeIndex = meetingIndex, kind = kind, index = index, targetId = targetId };

        if (drawer.IsBroken(targetId))
            port.Add(MakeLabel("нет встречи " + targetId, DialogueGraphNode.BrokenColor));
        else if (string.IsNullOrEmpty(targetId))
            port.Add(MakeLabel("повтор этой", Color.gray));

        outputContainer.Add(port);
        outputPorts.Add(port);
        return port;
    }

    private static string GetFirstLine(DialogueDataNPC data, string locale)
    {
        LocalizedString text = null;

        if (data.HasNodes)
        {
            DialogueNode start = data.nodes[0];
            if (start != null && start.lines != null && start.lines.Length > 0 && start.lines[0] != null)
                text = start.lines[0].text;
        }
        else if (data.lines.Length > 0)
        {
            text = data.lines[0];
        }

        if (text == null || text.IsEmpty) return string.Empty;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(text.TableReference);
        if (collection == null) return string.Empty;

        StringTable chosen = null;
        foreach (StringTable table in collection.StringTables)
        {
            if (chosen == null || table.LocaleIdentifier.Code == locale)
                chosen = table;
            if (table.LocaleIdentifier.Code == locale)
                break;
        }
        return DialogueLocalizationGUI.GetText(text, chosen);
    }

    // Условия появления и пауза, чтобы темп истории был виден прямо на графе
    private static void AddAvailability(SerializedProperty meeting, VisualElement body, StringBuilder search)
    {
        string flags = ConditionsText(meeting.FindPropertyRelative("conditions"));
        string counters = CounterConditionsText(meeting.FindPropertyRelative("counterConditions"));
        int waitRuns = meeting.FindPropertyRelative("waitRuns").intValue;

        var parts = new List<string>();
        if (flags.Length > 0) parts.Add(flags);
        if (counters.Length > 0) parts.Add(counters);

        if (parts.Count > 0)
        {
            string text = "появится, если " + string.Join(", ", parts);
            search.Append(' ').Append(text);
            var label = MakeLabel(text, DialogueGraphNode.ConditionColor);
            label.style.whiteSpace = WhiteSpace.Normal;
            body.Add(label);
        }

        if (waitRuns > 0)
            body.Add(MakeLabel("пауза: " + waitRuns + " забег(а) после прошлой", DialogueGraphNode.AnimationColor));

        var waiting = (NpcDialogueSet.WaitingMode)meeting.FindPropertyRelative("whileWaiting").enumValueIndex;
        if (waiting == NpcDialogueSet.WaitingMode.RepeatMeeting)
            body.Add(MakeLabel("пока ждем: повтор", Color.gray));
        else if (waiting == NpcDialogueSet.WaitingMode.Barks)
            body.Add(MakeLabel("пока ждем: болтовня", Color.gray));
        else if (waiting == NpcDialogueSet.WaitingMode.Reminder)
            body.Add(MakeLabel("пока ждем: напоминание", Color.gray));
    }

    private static string CounterConditionsText(SerializedProperty conditions)
    {
        string[] signs = { "≥", "≤", "=", "≠", ">", "<" };
        var builder = new StringBuilder();
        for (int i = 0; i < conditions.arraySize; i++)
        {
            SerializedProperty item = conditions.GetArrayElementAtIndex(i);
            string counter = item.FindPropertyRelative("counter").stringValue;
            if (string.IsNullOrEmpty(counter)) continue;

            if (builder.Length > 0) builder.Append(", ");
            int compare = Mathf.Clamp(item.FindPropertyRelative("compare").enumValueIndex, 0, signs.Length - 1);
            builder.Append(counter).Append(' ').Append(signs[compare]).Append(' ').Append(item.FindPropertyRelative("value").intValue);
        }
        return builder.ToString();
    }

    private static string ConditionsText(SerializedProperty conditions)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < conditions.arraySize; i++)
        {
            SerializedProperty item = conditions.GetArrayElementAtIndex(i);
            string flag = item.FindPropertyRelative("flag").stringValue;
            if (string.IsNullOrEmpty(flag)) continue;

            if (builder.Length > 0) builder.Append(", ");
            builder.Append(item.FindPropertyRelative("mustHave").boolValue ? flag : "нет " + flag);
        }
        return builder.ToString();
    }

    private static Label MakeBadge(string text, Color color)
    {
        var badge = new Label(text);
        badge.style.color = color;
        badge.style.unityFontStyleAndWeight = FontStyle.Bold;
        badge.style.marginRight = 6f;
        badge.style.unityTextAlign = TextAnchor.MiddleCenter;
        return badge;
    }

    private static Label MakeLabel(string text, Color color)
    {
        var label = new Label(text);
        label.style.color = color;
        label.style.fontSize = 11;
        return label;
    }
}
