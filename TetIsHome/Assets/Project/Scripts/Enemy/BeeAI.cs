using UnityEngine;

/// <summary>A flying, leashed enemy. The visual Animator contains Idle/Move/Attack/Damage/Death.</summary>
[RequireComponent(typeof(EnemyHealth), typeof(SphereCollider))]
public sealed class BeeAI : EnemyBase
{
    public enum BeeState { Patrol, Alert, Chase, Attack, Hit, Return, Repelled, Dead, Investigate }

    [SerializeField] private Animator animator;
    [SerializeField] private LayerMask sightMask = ~0;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField, Min(0.5f)] private float detectionRange = 6f;
    [SerializeField, Min(1f)] private float leashRange = 10f;
    [SerializeField, Min(0.1f)] private float patrolRadius = 1.7f;
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.2f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 3.5f;
    [SerializeField, Min(0.1f)] private float attackRange = 1.25f;
    [SerializeField, Min(1)] private int attackDamage = 7;
    [SerializeField, Min(0.1f)] private float attackCooldown = 2f;
    [SerializeField, Min(0f)] private float attackWindup = 0.4f;
    [SerializeField, Min(0f)] private float alertDuration = 0.55f;
    [SerializeField, Min(0f)] private float smokeRepelDuration = 12f;
    [SerializeField, Min(0.1f)] private float hoverHeight = 1.25f;

    public BeeState State { get; private set; }
    private Vector3 home;
    private Vector3 disturbancePosition;
    private float investigateUntil;

    private void OnEnable() { WorldStimulus.Emitted += SenseDisturbance; }
    private void OnDisable() { WorldStimulus.Emitted -= SenseDisturbance; }

    private void SenseDisturbance(Vector3 position, float radius, WorldStimulus.Kind kind, GameObject source)
    {
        if (kind != WorldStimulus.Kind.Disturbance || State != BeeState.Patrol ||
            health == null || health.IsDead || source == null ||
            source.GetComponent<PlayerMovement>() == null ||
            Vector3.Distance(transform.position, position) > radius ||
            Vector3.Distance(home, position) > leashRange) return;
        disturbancePosition = position + Vector3.up * hoverHeight;
        perception.Hear(position, 1f - Vector3.Distance(transform.position, position) / radius);
        if (!perception.ShouldInvestigate) return;
        investigateUntil = Time.time + 2f;
        State = BeeState.Investigate;
    }
    private SphereCollider body;
    private float stateUntil;
    private float nextAttack;
    private float phase;
    private bool hitApplied;
    private string animationName;
    private PlayerMovement collisionPlayer;
    private Collider[] playerColliders;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<SphereCollider>();
        body.isTrigger = false;
        body.radius = 1f;
        body.center = Vector3.zero;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null)
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                Material old = renderer.sharedMaterial;
                if (old == null || old.shader == lit) continue;
                var converted = new Material(lit);
                Texture texture = old.HasProperty("_MainTex") ? old.GetTexture("_MainTex") : null;
                if (texture != null) converted.SetTexture("_BaseMap", texture);
                renderer.material = converted;
            }
        }
        home = transform.position;
        phase = Random.Range(0f, Mathf.PI * 2f);
        State = BeeState.Patrol;
    }

    private void Update()
    {
        if (State == BeeState.Dead) return;
        AcquirePlayer();
        perception.Tick(Time.deltaTime);
        IgnorePhysicalContactWithPlayer();
        float now = Time.time;
        bool inLeash = PlayerIsAlive() &&
            Vector3.Distance(home, player.transform.position) <= leashRange;
        bool spotted = inLeash && perception.EvaluationMode != PerceptionFusion.Mode.HearingOnly && CanSpotPlayer();
        if (spotted) perception.See(player.transform.position);

        if (State == BeeState.Repelled)
        {
            MoveTowards(home + Vector3.up * hoverHeight, chaseSpeed);
            if (now >= stateUntil) State = BeeState.Return;
            Play("Move");
            return;
        }
        if (!inLeash && State != BeeState.Patrol) State = BeeState.Return;

        switch (State)
        {
            case BeeState.Patrol:
                if (spotted)
                {
                    State = BeeState.Alert;
                    stateUntil = now + alertDuration;
                    Play("Idle");
                    break;
                }
                Vector3 orbit = home + new Vector3(
                    Mathf.Cos(now * 0.65f + phase) * patrolRadius, 0f,
                    Mathf.Sin(now * 0.65f + phase) * patrolRadius);
                MoveTowards(orbit, patrolSpeed);
                Play("Move");
                break;
            case BeeState.Investigate:
                if (spotted) { State = BeeState.Alert; stateUntil = now + alertDuration; break; }
                if (now >= investigateUntil || Vector3.Distance(transform.position, disturbancePosition) < 0.4f)
                    State = BeeState.Return;
                else MoveTowards(disturbancePosition, patrolSpeed);
                Play("Move");
                break;
            case BeeState.Alert:
                FacePlayer();
                if (!spotted) State = BeeState.Return;
                else if (now >= stateUntil) State = BeeState.Chase;
                break;
            case BeeState.Chase:
                if (!inLeash) { State = BeeState.Return; break; }
                Vector3 target = player.transform.position + Vector3.up * hoverHeight;
                if (Vector3.Distance(transform.position, target) <= attackRange && now >= nextAttack)
                {
                    State = BeeState.Attack;
                    stateUntil = now + attackWindup;
                    nextAttack = now + attackCooldown;
                    hitApplied = false;
                    Play("Attack");
                    break;
                }
                MoveTowards(target, chaseSpeed);
                Play("Move");
                break;
            case BeeState.Attack:
                FacePlayer();
                if (!hitApplied && now >= stateUntil)
                {
                    hitApplied = true;
                    if (inLeash && Vector3.Distance(transform.position,
                            player.transform.position + Vector3.up * hoverHeight) <= attackRange + 0.35f)
                        DealDamageToPlayer(attackDamage);
                }
                if (now >= stateUntil + 0.35f) State = inLeash ? BeeState.Chase : BeeState.Return;
                break;
            case BeeState.Hit:
                if (now >= stateUntil) State = inLeash ? BeeState.Chase : BeeState.Return;
                break;
            case BeeState.Return:
                MoveTowards(home, chaseSpeed);
                Play("Move");
                if (Vector3.Distance(transform.position, home) < 0.2f) State = BeeState.Patrol;
                break;
        }
    }

    private void IgnorePhysicalContactWithPlayer()
    {
        if (body == null || player == null) return;
        if (collisionPlayer != player || playerColliders == null)
        {
            collisionPlayer = player;
            playerColliders = player.GetComponentsInChildren<Collider>(true);
        }
        foreach (var playerCollider in playerColliders)
        {
            if (playerCollider == null || !playerCollider.enabled ||
                !playerCollider.gameObject.activeInHierarchy ||
                Physics.GetIgnoreCollision(body, playerCollider)) continue;
            Physics.IgnoreCollision(body, playerCollider);
        }
    }

    private void MoveTowards(Vector3 destination, float speed)
    {
        Vector3 delta = destination - transform.position;
        if (delta.sqrMagnitude < 0.0025f) return;
        Vector3 direction = delta.normalized;
        if (Physics.SphereCast(transform.position, 0.25f, direction, out RaycastHit hit,
                Mathf.Min(speed * Time.deltaTime + 0.4f, delta.magnitude), obstacleMask,
                QueryTriggerInteraction.Ignore) && hit.collider.transform.root != transform.root &&
            (player == null || hit.collider.GetComponentInParent<PlayerMovement>() == null))
        {
            direction = Vector3.ProjectOnPlane(direction, hit.normal).normalized;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.up;
        }
        transform.position += direction * Mathf.Min(speed * Time.deltaTime, delta.magnitude);
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(direction), 8f * Time.deltaTime);
    }

    private bool CanSpotPlayer()
    {
        Vector3 target = player.transform.position + Vector3.up * 0.9f;
        Vector3 difference = target - transform.position;
        if (difference.sqrMagnitude > detectionRange * detectionRange) return false;
        RaycastHit[] hits = Physics.RaycastAll(transform.position, difference.normalized,
            difference.magnitude, sightMask, QueryTriggerInteraction.Ignore);
        float closest = float.MaxValue;
        Collider first = null;
        foreach (var hit in hits)
        {
            if (hit.collider.transform.root == transform.root || hit.distance >= closest) continue;
            closest = hit.distance;
            first = hit.collider;
        }
        return first != null && first.GetComponentInParent<PlayerMovement>() == player;
    }

    private void FacePlayer()
    {
        if (player == null) return;
        Vector3 direction = player.transform.position + Vector3.up * hoverHeight - transform.position;
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(direction), 8f * Time.deltaTime);
    }

    private void Play(string state)
    {
        if (animator == null || animationName == state) return;
        animationName = state;
        animator.CrossFadeInFixedTime(state, 0.12f);
    }

    /// <summary>Reserved for the smoke choice in the lucky-branch quest.</summary>
    public void RepelWithSmoke()
    {
        if (State == BeeState.Dead) return;
        State = BeeState.Repelled;
        stateUntil = Time.time + smokeRepelDuration;
        Play("Move");
    }

    protected override void OnDamaged(int amount)
    {
        if (health.IsDead || State == BeeState.Dead) return;
        State = BeeState.Hit;
        stateUntil = Time.time + 0.4f;
        Play("Damage");
        AcquirePlayer();
    }

    protected override void OnDied()
    {
        State = BeeState.Dead;
        Play("Death");
        if (body != null) body.enabled = false;
        Destroy(gameObject, 3f);
    }
}
