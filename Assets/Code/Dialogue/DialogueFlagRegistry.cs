using System.Collections.Generic;
using UnityEngine;

// Список флагов для выпадашек в редакторе. В игре флаги остаются строками
[CreateAssetMenu(fileName = "DialogueFlags", menuName = "DialogueNPC/Flag Registry")]
public class DialogueFlagRegistry : ScriptableObject
{
    [System.Serializable]
    public class Flag
    {
        public string name;
        [TextArea] public string description;
    }

    public List<Flag> flags = new List<Flag>();
    // Счетчики для условий вида "Забеги >= 3"
    public List<Flag> counters = new List<Flag>();

    public bool Contains(string flagName)
    {
        if (string.IsNullOrEmpty(flagName)) return false;

        foreach (var flag in flags)
        {
            if (flag != null && flag.name == flagName)
            {
                return true;
            }
        }
        return false;
    }
}
