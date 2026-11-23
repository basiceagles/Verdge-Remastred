using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NpcDialogueSet))]
public class NpcDialogueSetEditor : Editor
{
    private NpcSetDrawer drawer;

    private void OnEnable()
    {
        drawer = new NpcSetDrawer(serializedObject);
        DialogueProgress.Changed += Repaint;
    }

    private void OnDisable()
    {
        DialogueProgress.Changed -= Repaint;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        drawer.Refresh();

        if (GUILayout.Button("Открыть в окне «Сюжет»", GUILayout.Height(24f)))
        {
            DialogueGraphWindow.OpenSet((NpcDialogueSet)target);
        }
        EditorGUILayout.Space(4f);

        drawer.DrawSetSettingsGUI();
        EditorGUILayout.Space(6f);

        string currentId = drawer.CurrentMeetingId;
        for (int i = 0; i < drawer.meetingsProp.arraySize; i++)
        {
            drawer.DrawMeetingGUI(i, currentId, null);
        }

        if (GUILayout.Button("+ Встреча"))
        {
            int count = drawer.meetingsProp.arraySize;
            Vector2 position = count > 0
                ? drawer.GetMeeting(count - 1).FindPropertyRelative("editorPosition").vector2Value + new Vector2(340f, 0f)
                : Vector2.zero;

            drawer.AddMeeting(null, position);
            GUIUtility.ExitGUI();
        }

        drawer.DrawUnreachableGUI();

        EditorGUILayout.Space(10f);
        drawer.DrawReactionsGUI(null);
        EditorGUILayout.Space(10f);
        drawer.DrawBarksGUI();

        serializedObject.ApplyModifiedProperties();
    }
}
