using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueCounterChanger))]
public class DialogueCounterChangerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Счетчики меняются при вызове Apply(), например из UnityEvent конца забега.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(2f);

        DialogueFlagGUI.DrawCounterChanges(serializedObject.FindProperty("changes"), "Прибавить");

        if (Application.isPlaying)
        {
            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Применить сейчас"))
                ((DialogueCounterChanger)target).Apply();
        }

        serializedObject.ApplyModifiedProperties();
    }
}
