using System;
using System.Collections.Generic;
using UnityEngine;

public static class DialogueProgress
{
    private const string PrefsKey = "DialogueProgress";

    [Serializable]
    private class MeetingRecord
    {
        public string npcId;
        public string meetingId;
        // false значит эта встреча еще впереди, true значит уже пройдена
        public bool completed;
    }

    [Serializable]
    private class SaveData
    {
        public List<string> flags = new List<string>();
        public List<MeetingRecord> meetings = new List<MeetingRecord>();
    }

    private static HashSet<string> flags;
    private static Dictionary<string, string> meetings;
    private static HashSet<string> completedMeetings;
    private static bool isDirty;
    private static bool quitHooked;

    public static event Action Changed;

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
        Save();
    }

    public static bool IsMeetingCompleted(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return false;
        EnsureLoaded();
        return completedMeetings.Contains(npcId);
    }

    public static void ResetAll()
    {
        flags = new HashSet<string>();
        meetings = new Dictionary<string, string>();
        completedMeetings = new HashSet<string>();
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

    private static void EnsureLoaded()
    {
        if (flags != null) return;

        flags = new HashSet<string>();
        meetings = new Dictionary<string, string>();
        completedMeetings = new HashSet<string>();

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
            }
        }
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

        foreach (var pair in meetings)
        {
            data.meetings.Add(new MeetingRecord
            {
                npcId = pair.Key,
                meetingId = pair.Value,
                completed = completedMeetings.Contains(pair.Key)
            });
        }

        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }
}
