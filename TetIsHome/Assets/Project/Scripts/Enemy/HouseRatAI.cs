using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
public class HouseRatAI : EnemyBase
{
    public enum RatState { Patrol, Chase, Attack, Search, Flee, Sabotage, Captured, Investigate }

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints = Array.Empty<Transform>();
    [SerializeField, Min(0f)] private float patrolWait = 0.8f;
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.2f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 2.4f;

    [Header("Detection")]
    [SerializeField, Min(0.1f)] private float detectionRange = 4f;
    [SerializeField, Range(1f, 360f)] private float fieldOfView = 180f;
    [SerializeField, Min(0.1f)] private float loseRange = 6f;
    [SerializeField, Min(0f)] private float memoryTime = 2f;
    [SerializeField, Min(0f)] private float searchTime = 2f;
    [SerializeField, Min(0f)] private float eyeHeight = 0.27f;
    [SerializeField] private LayerMask sightMask = ~0;

    [Header("Bite")]
    [SerializeField, Min(0.1f)] private float attackRange = 0.95f;
    [SerializeField, Min(1)] private int attackDamage = 4;
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.5f;
    [SerializeField, Min(0f)] private float attackWindup = 0.32f;
    [SerializeField, Min(0.1f)] private float attackDuration = 0.9f;
    [SerializeField, Min(0f)] private float hitReactionTime = 0.2f;

    [Header("Escape after taking damage")]
    [SerializeField, Min(0.1f)] private float fleeDistance = 4f;
    [SerializeField, Min(0.1f)] private float fenceSnapDistance = 2f;

    [Header("Navigation and visuals")]
    [SerializeField, Min(0.1f)] private float navMeshSnapDistance = 0.5f;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.25f;
    [SerializeField] private Animator animator;

    public event Action ScaredOff;
    public event Action Captured;
    public event Action CakeBitten;

    /// <summary>Mot con chuot bi duoi di (chet, bo chay ra hang rao hoac bi bat). Moi con chi bao mot lan.</summary>
    public static event Action<HouseRatAI> AnyDrivenAway;
    private bool drivenAwayReported;

    private void ReportDrivenAway()
    {
        if (drivenAwayReported)
            return;

        drivenAwayReported = true;
        AnyDrivenAway?.Invoke(this);
    }

    public RatState State { get; private set; }
    public bool IsSabotaging => State == RatState.Sabotage && sabotageRequested;

    public void ConfigurePatrol(Transform[] points, int startingPoint)
    {
        patrolPoints = points ?? Array.Empty<Transform>();
        patrolIndex = patrolPoints.Length == 0 ? 0 : Mathf.Max(0, startingPoint) % patrolPoints.Length;
    }

    public void ConfigureEscape(Transform[] fences)
    {
        fenceTargets = fences ?? Array.Empty<Transform>();
    }

    private NavMeshAgent agent;
    private Transform[] fenceTargets = Array.Empty<Transform>();
    private Vector3 homePosition;
    private Vector3 lastSeenPosition;
    [SerializeField, Min(0f)] private float hearingRange = 3f;
    [SerializeField, Min(0f)] private float investigationTime = 2f;
    private Vector3 heardPosition;
    private float investigateUntil;

    private void OnEnable() { WorldStimulus.Emitted += Hear; }
    private void OnDisable() { WorldStimulus.Emitted -= Hear; }

    private void Hear(Vector3 position, float radius, WorldStimulus.Kind kind, GameObject source)
    {
        if (kind != WorldStimulus.Kind.Footstep || source == null ||
            source.GetComponent<PlayerMovement>() == null || health == null || health.IsDead ||
            State != RatState.Patrol || sabotageRequested || !navigationReady ||
            agent == null || !agent.isOnNavMesh ||
            Vector3.Distance(transform.position, position) > Mathf.Min(radius, hearingRange)) return;
        heardPosition = position;
        perception.Hear(position, 1f - Vector3.Distance(transform.position, position) / radius);
        if (perception.ShouldInvestigate) ChangeState(RatState.Investigate);
    }
    private int patrolIndex;
    private float waitUntil;
    private float lastSeenAt;
    private float searchUntil;
    private float attackStartedAt;
    private float nextAttackAt;
    private float reactionUntil;
    private float nextRepathAt;
    private float nextNavRetryAt;
    private float sabotageDelay;
    private float sabotageStartedAt = -1f;
    private Transform ingredientTarget;
    private bool sabotageRequested;
    private bool attackHitApplied;
    private bool waitingAtPatrolPoint;
    private bool warnedNoWaypoints;
    private bool warnedNoNavMesh;
    private bool warnedNoPath;
    private bool navigationReady;
    private bool scaredEventSent;
    private bool capturedEventSent;
    private bool hasDestination;
    private bool escapingToFence;
    private Vector3 currentDestination;

    protected override void Awake()
    {
        base.Awake();
        agent = GetComponent<NavMeshAgent>();
        // Cage bars block the player physically, but must not hide the lure from a rat.
        // Ray queries do not automatically respect the rat/solid collision matrix.
        int trapSolid = LayerMask.NameToLayer("RatTrapSolid");
        if (trapSolid >= 0) sightMask = sightMask.value & ~(1 << trapSolid);
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        if (animator != null)
            animator.applyRootMotion = false;
        homePosition = transform.position;
    }

    private void Start()
    {
        if (health.IsDead)
        {
            OnDied();
            return;
        }
        TryStartNavigation();
    }

    private void Update()
    {
        if (State == RatState.Captured || health.IsDead)
            return;

        if (!agent.enabled || !agent.isOnNavMesh || !navigationReady)
        {
            StopSafely();
            if (Time.time >= nextNavRetryAt)
                TryStartNavigation();
            UpdateAnimation();
            return;
        }

        if (State == RatState.Flee)
        {
            TickFlee();
            UpdateAnimation();
            return;
        }

        AcquirePlayer();
        perception.Tick(Time.deltaTime);
        bool seesPlayer = perception.EvaluationMode != PerceptionFusion.Mode.HearingOnly &&
            CanSeePlayer(detectionRange, fieldOfView, eyeHeight, sightMask);
        if (seesPlayer)
        {
            perception.See(player.transform.position);
            lastSeenPosition = player.transform.position;
            lastSeenAt = Time.time;
        }

        switch (State)
        {
            case RatState.Patrol:
                if (sabotageRequested)
                    ChangeState(RatState.Sabotage);
                else if (seesPlayer)
                    ChangeState(RatState.Chase);
                else
                    TickPatrol();
                break;
            case RatState.Investigate:
                if (seesPlayer)
                    ChangeState(RatState.Chase);
                else if (sabotageRequested)
                    ChangeState(RatState.Sabotage);
                else if (Time.time >= investigateUntil || ReachedDestination())
                    ChangeState(RatState.Patrol);
                break;
            case RatState.Chase:
                if (sabotageRequested && !PlayerThreatensCake())
                    ChangeState(RatState.Sabotage);
                else if (CanBitePlayer() && Time.time >= nextAttackAt)
                    ChangeState(RatState.Attack);
                else if (LostPlayer())
                    ChangeState(RatState.Search);
                else
                    TrySetDestination(lastSeenPosition);
                break;
            case RatState.Attack:
                TickAttack();
                break;
            case RatState.Search:
                if (seesPlayer)
                    ChangeState(RatState.Chase);
                else if (Time.time >= searchUntil || ReachedDestination())
                    ChangeState(sabotageRequested ? RatState.Sabotage : RatState.Patrol);
                break;
            case RatState.Sabotage:
                if (PlayerThreatensCake())
                    StartFlee();
                else
                    TickSabotage();
                break;
        }
        UpdateAnimation();
    }

    public void Capture()
    {
        if (State == RatState.Captured)
            return;

        sabotageRequested = false;
        ingredientTarget = null;
        StopSafely();
        State = RatState.Captured;
        SetSpeedAnimation(0f);
        if (!capturedEventSent)
        {
            capturedEventSent = true;
            Captured?.Invoke();
            ReportDrivenAway();
        }
    }

    public bool BeginSabotage(Transform target, float delay)
    {
        if (target == null || State == RatState.Captured || health.IsDead)
            return false;

        ingredientTarget = target;
        sabotageDelay = Mathf.Max(0f, delay);
        sabotageRequested = true;
        sabotageStartedAt = -1f;
        if (navigationReady && State != RatState.Flee)
            ChangeState(RatState.Sabotage);
        return true;
    }

    public void CancelSabotage()
    {
        sabotageRequested = false;
        ingredientTarget = null;
        sabotageStartedAt = -1f;
        if (State == RatState.Sabotage)
            ChangeState(RatState.Patrol);
    }

    private bool PlayerThreatensCake()
    {
        if (!PlayerIsAlive()) return false;
        var seating = player.GetComponent<PlayerSeating>();
        return (seating == null || !seating.IsSitting) &&
               Vector3.Distance(player.transform.position, transform.position) < 1.8f;
    }

    private void StartFlee()
    {
        if (State == RatState.Flee || State == RatState.Captured) return;
        State = RatState.Flee;
        sabotageRequested = false;
        ingredientTarget = null;
        sabotageStartedAt = -1f;
        attackHitApplied = true;
        if (agent.enabled && agent.isOnNavMesh)
            ChooseEscapeDestination();
    }

    private void TryStartNavigation()
    {
        nextNavRetryAt = Time.time + 1f;
        if (!agent.enabled)
            return;

        if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position,
                out NavMeshHit nearby, navMeshSnapDistance,
                new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }))
        {
            agent.Warp(nearby.position);
        }

        if (!agent.isOnNavMesh)
        {
            if (!warnedNoNavMesh)
            {
                Debug.LogWarning("HouseRatAI: no NavMesh for rat at " + transform.position, this);
                warnedNoNavMesh = true;
            }
            return;
        }

        warnedNoNavMesh = false;
        navigationReady = true;
        if (State == RatState.Flee)
            ChooseEscapeDestination();
        else
        {
            homePosition = transform.position;
            ChangeState(sabotageRequested ? RatState.Sabotage : RatState.Patrol);
        }
    }

    private void ChangeState(RatState next)
    {
        if (State == RatState.Captured || !navigationReady || !agent.isOnNavMesh)
            return;

        State = next;
        agent.isStopped = next == RatState.Attack;
        nextRepathAt = 0f;
        if (next == RatState.Patrol)
        {
            waitingAtPatrolPoint = false;
            agent.speed = patrolSpeed;
            SetPatrolDestination();
        }
        else if (next == RatState.Chase)
        {
            agent.speed = chaseSpeed;
            TrySetDestination(lastSeenPosition, true);
        }
        else if (next == RatState.Search)
        {
            agent.speed = patrolSpeed;
            searchUntil = Time.time + searchTime;
            TrySetDestination(lastSeenPosition, true);
        }
        else if (next == RatState.Investigate)
        {
            agent.speed = patrolSpeed;
            investigateUntil = Time.time + investigationTime;
            TrySetDestination(heardPosition, true);
        }
        else if (next == RatState.Attack)
        {
            attackStartedAt = Time.time;
            attackHitApplied = false;
            nextAttackAt = Time.time + Mathf.Max(attackCooldown, attackDuration);
            if (animator != null)
                animator.SetTrigger("Attack");
        }
        else if (next == RatState.Sabotage)
        {
            agent.speed = patrolSpeed;
            sabotageStartedAt = -1f;
            if (ingredientTarget != null)
                TrySetDestination(ingredientTarget.position, true);
        }
    }

    private void TickPatrol()
    {
        if (!ReachedDestination())
        {
            waitingAtPatrolPoint = false;
            return;
        }

        if (!waitingAtPatrolPoint)
        {
            waitingAtPatrolPoint = true;
            waitUntil = Time.time + patrolWait;
        }
        if (Time.time < waitUntil)
            return;

        waitingAtPatrolPoint = false;
        if (patrolPoints != null && patrolPoints.Length > 0)
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        SetPatrolDestination();
    }

    private void SetPatrolDestination()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            if (!warnedNoWaypoints)
            {
                Debug.LogWarning("HouseRatAI: patrol points are missing", this);
                warnedNoWaypoints = true;
            }
            TrySetDestination(homePosition, true);
            return;
        }

        for (int i = 0; i < patrolPoints.Length; i++)
        {
            Transform point = patrolPoints[patrolIndex];
            if (point != null && TrySetDestination(point.position, true))
                return;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        }
        StopSafely();
    }

    private bool CanBitePlayer()
    {
        if (!PlayerIsAlive() || Vector3.Distance(transform.position, player.transform.position) > attackRange)
            return false;
        return CanSeePlayer(Mathf.Max(attackRange + 0.2f, detectionRange), 180f,
            eyeHeight, sightMask);
    }

    private bool LostPlayer()
    {
        return !PlayerIsAlive() ||
               Vector3.Distance(transform.position, player.transform.position) > loseRange ||
               Time.time - lastSeenAt > memoryTime;
    }

    private void TickAttack()
    {
        if (!agent.isStopped)
            agent.isStopped = true;
        if (PlayerIsAlive())
        {
            Vector3 look = player.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(look), 450f * Time.deltaTime);
        }

        float elapsed = Time.time - attackStartedAt;
        if (!attackHitApplied && elapsed >= attackWindup)
        {
            attackHitApplied = true;
            if (CanBitePlayer())
                DealDamageToPlayer(attackDamage);
        }
        if (elapsed >= attackDuration)
            ChangeState(LostPlayer() ? RatState.Search : RatState.Chase);
    }

    private void TickSabotage()
    {
        if (!sabotageRequested || ingredientTarget == null)
        {
            sabotageRequested = false;
            ChangeState(RatState.Patrol);
            return;
        }

        if (!ReachedDestination())
        {
            sabotageStartedAt = -1f;
            TrySetDestination(ingredientTarget.position);
            return;
        }

        if (sabotageStartedAt < 0f)
            sabotageStartedAt = Time.time;
        if (Time.time - sabotageStartedAt < sabotageDelay)
            return;

        sabotageStartedAt = Time.time;
        CakeBitten?.Invoke();
    }

    protected override void OnDamaged(int amount)
    {
        if (health.IsDead || State == RatState.Captured)
            return;

        AcquirePlayer();
        if (animator != null && State != RatState.Attack)
            animator.SetTrigger("Idle Reaction");
        reactionUntil = Time.time + hitReactionTime;
        StartFlee();
    }

    protected override void OnDied()
    {
        if (State == RatState.Captured)
            return;

        StopSafely();
        Debug.Log($"[HouseRatAI] {name} hết máu và chết tại {transform.position}.", this);
        ReportDrivenAway();
        Destroy(gameObject);
    }

    private void TickFlee()
    {
        if (escapingToFence && ReachedDestination())
        {
            if (!scaredEventSent)
            {
                scaredEventSent = true;
                ScaredOff?.Invoke();
                ReportDrivenAway();
            }
            Debug.Log($"[HouseRatAI] {name} chạy tới hàng rào tại {transform.position} và biến mất.", this);
            Destroy(gameObject);
            return;
        }

        if ((!hasDestination || (!agent.pathPending &&
             agent.pathStatus != NavMeshPathStatus.PathComplete)) &&
            Time.time >= nextRepathAt)
        {
            ChooseEscapeDestination();
            return;
        }
        if (ReachedDestination())
            ChooseEscapeDestination();
    }

    private void ChooseEscapeDestination()
    {
        if (!agent.isOnNavMesh)
            return;

        AcquirePlayer();
        agent.isStopped = false;
        agent.speed = chaseSpeed;
        escapingToFence = false;
        Vector3 bestFence = transform.position;
        float bestFenceScore = float.NegativeInfinity;
        foreach (Transform fence in fenceTargets)
        {
            if (fence == null)
                continue;

            Renderer fenceRenderer = fence.GetComponent<Renderer>();
            Vector3 boundary = fenceRenderer != null
                ? fenceRenderer.bounds.ClosestPoint(transform.position)
                : fence.position;
            if (!TryFindCompletePath(boundary, fenceSnapDistance, out Vector3 point))
                continue;

            float pathLength = Vector3.Distance(transform.position, point);
            float distanceFromPlayer = PlayerIsAlive()
                ? Vector3.Distance(player.transform.position, point) : 0f;
            float score = distanceFromPlayer - pathLength * 0.5f;
            if (score > bestFenceScore)
            {
                bestFenceScore = score;
                bestFence = point;
            }
        }

        if (bestFenceScore > float.NegativeInfinity &&
            TrySetDestination(bestFence, true))
        {
            escapingToFence = true;
            return;
        }

        Vector3 away = PlayerIsAlive() ? transform.position - player.transform.position : -transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f)
            away = -transform.forward;
        away.Normalize();

        Vector3 bestPoint = transform.position;
        float bestScore = -1f;
        for (int i = 0; i < 12; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, (i % 2 == 0 ? 1 : -1) *
                (i / 2) * 30f, 0f) * away;
            Vector3 candidate = transform.position + direction * fleeDistance;
            if (!TryFindCompletePath(candidate, Mathf.Min(0.8f, fleeDistance), out Vector3 point))
                continue;

            float score = PlayerIsAlive() ? Vector3.Distance(point, player.transform.position) :
                Vector3.Distance(point, transform.position);
            if (score > bestScore)
            {
                bestScore = score;
                bestPoint = point;
            }
        }

        if (bestScore >= 0f)
            TrySetDestination(bestPoint, true);
        else
        {
            StopSafely();
            nextRepathAt = Time.time + 1f;
        }
    }

    private bool TrySetDestination(Vector3 destination, bool force = false)
    {
        if (!agent.enabled || !agent.isOnNavMesh || State == RatState.Captured)
            return false;
        if (!force && Time.time < nextRepathAt)
            return hasDestination && (agent.pathPending ||
                agent.pathStatus == NavMeshPathStatus.PathComplete);
        nextRepathAt = Time.time + repathInterval;

        if (!TryFindCompletePath(destination, 0.75f, out Vector3 reachable))
        {
            if (!warnedNoPath)
            {
                Debug.LogWarning("HouseRatAI: no complete path to destination", this);
                warnedNoPath = true;
            }
            StopSafely();
            return false;
        }
        warnedNoPath = false;
        agent.isStopped = false;
        if (!agent.SetDestination(reachable))
            return false;
        currentDestination = reachable;
        hasDestination = true;
        return true;
    }

    private bool TryFindCompletePath(Vector3 destination, float snapDistance, out Vector3 reachable)
    {
        reachable = transform.position;
        if (!agent.enabled || !agent.isOnNavMesh ||
            !NavMesh.SamplePosition(destination, out NavMeshHit sampled, snapDistance,
                new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }))
            return false;

        NavMeshPath path = new NavMeshPath();
        if (!agent.CalculatePath(sampled.position, path) ||
            path.status != NavMeshPathStatus.PathComplete)
            return false;
        reachable = sampled.position;
        return true;
    }

    private bool ReachedDestination()
    {
        if (!agent.isOnNavMesh || agent.pathPending || !hasDestination)
            return false;
        if (agent.hasPath)
            return agent.pathStatus == NavMeshPathStatus.PathComplete &&
                   agent.remainingDistance <= agent.stoppingDistance + 0.15f;
        return Vector3.Distance(transform.position, currentDestination) <=
               agent.stoppingDistance + 0.15f;
    }

    private void StopSafely()
    {
        hasDestination = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void UpdateAnimation()
    {
        if (animator == null)
            return;
        if (State == RatState.Captured || State == RatState.Attack || Time.time < reactionUntil)
            return;

        float speed = 0f;
        if (agent.enabled && agent.isOnNavMesh && !agent.isStopped &&
            agent.velocity.sqrMagnitude > 0.01f)
            speed = State == RatState.Chase || State == RatState.Flee ? 10f : 5f;
        SetSpeedAnimation(speed);
    }

    private void SetSpeedAnimation(float speed)
    {
        if (animator != null)
            animator.SetFloat("Speed", speed, 0.12f, Time.deltaTime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
