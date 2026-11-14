using System.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

// Поля ru/en для LocalizedString. Ключ в таблице создается сам при первом вводе текста
public static class DialogueLocalizationGUI
{
    public const string DefaultTableName = "NPCDialogues";

    private const string TableNamePath = "m_TableReference.m_TableCollectionName";
    private const string KeyIdPath = "m_TableEntryReference.m_KeyId";
    private const string KeyPath = "m_TableEntryReference.m_Key";

    // По этому префиксу чистка отличает ключи редактора от чужих
    public const string KeyPrefix = "dlg_";

    private static GUIStyle textAreaStyle;

    private static GUIStyle TextAreaStyle
    {
        get
        {
            if (textAreaStyle == null)
                textAreaStyle = new GUIStyle(EditorStyles.textArea) { wordWrap = true };
            return textAreaStyle;
        }
    }

    // Таблица, в которой лежит строка. Если строка пустая, берется таблица по умолчанию
    public static StringTableCollection GetCollection(SerializedProperty locProp, StringTableCollection fallback)
    {
        string tableName = locProp.FindPropertyRelative(TableNamePath).stringValue;
        if (string.IsNullOrEmpty(tableName)) return fallback;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
        return collection != null ? collection : fallback;
    }

    public static StringTableCollection GetDefaultCollection(SerializedProperty npcNameProp)
    {
        StringTableCollection collection = null;
        if (npcNameProp != null)
            collection = GetCollection(npcNameProp, null);
        if (collection == null)
            collection = LocalizationEditorSettings.GetStringTableCollection(DefaultTableName);
        return collection;
    }

    public static void DrawField(SerializedProperty locProp, StringTableCollection fallback, string keyHint)
    {
        StringTableCollection collection = GetCollection(locProp, fallback);
        if (collection == null)
        {
            EditorGUILayout.HelpBox("Не найдена таблица локализации " + DefaultTableName, MessageType.Warning);
            return;
        }

        foreach (StringTable table in collection.StringTables)
        {
            long keyId = ResolveKeyId(locProp, collection);
            string value = GetValue(table, keyId);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(table.LocaleIdentifier.Code, EditorStyles.miniLabel, GUILayout.Width(22f));

            EditorGUI.BeginChangeCheck();
            string newValue = EditorGUILayout.TextArea(value, TextAreaStyle);
            if (EditorGUI.EndChangeCheck())
            {
                SetValue(locProp, collection, table, keyHint, newValue);
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    public static string GetPreview(SerializedProperty locProp, StringTableCollection fallback, string localeCode)
    {
        StringTableCollection collection = GetCollection(locProp, fallback);
        if (collection == null) return string.Empty;

        long keyId = ResolveKeyId(locProp, collection);
        StringTable chosen = null;

        foreach (StringTable table in collection.StringTables)
        {
            if (chosen == null || table.LocaleIdentifier.Code == localeCode)
                chosen = table;
            if (table.LocaleIdentifier.Code == localeCode)
                break;
        }
        return GetValue(chosen, keyId);
    }

    // Для проверки ассета: текст строки в нужном языке
    public static string GetText(LocalizedString localized, StringTable table)
    {
        if (localized == null || table == null || localized.IsEmpty) return string.Empty;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(localized.TableReference);
        if (collection == null || collection.SharedData != table.SharedData) return string.Empty;

        var shared = collection.SharedData.GetEntryFromReference(localized.TableEntryReference);
        return shared != null ? GetValue(table, shared.Id) : string.Empty;
    }

    // Текст строки на нужном языке. Если такого языка нет, берется первый
    public static string GetText(LocalizedString localized, string localeCode)
    {
        if (localized == null || localized.IsEmpty) return string.Empty;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(localized.TableReference);
        if (collection == null) return string.Empty;

        StringTable chosen = null;
        foreach (StringTable table in collection.StringTables)
        {
            if (chosen == null || table.LocaleIdentifier.Code == localeCode)
                chosen = table;
            if (table.LocaleIdentifier.Code == localeCode)
                break;
        }
        return GetText(localized, chosen);
    }

    public static void Clear(SerializedProperty locProp)
    {
        locProp.FindPropertyRelative(TableNamePath).stringValue = string.Empty;
        locProp.FindPropertyRelative(KeyIdPath).longValue = 0;
        locProp.FindPropertyRelative(KeyPath).stringValue = string.Empty;

        SerializedProperty variables = locProp.FindPropertyRelative("m_LocalVariables");
        if (variables != null && variables.isArray)
            variables.arraySize = 0;
    }

    public static long ResolveKeyId(SerializedProperty locProp, StringTableCollection collection)
    {
        long keyId = locProp.FindPropertyRelative(KeyIdPath).longValue;
        if (keyId != 0)
            return collection.SharedData.GetEntry(keyId) != null ? keyId : 0;

        string key = locProp.FindPropertyRelative(KeyPath).stringValue;
        if (!string.IsNullOrEmpty(key) && collection.SharedData.Contains(key))
            return collection.SharedData.GetId(key);

        return 0;
    }

    public static string GetValue(StringTable table, long keyId)
    {
        if (table == null || keyId == 0) return string.Empty;

        StringTableEntry entry = table.GetEntry(keyId);
        return entry != null && entry.Value != null ? entry.Value : string.Empty;
    }

    public static void SetValue(SerializedProperty locProp, StringTableCollection collection, StringTable table, string keyHint, string value)
    {
        long keyId = ResolveKeyId(locProp, collection);

        if (keyId == 0)
        {
            Undo.RecordObject(collection.SharedData, "Add Localization Key");
            var shared = collection.SharedData.AddKey(MakeUniqueKey(collection, keyHint));
            EditorUtility.SetDirty(collection.SharedData);

            keyId = shared.Id;
            locProp.FindPropertyRelative(TableNamePath).stringValue = "GUID:" + collection.SharedData.TableCollectionNameGuid.ToString("N");
            locProp.FindPropertyRelative(KeyIdPath).longValue = keyId;
            locProp.FindPropertyRelative(KeyPath).stringValue = string.Empty;
            locProp.serializedObject.ApplyModifiedProperties();
        }

        Undo.RecordObject(table, "Edit Localization");
        table.AddEntry(keyId, value);
        EditorUtility.SetDirty(table);
    }

    private static string MakeUniqueKey(StringTableCollection collection, string hint)
    {
        var builder = new StringBuilder();
        foreach (char c in string.IsNullOrEmpty(hint) ? "dialogue" : hint)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        string baseKey = KeyPrefix + builder.ToString();
        string key = baseKey;
        int suffix = 2;

        while (collection.SharedData.Contains(key))
        {
            key = baseKey + "_" + suffix;
            suffix++;
        }
        return key;
    }
}
