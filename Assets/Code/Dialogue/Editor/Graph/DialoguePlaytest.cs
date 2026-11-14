using System.Collections.Generic;

// Проигрывание разговора в редакторе по тем же правилам, что в DialoguesSystem.
// Флаги свои, сохранение игрока не трогаем
public class DialoguePlaytest
{
    public enum State
    {
        Line,
        Choices,
        Finished
    }

    public struct LogEntry
    {
        public bool isPlayer;
        public DialogueNodeLine line;
        public DialogueChoice choice;
        public string nodeId;
    }

    public readonly HashSet<string> flags = new HashSet<string>();
    public readonly List<LogEntry> log = new List<LogEntry>();
    public readonly List<DialogueChoice> visibleChoices = new List<DialogueChoice>();
    public readonly List<DialogueChoice> hiddenChoices = new List<DialogueChoice>();

    public State state { get; private set; }
    public DialogueDataNPC Data { get; private set; }

    private DialogueNode currentNode;
    private int lineIndex;
    private int emptyJumps;

    public string CurrentNodeId
    {
        get { return currentNode != null ? currentNode.id : null; }
    }

    public void Start(DialogueDataNPC data)
    {
        Data = data;
        log.Clear();
        visibleChoices.Clear();
        hiddenChoices.Clear();
        emptyJumps = 0;

        if (data == null || !data.HasNodes)
        {
            state = State.Finished;
            return;
        }

        Enter(data.nodes[0]);
    }

    // Кнопка "Дальше" на реплике
    public void Next()
    {
        if (state != State.Line) return;
        ShowNextLine();
    }

    public void Choose(int index)
    {
        if (state != State.Choices || index < 0 || index >= visibleChoices.Count) return;

        DialogueChoice choice = visibleChoices[index];
        log.Add(new LogEntry { isPlayer = true, choice = choice, nodeId = CurrentNodeId });
        Apply(choice.effects);
        Enter(Data.FindNode(choice.targetNodeId));
    }

    public bool Check(DialogueFlagCondition[] conditions)
    {
        if (conditions == null) return true;

        foreach (var condition in conditions)
        {
            if (condition == null || string.IsNullOrEmpty(condition.flag)) continue;
            if (flags.Contains(condition.flag) != condition.mustHave) return false;
        }
        return true;
    }

    private void Apply(DialogueFlagEffect[] effects)
    {
        if (effects == null) return;

        foreach (var effect in effects)
        {
            if (effect == null || string.IsNullOrEmpty(effect.flag)) continue;

            if (effect.set)
                flags.Add(effect.flag);
            else
                flags.Remove(effect.flag);
        }
    }

    private void Enter(DialogueNode node)
    {
        visibleChoices.Clear();
        hiddenChoices.Clear();
        currentNode = node;
        lineIndex = -1;

        if (node == null)
        {
            state = State.Finished;
            return;
        }

        ShowNextLine();
    }

    private void ShowNextLine()
    {
        int next = FindAvailableLine(lineIndex + 1);
        if (next < 0)
        {
            ContinueAfterLines();
            return;
        }

        emptyJumps = 0;
        lineIndex = next;

        DialogueNodeLine line = currentNode.lines[next];
        Apply(line.effects);
        log.Add(new LogEntry { line = line, nodeId = CurrentNodeId });
        state = State.Line;

        // Как в игре: после последней реплики сразу показываем варианты
        if (FindAvailableLine(next + 1) < 0 && CollectChoices() > 0)
            state = State.Choices;
    }

    private void ContinueAfterLines()
    {
        if (CollectChoices() > 0)
        {
            state = State.Choices;
            return;
        }

        emptyJumps++;
        if (emptyJumps > Data.nodes.Length)
        {
            state = State.Finished;
            return;
        }

        if (currentNode.branches != null)
        {
            foreach (var branch in currentNode.branches)
            {
                if (branch != null && Check(branch.conditions))
                {
                    Enter(Data.FindNode(branch.targetNodeId));
                    return;
                }
            }
        }

        Enter(Data.FindNode(currentNode.nextNodeId));
    }

    private int FindAvailableLine(int fromIndex)
    {
        if (currentNode == null || currentNode.lines == null) return -1;

        for (int i = System.Math.Max(fromIndex, 0); i < currentNode.lines.Length; i++)
        {
            DialogueNodeLine line = currentNode.lines[i];
            if (line != null && Check(line.conditions))
                return i;
        }
        return -1;
    }

    private int CollectChoices()
    {
        visibleChoices.Clear();
        hiddenChoices.Clear();

        if (currentNode == null || currentNode.choices == null) return 0;

        foreach (var choice in currentNode.choices)
        {
            if (choice == null) continue;

            if (Check(choice.conditions))
                visibleChoices.Add(choice);
            else
                hiddenChoices.Add(choice);
        }
        return visibleChoices.Count;
    }
}
