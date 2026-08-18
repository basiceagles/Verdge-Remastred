#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds a debug button to the SubtitlesTrigger inspector that plays the
/// assigned subtitles immediately. Editor only.
/// </summary>
[CustomEditor(typeof(SubtitlesTrigger))]
public class SubtitlesTriggerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        SubtitlesTrigger trigger = (SubtitlesTrigger)target;

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(Application.isPlaying == false))
        {
            if (GUILayout.Button("Play Subtitles (Debug)"))
            {
                SubtitlesSystem.SubtitlesEnabled = true;
                trigger.PlaySubtitles();
            }
        }
    }
}
#endif
