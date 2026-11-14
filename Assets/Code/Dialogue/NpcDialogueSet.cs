using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(fileName = "NpcDialogueSet", menuName = "DialogueNPC/NPC Dialogue Set")]
public class NpcDialogueSet : ScriptableObject
{
    [System.Serializable]
    public class MeetingBranch
    {
        public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
        public string targetMeetingId;
    }

    [System.Serializable]
    public class Meeting
    {
        public string id;
        public DialogueDataNPC dialogue;
        // проверяются по порядку, срабатывает первый подходящий
        public MeetingBranch[] next = new MeetingBranch[0];
        // пусто значит в следующий раз повторится эта же встреча
        public string defaultNextId;
        // Позиция карточки в окне "Сюжет", на игру не влияет
        public Vector2 editorPosition;

        // Когда встреча может начаться. Пока условия не выполнены, NPC болтает или повторяет прошлое
        public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
        public DialogueCounterCondition[] counterConditions = new DialogueCounterCondition[0];
        // Сколько забегов должно пройти после прошлой встречи
        public int waitRuns;

        // Что говорить, когда встреча пройдена, а следующей пока нет
        public WaitingMode whileWaiting = WaitingMode.Auto;
        public DialogueDataNPC reminderDialogue;
    }

    public enum WaitingMode
    {
        // Ждем действия игрока: повтор этой встречи. Ждем забегов или история кончилась: болтовня
        Auto,
        RepeatMeeting,
        Barks,
        Reminder
    }

    // Почему новой встречи нет
    private enum WaitReason
    {
        None,
        // Переход ждет флаг, игрок может передумать
        PlayerChoice,
        // Ждем забегов или счетчиков
        Progress,
        // Дальше переходов нет
        ChainEnd
    }

    // Разговор вне цепочки встреч. Срабатывает вне очереди, когда выполнены условия
    [System.Serializable]
    public class Reaction
    {
        public string id;
        public DialogueDataNPC dialogue;
        public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
        public DialogueCounterCondition[] counterConditions = new DialogueCounterCondition[0];
        // Больше значит важнее, когда подходят сразу несколько
        public int priority;
        public bool once = true;
    }

    // Короткая фраза, когда нового сказать нечего
    [System.Serializable]
    public class Bark
    {
        public LocalizedString text = new LocalizedString();
        public float duration;
        public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
        public DialogueCounterCondition[] counterConditions = new DialogueCounterCondition[0];
    }

    public enum PickKind
    {
        None,
        Meeting,
        Reaction,
        Bark,
        Repeat
    }

    public struct Pick
    {
        public PickKind kind;
        public DialogueDataNPC dialogue;
        // id встречи или реакции
        public string id;
    }

    [Header("NPC Identification")]
    public string npcId;

    // Голос персонажа во всех его разговорах. Без клипа берется базовый звук NPC из DialogueSettings
    [Header("Typing Sound")]
    public DialogueTypingSound npcTypingSound = new DialogueTypingSound();

    [Header("Meetings")]
    public Meeting[] meetings = new Meeting[0];

    [Header("Reactions")]
    public Reaction[] reactions = new Reaction[0];

    [Header("Barks")]
    public Bark[] barks = new Bark[0];

    // Болтовня проигрывается через временные разговоры из одной реплики
    [System.NonSerialized] private Dictionary<Bark, DialogueDataNPC> barkDialogues;
    [System.NonSerialized] private int lastBarkIndex = -1;

    // Ключ прогресса. Без npcId берем имя ассета, чтобы прогресс не терялся
    public string ProgressKey
    {
        get { return string.IsNullOrEmpty(npcId) ? name : npcId; }
    }

    public Meeting FindMeeting(string id)
    {
        if (meetings == null || string.IsNullOrEmpty(id)) return null;

        foreach (var meeting in meetings)
        {
            if (meeting != null && meeting.id == id)
            {
                return meeting;
            }
        }
        return null;
    }

    // Переход после пройденной встречи считается здесь, а не в конце разговора.
    // Так флаг, полученный позже, сработает сразу при следующей встрече
    public Meeting GetCurrentMeeting()
    {
        Meeting meeting = FindMeeting(DialogueProgress.GetMeeting(ProgressKey));
        if (meeting == null)
        {
            if (meetings != null && meetings.Length > 0) return meetings[0];
            return null;
        }

        if (!DialogueProgress.IsMeetingCompleted(ProgressKey)) return meeting;

        return ResolveNext(meeting);
    }

    public DialogueDataNPC GetCurrentDialogue()
    {
        Meeting meeting = GetCurrentMeeting();
        return meeting != null ? meeting.dialogue : null;
    }

    public void OnDialogueCompleted()
    {
        Meeting current = GetCurrentMeeting();
        if (current != null)
            CompleteMeeting(current.id);
    }

    public void CompleteMeeting(string meetingId)
    {
        Meeting meeting = FindMeeting(meetingId);
        if (meeting == null) return;

        DialogueProgress.CompleteMeeting(ProgressKey, meeting.id);
    }

    // ============ Что сказать при разговоре ============

    // Порядок: реакция, новая встреча, болтовня, повтор прошлой встречи
    public Pick PickConversation()
    {
        Reaction reaction = FindReaction();
        if (reaction != null)
            return new Pick { kind = PickKind.Reaction, dialogue = reaction.dialogue, id = reaction.id };

        Meeting meeting = FindNewMeeting(out WaitReason reason);
        if (meeting != null)
            return new Pick { kind = PickKind.Meeting, dialogue = meeting.dialogue, id = meeting.id };

        Meeting last = FindMeeting(DialogueProgress.GetMeeting(ProgressKey));
        bool hasLast = last != null && last.dialogue != null && DialogueProgress.IsMeetingCompleted(ProgressKey);

        if (hasLast)
        {
            WaitingMode mode = last.whileWaiting;
            if (mode == WaitingMode.Auto)
                mode = reason == WaitReason.PlayerChoice ? WaitingMode.RepeatMeeting : WaitingMode.Barks;

            // Повтор и напоминание историю не двигают, но в них можно передумать
            if (mode == WaitingMode.Reminder && last.reminderDialogue != null)
                return new Pick { kind = PickKind.Repeat, dialogue = last.reminderDialogue, id = last.id };
            if (mode == WaitingMode.RepeatMeeting)
                return new Pick { kind = PickKind.Repeat, dialogue = last.dialogue, id = last.id };
        }

        DialogueDataNPC bark = PickBark();
        if (bark != null)
            return new Pick { kind = PickKind.Bark, dialogue = bark };

        if (hasLast)
            return new Pick { kind = PickKind.Repeat, dialogue = last.dialogue, id = last.id };

        return new Pick { kind = PickKind.None };
    }

    // Есть новая встреча или реакция. Для значка "!" над NPC
    public bool HasSomethingNew()
    {
        return FindReaction() != null || FindNewMeeting(out _) != null;
    }

    public void MarkReactionPlayed(string reactionId)
    {
        Reaction reaction = FindReactionById(reactionId);
        if (reaction != null && reaction.once)
            DialogueProgress.MarkReactionPlayed(ProgressKey, reaction.id);
    }

    public Reaction FindReactionById(string id)
    {
        if (reactions == null || string.IsNullOrEmpty(id)) return null;

        foreach (var reaction in reactions)
        {
            if (reaction != null && reaction.id == id)
                return reaction;
        }
        return null;
    }

    private Reaction FindReaction()
    {
        if (reactions == null) return null;

        Reaction best = null;
        foreach (var reaction in reactions)
        {
            if (reaction == null || reaction.dialogue == null || string.IsNullOrEmpty(reaction.id)) continue;
            if (reaction.once && DialogueProgress.IsReactionPlayed(ProgressKey, reaction.id)) continue;
            if (!DialogueProgress.Check(reaction.conditions) || !DialogueProgress.CheckCounters(reaction.counterConditions)) continue;

            if (best == null || reaction.priority > best.priority)
                best = reaction;
        }
        return best;
    }

    // Встреча, которая еще не пройдена и уже может начаться
    private Meeting FindNewMeeting(out WaitReason reason)
    {
        reason = WaitReason.None;
        if (meetings == null || meetings.Length == 0) return null;

        Meeting stored = FindMeeting(DialogueProgress.GetMeeting(ProgressKey));
        Meeting candidate;

        if (stored == null)
        {
            candidate = meetings[0];
        }
        else if (!DialogueProgress.IsMeetingCompleted(ProgressKey))
        {
            candidate = stored;
        }
        else
        {
            Meeting next = ResolveNext(stored);
            if (next == stored)
            {
                bool hasTransitions = (stored.next != null && stored.next.Length > 0) || !string.IsNullOrEmpty(stored.defaultNextId);
                reason = hasTransitions ? WaitReason.PlayerChoice : WaitReason.ChainEnd;
                return null;
            }
            candidate = next;
        }

        if (candidate == null || candidate.dialogue == null)
        {
            reason = WaitReason.ChainEnd;
            return null;
        }

        // Не хватает флагов, значит ждем решения игрока. Не хватает забегов или счетчиков, значит ждем прогресса
        if (!DialogueProgress.Check(candidate.conditions))
        {
            reason = WaitReason.PlayerChoice;
            return null;
        }
        if (!DialogueProgress.CheckCounters(candidate.counterConditions) || !IsPauseOver(candidate))
        {
            reason = WaitReason.Progress;
            return null;
        }

        return candidate;
    }

    public bool IsAvailable(Meeting meeting)
    {
        return DialogueProgress.Check(meeting.conditions)
            && DialogueProgress.CheckCounters(meeting.counterConditions)
            && IsPauseOver(meeting);
    }

    private bool IsPauseOver(Meeting meeting)
    {
        if (meeting.waitRuns <= 0) return true;

        int lastRun = DialogueProgress.GetLastMeetingRun(ProgressKey);
        return lastRun < 0 || DialogueProgress.GetCounter(DialogueProgress.RunsCounter) - lastRun >= meeting.waitRuns;
    }

    private DialogueDataNPC PickBark()
    {
        if (barks == null || barks.Length == 0) return null;

        var suitable = new List<int>();
        for (int i = 0; i < barks.Length; i++)
        {
            Bark bark = barks[i];
            if (bark == null || bark.text == null || bark.text.IsEmpty) continue;
            if (DialogueProgress.Check(bark.conditions) && DialogueProgress.CheckCounters(bark.counterConditions))
                suitable.Add(i);
        }

        if (suitable.Count == 0) return null;

        // Не повторяем ту же фразу два раза подряд, если есть из чего выбрать
        if (suitable.Count > 1)
            suitable.Remove(lastBarkIndex);

        lastBarkIndex = suitable[Random.Range(0, suitable.Count)];
        return GetBarkDialogue(barks[lastBarkIndex]);
    }

    private DialogueDataNPC GetBarkDialogue(Bark bark)
    {
        if (barkDialogues == null)
            barkDialogues = new Dictionary<Bark, DialogueDataNPC>();

        if (barkDialogues.TryGetValue(bark, out DialogueDataNPC cached) && cached != null)
            return cached;

        var data = CreateInstance<DialogueDataNPC>();
        data.hideFlags = HideFlags.DontSave;
        data.name = name + "_Bark";
        data.npcId = npcId;
        data.npcName = GetNpcName();
        data.nodes = new[]
        {
            new DialogueNode
            {
                id = "bark",
                lines = new[] { new DialogueNodeLine { text = bark.text, duration = bark.duration } }
            }
        };

        barkDialogues[bark] = data;
        return data;
    }

    // Имя берем из любого разговора персонажа
    private LocalizedString GetNpcName()
    {
        if (meetings != null)
        {
            foreach (var meeting in meetings)
            {
                if (meeting != null && meeting.dialogue != null)
                    return meeting.dialogue.npcName;
            }
        }
        return new LocalizedString();
    }

    private Meeting ResolveNext(Meeting current)
    {
        string nextId = current.defaultNextId;

        if (current.next != null)
        {
            foreach (var branch in current.next)
            {
                if (branch != null && DialogueProgress.Check(branch.conditions))
                {
                    nextId = branch.targetMeetingId;
                    break;
                }
            }
        }

        // Неизвестный или пустой id оставляет текущую встречу
        Meeting next = FindMeeting(nextId);
        return next != null ? next : current;
    }
}
