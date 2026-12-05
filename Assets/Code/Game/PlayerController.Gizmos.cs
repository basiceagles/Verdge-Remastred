#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public partial class PlayerController
{
    [Header("Movement Gizmos")]
    [SerializeField] private bool drawCollisionGizmos = true;
    [SerializeField] private bool drawGroundGizmos = true;
    [SerializeField] private bool drawWallGizmos = true;
    [SerializeField] private bool drawVaultGizmos = true;

    [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
    private static void DrawPlayerGizmos(PlayerController player, GizmoType gizmoType)
    {
        player.DrawMovementGizmos();
    }

    private void DrawMovementGizmos()
    {
        CharacterController capsule = controller != null ? controller : GetComponent<CharacterController>();
        if (capsule == null)
        {
            return;
        }

        Color previousColor = Gizmos.color;
        Color previousHandleColor = Handles.color;
        CompareFunction previousDepthTest = Handles.zTest;
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.identity;
        Handles.zTest = CompareFunction.Always;
        try
        {
            if (drawCollisionGizmos)
            {
                DrawCollisionGizmos(capsule);
            }
            if (drawGroundGizmos)
            {
                DrawGroundGizmos(capsule);
            }
            if (drawWallGizmos)
            {
                DrawWallGizmos(capsule);
            }
            if (drawVaultGizmos && vaultEnabled && controller != null)
            {
                DrawVaultGizmos();
            }
        }
        finally
        {
            Gizmos.color = previousColor;
            Handles.color = previousHandleColor;
            Handles.zTest = previousDepthTest;
            Gizmos.matrix = previousMatrix;
        }
    }

    private void DrawCollisionGizmos(CharacterController capsule)
    {
        Vector3 scale = capsule.transform.lossyScale;
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float halfSegment = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * 0.5f - radius);
        Vector3 center = capsule.transform.TransformPoint(capsule.center);
        Vector3 offset = capsule.transform.up * halfSegment;
        SetGizmoColor(Color.white);
        DrawGizmoCapsule(center - offset, center + offset, radius);
        Handles.Label(center + Vector3.right * radius, $"CharacterController: R {radius:F2} м");

        CapsuleCollider extraCapsule = GetComponent<CapsuleCollider>();
        if (extraCapsule != null && extraCapsule.enabled)
        {
            int direction = extraCapsule.direction;
            Vector3 extraScale = extraCapsule.transform.lossyScale;
            float extraRadius = extraCapsule.radius * Mathf.Max(Mathf.Abs(extraScale[(direction + 1) % 3]),
                Mathf.Abs(extraScale[(direction + 2) % 3]));
            Vector3 axis = Vector3.zero;
            axis[direction] = 1f;
            Vector3 extraOffset = extraCapsule.transform.TransformDirection(axis) *
                Mathf.Max(0f, extraCapsule.height * Mathf.Abs(extraScale[direction]) * 0.5f - extraRadius);
            Vector3 extraCenter = extraCapsule.transform.TransformPoint(extraCapsule.center);
            SetGizmoColor(new Color(1f, 0.5f, 0f));
            DrawGizmoCapsule(extraCenter - extraOffset, extraCenter + extraOffset, extraRadius);
            Handles.Label(extraCenter - Vector3.right * extraRadius, $"CapsuleCollider: R {extraRadius:F2} м");
        }
    }

    private void DrawGroundGizmos(CharacterController capsule)
    {
        if (controller == null)
        {
            return;
        }
        // Exactly the probes CheckGround / CanStandUp use at runtime.
        GetGroundProbe(out Vector3 origin, out float radius, out float distance);
        LayerMask groundMask = groundLayer | slideLayer | rampLayer | wallLayer;
        SetGizmoColor(Color.green);
        DrawGizmoCapsule(origin, origin + Vector3.down * distance, radius);
        Handles.Label(origin + Vector3.right * radius,
            $"Земля: {groundCheckDistance:F2} м под ногами, R {radius:F2} м");
        if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore))
        {
            SetGizmoColor(Color.green);
            DrawGizmoSphere(origin + Vector3.down * hit.distance, radius);
            Gizmos.DrawSphere(hit.point, 0.025f);
            Handles.Label(hit.point, "Контакт земли: " + LayerMask.LayerToName(hit.collider.gameObject.layer));
        }

        GetRampRay(out Vector3 rampOrigin, out float rampDist);
        SetGizmoColor(new Color(0.5f, 1f, 0.5f));
        Handles.DrawLine(rampOrigin, rampOrigin + Vector3.down * rampDist);

        if (GetStandUpProbe(out Vector3 standOrigin, out float standRadius, out float standDist))
        {
            int mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer);
            bool blocked = Physics.SphereCast(standOrigin, standRadius, Vector3.up, out _, standDist, mask, QueryTriggerInteraction.Ignore);
            SetGizmoColor(blocked ? Color.red : Color.gray);
            DrawGizmoCapsule(standOrigin, standOrigin + Vector3.up * standDist, standRadius);
            Handles.Label(standOrigin + Vector3.up * standDist, blocked ? "Встать нельзя: потолок" : "Проверка вставания");
        }
    }

    private void DrawWallGizmos(CharacterController capsule)
    {
        if (controller == null)
        {
            return;
        }
        // Exactly the probes CheckForWalls / HandleWallRun use at runtime.
        Vector3 origin = transform.position;
        float probeRadius = WallProbeRadius;
        SetGizmoColor(Color.yellow);
        DrawGizmoSphere(origin, probeRadius);
        Handles.Label(origin + Vector3.back * probeRadius,
            $"Поиск стены: тело {BodyRadius:F2} + запас {wallCheckMargin:F2} м");

        Vector3 direction = -wallFaceNormal;
        Vector3 rayOrigin = origin;
        float distance = probeRadius + 0.05f;
        if (!wallRunning)
        {
            Collider nearestWall = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (Collider wall in Physics.OverlapSphere(origin, probeRadius, wallLayer, QueryTriggerInteraction.Ignore))
            {
                Vector3 toWall = SafeClosestPoint(wall, origin) - origin;
                if (Mathf.Abs(Vector3.Dot(toWall.normalized, Vector3.up)) >= 0.3f)
                {
                    continue;
                }
                if (toWall.sqrMagnitude < nearestDistance)
                {
                    nearestWall = wall;
                    nearestDistance = toWall.sqrMagnitude;
                }
            }
            direction = nearestWall != null ? (SafeClosestPoint(nearestWall, origin) - origin).normalized : Vector3.zero;
            rayOrigin = origin - direction * 0.1f;
            distance = probeRadius + 0.1f;
        }
        if (direction.sqrMagnitude > 0f)
        {
            Handles.DrawLine(rayOrigin, rayOrigin + direction * distance);
            if (Physics.Raycast(rayOrigin, direction, out RaycastHit hit, distance, wallLayer, QueryTriggerInteraction.Ignore))
            {
                SetGizmoColor(Color.yellow);
                Gizmos.DrawSphere(hit.point, 0.035f);
                Handles.DrawLine(hit.point, hit.point + hit.normal * 0.3f);
                Handles.Label(hit.point, "Контакт стены");
            }
        }

        SetGizmoColor(new Color(1f, 0.4f, 0.7f));
        Vector3 forward = wallRunning ? wallForward : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        float forwardDist = BodyRadius + 0.15f;
        DrawGizmoCapsule(origin, origin + forward * forwardDist, 0.15f);
        Handles.Label(origin + forward * forwardDist, "Препятствие при беге по стене");
    }

    private void DrawVaultGizmos()
    {
        GetVaultCapsule(transform.position, out Vector3 bottom, out Vector3 top, out float radius);
        float feet = bottom.y - radius;
        float bodyMiddle = (bottom.y + top.y) * 0.5f;
        Vector3 middle = (bottom + top) * 0.5f;
        SetGizmoColor(Color.cyan);
        Handles.DrawWireDisc(middle, Vector3.up, radius + vaultReach);
        Handles.Label(middle, "Валтинг: край не выше середины тела");

        if (isVaulting)
        {
            DrawVaultPathGizmo(vaultStart, vaultEnd);
            return;
        }

        Vector3 origin = new Vector3(bottom.x, feet + 0.1f, bottom.z);
        Vector3 direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Handles.DrawLine(origin, origin + direction * (radius + vaultReach));
        Handles.DrawLine(origin, origin + Vector3.down * 0.13f);
        if (!VaultRaycast(origin, direction, radius + vaultReach, out RaycastHit wall))
        {
            return;
        }

        Gizmos.DrawSphere(wall.point, 0.025f);
        Vector3 probe = wall.point + Vector3.ProjectOnPlane(-wall.normal, Vector3.up).normalized * (radius + 0.08f);
        probe.y = bodyMiddle + 0.05f;
        Handles.DrawLine(probe, probe + Vector3.down * (bodyMiddle - feet + 0.05f));
        if (VaultRaycast(probe, Vector3.down, bodyMiddle - feet + 0.05f, out RaycastHit ledge))
        {
            Vector3 end = ledge.point + Vector3.up * (transform.position.y - feet + 0.03f);
            Vector3 raised = new Vector3(transform.position.x, end.y, transform.position.z);
            bool fits = Mathf.Abs(wall.normal.y) <= 0.3f && ledge.point.y - feet >= 0.15f &&
                ledge.point.y <= bodyMiddle && ledge.normal.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad) &&
                VaultPathClear(transform.position, raised) && VaultPathClear(raised, end);
            SetGizmoColor(fits ? Color.cyan : Color.red);
            Gizmos.DrawSphere(ledge.point, 0.03f);
            Handles.Label(ledge.point, fits ? "Площадка подходит по геометрии" : "Высота или проход не подходят");
            DrawVaultPathGizmo(transform.position, end);
        }
    }

    private void DrawVaultPathGizmo(Vector3 start, Vector3 end)
    {
        Vector3 raised = new Vector3(start.x, end.y, start.z);
        Handles.DrawLine(start, raised);
        Handles.DrawLine(raised, end);
        Vector3 scale = controller.transform.lossyScale;
        foreach (Vector3 position in new[] { start, raised, end })
        {
            GetVaultCapsule(position, out Vector3 bottom, out Vector3 top, out float radius);
            radius = Mathf.Max(0.01f, radius - controller.skinWidth *
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - 0.005f);
            DrawGizmoCapsule(bottom, top, radius);
        }
    }

    private static void SetGizmoColor(Color color)
    {
        Gizmos.color = color;
        Handles.color = color;
    }

    private static void DrawGizmoSphere(Vector3 center, float radius)
    {
        Handles.DrawWireDisc(center, Vector3.up, radius);
        Handles.DrawWireDisc(center, Vector3.right, radius);
        Handles.DrawWireDisc(center, Vector3.forward, radius);
    }

    private static void DrawGizmoCapsule(Vector3 bottom, Vector3 top, float radius)
    {
        if (radius <= 0f)
        {
            Handles.DrawLine(bottom, top);
            return;
        }
        Vector3 axis = top - bottom;
        if (axis.sqrMagnitude < 0.000001f)
        {
            DrawGizmoSphere(bottom, radius);
            return;
        }
        axis.Normalize();
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
        Vector3 otherSide = Vector3.Cross(axis, side);
        Handles.DrawWireDisc(bottom, axis, radius);
        Handles.DrawWireDisc(top, axis, radius);
        foreach (Vector3 normal in new[] { side, otherSide })
        {
            Vector3 radial = Vector3.Cross(axis, normal);
            Handles.DrawWireArc(top, normal, radial, 180f, radius);
            Handles.DrawWireArc(bottom, -normal, radial, 180f, radius);
            Handles.DrawLine(bottom + radial * radius, top + radial * radius);
            Handles.DrawLine(bottom - radial * radius, top - radial * radius);
        }
    }
}
#endif
