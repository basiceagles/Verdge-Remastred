using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Localization;

// Общие настройки диалогов на весь проект. Лежит в Resources, чтобы игра находила его в любой сцене
public class DialogueSettings : ScriptableObject
{
    public const string ResourcePath = "DialogueSettings";

    public LocalizedString playerName = new LocalizedString();
    public DialogueTypingSound playerTypingSound = new DialogueTypingSound();
    public DialogueTypingSound npcTypingSound = new DialogueTypingSound();
    public AudioMixerGroup typingMixerGroup;

    private static DialogueSettings instance;
    private static bool searched;

    // null, если ассет еще не создан
    public static DialogueSettings Instance
    {
        get
        {
            if (instance == null && !searched)
            {
                searched = true;
                instance = Resources.Load<DialogueSettings>(ResourcePath);
            }
            return instance;
        }
    }

#if UNITY_EDITOR
    // Ассет создали или удалили в редакторе, ищем заново
    public static void ResetCache()
    {
        instance = null;
        searched = false;
    }
#endif
}
