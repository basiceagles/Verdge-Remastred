using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

// Держит таблицы локализации в порядке, когда тексты из разговоров удаляются или копируются
public static class DialogueLocalizationSync
{
    private const string KeyIdMarker = "m_KeyId: ";
    private const long MaxScannedFileSize = 20 * 1024 * 1024;

    public struct KeyRef
    {
        public StringTableCollection collection;
        public long id;
    }

    // ============ Сбор ключей ============

    // Все тексты внутри свойства: узла, реплики, варианта или массива
    public static List<KeyRef> CollectKeys(SerializedProperty root)
    {
        var result = new List<KeyRef>();
        foreach (var locProp in FindLocalizedStrings(root))
        {
            StringTableCollection collection = DialogueLocalizationGUI.GetCollection(locProp, null);
            if (collection == null) continue;

            long id = DialogueLocalizationGUI.ResolveKeyId(locProp, collection);
            if (id != 0)
                result.Add(new KeyRef { collection = collection, id = id });
        }
        return result;
    }

    // Только тексты узлов. Старый линейный формат и имя NPC не трогаем
    public static List<KeyRef> CollectNodeKeys(DialogueDataNPC data)
    {
        var result = new List<KeyRef>();
        if (data == null || data.nodes == null) return result;

        foreach (var node in data.nodes)
        {
            if (node == null) continue;

            if (node.lines != null)
            {
                foreach (var line in node.lines)
                {
                    if (line != null) AddKey(result, line.text);
                }
            }

            if (node.choices != null)
            {
                foreach (var choice in node.choices)
                {
                    if (choice != null) AddKey(result, choice.text);
                }
            }
        }
        return result;
    }

    public static List<SerializedProperty> FindLocalizedStrings(SerializedProperty root)
    {
        var result = new List<SerializedProperty>();
        if (root == null) return result;

        if (root.type == nameof(LocalizedString))
        {
            result.Add(root.Copy());
            return result;
        }

        SerializedProperty iterator = root.Copy();
        SerializedProperty end = root.GetEndProperty();
        bool enterChildren = true;

        while (iterator.Next(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
        {
            enterChildren = true;
            if (iterator.type == nameof(LocalizedString))
            {
                result.Add(iterator.Copy());
                enterChildren = false;
            }
        }
        return result;
    }

    // ============ Удаление ============

    // Удаляет ключи, на которые больше никто не ссылается. exclude это разговоры, которые сейчас удаляются
    public static int RemoveUnusedKeys(List<KeyRef> keys, ICollection<DialogueDataNPC> exclude = null, bool recordUndo = true)
    {
        if (keys == null || keys.Count == 0) return 0;

        HashSet<long> used = CollectUsedKeyIds(exclude);
        int removed = 0;
        var done = new HashSet<long>();

        foreach (var key in keys)
        {
            if (key.collection == null || key.id == 0 || used.Contains(key.id) || !done.Add(key.id)) continue;
            if (RemoveKey(key.collection, key.id, recordUndo))
                removed++;
        }
        return removed;
    }

    public static List<KeyRef> FindOrphanKeys(StringTableCollection collection)
    {
        var result = new List<KeyRef>();
        if (collection == null) return result;

        HashSet<long> used = CollectUsedKeyIds(null);
        foreach (var entry in collection.SharedData.Entries)
        {
            if (entry == null || entry.Key == null) continue;
            if (entry.Key.StartsWith(DialogueLocalizationGUI.KeyPrefix) && !used.Contains(entry.Id))
                result.Add(new KeyRef { collection = collection, id = entry.Id });
        }
        return result;
    }

    private static bool RemoveKey(StringTableCollection collection, long id, bool recordUndo)
    {
        var entry = collection.SharedData.GetEntry(id);
        if (entry == null) return false;

        if (recordUndo)
        {
            var objects = new List<Object> { collection.SharedData };
            foreach (StringTable table in collection.StringTables)
                objects.Add(table);
            Undo.RecordObjects(objects.ToArray(), "Remove Localization Key");
        }

        foreach (StringTable table in collection.StringTables)
        {
            table.RemoveEntry(id);
            EditorUtility.SetDirty(table);
        }

        collection.SharedData.RemoveKey(id);
        EditorUtility.SetDirty(collection.SharedData);
        return true;
    }

    // Разговоры проверяем в памяти, чтобы учесть несохраненные правки. Остальные ассеты ищем по тексту файлов
    private static HashSet<long> CollectUsedKeyIds(ICollection<DialogueDataNPC> exclude)
    {
        var used = new HashSet<long>();
        var dialoguePaths = new HashSet<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            dialoguePaths.Add(path);

            var data = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(path);
            if (data == null || (exclude != null && exclude.Contains(data))) continue;

            AddAllKeyIds(data, used);
        }

        // Болтовня персонажей тоже держит тексты. Смотрим в памяти, чтобы учесть несохраненные правки
        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            dialoguePaths.Add(path);

            var set = AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(path);
            if (set == null || set.barks == null) continue;

            foreach (var bark in set.barks)
            {
                if (bark != null)
                    AddKeyId(bark.text, used);
            }
        }

        ScanFiles("*.asset", dialoguePaths, used);
        ScanFiles("*.prefab", dialoguePaths, used);
        return used;
    }

    private static void ScanFiles(string pattern, HashSet<string> skipPaths, HashSet<long> used)
    {
        string dataPath = Application.dataPath;

        foreach (string file in Directory.GetFiles(dataPath, pattern, SearchOption.AllDirectories))
        {
            string assetPath = "Assets" + file.Substring(dataPath.Length).Replace('\\', '/');
            if (skipPaths.Contains(assetPath)) continue;

            var info = new FileInfo(file);
            if (info.Length > MaxScannedFileSize) continue;

            // Файл перечитываем, только если он менялся с прошлого раза
            if (!scanCache.TryGetValue(file, out ScannedFile cached)
                || cached.writeTime != info.LastWriteTimeUtc || cached.length != info.Length)
            {
                cached = new ScannedFile { writeTime = info.LastWriteTimeUtc, length = info.Length, ids = ReadKeyIds(file) };
                scanCache[file] = cached;
            }

            used.UnionWith(cached.ids);
        }
    }

    private struct ScannedFile
    {
        public System.DateTime writeTime;
        public long length;
        public List<long> ids;
    }

    private static readonly Dictionary<string, ScannedFile> scanCache = new Dictionary<string, ScannedFile>();

    private static List<long> ReadKeyIds(string file)
    {
        var ids = new List<long>();
        string text = File.ReadAllText(file);
        int index = text.IndexOf(KeyIdMarker);

        while (index >= 0)
        {
            int start = index + KeyIdMarker.Length;
            int end = start;
            while (end < text.Length && char.IsDigit(text[end]))
                end++;

            if (end > start && long.TryParse(text.Substring(start, end - start), out long id))
                ids.Add(id);

            index = text.IndexOf(KeyIdMarker, end);
        }
        return ids;
    }

    private static void AddAllKeyIds(DialogueDataNPC data, HashSet<long> used)
    {
        AddKeyId(data.npcName, used);

        foreach (var line in data.lines)
            AddKeyId(line, used);

        if (data.playerResponses != null)
        {
            foreach (var response in data.playerResponses)
            {
                if (response == null) continue;
                AddKeyId(response.playerName, used);
                AddKeyId(response.playerText, used);
            }
        }

        foreach (var key in CollectNodeKeys(data))
            used.Add(key.id);
    }

    private static void AddKeyId(LocalizedString localized, HashSet<long> used)
    {
        if (TryGetKey(localized, out KeyRef key))
            used.Add(key.id);
    }

    private static void AddKey(List<KeyRef> result, LocalizedString localized)
    {
        if (TryGetKey(localized, out KeyRef key))
            result.Add(key);
    }

    private static bool TryGetKey(LocalizedString localized, out KeyRef key)
    {
        key = default;
        if (localized == null || localized.IsEmpty) return false;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(localized.TableReference);
        if (collection == null) return false;

        var entry = collection.SharedData.GetEntryFromReference(localized.TableEntryReference);
        if (entry == null) return false;

        key = new KeyRef { collection = collection, id = entry.Id };
        return true;
    }

    // ============ Копии ============

    // Дает строке новый ключ с тем же текстом во всех языках
    public static void MakeIndependent(SerializedProperty locProp, StringTableCollection fallback, string keyHint)
    {
        StringTableCollection collection = DialogueLocalizationGUI.GetCollection(locProp, fallback);
        if (collection == null) return;

        long oldId = DialogueLocalizationGUI.ResolveKeyId(locProp, collection);
        if (oldId == 0) return;

        var texts = new List<KeyValuePair<StringTable, string>>();
        foreach (StringTable table in collection.StringTables)
            texts.Add(new KeyValuePair<StringTable, string>(table, DialogueLocalizationGUI.GetValue(table, oldId)));

        DialogueLocalizationGUI.Clear(locProp);
        locProp.serializedObject.ApplyModifiedProperties();

        foreach (var pair in texts)
            DialogueLocalizationGUI.SetValue(locProp, collection, pair.Key, keyHint, pair.Value);
    }

    // Ключи этого разговора, которые есть еще где-то: в другом разговоре или дважды в этом
    public static HashSet<long> FindSharedKeys(DialogueDataNPC data)
    {
        var result = new HashSet<long>();
        if (data == null) return result;

        var others = new HashSet<long>();
        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
        {
            var other = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid));
            if (other == null || other == data) continue;
            foreach (var key in CollectNodeKeys(other))
                others.Add(key.id);
        }

        var seen = new HashSet<long>();
        foreach (var key in CollectNodeKeys(data))
        {
            if (others.Contains(key.id) || !seen.Add(key.id))
                result.Add(key.id);
        }
        return result;
    }
}
