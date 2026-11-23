using System;
using System.Collections.Generic;
using UnityEngine;

public static class DialogueProgress
{
    private const string PrefsKey = "DialogueProgress";

    // Счетчик забегов. По нему считается пауза между встречами
    public const string RunsCounter = "Забеги";

    [Serializable]
    private class MeetingRecord
    {
        public string npcId;
        public string meetingId;
        // false значит эта встреча еще впереди, true значит уже пройдена
        public bool completed;
        // Номер забега, когда пройдена последняя встреча. -1 значит еще ни одной
        public int lastRun = -1;
    }

    [Serializable]
    private class CounterRecord
    {
        public string name;
        public int value;
    }

    [Serializable]
    private class SaveData
    {
        public List<string> flags = new List<string>();
        public List<MeetingRecord> meetings = new List<MeetingRecord>();
        public List<CounterRecord> counters = new List<CounterRecord>();
        public List<string> playedReactions = new List<string>();
    }

    private static HashSet<string> flags;
    private static Dictionary<string, string> meetings;
    private static HashSet<string> completedMeetings;
    private static Dictionary<string, int> lastMeetingRuns;
    private static Dictionary<string, int> counters;
    private static HashSet<string> playedReactions;
    private static bool isDirty;
    private static bool quitHooked;

    public static event Action Changed;

    // ============ Флаги ============

    public static bool HasFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return false;
        EnsureLoaded();
        return flags.Contains(flag);
    }

    public static void SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return;
        EnsureLoaded();
        if (flags.Add(flag))
        {
            Save();
        }
    }

    public static void RemoveFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return;
        EnsureLoaded();
        if (flags.Remove(flag))
        {
            Save();
        }
    }

    public static IEnumerable<string> GetAllFlags()
    {
        EnsureLoaded();
        return flags;
    }

    // Пустой или null список условий считается выполненным
    public static bool Check(DialogueFlagCondition[] conditions)
    {
        if (conditions == null) return true;

        foreach (var condition in conditions)
        {
            if (condition == null || string.IsNullOrEmpty(condition.flag)) continue;
            if (HasFlag(condition.flag) != condition.mustHave) return false;
        }
        return true;
    }

    public static void Apply(DialogueFlagEffect[] effects)
    {
        if (effects == null) return;

        foreach (var effect in effects)
        {
            if (effect == null || string.IsNullOrEmpty(effect.flag)) continue;

            if (effect.set)
                SetFlag(effect.flag);
            else
                RemoveFlag(effect.flag);
        }
    }

    // ============ Счетчики ============

    public static int GetCounter(string counter)
    {
        if (string.IsNullOrEmpty(counter)) return 0;
        EnsureLoaded();
        counters.TryGetValue(counter, out int value);
        return value;
    }

    public static void SetCounter(string counter, int value)
    {
        if (string.IsNullOrEmpty(counter)) return;
        EnsureLoaded();
        if (GetCounter(counter) == value) return;

        counters[counter] = value;
        Save();
    }

    public static void AddCounter(string counter, int amount)
    {
        if (string.IsNullOrEmpty(counter) || amount == 0) return;
        SetCounter(counter, GetCounter(counter) + amount);
    }

    public static void Apply(DialogueCounterChange[] changes)
    {
        if (changes == null) return;

        foreach (var change in changes)
        {
            if (change != null)
                AddCounter(change.counter, change.amount);
        }
    }

    public static IEnumerable<KeyValuePair<string, int>> GetAllCounters()
    {
        EnsureLoaded();
        return counters;
    }

    public static bool CheckCounters(DialogueCounterCondition[] conditions)
    {
        if (conditions == null) return true;

        foreach (var condition in conditions)
        {
            if (condition == null || string.IsNullOrEmpty(condition.counter)) continue;
            if (!Compare(GetCounter(condition.counter), condition.compare, condition.value)) return false;
        }
        return true;
    }

    public static bool Compare(int current, DialogueCompare compare, int value)
    {
        switch (compare)
        {
            case DialogueCompare.GreaterOrEqual: return current >= value;
            case DialogueCompare.LessOrEqual: return current <= value;
            case DialogueCompare.Equal: return current == value;
            case DialogueCompare.NotEqual: return current != value;
            case DialogueCompare.Greater: return current > value;
            default: return current < value;
        }
    }

    // ============ Встречи ============

    public static string GetMeeting(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return null;
        EnsureLoaded();
        meetings.TryGetValue(npcId, out string meetingId);
        return meetingId;
    }

    public static void SetMeeting(string npcId, string meetingId)
    {
        if (string.IsNullOrEmpty(npcId)) return;
        EnsureLoaded();
        meetings[npcId] = meetingId;
        completedMeetings.Remove(npcId);
        Save();
    }

    public static void CompleteMeeting(string npcId, string meetingId)
    {
        if (string.IsNullOrEmpty(npcId)) return;
        EnsureLoaded();
        meetings[npcId] = meetingId;
        completedMeetings.Add(npcId);
        lastMeetingRuns[npcId] = GetCounter(RunsCounter);
        Save();
    }

    public static bool IsMeetingCompleted(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return false;
        EnsureLoaded();
        return completedMeetings.Contains(npcId);
    }

    // -1, если у персонажа еще не было пройденных встреч
    public static int GetLastMeetingRun(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return -1;
        EnsureLoaded();
        return lastMeetingRuns.TryGetValue(npcId, out int run) ? run : -1;
    }

    // ============ Реакции ============

    public static bool IsReactionPlayed(string npcId, string reactionId)
    {
        if (string.IsNullOrEmpty(reactionId)) return false;
        EnsureLoaded();
        return playedReactions.Contains(npcId + "/" + reactionId);
    }

    public static void MarkReactionPlayed(string npcId, string reactionId)
    {
        if (string.IsNullOrEmpty(reactionId)) return;
        EnsureLoaded();
        if (playedReactions.Add(npcId + "/" + reactionId))
            Save();
    }

    // ============ Сброс и сохранение ============

    public static void ResetAll()
    {
        CreateEmpty();
        isDirty = false;
        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Встречи с NPC не трогает
    public static void ResetFlags()
    {
        EnsureLoaded();
        flags.Clear();
        Save();
    }

    private static void CreateEmpty()
    {
        flags = new HashSet<string>();
        meetings = new Dictionary<string, string>();
        completedMeetings = new HashSet<string>();
        lastMeetingRuns = new Dictionary<string, int>();
        counters = new Dictionary<string, int>();
        playedReactions = new HashSet<string>();
    }

    private static void EnsureLoaded()
    {
        if (flags != null) return;

        CreateEmpty();

        string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (string.IsNullOrEmpty(json)) return;

        SaveData data = JsonUtility.FromJson<SaveData>(json);
        if (data == null) return;

        if (data.flags != null)
        {
            foreach (var flag in data.flags)
            {
                if (!string.IsNullOrEmpty(flag)) flags.Add(flag);
            }
        }

        if (data.meetings != null)
        {
            foreach (var record in data.meetings)
            {
                if (record == null || string.IsNullOrEmpty(record.npcId)) continue;

                meetings[record.npcId] = record.meetingId;
                if (record.completed)
                    completedMeetings.Add(record.npcId);
                if (record.lastRun >= 0)
                    lastMeetingRuns[record.npcId] = record.lastRun;
            }
        }

        if (data.counters != null)
        {
            foreach (var record in data.counters)
            {
                if (record != null && !string.IsNullOrEmpty(record.name))
                    counters[record.name] = record.value;
            }
        }

        if (data.playedReactions != null)
            playedReactions.UnionWith(data.playedReactions);
    }

    // В игре запись на диск откладывается до Flush, чтобы несколько флагов подряд не писали файл каждый раз.
    // В редакторе вне Play Mode пишем сразу, иначе правки из окон отладки потеряются
    private static void Save()
    {
        if (Application.isPlaying)
        {
            if (!isDirty)
            {
                isDirty = true;
                if (!quitHooked)
                {
                    quitHooked = true;
                    Application.quitting += Flush;
                }
            }
            Changed?.Invoke();
            return;
        }

        WriteToPrefs();
        Changed?.Invoke();
    }

    // Записать несохраненные изменения. Вызывается в конце разговора, при паузе и выходе из игры
    public static void Flush()
    {
        if (!isDirty || flags == null) return;
        WriteToPrefs();
    }

    private static void WriteToPrefs()
    {
        isDirty = false;
        var data = new SaveData();
        data.flags.AddRange(flags);
        data.playedReactions.AddRange(playedReactions);

        foreach (var pair in meetings)
        {
            data.meetings.Add(new MeetingRecord
            {
                npcId = pair.Key,
                meetingId = pair.Value,
                completed = completedMeetings.Contains(pair.Key),
                lastRun = lastMeetingRuns.TryGetValue(pair.Key, out int run) ? run : -1
            });
        }

        foreach (var pair in counters)
        {
            data.counters.Add(new CounterRecord { name = pair.Key, value = pair.Value });
        }

        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }
}
