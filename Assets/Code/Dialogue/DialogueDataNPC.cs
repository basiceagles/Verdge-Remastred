using UnityEngine;
using UnityEngine.Localization;
using SmallHedge.SoundManager;

[System.Serializable]
public class PlayerResponse
{
    public int afterNpcLineIndex = 0;

    public LocalizedString playerName;

    public LocalizedString playerText;

    [Header("Audio")]
    public SoundType voiceSound;

    public float duration = 0f;
}

[System.Serializable]
public class DialogueFlagCondition
{
    public string flag;
    public bool mustHave = true;
}

[System.Serializable]
public class DialogueFlagEffect
{
    public string flag;
    // true ставит флаг, false снимает
    public bool set = true;
}

public enum DialogueCompare
{
    GreaterOrEqual,
    LessOrEqual,
    Equal,
    NotEqual,
    Greater,
    Less
}

// Условие по счетчику, например "Забеги >= 3"
[System.Serializable]
public class DialogueCounterCondition
{
    public string counter;
    public DialogueCompare compare = DialogueCompare.GreaterOrEqual;
    public int value = 1;
}

[System.Serializable]
public class DialogueCounterChange
{
    public string counter;
    public int amount = 1;
}

public enum DialogueTypingSoundMode
{
    // Клип играет по кругу, пока появляются буквы
    WhileTyping,
    // Короткий звук на каждые N букв
    PerLetter
}

// Звук печати текста. Без клипа звука нет
[System.Serializable]
public class DialogueTypingSound
{
    public AudioClip clip;
    public DialogueTypingSoundMode mode = DialogueTypingSoundMode.WhileTyping;
    [Range(0f, 1f)] public float volume = 1f;
    [Min(1)] public int lettersPerSound = 2;
    [Range(0f, 0.5f)] public float pitchVariation = 0.05f;

    public bool HasClip
    {
        get { return clip != null; }
    }
}

// Keep первым, чтобы старые реплики не меняли поведение
public enum DialogueAnimationMode
{
    Keep,
    Clip,
    Clear
}

[System.Serializable]
public class DialogueNodeLine
{
    public LocalizedString text = new LocalizedString();
    // у SoundType нет пустого значения, поэтому звук включается отдельно
    public bool useSound = false;
    public SoundType sound;
    public float duration = 0f;
    public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
    public DialogueFlagEffect[] effects = new DialogueFlagEffect[0];
    public DialogueAnimationMode animationMode = DialogueAnimationMode.Keep;
    public AnimationClip animation;
    // Свой звук печати для этой реплики, остальные настройки берутся у голоса NPC
    public AudioClip typingClipOverride;
}

[System.Serializable]
public class DialogueChoice
{
    public LocalizedString text = new LocalizedString();
    // пусто значит конец диалога
    public string targetNodeId;
    public bool useSound = false;
    public SoundType voiceSound;
    public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
    public DialogueFlagEffect[] effects = new DialogueFlagEffect[0];
    // После выбора герой произносит этот текст репликой с печатью
    public bool showAsLine = false;
    public float duration = 0f;
    // Свой звук печати для этой фразы героя, остальные настройки берутся у звука героя
    public AudioClip typingClipOverride;
}

[System.Serializable]
public class DialogueBranch
{
    public DialogueFlagCondition[] conditions = new DialogueFlagCondition[0];
    public string targetNodeId;
}

[System.Serializable]
public class DialogueNode
{
    public string id;
    public DialogueNodeLine[] lines = new DialogueNodeLine[0];
    public DialogueChoice[] choices = new DialogueChoice[0];
    // проверяются, только если нет доступных вариантов ответа
    public DialogueBranch[] branches = new DialogueBranch[0];
    public string nextNodeId;
    // Позиция карточки в окне "Сюжет", на игру не влияет
    public Vector2 editorPosition;
}

[CreateAssetMenu(fileName = "DialogueDataNPC", menuName = "DialogueNPC/Dialogue Data")]
public class DialogueDataNPC : ScriptableObject
{
    [Header("NPC Identification")]
    public string npcId;

    [Header("Localization")]
    [SerializeField] private LocalizedString _npcName = new LocalizedString();
    [SerializeField] private LocalizedString[] _lines = new LocalizedString[0];

    [Header("Player Responses")]
    public PlayerResponse[] playerResponses = new PlayerResponse[0];

    [Header("Audio")]
    public SoundType[] npcLineSounds;
    public float[] audioClipPlayDurations;

    // Если узлы заданы, диалог идет по ним, а старые lines и playerResponses не используются
    [Header("Branching")]
    public DialogueNode[] nodes = new DialogueNode[0];

    // Пусто значит персонаж выглядит как в мире, пока реплика не задаст клип
    [Header("Animation")]
    public AnimationClip defaultAnimation;

    // Голос теперь задается у персонажа (NpcDialogueSet). Это поле осталось для совместимости
    // и используется, только если у персонажа голоса нет
    [HideInInspector]
    public DialogueTypingSound npcTypingSound = new DialogueTypingSound();

    // ============ Public Properties ============

    public LocalizedString npcName
    {
        get
        {
            if (_npcName == null)
                _npcName = new LocalizedString();
            return _npcName;
        }
        set { _npcName = value; }
    }

    public LocalizedString[] lines
    {
        get
        {
            if (_lines == null)
                _lines = new LocalizedString[0];
            return _lines;
        }
        set { _lines = value; }
    }

    public PlayerResponse GetPlayerResponseAfter(int npcLineIndex)
    {
        if (playerResponses == null) return null;

        foreach (var response in playerResponses)
        {
            if (response != null && response.afterNpcLineIndex == npcLineIndex)
            {
                return response;
            }
        }
        return null;
    }

    public bool HasPlayerResponseAfter(int npcLineIndex)
    {
        return GetPlayerResponseAfter(npcLineIndex) != null;
    }

    public bool HasNodes
    {
        get { return nodes != null && nodes.Length > 0; }
    }

    public DialogueNode FindNode(string id)
    {
        if (nodes == null || string.IsNullOrEmpty(id)) return null;

        foreach (var node in nodes)
        {
            if (node != null && node.id == id)
            {
                return node;
            }
        }
        return null;
    }
}
