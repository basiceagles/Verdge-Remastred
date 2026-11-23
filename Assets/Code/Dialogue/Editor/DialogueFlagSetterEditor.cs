using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueFlagSetter))]
public class DialogueFlagSetterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Флаги меняются при вызове Apply(), например из UnityEvent.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(2f);

        DialogueFlagGUI.DrawEffects(serializedObject.FindProperty("effects"), "Меняет флаги", string.Empty);

        if (Application.isPlaying)
        {
            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Применить сейчас"))
                ((DialogueFlagSetter)target).Apply();
        }

        serializedObject.ApplyModifiedProperties();
    }
}
