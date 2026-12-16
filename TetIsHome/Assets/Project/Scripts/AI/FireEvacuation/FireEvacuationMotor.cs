using UnityEngine;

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
        public Vector3 Velocity { get; private set; }
        public bool Blocked { get; private set; }
        public enum Rejection { None, Ground, Sweep, Overlap, Fire }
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
