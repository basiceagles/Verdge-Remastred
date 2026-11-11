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
