using UnityEngine;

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
    }

    [Header("NPC Identification")]
    public string npcId;

    // Голос персонажа во всех его разговорах. Без клипа берется базовый звук NPC из DialogueSettings
    [Header("Typing Sound")]
    public DialogueTypingSound npcTypingSound = new DialogueTypingSound();

    [Header("Meetings")]
    public Meeting[] meetings = new Meeting[0];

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
