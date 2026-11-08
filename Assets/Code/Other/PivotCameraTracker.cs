using System;
using UnityEngine;

/// <summary>Local axis of the pivot that should point at the target.</summary>
public enum PivotAimAxis
{
    /// <summary>Pick the pivot axis that points along its parent's forward.</summary>
    Auto,
    Forward,
    Back,
    Up,
    Down,
    Right,
    Left
}

/// <summary>
/// Smoothly rotates a pivot so the camera's forward axis looks at the player
/// while the player is inside a trigger volume.
///
/// The object is never moved: only the pivot's local rotation changes. Yaw and
/// pitch are clamped relative to the aim axis's default (rest) orientation, so
/// the camera can only turn inside the configured limits.
///
/// If Camera Transform is left empty, the first Camera found under the pivot is
/// used automatically. This compensates for a camera that is rotated relative
/// to its pivot, so the camera's view aims at the player instead of the pivot's
/// forward axis.
///
/// If no Camera is found, the pivot's Aim Axis is aimed at the player instead.
/// Auto picks the pivot axis that points along its parent's forward, which
/// matches a Z-up camera model whose lens points along local -Y.
///
/// The pivot's rotation at startup is the default (rest) orientation.
/// Default Yaw / Default Tilt offsets are applied on top. The camera rests at
/// that orientation and returns to it when the player leaves the trigger.
///
/// The rotation math is skipped completely while the player is outside the
/// trigger (and while the camera is not returning to its default rotation).
///
/// Setup A - component on the trigger volume:
///   Add this component to the trigger volume, assign "Pivot" to the transform
///   that should rotate, and make sure the trigger volume has a Collider with
///   "Is Trigger" enabled.
///
/// Setup B - component on the camera/pivot:
///   Add this component to the camera (or its pivot) and give that object a
///   trigger Collider. Leave "Pivot" empty to rotate this transform.
///
/// Setup C - external trigger:
///   Use the existing Trigger component on a trigger volume and call
///   BeginTracking() / StopTracking() from its UnityEvents. When BeginTracking()
///   is called without a target, the object with the Player tag is found once.
/// </summary>
[DisallowMultipleComponent]
public class PivotCameraTracker : MonoBehaviour
{
    // ========================================================================
    // REFERENCES
    // ========================================================================

    [Header("References")]

    [Tooltip(
        "Transform that rotates. Leave empty to rotate this transform.\n\n" +
        "Place the pivot at the camera's rotation centre. Its Aim Axis (or a " +
        "Camera below it) is aimed at the player."
    )]
    [SerializeField] private Transform pivot;

    [Tooltip(
        "Camera whose forward axis should aim at the target. Leave empty to use " +
        "the first Camera below the pivot.\n\n" +
        "A Camera on the pivot itself is ignored so the pivot's Aim Axis is used. " +
        "Assign it here to force camera-forward aiming instead."
    )]
    [SerializeField] private Transform cameraTransform;

    [Tooltip(
        "Optional explicit target. When empty, the object with the Player tag " +
        "is used."
    )]
    [SerializeField] private Transform target;

    [Tooltip("Tag used to recognise the player inside the trigger.")]
    [SerializeField] private string playerTag = "Player";

    // ========================================================================
    // AIM
    // ========================================================================

    [Header("Aim")]

    [Tooltip("Aim at the target's collider centre instead of its pivot.")]
    [SerializeField] private bool useColliderCenter = true;

    [Tooltip(
        "World-space offset added to the aim position. Raise it to aim at the " +
        "player's chest or head instead of their centre."
    )]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 0.5f, 0f);

    [Tooltip("Maximum horizontal rotation from the default orientation, in degrees.")]
    [SerializeField, Min(0f)] private float maxYaw = 80f;

    [Tooltip("Maximum vertical rotation from the default orientation, in degrees.")]
    [SerializeField, Min(0f)] private float maxPitch = 60f;

    [Tooltip(
        "Which local axis of the pivot should point at the target.\n\n" +
        "Auto uses a Camera below the pivot when available; otherwise it picks " +
        "the pivot axis that points along its parent's forward (for example a " +
        "Z-up model whose lens points along local -Y).\n\n" +
        "An explicit axis always aims that pivot axis, even when a Camera is present."
    )]
    [SerializeField] private PivotAimAxis aimAxis = PivotAimAxis.Auto;

    // ========================================================================
    // DEFAULT ROTATION OFFSET
    // ========================================================================

    [Header("Default Rotation Offset")]

    [Tooltip(
        "Yaw offset applied to the pivot's default (rest) rotation, in degrees.\n\n" +
        "The tracking limits are measured from this offset orientation, and the " +
        "camera returns to it when the player leaves."
    )]
    [SerializeField] private float defaultYawOffset = 0f;

    [Tooltip(
        "Tilt (pitch) offset applied to the default (rest) rotation, in degrees.\n\n" +
        "The tracking limits are measured from this offset orientation, and the " +
        "camera returns to it when the player leaves."
    )]
    [SerializeField] private float defaultTiltOffset = 0f;

    // ========================================================================
    // SMOOTHING
    // ========================================================================

    [Header("Smoothing")]

    [Tooltip("How quickly the camera turns toward the player. Higher values are snappier.")]
    [SerializeField, Min(0.01f)] private float trackingSharpness = 8f;

    [Tooltip("How quickly the camera returns to its default rotation after the player leaves.")]
    [SerializeField, Min(0.01f)] private float returnSharpness = 3f;

    [Tooltip("Return to the default (offset) rotation when the player leaves the trigger.")]
    [SerializeField] private bool returnToDefaultRotation = true;

    // ========================================================================
    // RUNTIME STATE
    // ========================================================================

    private Quaternion pivotStartLocalRotation;
    private Quaternion defaultLocalRotation;
    private Quaternion cameraLocalRotation = Quaternion.identity;
    private Quaternion aimAxisRotation = Quaternion.identity;
    private Transform pivotTransform;
    private Transform pivotParent;
    private Collider targetCollider;
    private bool hasStartRotation;
    private bool hasCameraTransform;

    private bool isTracking;
    private bool isReturning;
    private int playerCollidersInside;

    /// <summary>True while the player is inside the trigger and being tracked.</summary>
    public bool IsTracking => isTracking;

    // ========================================================================
    // LIFECYCLE
    // ========================================================================

    private void Awake()
    {
        CacheStartRotation();
    }

    private void OnValidate()
    {
        // Keep the inspector settings live while tuning in play mode.
        if (!hasStartRotation)
            return;

        CacheCameraRotation();
        RefreshDefaultRotation();
    }

    private void LateUpdate()
    {
        // Nothing to do while the player is outside and the camera is idle.
        if (!isTracking && !isReturning)
            return;

        if (!hasStartRotation)
            CacheStartRotation();

        if (pivotTransform == null)
        {
            // The pivot was destroyed. Stop doing any work.
            isTracking = false;
            isReturning = false;
            return;
        }

        if (isTracking)
        {
            if (target == null)
            {
                // The target was destroyed while inside the trigger. Clear the
                // collider count so a newly spawned player can be tracked.
                isTracking = false;
                isReturning = returnToDefaultRotation;
                playerCollidersInside = 0;
                targetCollider = null;
                return;
            }

            Vector3 aimPosition = useColliderCenter && targetCollider != null
                ? targetCollider.bounds.center
                : target.position;

            Quaternion desiredLocalRotation =
                GetClampedLocalRotation(aimPosition + targetOffset);

            float t = 1f - Mathf.Exp(-trackingSharpness * Time.deltaTime);
            pivotTransform.localRotation = Quaternion.Slerp(
                pivotTransform.localRotation,
                desiredLocalRotation,
                t
            );
            return;
        }

        // Return smoothly to the default (offset) rotation.
        float returnT = 1f - Mathf.Exp(-returnSharpness * Time.deltaTime);
        pivotTransform.localRotation = Quaternion.Slerp(
            pivotTransform.localRotation,
            defaultLocalRotation,
            returnT
        );

        if (Quaternion.Angle(pivotTransform.localRotation, defaultLocalRotation) <= 0.05f)
        {
            pivotTransform.localRotation = defaultLocalRotation;
            isReturning = false;
        }
    }

    // ========================================================================
    // TRIGGER CALLBACKS
    // ========================================================================

    private void OnTriggerEnter(Collider other)
    {
        Transform playerTransform = FindPlayerTransform(other);
        if (playerTransform == null)
            return;

        // The player may have more than one collider. Keep tracking until the
        // last one leaves the trigger.
        playerCollidersInside++;

        if (!isTracking || target == null)
            BeginTracking(playerTransform);
    }

    private void OnTriggerExit(Collider other)
    {
        if (FindPlayerTransform(other) == null)
            return;

        playerCollidersInside = Mathf.Max(0, playerCollidersInside - 1);

        if (playerCollidersInside == 0)
            StopTracking();
    }

    // ========================================================================
    // PUBLIC API (for the existing Trigger component / UnityEvents)
    // ========================================================================

    /// <summary>
    /// Starts tracking. The player is found by tag if no target is assigned.
    /// </summary>
    public void BeginTracking()
    {
        BeginTracking(null);
    }

    /// <summary>
    /// Starts tracking the supplied target.
    /// </summary>
    public void BeginTracking(Transform newTarget)
    {
        bool targetChanged = false;

        if (newTarget != null && (!isTracking || target == null))
        {
            target = newTarget;
            targetChanged = true;
        }

        if (target == null)
        {
            target = ResolveTarget();
            if (target != null)
                targetChanged = true;
        }

        if (target == null)
            return;

        if (targetChanged || (useColliderCenter && targetCollider == null))
        {
            targetCollider = useColliderCenter
                ? target.GetComponentInChildren<Collider>()
                : null;
        }

        // Allows the component to start disabled and be enabled by an external
        // Trigger event when the player enters.
        enabled = true;

        isTracking = true;
        isReturning = false;
    }

    /// <summary>
    /// Stops tracking. The camera returns to its default rotation if enabled.
    /// </summary>
    public void StopTracking()
    {
        isTracking = false;
        isReturning = returnToDefaultRotation;
    }

    /// <summary>
    /// Captures the pivot's current rotation as the new default base.
    /// Default Yaw / Default Tilt offsets are applied on top of it.
    /// </summary>
    [ContextMenu("Recapture Start Rotation")]
    public void RecaptureStartRotation()
    {
        CacheStartRotation();
    }

    // ========================================================================
    // HELPERS
    // ========================================================================

    private void CacheStartRotation()
    {
        pivotTransform = pivot != null ? pivot : transform;
        pivotParent = pivotTransform.parent;
        pivotStartLocalRotation = pivotTransform.localRotation;
        CacheCameraRotation();
        RefreshDefaultRotation();
        hasStartRotation = true;
    }

    private void CacheCameraRotation()
    {
        // An explicit aim axis always wins. This lets the user force the model's
        // lens axis even when a Camera component sits on the pivot itself.
        if (aimAxis != PivotAimAxis.Auto)
        {
            hasCameraTransform = false;
            cameraLocalRotation = Quaternion.identity;
            aimAxisRotation = GetAimAxisRotation(aimAxis);
            return;
        }

        Transform resolvedCamera = ResolveCameraTransform(pivotTransform);
        hasCameraTransform = resolvedCamera != null;

        if (!hasCameraTransform)
        {
            // No camera to compensate for: aim the pivot's chosen local axis.
            // Use the captured default rotation so Auto does not flip axes while
            // the pivot is turning.
            cameraLocalRotation = Quaternion.identity;
            aimAxisRotation = ResolveAimAxisRotation(pivotTransform, pivotStartLocalRotation);
            return;
        }

        if (resolvedCamera != pivotTransform && !resolvedCamera.IsChildOf(pivotTransform))
        {
            Debug.LogWarning(
                "PivotCameraTracker: the camera is not a child of the pivot, so " +
                "rotating the pivot will not rotate the camera. Use the camera's " +
                "parent as the pivot instead.",
                this
            );
        }

        cameraLocalRotation =
            Quaternion.Inverse(pivotTransform.rotation) * resolvedCamera.rotation;
        aimAxisRotation = Quaternion.identity;
    }

    private Transform ResolveCameraTransform(Transform pivotTransform)
    {
        if (cameraTransform != null)
            return cameraTransform;

        // Ignore a Camera on the pivot itself: its forward is usually the
        // pivot's +Z, which may be the model's top instead of its lens. A
        // Camera below the pivot is still used for forward compensation.
        Camera[] cameras = pivotTransform.GetComponentsInChildren<Camera>(true);
        foreach (Camera cameraComponent in cameras)
        {
            if (cameraComponent.transform != pivotTransform)
                return cameraComponent.transform;
        }

        return null;
    }

    private Quaternion ResolveAimAxisRotation(
        Transform pivotTransform,
        Quaternion pivotLocalRotation
    )
    {
        if (aimAxis != PivotAimAxis.Auto)
            return GetAimAxisRotation(aimAxis);

        Transform parent = pivotTransform.parent;
        Quaternion parentWorld = parent != null ? parent.rotation : Quaternion.identity;
        Vector3 parentForward = parent != null ? parent.forward : Vector3.forward;
        Quaternion pivotWorld = parentWorld * pivotLocalRotation;

        PivotAimAxis bestAxis = PivotAimAxis.Forward;
        float bestDot = float.NegativeInfinity;

        foreach (PivotAimAxis axis in Enum.GetValues(typeof(PivotAimAxis)))
        {
            if (axis == PivotAimAxis.Auto)
                continue;

            float dot = Vector3.Dot(
                pivotWorld * GetAimAxisVector(axis),
                parentForward
            );

            if (dot > bestDot)
            {
                bestDot = dot;
                bestAxis = axis;
            }
        }

        return GetAimAxisRotation(bestAxis);
    }

    private static Quaternion GetAimAxisRotation(PivotAimAxis axis)
    {
        switch (axis)
        {
            case PivotAimAxis.Back:
                return Quaternion.Euler(0f, 180f, 0f);
            case PivotAimAxis.Up:
                return Quaternion.Euler(-90f, 0f, 0f);
            case PivotAimAxis.Down:
                return Quaternion.Euler(90f, 0f, 0f);
            case PivotAimAxis.Right:
                return Quaternion.Euler(0f, 90f, 0f);
            case PivotAimAxis.Left:
                return Quaternion.Euler(0f, -90f, 0f);
            default:
                return Quaternion.identity;
        }
    }

    private static Vector3 GetAimAxisVector(PivotAimAxis axis)
    {
        switch (axis)
        {
            case PivotAimAxis.Back:
                return Vector3.back;
            case PivotAimAxis.Up:
                return Vector3.up;
            case PivotAimAxis.Down:
                return Vector3.down;
            case PivotAimAxis.Right:
                return Vector3.right;
            case PivotAimAxis.Left:
                return Vector3.left;
            default:
                return Vector3.forward;
        }
    }

    private void RefreshDefaultRotation()
    {
        // Apply the yaw/tilt offsets in the aim frame (the camera's forward or
        // the pivot's chosen axis), then convert back to the pivot's local
        // rotation. This keeps yaw horizontal and tilt vertical even when the
        // pivot itself has a rotated local orientation (for example camera2).
        defaultLocalRotation =
            pivotStartLocalRotation *
            cameraLocalRotation *
            aimAxisRotation *
            Quaternion.Euler(defaultTiltOffset, defaultYawOffset, 0f) *
            Quaternion.Inverse(aimAxisRotation) *
            Quaternion.Inverse(cameraLocalRotation);
    }

    private Transform ResolveTarget()
    {
        if (target != null)
            return target;

        GameObject playerObject = GameObject.FindWithTag(playerTag);
        return playerObject != null ? playerObject.transform : null;
    }

    /// <summary>
    /// Returns the rotation the pivot needs to aim at the target while staying
    /// inside the yaw/pitch limits relative to the default (offset) orientation.
    /// </summary>
    private Quaternion GetClampedLocalRotation(Vector3 targetPosition)
    {
        Quaternion defaultWorldRotation =
            (pivotParent != null ? pivotParent.rotation : Quaternion.identity) *
            defaultLocalRotation;

        // Aim using the camera's forward axis when one exists, otherwise the
        // pivot's chosen local axis (Auto matches a camera model's lens axis).
        Quaternion aimDefaultWorldRotation =
            defaultWorldRotation * cameraLocalRotation * aimAxisRotation;

        Vector3 toTarget = targetPosition - pivotTransform.position;
        Vector3 localDirection = Quaternion.Inverse(aimDefaultWorldRotation) * toTarget;

        if (localDirection.sqrMagnitude < 0.000001f)
            return defaultLocalRotation;

        float yaw = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
        float flatDistance = Mathf.Sqrt(
            localDirection.x * localDirection.x +
            localDirection.z * localDirection.z
        );
        float pitch = -Mathf.Atan2(localDirection.y, flatDistance) * Mathf.Rad2Deg;

        yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
        pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);

        // Rotate around the aim frame, then compensate for the camera's local
        // rotation and the pivot's chosen aim axis.
        return defaultLocalRotation *
               cameraLocalRotation *
               aimAxisRotation *
               Quaternion.Euler(pitch, yaw, 0f) *
               Quaternion.Inverse(aimAxisRotation) *
               Quaternion.Inverse(cameraLocalRotation);
    }

    private Transform FindPlayerTransform(Collider other)
    {
        if (other.CompareTag(playerTag))
            return other.transform;

        Transform root = other.transform.root;
        if (root.CompareTag(playerTag))
            return root;

        // Cover a tagged parent between the collider and the root.
        Transform current = other.transform.parent;
        while (current != null)
        {
            if (current.CompareTag(playerTag))
                return current;

            current = current.parent;
        }

        return null;
    }

    // ========================================================================
    // GIZMOS
    // ========================================================================

    private void OnDrawGizmosSelected()
    {
        Transform gizmoPivot = pivot != null ? pivot : transform;
        if (gizmoPivot == null)
            return;

        Quaternion gizmoCameraLocalRotation;
        Quaternion gizmoAimAxisRotation;

        if (Application.isPlaying && hasStartRotation)
        {
            gizmoCameraLocalRotation = cameraLocalRotation;
            gizmoAimAxisRotation = aimAxisRotation;
        }
        else if (aimAxis != PivotAimAxis.Auto)
        {
            gizmoCameraLocalRotation = Quaternion.identity;
            gizmoAimAxisRotation = GetAimAxisRotation(aimAxis);
        }
        else
        {
            Transform resolvedCamera = ResolveCameraTransform(gizmoPivot);

            if (resolvedCamera != null)
            {
                gizmoCameraLocalRotation =
                    Quaternion.Inverse(gizmoPivot.rotation) * resolvedCamera.rotation;
                gizmoAimAxisRotation = Quaternion.identity;
            }
            else
            {
                gizmoCameraLocalRotation = Quaternion.identity;
                gizmoAimAxisRotation = ResolveAimAxisRotation(
                    gizmoPivot,
                    gizmoPivot.localRotation
                );
            }
        }

        Quaternion parentWorld =
            gizmoPivot.parent != null ? gizmoPivot.parent.rotation : Quaternion.identity;

        Quaternion defaultWorldRotation;

        if (Application.isPlaying && hasStartRotation)
        {
            defaultWorldRotation = parentWorld * defaultLocalRotation;
        }
        else
        {
            // Edit-mode preview of the default offset.
            Quaternion previewDefaultLocalRotation =
                gizmoPivot.localRotation *
                gizmoCameraLocalRotation *
                gizmoAimAxisRotation *
                Quaternion.Euler(defaultTiltOffset, defaultYawOffset, 0f) *
                Quaternion.Inverse(gizmoAimAxisRotation) *
                Quaternion.Inverse(gizmoCameraLocalRotation);

            defaultWorldRotation = parentWorld * previewDefaultLocalRotation;
        }

        Quaternion aimDefaultWorldRotation =
            defaultWorldRotation * gizmoCameraLocalRotation * gizmoAimAxisRotation;

        const float rayLength = 3f;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(gizmoPivot.position, 0.1f);
        Gizmos.DrawRay(gizmoPivot.position, aimDefaultWorldRotation * Vector3.forward * rayLength);

        Gizmos.color = new Color(1f, 0.6f, 0f, 0.7f);
        Gizmos.DrawRay(
            gizmoPivot.position,
            aimDefaultWorldRotation * Quaternion.Euler(0f, -maxYaw, 0f) * Vector3.forward * rayLength
        );
        Gizmos.DrawRay(
            gizmoPivot.position,
            aimDefaultWorldRotation * Quaternion.Euler(0f, maxYaw, 0f) * Vector3.forward * rayLength
        );
        Gizmos.DrawRay(
            gizmoPivot.position,
            aimDefaultWorldRotation * Quaternion.Euler(-maxPitch, 0f, 0f) * Vector3.forward * rayLength
        );
        Gizmos.DrawRay(
            gizmoPivot.position,
            aimDefaultWorldRotation * Quaternion.Euler(maxPitch, 0f, 0f) * Vector3.forward * rayLength
        );
    }
}
