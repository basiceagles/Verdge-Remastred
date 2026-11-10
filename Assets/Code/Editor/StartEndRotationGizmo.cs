#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Editor-only gizmo that draws a line from every object named "Start" or "End"
/// along its local forward axis. The line shows which way the point is rotated,
/// which is what the level generator uses to connect rooms.
///
/// No component needs to be attached. The lines are drawn automatically for
/// Start/End points in the open scene and in the prefab stage.
/// Use Tools > Level Generator > Start-End Rotation Gizmo to toggle it.
/// </summary>
[InitializeOnLoad]
static class StartEndRotationGizmo
{
    const string StartName = "Start";
    const string EndName = "End";
    const string EnabledKey = "StartEndRotationGizmo.Enabled";
    const string MenuPath = "Tools/Level Generator/Start-End Rotation Gizmo";

    const float LineLength = 2.5f;
    const double RefreshInterval = 0.25;

    static readonly Color StartColor = new Color(0.2f, 1f, 0.45f);
    static readonly Color EndColor = new Color(1f, 0.55f, 0.1f);
    static readonly List<Transform> s_Points = new List<Transform>();

    static double s_NextRefreshTime;

    static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledKey, true);
        set => EditorPrefs.SetBool(EnabledKey, value);
    }

    static StartEndRotationGizmo()
    {
        SceneView.duringSceneGui += OnSceneGui;
    }

    [MenuItem(MenuPath, false, 100)]
    static void ToggleEnabled()
    {
        Enabled = !Enabled;
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleEnabledValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void OnSceneGui(SceneView sceneView)
    {
        if (!Enabled)
        {
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (now >= s_NextRefreshTime)
        {
            s_NextRefreshTime = now + RefreshInterval;
            RefreshPoints();
        }

        Color previousColor = Handles.color;
        CompareFunction previousZTest = Handles.zTest;
        Handles.zTest = CompareFunction.Always;
        try
        {
            for (int i = 0; i < s_Points.Count; i++)
            {
                Transform point = s_Points[i];
                if (point == null)
                {
                    continue;
                }

                Handles.color = IsStart(point) ? StartColor : EndColor;
                Vector3 origin = point.position;
                Handles.DrawLine(origin, origin + point.forward * LineLength);
            }
        }
        finally
        {
            Handles.color = previousColor;
            Handles.zTest = previousZTest;
        }
    }

    static void RefreshPoints()
    {
        s_Points.Clear();

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.prefabContentsRoot != null)
        {
            AddPoints(stage.prefabContentsRoot.GetComponentsInChildren<Transform>(true));
            return;
        }

        AddPoints(UnityEngine.Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None));
    }

    static void AddPoints(Transform[] transforms)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform point = transforms[i];
            if (point != null && (IsStart(point) || IsEnd(point)))
            {
                s_Points.Add(point);
            }
        }
    }

    static bool IsStart(Transform point)
    {
        return string.Equals(point.name, StartName, StringComparison.OrdinalIgnoreCase);
    }

    static bool IsEnd(Transform point)
    {
        return string.Equals(point.name, EndName, StringComparison.OrdinalIgnoreCase);
    }
}
#endif
