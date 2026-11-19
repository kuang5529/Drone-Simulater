using UnityEngine;

// Resolve the camera eye after the existing follower, without moving the drone.
[DefaultExecutionOrder(500)]
[RequireComponent(typeof(Camera))]
public class CameraGeometryGuard : MonoBehaviour
{
    public Transform drone;
    public LayerMask collisionMask = ~0;
    [Min(0.001f)] public float minimumClearance = 0.015f;
    [Min(0.0001f)] public float skin = 0.002f;
    [Range(1, 16)] public int separationIterations = 8;

    public bool WasAdjusted { get; private set; }
    public float LastClearance { get; private set; }
    private Camera view;
    private SphereCollider probe;
    private readonly Collider[] overlaps = new Collider[64];
    private readonly RaycastHit[] hits = new RaycastHit[64];

    private void Awake()
    {
        view = GetComponent<Camera>();
        var obj = new GameObject("Camera clearance query") { hideFlags = HideFlags.HideAndDontSave };
        probe = obj.AddComponent<SphereCollider>();
        probe.isTrigger = true;
        probe.enabled = false; // query shape only; it never affects the physics simulation
    }

    private bool IsSolid(Collider col)
    {
        return col && !col.isTrigger && col != probe &&
               !col.transform.IsChildOf(transform) &&
               (!drone || !col.transform.IsChildOf(drone));
    }

    private void LateUpdate()
    {
        if (!drone) return;
        Vector3 desired = transform.position;
        float nearHeight = view.nearClipPlane * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
        float nearWidth = nearHeight * view.aspect;
        // A sphere enclosing every near-plane corner also protects oblique views.
        LastClearance = Mathf.Max(minimumClearance,
            Mathf.Sqrt(view.nearClipPlane * view.nearClipPlane + nearHeight * nearHeight + nearWidth * nearWidth)) + skin;
        probe.radius = LastClearance;

        Vector3 start = SeparateFromSolids(drone.position);
        Vector3 delta = desired - start;
        float distance = delta.magnitude;
        Vector3 resolved = desired;
        if (distance > 0.00001f)
        {
            int count = Physics.SphereCastNonAlloc(start, LastClearance, delta / distance,
                hits, distance, collisionMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] results = hits;
            if (count == hits.Length)
            {
                results = Physics.SphereCastAll(start, LastClearance, delta / distance,
                    distance, collisionMask, QueryTriggerInteraction.Ignore);
                count = results.Length;
            }
            float travel = distance;
            for (int i = 0; i < count; i++)
                if (IsSolid(results[i].collider)) travel = Mathf.Min(travel, Mathf.Max(0, results[i].distance - skin));
            resolved = start + delta / distance * travel;
        }
        resolved = SeparateFromSolids(resolved);
        WasAdjusted = (resolved - desired).sqrMagnitude > 0.00000001f;
        transform.position = resolved;
    }

    private Vector3 SeparateFromSolids(Vector3 position)
    {
        for (int step = 0; step < separationIterations; step++)
        {
            int count = Physics.OverlapSphereNonAlloc(position, LastClearance, overlaps,
                collisionMask, QueryTriggerInteraction.Ignore);
            Collider[] results = overlaps;
            if (count == overlaps.Length)
            {
                results = Physics.OverlapSphere(position, LastClearance, collisionMask, QueryTriggerInteraction.Ignore);
                count = results.Length;
            }
            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                Collider other = results[i];
                if (!IsSolid(other)) continue;
                if (Physics.ComputePenetration(probe, position, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation, out Vector3 direction, out float depth))
                {
                    position += direction * (depth + skin);
                    moved = true;
                }
            }
            if (!moved) break;
        }
        return position;
    }

    private void OnDestroy()
    {
        if (probe) Destroy(probe.gameObject);
    }
}
