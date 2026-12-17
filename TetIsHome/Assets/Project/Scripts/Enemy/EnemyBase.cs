using UnityEngine;

// Shared health lifecycle, target lookup, and sight rules for enemy behaviours.
// Movement and animation stay with each concrete enemy.
[RequireComponent(typeof(EnemyHealth))]
public abstract class EnemyBase : MonoBehaviour
{
    protected EnemyHealth health;
    protected PlayerMovement player;
    [SerializeField] private PerceptionFusion.Mode perceptionMode = PerceptionFusion.Mode.Fused;
    protected readonly PerceptionFusion perception = new PerceptionFusion();
    public float PerceptionConfidence => perception.CombinedConfidence;
    public float SightConfidence => perception.SightConfidence;
    public float SoundConfidence => perception.SoundConfidence;

    protected virtual void Awake()
    {
        perception.EvaluationMode = perceptionMode;
        health = GetComponent<EnemyHealth>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    protected virtual void OnDestroy()
    {
        if (health == null)
            return;

        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    protected void AcquirePlayer()
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerMovement>();
    }

    protected bool PlayerIsAlive()
    {
        return player != null && player.isActiveAndEnabled &&
               GameSession.Instance.Health > 0;
    }

    protected bool CanSeePlayer(float range, float fieldOfView,
        float eyeHeight, LayerMask sightMask)
    {
        if (!PlayerIsAlive())
            return false;

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.transform.position + Vector3.up * 0.9f;
        Vector3 direction = target - origin;
        if (direction.sqrMagnitude > range * range || direction.sqrMagnitude < 0.0001f)
            return false;

        Vector3 flatDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (flatDirection.sqrMagnitude > 0.01f &&
            Vector3.Angle(transform.forward, flatDirection) > fieldOfView * 0.5f)
            return false;

        return Physics.Raycast(origin, direction.normalized, out RaycastHit hit,
                   direction.magnitude, sightMask, QueryTriggerInteraction.Ignore) &&
               hit.collider.GetComponentInParent<PlayerMovement>() == player;
    }

    protected bool DealDamageToPlayer(int amount)
    {
        return EnemyDamage.TryApply(player, amount, transform.position);
    }

    protected virtual void OnDamaged(int amount) { }
    protected virtual void OnDied() { }
}
