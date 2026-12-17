using UnityEngine;
using UnityEngine.AI;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Policies;

/// <summary>Learned search direction only. Combat and target confirmation stay with WildDogAI.</summary>
[RequireComponent(typeof(NavMeshAgent), typeof(BehaviorParameters))]
public sealed class WildDogSearchAgent : Agent
{
    public WildDogSearchTraining training;
    public bool trainingMode;
    public float stepDistance = 2f;
    public float obstacleRange = 3f;
    private NavMeshAgent motor;
    private Vector3 soundPosition;
    private float soundConfidence;
    private float elapsed;
    private bool searching;
    private Vector3 lastDestination;
    private float nextDecisionAt;
    private float previousTargetDistance;
    private Vector3 previousPosition;
    public float distanceTravelled { get; private set; }
    public int actionsTaken { get; private set; }
    public int idleActions { get; private set; }
    public int sampledDestinations { get; private set; }
    public int acceptedDestinations { get; private set; }

    public override void Initialize() { motor = GetComponent<NavMeshAgent>(); MaxStep = 0; }
    public override void OnEpisodeBegin()
    {
        if (trainingMode && training != null) training.ResetEpisode(this);
    }

    public void BeginSearch(Vector3 position, float confidence)
    {
        soundPosition = position;
        soundConfidence = Mathf.Clamp01(confidence);
        elapsed = 0f;
        nextDecisionAt = 0f;
        searching = true;
        lastDestination = transform.position;
        previousTargetDistance = trainingMode && training != null && training.target != null
            ? Vector3.Distance(transform.position, training.target.position) : 0f;
        previousPosition = transform.position;
        distanceTravelled = 0f;
        actionsTaken = 0;
        idleActions = 0;
        sampledDestinations = 0;
        acceptedDestinations = 0;
    }

    public void StopSearch() { searching = false; if (motor.isOnNavMesh) motor.ResetPath(); }

    private void FixedUpdate()
    {
        if (!searching || !motor.isOnNavMesh) return;
        distanceTravelled += Vector2.Distance(new Vector2(transform.position.x, transform.position.z),
            new Vector2(previousPosition.x, previousPosition.z));
        previousPosition = transform.position;
        elapsed += Time.fixedDeltaTime;
        if (trainingMode && training != null)
        {
            float targetDistance = Vector3.Distance(transform.position, training.target.position);
            AddReward(Mathf.Clamp((previousTargetDistance - targetDistance) * 0.02f, -0.01f, 0.01f));
            previousTargetDistance = targetDistance;
            if (training.CanSeeTarget(transform.position))
            {
                AddReward(1f);
                training.RecordSuccess();
                EndEpisode();
                return;
            }
            if (elapsed >= training.episodeSeconds)
            {
                AddReward(-0.25f);
                training.RecordFailure();
                EndEpisode();
                return;
            }
        }
        if (Time.time >= nextDecisionAt && !motor.pathPending &&
            (!motor.hasPath || motor.remainingDistance <= motor.stoppingDistance + 0.2f))
        {
            nextDecisionAt = Time.time + 0.3f;
            RequestDecision();
        }
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        Vector3 localSound = transform.InverseTransformPoint(soundPosition);
        sensor.AddObservation(Mathf.Clamp(localSound.x / 12f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(localSound.z / 12f, -1f, 1f));
        sensor.AddObservation(soundConfidence);
        sensor.AddObservation(Mathf.Clamp01(elapsed / 20f));
        Vector3 localVelocity = transform.InverseTransformDirection(motor.velocity);
        sensor.AddObservation(Mathf.Clamp(localVelocity.x / 5f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(localVelocity.z / 5f, -1f, 1f));
        for (int i = 0; i < 8; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, i * 45f, 0f) * transform.forward;
            bool blocked = Physics.Raycast(transform.position + Vector3.up * 0.5f, direction,
                out RaycastHit hit, obstacleRange, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.transform.root != transform.root;
            sensor.AddObservation(blocked ? hit.distance / obstacleRange : 1f);
        }
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (!searching || !motor.isOnNavMesh) return;
        int choice = actions.DiscreteActions[0];
        if (choice < 0 || choice > 8) return;
        actionsTaken++;
        if (choice == 0) idleActions++;
        if (trainingMode) AddReward(-0.003f);
        if (choice == 0) { if (trainingMode) AddReward(-0.01f); return; }
        Vector3 direction = Quaternion.Euler(0f, (choice - 1) * 45f, 0f) * transform.forward;
        Vector3 candidate = motor.nextPosition + direction * stepDistance;
        candidate.y -= motor.baseOffset;
        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.75f, motor.areaMask))
        {
            if (actionsTaken == 1 && trainingMode && training != null && training.IsEvaluation)
            {
                bool wideSample = NavMesh.SamplePosition(candidate, out NavMeshHit wideHit, 5f, NavMesh.AllAreas);
                Debug.Log($"WILD_DOG_SAMPLE origin={transform.position} candidate={candidate} " +
                    $"mask={motor.areaMask} wide={wideSample} wide_hit={wideHit.position}");
            }
            if (trainingMode) AddReward(-0.03f);
            return;
        }
        sampledDestinations++;
        if (!motor.SetDestination(hit.position))
        {
            if (trainingMode) AddReward(-0.03f);
            return;
        }
        acceptedDestinations++;
        if (trainingMode && Vector3.Distance(hit.position, lastDestination) < 0.5f)
            AddReward(-0.01f);
        lastDestination = hit.position;
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var actions = actionsOut.DiscreteActions;
        Vector3 local = transform.InverseTransformDirection(soundPosition - transform.position);
        if (local.sqrMagnitude < 0.25f) { actions[0] = 0; return; }
        float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        actions[0] = 1 + Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
    }
}
