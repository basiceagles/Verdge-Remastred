#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives every newly created or spawned ProBuilder mesh a default Auto UV
/// scale of 0.125 on both axes (the "8" preset in the ProBuilder UV editor).
///
/// Objects that already exist when this script loads are left untouched.
/// The scale is re-applied whenever ProBuilder rebuilds a tracked shape
/// (resize, change shape, reset shape, ...) and when new faces appear, so the
/// mesh keeps the default without breaking the ProBuilder shape editor.
///
/// Use Tools > ProBuilder > Default New Mesh UV Scale to toggle it.
/// </summary>
[InitializeOnLoad]
static class ProBuilderDefaultUvScale
{
    const float k_UvScaleX = 0.125f;
    const float k_UvScaleY = 0.125f;

    const string k_EnabledPrefKey = "ProBuilderDefaultUvScale.Enabled";
    const string k_TrackedSessionKey = "ProBuilderDefaultUvScale.Tracked";
    const string k_MenuPath = "Tools/ProBuilder/Default New Mesh UV Scale (0.125)";

    static bool s_Enabled;
    static bool s_PendingSweep;
    static bool s_PendingBaseline;
    static bool s_Sweeping;

    // Meshes that existed when the script loaded, or that we have already seen.
    static readonly HashSet<int> s_Known = new HashSet<int>();
    // Meshes created while the feature was enabled; these keep the 0.125 scale.
    static readonly HashSet<int> s_Tracked = new HashSet<int>();
    static readonly List<ProBuilderMesh> s_Meshes = new List<ProBuilderMesh>();
    static string s_LastPersistedTrackedIds = string.Empty;

    static ProBuilderDefaultUvScale()
    {
        s_Enabled = EditorPrefs.GetBool(k_EnabledPrefKey, true);
        LoadTrackedIds();

        ObjectChangeEvents.changesPublished += OnChangesPublished;
        EditorApplication.hierarchyChanged += OnHierarchyChanged;
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        PrefabStage.prefabStageOpened += OnPrefabStageOpened;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        s_PendingBaseline = true;
        QueueSweep();
    }

    #region Events

    static void OnChangesPublished(ref ObjectChangeEventStream stream) => QueueSweep();
    static void OnHierarchyChanged() => QueueSweep();
    static void OnUndoRedo() => QueueSweep();

    static void OnSceneOpened(Scene scene, OpenSceneMode mode) => QueueSweep(true);
    static void OnPrefabStageOpened(PrefabStage stage) => QueueSweep(true);

    static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            QueueSweep(true);
    }

    #endregion

    #region Menu

    [MenuItem(k_MenuPath, false, 100)]
    static void ToggleEnabled()
    {
        s_Enabled = !s_Enabled;
        EditorPrefs.SetBool(k_EnabledPrefKey, s_Enabled);
        Menu.SetChecked(k_MenuPath, s_Enabled);
    }

    [MenuItem(k_MenuPath, true)]
    static bool ToggleEnabledValidate()
    {
        Menu.SetChecked(k_MenuPath, s_Enabled);
        return true;
    }

    #endregion

    #region Sweep

    static void QueueSweep(bool baseline = false)
    {
        if (baseline)
            s_PendingBaseline = true;

        if (s_PendingSweep)
            return;

        s_PendingSweep = true;
        EditorApplication.delayCall += RunSweep;
    }

    static void RunSweep()
    {
        s_PendingSweep = false;

        if (s_Sweeping)
        {
            QueueSweep();
            return;
        }

        // Only editor-created objects are in scope, not objects spawned at runtime.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        s_Sweeping = true;
        try
        {
            CollectMeshes(s_Meshes);

            if (s_PendingBaseline)
            {
                s_PendingBaseline = false;
                for (int i = 0; i < s_Meshes.Count; i++)
                    s_Known.Add(s_Meshes[i].GetInstanceID());
            }

            bool changed = false;
            var currentIds = new HashSet<int>();

            for (int i = 0; i < s_Meshes.Count; i++)
            {
                var mesh = s_Meshes[i];
                if (mesh == null)
                    continue;

                int id = mesh.GetInstanceID();
                currentIds.Add(id);

                bool isNew = !s_Known.Contains(id);
                s_Known.Add(id);

                if (!s_Enabled)
                    continue;

                if (isNew)
                    s_Tracked.Add(id);

                if (s_Tracked.Contains(id))
                    changed |= ApplyDefaultScale(mesh);
            }

            // Forget meshes that no longer exist. This also makes sure an
            // instance ID that gets reused later is treated as a new object.
            s_Known.IntersectWith(currentIds);
            s_Tracked.IntersectWith(currentIds);

            PersistTrackedIds();

            if (changed)
                SceneView.RepaintAll();
        }
        finally
        {
            s_Sweeping = false;
        }
    }

    static void CollectMeshes(List<ProBuilderMesh> results)
    {
        results.Clear();

        var found = Object.FindObjectsByType<ProBuilderMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            if (IsEditableSceneMesh(found[i]))
                results.Add(found[i]);
        }

        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.prefabContentsRoot != null)
        {
            var stageMeshes = stage.prefabContentsRoot.GetComponentsInChildren<ProBuilderMesh>(true);
            for (int i = 0; i < stageMeshes.Length; i++)
            {
                if (IsEditableSceneMesh(stageMeshes[i]) && !results.Contains(stageMeshes[i]))
                    results.Add(stageMeshes[i]);
            }
        }
    }

    static bool IsEditableSceneMesh(ProBuilderMesh mesh)
    {
        if (mesh == null)
            return false;

        var go = mesh.gameObject;
        if (go == null)
            return false;

        // Ignore preview / temporary objects created by ProBuilder tools.
        if ((mesh.hideFlags & HideFlags.DontSave) != 0 || (go.hideFlags & HideFlags.DontSave) != 0)
            return false;

        if (!go.scene.IsValid() || EditorUtility.IsPersistent(go))
            return false;

        return true;
    }

    #endregion

    #region UV scale

    static bool ApplyDefaultScale(ProBuilderMesh mesh)
    {
        if (mesh == null || mesh.faceCount == 0)
            return false;

        var faces = mesh.faces;
        bool needsUpdate = false;

        for (int i = 0; i < faces.Count; i++)
        {
            var face = faces[i];
            if (face == null || face.manualUV)
                continue; // Leave manually unwrapped faces alone.

            if (!IsTargetScale(face.uv.scale))
            {
                needsUpdate = true;
                break;
            }
        }

        if (!needsUpdate)
            return false;

        var shape = FindShapeComponent(mesh);
        int oldMeshVersion = GetSerializedInt(mesh, "m_VersionIndex");
        bool shapeWasEditable =
            shape == null || GetSerializedInt(shape, "m_UnmodifiedMeshVersion") == oldMeshVersion;

        RecordUndo(mesh, "Set Default UV Scale");
        if (shape != null && shapeWasEditable)
            Undo.RecordObject(shape, "Set Default UV Scale");

        for (int i = 0; i < faces.Count; i++)
        {
            var face = faces[i];
            if (face == null || face.manualUV)
                continue;

            var uv = face.uv;
            uv.scale = new Vector2(k_UvScaleX, k_UvScaleY);
            face.uv = uv;
        }

        mesh.RefreshUV(faces);

        // RefreshUV bumps the mesh version. Keep the shape component in sync,
        // otherwise ProBuilder thinks the shape was manually modified and
        // disables its shape editor.
        if (shape != null && shapeWasEditable)
            SetSerializedInt(shape, "m_UnmodifiedMeshVersion", GetSerializedInt(mesh, "m_VersionIndex"));

        EditorUtility.SetDirty(mesh);

        if (PrefabUtility.IsPartOfPrefabInstance(mesh))
            PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);

        return true;
    }

    static bool IsTargetScale(Vector2 scale)
    {
        return Mathf.Approximately(scale.x, k_UvScaleX) && Mathf.Approximately(scale.y, k_UvScaleY);
    }

    static Component FindShapeComponent(ProBuilderMesh mesh)
    {
        var components = mesh.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            var component = components[i];
            if (component != null && component.GetType().Name == "ProBuilderShape")
                return component;
        }

        return null;
    }

    static void RecordUndo(ProBuilderMesh mesh, string name)
    {
        if (mesh.vertexCount > 256)
            Undo.RegisterCompleteObjectUndo(mesh, name);
        else
            Undo.RecordObject(mesh, name);
    }

    static int GetSerializedInt(Object target, string propertyName)
    {
        if (target == null)
            return -1;

        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(propertyName);
        return property != null ? property.intValue : -1;
    }

    static void SetSerializedInt(Object target, string propertyName, int value)
    {
        if (target == null)
            return;

        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(propertyName);
        if (property == null)
            return;

        property.intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    #endregion

    #region Persistence

    static void LoadTrackedIds()
    {
        string data = SessionState.GetString(k_TrackedSessionKey, string.Empty);
        s_LastPersistedTrackedIds = data;
        if (string.IsNullOrEmpty(data))
            return;

        var parts = data.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            if (int.TryParse(parts[i], out int id))
                s_Tracked.Add(id);
        }
    }

    static void PersistTrackedIds()
    {
        string data = string.Join(",", s_Tracked);
        if (data == s_LastPersistedTrackedIds)
            return;

        s_LastPersistedTrackedIds = data;
        SessionState.SetString(k_TrackedSessionKey, data);
    }

    #endregion
}
#endif
