using UnityEngine;

namespace TetIsHome.FireEvacuation
{
    /// <summary>Shared planar fire footprint for observations, validation and fallback.</summary>
    public sealed class FireHazardZone : MonoBehaviour
    {
        public FireIncidentController incident;
        public GameObject firePoint;
        [Min(.1f)] public float radius = 1.4f;
        public Vector3 localCenter;
        public Vector3 WorldCenter => transform.TransformPoint(localCenter);
        public bool Burning => isActiveAndEnabled && (incident == null || incident.IsBurning(firePoint));
        public bool Contains(Vector3 point, float clearance = 0f)
        {
            Vector3 delta = point - WorldCenter;
            delta.y = 0;
            return Burning && delta.sqrMagnitude < Mathf.Pow(radius + clearance, 2);
        }
        public float RayDistance(Vector3 origin, Vector3 direction, float range)
        {
            if (!Burning) return range;
            Vector3 relative = WorldCenter - origin;
            relative.y = 0;
            float along = Vector3.Dot(relative, direction);
            float sideSq = relative.sqrMagnitude - along * along;
            float r = radius + .25f;
            if (sideSq > r * r) return range;
            float halfChord = Mathf.Sqrt(Mathf.Max(0, r * r - sideSq));
            // Both intersections can be behind the ray even when along + radius is positive.
            if (along + halfChord < 0) return range;
            return Mathf.Clamp(along - halfChord, 0, range);
        }
        public bool Crosses(Vector3 from, Vector3 to, float clearance)
        {
            if (!Burning) return false;
            Vector3 center = WorldCenter;
            from.y = to.y = center.y = 0;
            Vector3 segment = to - from;
            float t = segment.sqrMagnitude > .000001f
                ? Mathf.Clamp01(Vector3.Dot(center - from, segment) / segment.sqrMagnitude) : 0;
            Vector3 closest = from + segment * t;
            float expanded = radius + clearance;
            return (closest - center).sqrMagnitude < expanded * expanded;
        }
    }
}
