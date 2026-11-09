#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps primitive colliders fitted to the bounds of ProBuilder shapes.
///
/// Every time a shape is resized or rebuilt (inspector size field, Edit Shape
/// tool, shape change, undo/redo, ...) its Box, Sphere, Capsule and Wheel
/// colliders are resized and recentered to match the new mesh bounds.
///
/// Objects that already exist when this script loads are left untouched until
/// they are edited. MeshColliders are ignored; they reference the generated
/// mesh directly and do not need a size.
///
/// Use Tools > ProBuilder > Auto-Update Colliders On Shape Resize to toggle it,
/// or Tools > ProBuilder > Update Colliders On Selected Objects to fit the
/// colliders of the current selection once.
/// </summary>
[InitializeOnLoad]
static class ProBuilderColliderSync
{
    // PhysX rejects zero-sized colliders, so never write less than this.
    const float k_MinColliderSize = 0.001f;

    const string k_EnabledPrefKey = "ProBuilderColliderSync.Enabled";
    const string k_MenuPath = "Tools/ProBuilder/Auto-Update Colliders On Shape Resize";
    const string k_SyncSelectionMenuPath = "Tools/ProBuilder/Update Colliders On Selected Objects";

    static bool s_Enabled;
    static bool s_PendingSweep;
    static bool s_PendingBaseline;
    static bool s_Sweeping;

    // Instance ID -> ProBuilderMesh.m_VersionIndex last seen.
    static readonly Dictionary<int, int> s_KnownVersions = new Dictionary<int, int>();
    static readonly List<ProBuilderMesh> s_Meshes = new List<ProBuilderMesh>();
    static readonly HashSet<int> s_CurrentIds = new HashSet<int>();
    static readonly List<int> s_StaleIds = new List<int>();

    static ProBuilderColliderSync()
    {
        s_Enabled = EditorPrefs.GetBool(k_EnabledPrefKey, true);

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

    [MenuItem(k_MenuPath, false, 101)]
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

    [MenuItem(k_SyncSelectionMenuPath, false, 102)]
    static void SyncSelected()
    {
        var selection = Selection.gameObjects;
        bool changed = false;

        for (int i = 0; i < selection.Length; i++)
        {
            var mesh = selection[i] != null ? selection[i].GetComponent<ProBuilderMesh>() : null;
            if (mesh != null)
                changed |= SyncColliders(mesh, true);
        }

        if (changed)
            SceneView.RepaintAll();
    }

    [MenuItem(k_SyncSelectionMenuPath, true)]
    static bool SyncSelectedValidate()
    {
        var selection = Selection.gameObjects;
        for (int i = 0; i < selection.Length; i++)
        {
            if (selection[i] != null && selection[i].GetComponent<ProBuilderMesh>() != null)
                return true;
        }

        return false;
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

        // Colliders are only refitted while editing, never while playing.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        s_Sweeping = true;
        try
        {
            CollectMeshes(s_Meshes);

            bool baseline = s_PendingBaseline;
            s_PendingBaseline = false;

            bool changed = false;
            s_CurrentIds.Clear();

            for (int i = 0; i < s_Meshes.Count; i++)
            {
                var mesh = s_Meshes[i];
                if (mesh == null)
                    continue;

                int id = mesh.GetInstanceID();
                s_CurrentIds.Add(id);

                int version = GetMeshVersion(mesh);
                bool known = s_KnownVersions.TryGetValue(id, out int lastVersion);

                if (!known)
                {
                    s_KnownVersions[id] = version;

                    // Objects that existed before the script loaded are left alone.
                    if (baseline || !s_Enabled)
                        continue;

                    // A shape that was just created only keeps the collider
                    // ProBuilder added if it still has its default values.
                    if (FindShapeComponent(mesh) != null && HasDefaultColliders(mesh))
                        changed |= SyncColliders(mesh);

                    continue;
                }

                if (version == lastVersion)
                    continue;

                s_KnownVersions[id] = version;

                // Resizing or rebuilding a shape changes the mesh version.
                if (s_Enabled && FindShapeComponent(mesh) != null)
                    changed |= SyncColliders(mesh);
            }

            RemoveStaleMeshes();

            if (changed)
                SceneView.RepaintAll();
        }
        finally
        {
            s_Sweeping = false;
        }
    }

    static void RemoveStaleMeshes()
    {
        if (s_KnownVersions.Count == 0)
            return;

        s_StaleIds.Clear();
        foreach (var pair in s_KnownVersions)
        {
            if (!s_CurrentIds.Contains(pair.Key))
                s_StaleIds.Add(pair.Key);
        }

        for (int i = 0; i < s_StaleIds.Count; i++)
            s_KnownVersions.Remove(s_StaleIds[i]);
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

    #region Colliders

    static bool SyncColliders(ProBuilderMesh mesh, bool recordUndo = false)
    {
        if (mesh == null)
            return false;

        var filter = mesh.GetComponent<MeshFilter>();
        var umesh = filter != null ? filter.sharedMesh : null;
        if (umesh == null || umesh.vertexCount == 0)
            return false;

        var colliders = mesh.GetComponents<Collider>();
        if (colliders.Length == 0)
            return false;

        // Make sure the bounds reflect the geometry that was just built.
        umesh.RecalculateBounds();
        var bounds = umesh.bounds;
        var center = bounds.center;

        bool modified = false;

        for (int i = 0; i < colliders.Length; i++)
        {
            var collider = colliders[i];
            if (collider == null)
                continue;

            bool changed = false;

            if (collider is BoxCollider box)
            {
                var size = ClampSize(bounds.size);
                if (!Approximately(box.center, center) || !Approximately(box.size, size))
                {
                    box.center = center;
                    box.size = size;
                    changed = true;
                }
            }
            else if (collider is SphereCollider sphere)
            {
                float radius = Mathf.Max(LargestExtent(bounds), k_MinColliderSize);
                if (!Approximately(sphere.center, center) || !Mathf.Approximately(sphere.radius, radius))
                {
                    sphere.center = center;
                    sphere.radius = radius;
                    changed = true;
                }
            }
            else if (collider is CapsuleCollider capsule)
            {
                GetCapsuleSize(bounds, capsule.direction, out float radius, out float height);
                if (!Approximately(capsule.center, center)
                    || !Mathf.Approximately(capsule.radius, radius)
                    || !Mathf.Approximately(capsule.height, height))
                {
                    capsule.center = center;
                    capsule.radius = radius;
                    capsule.height = height;
                    changed = true;
                }
            }
            else if (collider is WheelCollider wheel)
            {
                float radius = Mathf.Max(LargestExtent(bounds), k_MinColliderSize);
                if (!Approximately(wheel.center, center) || !Mathf.Approximately(wheel.radius, radius))
                {
                    wheel.center = center;
                    wheel.radius = radius;
                    changed = true;
                }
            }

            if (!changed)
                continue;

            if (recordUndo)
                Undo.RecordObject(collider, "Fit Collider To Mesh");

            EditorUtility.SetDirty(collider);

            if (PrefabUtility.IsPartOfPrefabInstance(collider))
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);

            modified = true;
        }

        return modified;
    }

    static bool HasDefaultColliders(ProBuilderMesh mesh)
    {
        var colliders = mesh.GetComponents<Collider>();
        if (colliders.Length == 0)
            return false;

        for (int i = 0; i < colliders.Length; i++)
        {
            switch (colliders[i])
            {
                case BoxCollider box:
                    if (!Approximately(box.center, Vector3.zero) || !Approximately(box.size, Vector3.one))
                        return false;
                    break;

                case SphereCollider sphere:
                    if (!Approximately(sphere.center, Vector3.zero) || !Mathf.Approximately(sphere.radius, 0.5f))
                        return false;
                    break;

                case CapsuleCollider capsule:
                    if (!Approximately(capsule.center, Vector3.zero)
                        || !Mathf.Approximately(capsule.radius, 0.5f)
                        || !Mathf.Approximately(capsule.height, 2f))
                        return false;
                    break;

                case WheelCollider wheel:
                    if (!Approximately(wheel.center, Vector3.zero) || !Mathf.Approximately(wheel.radius, 0.5f))
                        return false;
                    break;

                case MeshCollider _:
                    // MeshColliders are not fitted and need no action.
                    break;

                default:
                    return false;
            }
        }

        return true;
    }

    static void GetCapsuleSize(Bounds bounds, int direction, out float radius, out float height)
    {
        var extents = bounds.extents;
        var size = bounds.size;

        switch (direction)
        {
            case 0: // X
                radius = Mathf.Max(extents.y, extents.z);
                height = size.x;
                break;

            case 2: // Z
                radius = Mathf.Max(extents.x, extents.y);
                height = size.z;
                break;

            default: // Y
                radius = Mathf.Max(extents.x, extents.z);
                height = size.y;
                break;
        }

        radius = Mathf.Max(radius, k_MinColliderSize);
        height = Mathf.Max(height, radius * 2f);
    }

    static Vector3 ClampSize(Vector3 size)
    {
        return new Vector3(
            Mathf.Max(size.x, k_MinColliderSize),
            Mathf.Max(size.y, k_MinColliderSize),
            Mathf.Max(size.z, k_MinColliderSize));
    }

    static float LargestExtent(Bounds bounds)
    {
        return Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
    }

    static bool Approximately(Vector3 a, Vector3 b)
    {
        return Mathf.Approximately(a.x, b.x)
            && Mathf.Approximately(a.y, b.y)
            && Mathf.Approximately(a.z, b.z);
    }

    #endregion

    #region ProBuilder helpers

    static int GetMeshVersion(ProBuilderMesh mesh)
    {
        // m_VersionIndex is incremented by ProBuilderMesh every time the mesh is
        // rebuilt, including when a ProBuilderShape is resized.
        var serialized = new SerializedObject(mesh);
        var property = serialized.FindProperty("m_VersionIndex");
        return property != null ? property.intValue : -1;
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

    #endregion
}
#endif
