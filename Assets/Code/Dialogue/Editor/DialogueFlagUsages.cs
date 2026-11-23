using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct DialogueFlagUsage
{
    public Object asset;
    public string description;
    // id узла или встречи, чтобы окно могло показать место
    public string elementId;
    public bool isMeeting;
    // Строка в UnityEvent сцены или префаба, переименование ее не поменяет
    public bool isEventString;
}

// Поиск и переименование флагов по всему проекту
public static class DialogueFlagUsages
{
    private static readonly string[] EventMethods = { "SetDialogueFlag", "RemoveDialogueFlag" };

    // ============ Поиск ============

    public static List<DialogueFlagUsage> Find(string flag)
    {
        var result = new List<DialogueFlagUsage>();
        if (string.IsNullOrEmpty(flag)) return result;

        FindInDialogues(flag, result);
        FindInSets(flag, result);
        FindInPrefabs(flag, result);
        FindInScenes(flag, result);
        FindEventStrings(flag, result);
        return result;
    }

    // Закрытые сцены, которые придется открыть и сохранить при переименовании
    public static List<string> FindClosedScenesWithFlag(string flag)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(flag)) return result;

        HashSet<string> loaded = GetLoadedScenePaths();
        foreach (string path in FindFiles("*.unity"))
        {
            if (!loaded.Contains(path) && FileMayHaveSetterWithFlag(path, flag))
                result.Add(path);
        }
        return result;
    }

    private static void FindInDialogues(string flag, List<DialogueFlagUsage> result)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
        {
            var data = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null || data.nodes == null) continue;

            foreach (var node in data.nodes)
            {
                if (node == null) continue;

                for (int i = 0; i < node.lines.Length; i++)
                {
                    var line = node.lines[i];
                    if (line != null && (Uses(line.conditions, flag) || Uses(line.effects, flag)))
                        Add(result, data, data.name + ", узел " + node.id + ", реплика " + (i + 1), node.id, false);
                }

                for (int i = 0; i < node.choices.Length; i++)
                {
                    var choice = node.choices[i];
                    if (choice != null && (Uses(choice.conditions, flag) || Uses(choice.effects, flag)))
                        Add(result, data, data.name + ", узел " + node.id + ", вариант " + (i + 1), node.id, false);
                }

                for (int i = 0; i < node.branches.Length; i++)
                {
                    var branch = node.branches[i];
                    if (branch != null && Uses(branch.conditions, flag))
                        Add(result, data, data.name + ", узел " + node.id + ", переход " + (i + 1), node.id, false);
                }
            }
        }
    }

    private static void FindInSets(string flag, List<DialogueFlagUsage> result)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(AssetDatabase.GUIDToAssetPath(guid));
            if (set == null || set.meetings == null) continue;

            foreach (var meeting in set.meetings)
            {
                if (meeting == null) continue;

                if (Uses(meeting.conditions, flag))
                    Add(result, set, set.name + ", встреча " + meeting.id + ", условие начала", meeting.id, true);

                if (meeting.next == null) continue;
                foreach (var branch in meeting.next)
                {
                    if (branch != null && Uses(branch.conditions, flag))
                        Add(result, set, set.name + ", встреча " + meeting.id, meeting.id, true);
                }
            }

            if (set.reactions != null)
            {
                foreach (var reaction in set.reactions)
                {
                    if (reaction != null && Uses(reaction.conditions, flag))
                        Add(result, set, set.name + ", реакция " + reaction.id, null, true);
                }
            }

            if (set.barks != null)
            {
                for (int i = 0; i < set.barks.Length; i++)
                {
                    if (set.barks[i] != null && Uses(set.barks[i].conditions, flag))
                        Add(result, set, set.name + ", болтовня " + (i + 1), null, true);
                }
            }
        }
    }

    private static void FindInPrefabs(string flag, List<DialogueFlagUsage> result)
    {
        foreach (string path in FindFiles("*.prefab"))
        {
            if (!FileMayHaveSetterWithFlag(path, flag)) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            foreach (var setter in prefab.GetComponentsInChildren<DialogueFlagSetter>(true))
            {
                if (SetterUses(setter, flag))
                    Add(result, prefab, path + ", объект " + setter.gameObject.name, null, false);
            }
        }
    }

    private static void FindInScenes(string flag, List<DialogueFlagUsage> result)
    {
        foreach (var setter in GetSettersInLoadedScenes())
        {
            if (SetterUses(setter, flag))
                Add(result, setter.gameObject, setter.gameObject.scene.path + ", объект " + setter.gameObject.name, null, false);
        }

        foreach (string path in FindClosedScenesWithFlag(flag))
        {
            Add(result, AssetDatabase.LoadAssetAtPath<SceneAsset>(path), path + " (сцена закрыта)", null, false);
        }
    }

    // ============ Переименование ============

    // Меняет имя флага в разговорах, сетах, префабах, сценах, реестре и сохранении игрока.
    // Закрытые сцены с этим флагом открываются в фоне, правятся и сохраняются
    public static void Rename(string oldName, string newName)
    {
        if (string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName) || oldName == newName) return;

        List<string> closedScenes = FindClosedScenesWithFlag(oldName);

        foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC"))
            RenameInObject(AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid)), oldName, newName);

        foreach (string guid in AssetDatabase.FindAssets("t:NpcDialogueSet"))
            RenameInObject(AssetDatabase.LoadAssetAtPath<NpcDialogueSet>(AssetDatabase.GUIDToAssetPath(guid)), oldName, newName);

        RenameInPrefabs(oldName, newName);

        foreach (var setter in GetSettersInLoadedScenes())
            RenameInObject(setter, oldName, newName);

        RenameInClosedScenes(closedScenes, oldName, newName);

        DialogueFlagRegistry registry = DialogueFlagGUI.Registry;
        if (registry != null)
        {
            Undo.RecordObject(registry, "Rename Dialogue Flag");
            foreach (var flag in registry.flags)
            {
                if (flag != null && flag.name == oldName)
                    flag.name = newName;
            }
            EditorUtility.SetDirty(registry);
        }

        if (DialogueProgress.HasFlag(oldName))
        {
            DialogueProgress.RemoveFlag(oldName);
            DialogueProgress.SetFlag(newName);
        }

        AssetDatabase.SaveAssets();
    }

    private static void RenameInPrefabs(string oldName, string newName)
    {
        foreach (string path in FindFiles("*.prefab"))
        {
            if (!FileMayHaveSetterWithFlag(path, oldName)) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool changed = false;

            foreach (var setter in root.GetComponentsInChildren<DialogueFlagSetter>(true))
                changed |= RenameInObject(setter, oldName, newName);

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, path);

            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void RenameInClosedScenes(List<string> paths, string oldName, string newName)
    {
        foreach (string path in paths)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            bool changed = false;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var setter in root.GetComponentsInChildren<DialogueFlagSetter>(true))
                    changed |= RenameInObject(setter, oldName, newName);
            }

            if (changed)
                EditorSceneManager.SaveScene(scene);

            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static bool RenameInObject(Object target, string oldName, string newName)
    {
        if (target == null) return false;

        var serialized = new SerializedObject(target);
        SerializedProperty iterator = serialized.GetIterator();
        bool changed = false;

        while (iterator.Next(true))
        {
            if (iterator.propertyType == SerializedPropertyType.String && iterator.name == "flag" && iterator.stringValue == oldName)
            {
                iterator.stringValue = newName;
                changed = true;
            }
        }

        if (changed)
            serialized.ApplyModifiedProperties();
        return changed;
    }

    // ============ Помощники ============

    private static List<DialogueFlagSetter> GetSettersInLoadedScenes()
    {
        var result = new List<DialogueFlagSetter>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (var root in scene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<DialogueFlagSetter>(true));
        }
        return result;
    }

    private static HashSet<string> GetLoadedScenePaths()
    {
        var result = new HashSet<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded && !string.IsNullOrEmpty(scene.path))
                result.Add(scene.path);
        }
        return result;
    }

    private static bool SetterUses(DialogueFlagSetter setter, string flag)
    {
        var serialized = new SerializedObject(setter);
        SerializedProperty effects = serialized.FindProperty("effects");
        for (int i = 0; i < effects.arraySize; i++)
        {
            if (effects.GetArrayElementAtIndex(i).FindPropertyRelative("flag").stringValue == flag)
                return true;
        }
        return false;
    }

    // Быстрая проверка по тексту файла, чтобы не грузить каждую сцену и префаб
    private static bool FileMayHaveSetterWithFlag(string assetPath, string flag)
    {
        string text = File.ReadAllText(assetPath);
        bool hasSetter = text.Contains(SetterScriptGuid) || text.Contains("effects.Array.data");
        return hasSetter && ContainsValue(text, flag);
    }

    private static string setterScriptGuid;

    private static string SetterScriptGuid
    {
        get
        {
            if (string.IsNullOrEmpty(setterScriptGuid))
            {
                foreach (string guid in AssetDatabase.FindAssets("DialogueFlagSetter t:MonoScript"))
                {
                    if (Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)) == nameof(DialogueFlagSetter))
                        setterScriptGuid = "guid: " + guid;
                }
            }
            return setterScriptGuid ?? "\0";
        }
    }

    // Unity пишет не латинские строки в YAML как \uXXXX, поэтому ищем оба вида
    private static bool ContainsValue(string text, string value)
    {
        if (text.Contains(value)) return true;

        string escaped = Escape(value);
        return escaped != value && (text.Contains(escaped) || text.Contains(escaped.ToLowerInvariant()));
    }

    private static string Escape(string value)
    {
        var builder = new StringBuilder();
        foreach (char c in value)
        {
            if (c < 128)
                builder.Append(c);
            else
                builder.Append("\\u").Append(((int)c).ToString("X4"));
        }
        return builder.ToString();
    }

    private static List<string> FindFiles(string pattern)
    {
        var result = new List<string>();
        string dataPath = Application.dataPath;
        foreach (string file in Directory.GetFiles(dataPath, pattern, SearchOption.AllDirectories))
            result.Add("Assets" + file.Substring(dataPath.Length).Replace('\\', '/'));
        return result;
    }

    private static bool Uses(DialogueFlagCondition[] conditions, string flag)
    {
        if (conditions == null) return false;
        foreach (var condition in conditions)
        {
            if (condition != null && condition.flag == flag) return true;
        }
        return false;
    }

    private static bool Uses(DialogueFlagEffect[] effects, string flag)
    {
        if (effects == null) return false;
        foreach (var effect in effects)
        {
            if (effect != null && effect.flag == flag) return true;
        }
        return false;
    }

    private static void Add(List<DialogueFlagUsage> result, Object asset, string description, string elementId, bool isMeeting)
    {
        result.Add(new DialogueFlagUsage { asset = asset, description = description, elementId = elementId, isMeeting = isMeeting });
    }

    // Старый способ: SetDialogueFlag("...") строкой из UnityEvent. Переименование его не меняет
    private static void FindEventStrings(string flag, List<DialogueFlagUsage> result)
    {
        foreach (string pattern in new[] { "*.unity", "*.prefab" })
        {
            foreach (string path in FindFiles(pattern))
            {
                string text = File.ReadAllText(path);
                if (!ContainsEventMethod(text) || !ContainsValue(text, flag)) continue;

                result.Add(new DialogueFlagUsage
                {
                    asset = AssetDatabase.LoadMainAssetAtPath(path),
                    description = path + ": строка в UnityEvent. Замени на DialogueFlagSetter или поправь вручную",
                    isEventString = true
                });
            }
        }
    }

    private static bool ContainsEventMethod(string text)
    {
        foreach (var method in EventMethods)
        {
            if (text.Contains("m_MethodName: " + method))
                return true;
        }
        return false;
    }
}
