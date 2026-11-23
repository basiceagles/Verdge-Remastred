using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueSettings))]
public class DialogueSettingsEditor : Editor
{
    public const string AssetFolder = "Assets/Dialogues/Resources";
    public const string AssetPath = AssetFolder + "/" + DialogueSettings.ResourcePath + ".asset";

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Настройки диалогов", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Действуют во всех сценах. Звук печати играет, только пока текст печатается.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(6f);

        EditorGUILayout.PropertyField(serializedObject.FindProperty("playerName"), new GUIContent("Имя героя"));

        EditorGUILayout.Space(6f);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("playerTypingSound"),
            new GUIContent("Звук печати героя", "Для всех фраз героя, пока у варианта ответа не задан свой клип"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("npcTypingSound"),
            new GUIContent("Звук печати NPC", "Для всех NPC, пока у персонажа не задан свой голос или у фразы свой клип"), true);

        EditorGUILayout.Space(6f);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("typingMixerGroup"),
            new GUIContent("Группа микшера", "Чтобы громкость звука печати подчинялась настройкам звука игры"));

        serializedObject.ApplyModifiedProperties();
    }

    // Открывает ассет настроек в инспекторе, при необходимости создает его
    public static void SelectOrCreate()
    {
        DialogueSettings.ResetCache();
        DialogueSettings settings = DialogueSettings.Instance;

        if (settings == null)
        {
            if (!EditorUtility.DisplayDialog("Настройки диалогов",
                "Ассета настроек еще нет. Создать его в " + AssetPath + "?", "Создать", "Отмена"))
                return;

            if (!AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.CreateFolder("Assets/Dialogues", "Resources");

            settings = CreateInstance<DialogueSettings>();
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            DialogueSettings.ResetCache();
        }

        Selection.activeObject = settings;
        EditorGUIUtility.PingObject(settings);
    }
}
