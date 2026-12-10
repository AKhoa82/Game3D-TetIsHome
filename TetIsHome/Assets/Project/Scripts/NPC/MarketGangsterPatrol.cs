using UnityEngine;
using UnityEngine.AI;

/// <summary>Walks between market waypoints and waits briefly at each stop.</summary>
[RequireComponent(typeof(NavMeshAgent))]
public sealed class MarketGangsterPatrol : MonoBehaviour
{
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField, Min(0f)] private float pauseSeconds = 1.5f;
    [SerializeField] private Animator animator;

    private static readonly int Moving = Animator.StringToHash("Moving");
    private NavMeshAgent agent;
    private int nextPoint;
    private float resumeAt;
    private bool waiting;
    private Vector3 currentGoal;
    private Vector3 lastProgressPosition;
    private float lastProgressAt;
    private float detourUntil;

    public void Configure(Transform[] points)
    {
        patrolPoints = points;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            Debug.LogWarning("MarketGangsterPatrol needs patrol points.", this);
            enabled = false;
            return;
        }
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, agent.areaMask) ||
            !agent.Warp(hit.position))
        {
            Debug.LogWarning("Market gangster is not near the market NavMesh.", this);
            enabled = false;
            return;
        }
        nextPoint = patrolPoints.Length > 1 ? 1 : 0;
        MoveToNextPoint();
    }

    private void Update()
    {
        if (!agent.isOnNavMesh)
            return;

        if (waiting)
        {
            if (Time.time >= resumeAt)
            {
                waiting = false;
                MoveToNextPoint();
            }
        }
        else if (detourUntil > 0f &&
            (Time.time >= detourUntil ||
             (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)))
        {
            detourUntil = 0f;
            agent.SetDestination(currentGoal);
            lastProgressPosition = transform.position;
            lastProgressAt = Time.time;
        }
        else if (detourUntil <= 0f && !agent.pathPending &&
                 agent.remainingDistance <= agent.stoppingDistance + 0.15f)
        {
            waiting = true;
            resumeAt = Time.time + pauseSeconds;
            agent.ResetPath();
        }
        else if (!agent.pathPending && detourUntil <= 0f)
        {
            if (Vector3.Distance(transform.position, lastProgressPosition) >= 0.4f)
            {
                lastProgressPosition = transform.position;
                lastProgressAt = Time.time;
            }
            if (Time.time - lastProgressAt >= 1.5f)
            {
                if (MarketNavMeshDetour.TryFind(agent, currentGoal, -1, null, out Vector3 detour))
                {
                    agent.SetDestination(detour);
                    detourUntil = Time.time + 3f;
                }
                else
                {
                    agent.ResetPath();
                    agent.SetDestination(currentGoal);
                }
                lastProgressPosition = transform.position;
                lastProgressAt = Time.time;
            }
        }

        if (animator != null)
            animator.SetBool(Moving, !waiting && agent.velocity.sqrMagnitude > 0.02f);
    }

    private void MoveToNextPoint()
    {
        for (int attempt = 0; attempt < patrolPoints.Length; attempt++)
        {
            Transform point = patrolPoints[nextPoint];
            nextPoint = (nextPoint + 1) % patrolPoints.Length;
            if (point == null || !NavMesh.SamplePosition(point.position, out NavMeshHit hit, 2f, agent.areaMask))
                continue;
            if (agent.SetDestination(hit.position))
            {
                currentGoal = hit.position;
                lastProgressPosition = transform.position;
                lastProgressAt = Time.time;
                detourUntil = 0f;
                return;
            }
        }
        Debug.LogWarning("No reachable market patrol point found.", this);
        enabled = false;
    }
}
