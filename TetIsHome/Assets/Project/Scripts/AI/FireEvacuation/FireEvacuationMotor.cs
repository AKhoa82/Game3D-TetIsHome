using UnityEngine;
using System.Collections.Generic;

namespace TetIsHome.FireEvacuation
{
    /// <summary>Kinematic capsule sweep. No route planning or steering is supplied to the policy.</summary>
    [DisallowMultipleComponent]
    public sealed class FireEvacuationMotor : MonoBehaviour
    {
        public float speed = 2.2f;
        public float radius = .25f;
        public float height = 1.3f;
        public float turnSpeed = 360f;
        public LayerMask obstacleMask = ~0;
        public Animator animator;
        public bool avoidPeers = true;
        static readonly List<FireEvacuationMotor> peers = new List<FireEvacuationMotor>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPeers() => peers.Clear();
        void OnEnable() { if (!peers.Contains(this)) peers.Add(this); }
        void OnDisable() => peers.Remove(this);
        public Vector3 Velocity { get; private set; }
        public bool Blocked { get; private set; }
        public enum Rejection { None, Ground, Sweep, Overlap, Fire, Peer }
        public Rejection LastRejection { get; private set; }
        public Collider LastBlockingCollider { get; private set; }
        readonly RaycastHit[] hits = new RaycastHit[64];
        readonly Collider[] overlaps = new Collider[32];
        static readonly int Speed = Animator.StringToHash("Speed");

        public bool Own(Collider collider) => collider != null && (collider.transform == transform || collider.transform.IsChildOf(transform));
        public float Sense(Vector3 origin, Vector3 direction, float range)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, hits, range, obstacleMask, QueryTriggerInteraction.Ignore);
            float distance = range;
            for (int i = 0; i < count; i++)
                if (!Own(hits[i].collider)) distance = Mathf.Min(distance, hits[i].distance);
            if (avoidPeers) foreach (var peer in peers)
            {
                if (peer == null || peer == this || !peer.isActiveAndEnabled || origin.y < peer.transform.position.y || origin.y > peer.transform.position.y + peer.height) continue;
                Vector3 delta = peer.transform.position - origin; delta.y = 0;
                float along = Vector3.Dot(delta, direction);
                float side = delta.sqrMagnitude - along * along;
                float r = peer.radius;
                if (side > r * r) continue;
                float half = Mathf.Sqrt(Mathf.Max(0, r * r - side));
                if (along + half >= 0) distance = Mathf.Min(distance, Mathf.Max(0, along - half));
            }
            return distance;
        }
        public bool GroundAt(Vector3 position, out float y)
        {
            int count = Physics.RaycastNonAlloc(position + Vector3.up * .5f, Vector3.down, hits, 1.2f, obstacleMask, QueryTriggerInteraction.Ignore);
            float distance = float.MaxValue;
            y = position.y;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (Own(hit.collider) || hit.normal.y < .7f || hit.distance >= distance) continue;
                distance = hit.distance;
                y = hit.point.y;
                found = true;
            }
            return found && Mathf.Abs(y - position.y) < .4f;
        }
        public bool CanStep(Vector3 from, Vector3 to, FireHazardZone[] hazards, bool avoidFire, float clearance = 0f)
        {
            LastRejection = Rejection.None;
            LastBlockingCollider = null;
            if (!GroundAt(to, out float groundY)) { LastRejection = Rejection.Ground; return false; }
            Vector3 delta = to - from;
            delta.y = 0;
            float length = delta.magnitude;
            if (length < .0001f) return true;
            // Use current Transform positions too: multiple agents can move in
            // one physics tick before Unity updates collider broadphase data.
            if (avoidPeers) foreach (var peer in peers)
            {
                if (peer == null || peer == this || !peer.isActiveAndEnabled ||
                    from.y >= peer.transform.position.y + peer.height || from.y + height <= peer.transform.position.y) continue;
                Vector3 relative = peer.transform.position - from; relative.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(relative, delta) / delta.sqrMagnitude);
                Vector3 closest = from + delta * t;
                Vector3 gap = closest - peer.transform.position; gap.y = 0;
                float combined = radius + peer.radius + .04f + clearance;
                if (gap.sqrMagnitude < combined * combined)
                {
                    Vector3 after = to - peer.transform.position; after.y = 0;
                    // If an old save starts overlapped, permit separating motion only.
                    if (relative.sqrMagnitude < combined * combined && after.sqrMagnitude > relative.sqrMagnitude + .0001f) continue;
                    LastRejection = Rejection.Peer; return false;
                }
            }
            int count = Physics.CapsuleCastNonAlloc(from + Vector3.up * (radius + .04f),
                from + Vector3.up * (height - radius), radius, delta / length, hits,
                length + .02f, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Own(hits[i].collider) && hits[i].normal.y < .7f)
                { LastRejection = Rejection.Sweep; LastBlockingCollider = hits[i].collider; return false; }
            // Sweeps can miss a collider when starting overlapped. Validate the destination too.
            Vector3 destination = new Vector3(to.x, groundY, to.z);
            float checkedRadius = radius + clearance;
            count = Physics.OverlapCapsuleNonAlloc(destination + Vector3.up * (checkedRadius + .04f),
                destination + Vector3.up * (height - checkedRadius), checkedRadius, overlaps, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (!Own(overlaps[i]))
                { LastRejection = Rejection.Overlap; LastBlockingCollider = overlaps[i]; return false; }
            if (avoidFire && hazards != null)
                foreach (var hazard in hazards)
                    if (hazard != null && hazard.Crosses(from, to, radius))
                    { LastRejection = Rejection.Fire; return false; }
            return true;
        }
        public void Move(Vector2 action, float deltaTime, FireHazardZone[] hazards = null, bool avoidFire = false)
        {
            Vector3 before = transform.position;
            Vector2 clamped = Vector2.ClampMagnitude(action, 1);
            Vector3 step = new Vector3(clamped.x, 0, clamped.y) * (speed * deltaTime);
            Vector3 target = before + step;
            Blocked = step.sqrMagnitude > .00001f && !CanStep(before, target, hazards, avoidFire);
            if (!Blocked && GroundAt(target, out float y))
            {
                target.y = y;
                transform.position = target;
                Physics.SyncTransforms();
            }
            Velocity = deltaTime > 0 ? (transform.position - before) / deltaTime : Vector3.zero;
            if (Velocity.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Velocity.normalized), turnSpeed * deltaTime);
            if (animator != null && animator.isActiveAndEnabled) animator.SetFloat(Speed, Velocity.magnitude / speed, .12f, deltaTime);
        }
        public void Stop()
        {
            Velocity = Vector3.zero;
            Blocked = false;
            if (animator != null && animator.isActiveAndEnabled) animator.SetFloat(Speed, 0);
        }
    }
}
