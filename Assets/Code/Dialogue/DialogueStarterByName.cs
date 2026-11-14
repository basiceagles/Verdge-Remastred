using UnityEngine;
using UnityEngine.Events;

public class DialogueStarterByName : MonoBehaviour, IInteractable
{
    [SerializeField] private DialoguesSystem dialogueSystem;
    [SerializeField] private GameObject UITip;
    [SerializeField] private bool useEndEvents = false;
    [SerializeField] private UnityEvent[] onDialogueEndEvents;
    [SerializeField] private UnityEvent[] onDialogueStartEvents;
    [SerializeField] private string npcId;
    // If set, dialogue is picked from the set and npcId is not used
    [SerializeField] private NpcDialogueSet dialogueSet;
    // Optional. If empty, DialogueActor on this object is used
    [SerializeField] private DialogueActor actor;

    [SerializeField] private bool isDialoguePlaying = false;

    private static bool anyDialoguePlaying = false;

    private bool isActiveDialogueStarter = false;
    // Flags can change during the dialogue, so remember which meeting actually started
    private string startedMeetingId;

    private void Awake()
    {
        UITip.gameObject.SetActive(false);

        if (actor == null)
            TryGetComponent(out actor);

        if (dialogueSystem == null)
        {
            dialogueSystem = FindFirstObjectByType<DialoguesSystem>();
            if (dialogueSystem == null)
                Debug.LogWarning($"[{nameof(DialogueStarterByName)}] No DialoguesSystem found in scene on {gameObject.name}.");
        }
    }

    private void OnEnable()
    {
        if (dialogueSystem != null)
        {
            dialogueSystem.DialogueEnded += OnDialogueEnded;
            dialogueSystem.DialogueFinished += OnDialogueFinished;
        }
    }

    public void SetDialoguePlaying(bool value)
    {
        isDialoguePlaying = value;
        anyDialoguePlaying = value;
    }

    private void OnDisable()
    {
        if (dialogueSystem != null)
        {
            dialogueSystem.DialogueEnded -= OnDialogueEnded;
            dialogueSystem.DialogueFinished -= OnDialogueFinished;
        }
    }

    public void StartDialogue()
    {
        if (useEndEvents && onDialogueStartEvents != null)
        {
            for (int i = 0; i < onDialogueStartEvents.Length; i++)
            {
                var unityEvent = onDialogueStartEvents[i];
                if (unityEvent != null)
                {
                    unityEvent.Invoke();
                }
            }
        }

        if (dialogueSystem == null || (dialogueSet == null && string.IsNullOrEmpty(npcId)))
            return;

        if (anyDialoguePlaying)
        {
            if (!dialogueSystem.IsDialogueActive())
            {
                anyDialoguePlaying = false;
            }
            else
            {
                return;
            }
        }

        if (dialogueSet != null)
        {
            NpcDialogueSet.Meeting meeting = dialogueSet.GetCurrentMeeting();
            DialogueDataNPC data = meeting != null ? meeting.dialogue : null;
            if (data != null)
            {
                isActiveDialogueStarter = true;
                startedMeetingId = meeting.id;

                anyDialoguePlaying = true;
                isDialoguePlaying = true;

                dialogueSystem.StartDialogueAsset(data, actor, dialogueSet.npcTypingSound);
            }
            return;
        }

        int index = FindDialogueIndexByName();
        if (index >= 0)
        {
            // Mark this instance as the one that started the current dialogue
            isActiveDialogueStarter = true;

            anyDialoguePlaying = true;
            isDialoguePlaying = true;

            dialogueSystem.StartDialogue(index);
        }
    }

    private int FindDialogueIndexByName()
    {
        return FindIndexInSystem(dialogueSystem, npcId);
    }

    private int FindIndexInSystem(DialoguesSystem system, string targetNpcId)
    {
        // Simple linear search through DialogueDataNPC array
        var systemType = typeof(DialoguesSystem);
        var field = systemType.GetField("dialogues", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null)
            return -1;
        var value = field.GetValue(system) as DialogueDataNPC[];
        if (value == null)
            return -1;
        for (int i = 0; i < value.Length; i++)
        {
            var data = value[i];
            if (data != null && data.npcId == targetNpcId)
            {
                return i;
            }
        }
        return -1;
    }

    // Fires before DialogueEnded, so isActiveDialogueStarter is still valid here
    private void OnDialogueFinished(DialogueDataNPC data)
    {
        if (!isActiveDialogueStarter || dialogueSet == null)
        {
            return;
        }

        NpcDialogueSet.Meeting started = dialogueSet.FindMeeting(startedMeetingId);
        if (started != null && started.dialogue == data)
        {
            dialogueSet.CompleteMeeting(startedMeetingId);
        }
    }

    private void OnDialogueEnded()
    {
        // Only react if this instance actually started the active dialogue
        if (!isActiveDialogueStarter)
        {
            return;
        }

        isActiveDialogueStarter = false;

        anyDialoguePlaying = false;
        isDialoguePlaying = false;

        if (useEndEvents && onDialogueEndEvents != null)
        {
            for (int i = 0; i < onDialogueEndEvents.Length; i++)
            {
                var unityEvent = onDialogueEndEvents[i];
                if (unityEvent != null)
                {
                    unityEvent.Invoke();
                }
            }
        }
    }

    public void ShowUITip()
    {
        UITip.SetActive(true);
    }

    public void HideUITip()
    {
        UITip.SetActive(false);
    }

    public void OnFocus()
    {
        ShowUITip();
    }

    public void OnLoseFocus()
    {
        HideUITip();
    }

    public void OnInteract()
    {
        StartDialogue();
        HideUITip();
    }
}
