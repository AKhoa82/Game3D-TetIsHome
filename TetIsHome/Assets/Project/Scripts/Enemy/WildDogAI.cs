using UnityEngine;
using UnityEngine.AI;
using Unity.InferenceEngine;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;

[RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
public class WildDogAI : EnemyBase
{
    public enum DogState { Patrol, Chase, Attack, Search, Retreat, Flee, ReturnHome, Calm, Investigate }

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField, Min(0f)] private float patrolWait = 1f;
    [SerializeField, Min(0.1f)] private float patrolSpeed = 2f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 3.5f;

    [Header("Detection")]
    [SerializeField, Min(0.1f)] private float detectionRange = 12f;
    [SerializeField, Range(1f, 360f)] private float fieldOfView = 170f;
    [SerializeField, Min(0.1f)] private float loseRange = 18f;
    [SerializeField, Min(0f)] private float memoryTime = 3f;
    [SerializeField, Min(0f)] private float searchTime = 3f;
    [SerializeField, Min(0f)] private float eyeHeight = 0.8f;
    [SerializeField] private LayerMask sightMask = ~0;

    [Header("Combat")]
    [SerializeField, Min(0.1f)] private float attackRange = 1.6f;
    [SerializeField, Min(1)] private int attackDamage = 10;
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.5f;
    [SerializeField, Min(0f)] private float attackWindup = 0.4f;
    [SerializeField, Min(0.1f)] private float attackDuration = 1.4f;
    [SerializeField, Min(0f)] private float retreatTime = 1.5f;
    [SerializeField, Min(0f)] private float retreatDistance = 4f;
    [SerializeField, Min(0f)] private float hitReactionTime = 0.45f;

    [Header("Nonlethal retreat")]
    [SerializeField, Min(0.1f)] private float fleeDuration = 60f;
    [SerializeField, Min(0.1f)] private float fleeDistance = 10f;

    [Header("Feeding Settings")]
    [SerializeField, Min(1f)]
    private float calmDuration = 30f;

    [SerializeField, Min(0.1f)]
    private float eatingDuration = 2f;

    [SerializeField, Min(0.5f)]
    private float feedingDistance = 3f;

    private float calmUntil;
    private float eatingUntil;
    private bool calmWalking;

    [Header("Visual")]
    [SerializeField] private Animator animator;

    [Header("Navigation")]
    [SerializeField, Min(0.1f)] private float navMeshSnapDistance = 3f;

    public DogState State { get; private set; }

    private NavMeshAgent agent;
    private Vector3 homePosition;
    private Vector3 lastSeenPosition;
    private Vector3 heardPosition;
    private float heardAt = -100f;
    [SerializeField, Min(0f)] private float hearingMemory = 4f;
    [Header("Learned search (optional)")]
    [SerializeField] private ModelAsset searchModel;
    private WildDogSearchAgent searchPolicy;

    private void OnEnable() { WorldStimulus.Emitted += Hear; }

    private void Hear(Vector3 position, float radius, WorldStimulus.Kind kind, GameObject source)
    {
        if (kind != WorldStimulus.Kind.Footstep || source == null ||
            source.GetComponent<PlayerMovement>() == null || health == null || health.IsDead ||
            State == DogState.Calm || State == DogState.Flee || State == DogState.ReturnHome ||
            State == DogState.Attack || !startedPatrol || agent == null || !agent.isOnNavMesh ||
            Vector3.Distance(transform.position, position) > radius) return;
        heardPosition = position;
        heardAt = Time.time;
        perception.Hear(position, 1f - Vector3.Distance(transform.position, position) / radius);
        if (perception.ShouldInvestigate && (State == DogState.Patrol || State == DogState.Search))
            ChangeState(DogState.Investigate);
        else if (State == DogState.Investigate)
        {
            if (searchPolicy != null) searchPolicy.BeginSearch(heardPosition, perception.SoundConfidence);
            else SetDestination(heardPosition);
        }
    }
    private int patrolIndex;
    private float waitUntil;
    private float lastSeenTime;
    private float nextAttackTime;
    private float retreatUntil;
    private float searchUntil;
    private float attackStartedAt;
    private float hitReactionUntil;
    private bool attackHitApplied;
    private string currentAnimation;
    private bool waitingAtPatrolPoint;
    private bool startedPatrol;
    private bool warnedAboutNavMesh;
    private float nextNavMeshRetry;
    private float recoverAt;
    private enum FleeReason { Defeated, Scared }
    private FleeReason fleeReason;
    private Transform scareSource;
    private float scareEscapeDistance;
    private float nextScareRepath;

    protected override void Awake()
    {
        base.Awake();
        agent = GetComponent<NavMeshAgent>();
        if (searchModel != null)
        {
            var behavior = GetComponent<BehaviorParameters>();
            if (behavior == null) behavior = gameObject.AddComponent<BehaviorParameters>();
            behavior.BehaviorName = "WildDogSearch";
            behavior.BrainParameters.VectorObservationSize = 14;
            behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(9);
            behavior.Model = searchModel;
            behavior.BehaviorType = BehaviorType.InferenceOnly;
            searchPolicy = GetComponent<WildDogSearchAgent>();
            if (searchPolicy == null) searchPolicy = gameObject.AddComponent<WildDogSearchAgent>();
        }
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        homePosition = transform.position;
    }

    private void Start()
    {
        if (health.IsDead)
        {
            OnDied();
            return;
        }
        TryStartPatrol();
    }

    private void Update()
    {
        if (State == DogState.Calm)
        {
            TickCalm();
            return;
        }

        if (State == DogState.Flee)
        {
            TickFlee();
            return;
        }

        if (State == DogState.ReturnHome)
        {
            TickReturnHome();
            return;
        }

        if (health.IsDead)
            return;

        if (!agent.enabled || !agent.isOnNavMesh || !startedPatrol)
        {
            if (Time.time >= nextNavMeshRetry)
                TryStartPatrol();
            return;
        }

        AcquirePlayer();
        perception.Tick(Time.deltaTime);

        bool canSeePlayer = perception.EvaluationMode != PerceptionFusion.Mode.HearingOnly && CanSeePlayer();
        if (canSeePlayer)
        {
            perception.See(player.transform.position);
            lastSeenPosition = player.transform.position;
            lastSeenTime = Time.time;
        }

        switch (State)
        {
            case DogState.Patrol:
                if (canSeePlayer)
                    ChangeState(DogState.Chase);
                else
                    TickPatrol();
                break;

            case DogState.Investigate:
                if (canSeePlayer) ChangeState(DogState.Chase);
                else if (Time.time - heardAt > (searchPolicy != null ? 12f : hearingMemory) ||
                         (searchPolicy == null && ReachedDestination()))
                    ChangeState(DogState.Patrol);
                break;

            case DogState.Chase:
                if (CanAttackPlayer() && Time.time >= nextAttackTime)
                    ChangeState(DogState.Attack);
                else if (HasLostPlayer())
                    ChangeState(DogState.Search);
                else
                    SetDestination(lastSeenPosition);
                break;

            case DogState.Attack:
                TickAttack();
                break;

            case DogState.Search:
                if (canSeePlayer)
                    ChangeState(DogState.Chase);
                else if (Time.time >= searchUntil ||
                         (ReachedDestination() && Time.time - lastSeenTime >= memoryTime))
                    ChangeState(DogState.Patrol);
                break;

            case DogState.Retreat:
                if (Time.time >= retreatUntil || ReachedDestination())
                    ChangeState(canSeePlayer ? DogState.Chase : DogState.Search);
                break;
        }

        UpdateAnimation();
    }

    private void TryStartPatrol()
    {
        nextNavMeshRetry = Time.time + 1f;
        if (!agent.enabled)
            return;

        if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position,
                out NavMeshHit nearby, navMeshSnapDistance, agent.areaMask))
        {
            if (!agent.Warp(nearby.position))
            {
                agent.enabled = false;
                transform.position = nearby.position;
                agent.enabled = true;
            }
        }

        if (!agent.isOnNavMesh)
        {
            if (!warnedAboutNavMesh)
            {
                Debug.LogWarning("WildDogAI: no NavMesh near " + transform.position, this);
                warnedAboutNavMesh = true;
            }
            return;
        }

        warnedAboutNavMesh = false;
        homePosition = transform.position;
        startedPatrol = true;
        ChangeState(DogState.Patrol);
    }

    private bool CanSeePlayer()
    {
        return CanSeePlayer(detectionRange, fieldOfView, eyeHeight, sightMask);
    }

    private bool CanAttackPlayer()
    {
        return State != DogState.Calm && State != DogState.Flee &&
               State != DogState.ReturnHome && PlayerIsAlive() &&
               Vector3.Distance(transform.position, player.transform.position) <= attackRange &&
               perception.EvaluationMode != PerceptionFusion.Mode.HearingOnly && CanSeePlayer();
    }

    private bool HasLostPlayer()
    {
        return !PlayerIsAlive() ||
               Vector3.Distance(transform.position, player.transform.position) > loseRange ||
               Time.time - lastSeenTime > memoryTime;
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
        if (patrolPoints.Length > 0)
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        SetPatrolDestination();
    }

    public bool CanBeFed =>
    isActiveAndEnabled &&
    health != null &&
    !health.IsDead &&
    agent != null &&
    agent.enabled &&
    agent.isOnNavMesh &&
    startedPatrol &&
    State != DogState.Calm &&
    State != DogState.Flee &&
    State != DogState.ReturnHome;

    public bool IsEating => isActiveAndEnabled && State == DogState.Calm &&
        health != null && !health.IsDead && Time.time < eatingUntil;

    public bool CanBeScared => CanBeFed;

    // Caller handles weapon/range/visibility and pays only after a valid escape path is accepted.
    public bool TryScare(GameObject scarer, float distance = 10f, float duration = 15f)
    {
        if (!CanBeScared || scarer == null || distance <= 0f || duration <= 0f ||
            !TryFindEscapePath(scarer.transform.position, distance, out NavMeshPath path) ||
            !agent.SetPath(path))
            return false;

        CancelFeeding();
        fleeReason = FleeReason.Scared;
        scareSource = scarer.transform;
        scareEscapeDistance = distance;
        recoverAt = Time.time + duration;
        nextScareRepath = Time.time + 1f;
        attackHitApplied = true;
        attackStartedAt = 0f;
        hitReactionUntil = 0f;
        State = DogState.Flee;
        agent.isStopped = false;
        agent.speed = chaseSpeed;
        PlayAnimation("Run");
        var audio = GetComponent<WildDogAudio>();
        if (audio == null || !audio.isActiveAndEnabled)
            WildDogAudio.PlayScareAt(transform.position);
        return true;
    }

    private bool TryFindEscapePath(Vector3 source, float distance, out NavMeshPath escapePath)
    {
        escapePath = null;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - source, Vector3.up);
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();
        // Prefer straight away; use side exits only when walls block that route.
        foreach (float angle in new[] { 0f, 30f, -30f, 60f, -60f, 80f, -80f })
        {
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * away;
            Vector3 goal = transform.position + direction * distance;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, 1.5f, filter)) continue;
            Vector3 travel = Vector3.ProjectOnPlane(hit.position - transform.position, Vector3.up);
            if (travel.magnitude < distance * 0.7f || Vector3.Dot(travel, away) <= 0f ||
                (hit.position - source).sqrMagnitude <= (transform.position - source).sqrMagnitude)
                continue;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                continue;
            // Do not choose a detour that starts by running back towards the player.
            bool safe = true;
            float minimumDistance = Mathf.Max(0f, Vector3.Distance(transform.position, source) - 0.25f);
            Vector3 previous = transform.position;
            foreach (Vector3 corner in path.corners)
            {
                Vector3 segment = corner - previous;
                float t = segment.sqrMagnitude > 0f
                    ? Mathf.Clamp01(Vector3.Dot(source - previous, segment) / segment.sqrMagnitude) : 0f;
                if (Vector3.Distance(previous + segment * t, source) < minimumDistance) safe = false;
                previous = corner;
            }
            if (!safe) continue;
            escapePath = path;
            return true;
        }
        return false;
    }

    public bool TryFeed(GameObject feeder, string foodItemId)
    {
        if (!CanBeFed || feeder == null)
            return false;

        if (GameSession.Instance.Health <= 0 ||
            UIState.BlocksGameplayInput)
            return false;

        float distance = Vector3.Distance(
            feeder.transform.position,
            transform.position
        );

        if (distance > feedingDistance)
            return false;

        if (!InventoryManager.Instance.Remove(foodItemId, 1))
            return false;

        State = DogState.Calm;

        eatingUntil = Time.time + eatingDuration;
        calmUntil = Time.time +
            Mathf.Max(calmDuration, eatingDuration);

        calmWalking = false;

        // Huy don tan cong dang cho.
        attackHitApplied = true;
        attackStartedAt = 0f;
        nextAttackTime = calmUntil;

        hitReactionUntil = 0f;

        // Dung di chuyen khi an.
        agent.isStopped = true;
        agent.ResetPath();

        PlayAnimation("Idle");

        var feedingVisual = GetComponent<DogFeedingVisual>();
        if (feedingVisual != null) feedingVisual.ShowFood(eatingDuration);
        else Debug.LogWarning("[WildDog] Missing DogFeedingVisual on " + name, this);

        Debug.Log("[WildDog] Da cho cho an!", this);

        return true;
    }

    private void TickCalm()
    {
        if (Time.time >= calmUntil)
        {
            nextAttackTime = Time.time;

            if (agent.enabled && agent.isOnNavMesh)
            {
                ChangeState(DogState.Patrol);
            }
            else
            {
                State = DogState.Patrol;
                startedPatrol = false;
            }

            return;
        }

        if (!agent.enabled || !agent.isOnNavMesh)
            return;

        if (Time.time < eatingUntil)
        {
            agent.isStopped = true;
            PlayAnimation("Idle");
            return;
        }

        // An xong, tiep tuc tuan tra nhung khong duoi Player.
        if (!calmWalking)
        {
            calmWalking = true;
            agent.isStopped = false;
            agent.speed = patrolSpeed;
            waitingAtPatrolPoint = false;

            SetPatrolDestination();
        }

        TickPatrol();
        UpdateAnimation();
    }

    private void TickAttack()
    {
        agent.isStopped = true;
        if (PlayerIsAlive())
        {
            Vector3 look = player.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(look), 360f * Time.deltaTime);
        }

        float elapsed = Time.time - attackStartedAt;
        if (!attackHitApplied && elapsed >= attackWindup)
        {
            attackHitApplied = true;
            if (CanAttackPlayer())
            {
                DealDamageToPlayer(attackDamage);
            }
        }

        if (elapsed >= attackDuration)
            ChangeState(HasLostPlayer() ? DogState.Search : DogState.Chase);
    }

    protected override void OnDamaged(int amount)
    {
        if (health.IsDead)
            return;

        // Damage still changes HP, but cannot restart attacks while escaping/returning.
        if (State == DogState.Flee || State == DogState.ReturnHome)
            return;

        if (State == DogState.Calm)
        {
            CancelFeeding();
            nextAttackTime = Time.time;
            State = DogState.Patrol;
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
        }

        hitReactionUntil = Time.time + hitReactionTime;
        PlayAnimation("Hit");
        AcquirePlayer();
        if (!PlayerIsAlive())
            return;

        lastSeenPosition = player.transform.position;
        lastSeenTime = Time.time;
        if (!agent.enabled || !agent.isOnNavMesh)
            return;
        if (retreatTime <= 0f || retreatDistance <= 0f)
        {
            ChangeState(DogState.Chase);
            return;
        }

        Vector3 away = transform.position - player.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;

        Vector3 goal = transform.position + away.normalized * retreatDistance;
        if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, retreatDistance, agent.areaMask))
        {
            ChangeState(DogState.Chase);
            return;
        }

        retreatUntil = Time.time + retreatTime;
        ChangeState(DogState.Retreat);
        SetDestination(hit.position);
    }

    protected override void OnDied()
    {
        CancelFeeding();
        fleeReason = FleeReason.Defeated;
        scareSource = null;
        State = DogState.Flee;
        attackHitApplied = true;
        recoverAt = Time.time + fleeDuration;
        AcquirePlayer();
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = chaseSpeed;
            Vector3 away = PlayerIsAlive()
                ? transform.position - player.transform.position
                : -transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;

            Vector3 goal = transform.position + away.normalized * fleeDistance;
            if (NavMesh.SamplePosition(goal, out NavMeshHit escape,
                    navMeshSnapDistance, agent.areaMask))
                SetDestination(escape.position);
        }
        PlayAnimation("Run");
    }

    private void CancelFeeding()
    {
        calmUntil = 0f;
        eatingUntil = 0f;
        calmWalking = false;
        GetComponent<DogFeedingVisual>()?.ClearFood();
    }

    private void OnDisable()
    {
        WorldStimulus.Emitted -= Hear;
        bool wasCalm = State == DogState.Calm;
        CancelFeeding();
        if (wasCalm)
        {
            State = DogState.Patrol;
            startedPatrol = false;
        }
    }

    private void TickFlee()
    {
        if (Time.time < recoverAt)
        {
            if (fleeReason == FleeReason.Scared && scareSource != null &&
                Time.time >= nextScareRepath && agent.enabled && agent.isOnNavMesh)
            {
                nextScareRepath = Time.time + 1f;
                if ((transform.position - scareSource.position).sqrMagnitude < 25f &&
                    TryFindEscapePath(scareSource.position, scareEscapeDistance, out NavMeshPath path))
                    agent.SetPath(path);
            }
            UpdateAnimation();
            return;
        }

        if (fleeReason == FleeReason.Defeated)
            health.RestoreFullHealth();
        scareSource = null;
        State = DogState.ReturnHome;
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed;
            SetDestination(homePosition);
        }
        UpdateAnimation();
    }

    private void TickReturnHome()
    {
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            if (agent.enabled && Time.time >= nextNavMeshRetry)
            {
                nextNavMeshRetry = Time.time + 1f;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit,
                        navMeshSnapDistance, agent.areaMask) && agent.Warp(hit.position))
                {
                    agent.isStopped = false;
                    agent.speed = patrolSpeed;
                    SetDestination(homePosition);
                }
            }
            return;
        }

        if (ReachedDestination() && Vector3.Distance(transform.position, homePosition) <= agent.stoppingDistance + 0.3f)
            ChangeState(DogState.Patrol);
        else if (!agent.pathPending && (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete) &&
                 Time.time >= nextNavMeshRetry)
        {
            nextNavMeshRetry = Time.time + 1f;
            SetDestination(homePosition);
        }
        UpdateAnimation();
    }

    private void ChangeState(DogState next)
    {
        if (!agent.enabled || !agent.isOnNavMesh)
            return;
        if (State == DogState.Investigate && next != DogState.Investigate)
            searchPolicy?.StopSearch();
        State = next;
        agent.isStopped = next == DogState.Attack;

        if (next == DogState.Patrol)
        {
            waitingAtPatrolPoint = false;
            agent.speed = patrolSpeed;
            SetPatrolDestination();
        }
        else if (next == DogState.Chase)
        {
            agent.speed = chaseSpeed;
            SetDestination(lastSeenPosition);
        }
        else if (next == DogState.Search)
        {
            agent.speed = patrolSpeed;
            searchUntil = Time.time + searchTime;
            SetDestination(lastSeenPosition);
        }
        else if (next == DogState.Investigate)
        {
            agent.speed = patrolSpeed;
            if (searchPolicy != null) searchPolicy.BeginSearch(heardPosition, perception.SoundConfidence);
            else SetDestination(heardPosition);
        }
        else if (next == DogState.Attack)
        {
            attackStartedAt = Time.time;
            attackHitApplied = false;
            nextAttackTime = Time.time + attackCooldown;
            PlayAnimation("Attack");
        }
        else if (next == DogState.Retreat)
            agent.speed = chaseSpeed;
    }

    private void SetPatrolDestination()
    {
        Transform point = patrolPoints.Length > 0 ? patrolPoints[patrolIndex] : null;
        SetDestination(point != null ? point.position : homePosition);
    }

    private void SetDestination(Vector3 position)
    {
        if (!agent.isOnNavMesh)
            return;

        if (!agent.isStopped)
            agent.SetDestination(position);
    }

    private bool ReachedDestination()
    {
        return agent.isOnNavMesh && !agent.pathPending &&
               (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.2f);
    }

    private void UpdateAnimation()
    {
        if (animator == null)
            return;
        if (Time.time < hitReactionUntil)
            return;
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            PlayAnimation("Idle");
            return;
        }
        if (State == DogState.Attack)
        {
            PlayAnimation("Attack");
            return;
        }
        bool moving = !agent.isStopped && agent.velocity.sqrMagnitude > 0.04f;
        PlayAnimation(!moving ? "Idle" :
            State == DogState.Chase || State == DogState.Retreat || State == DogState.Flee ? "Run" : "Walk");
    }

    private void PlayAnimation(string state)
    {
        if (animator == null || currentAnimation == state)
            return;
        currentAnimation = state;
        animator.CrossFadeInFixedTime(state, 0.12f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
