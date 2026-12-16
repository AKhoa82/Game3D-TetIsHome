using System;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;

namespace TetIsHome.FireEvacuation
{
    [RequireComponent(typeof(FireEvacuationMotor))]
    public sealed class FireEvacuationAgent : Agent
    {
        public const int RayCount = 16;
        public const int ObservationCount = 7 + RayCount * 2;
        public const float SensorRange = 8f;
        public bool training;
        public bool discreteActions;
        public bool maskUnsafeActions;
        public FireTrainingEnvironment environment;
        public FireSafeZone safeZone;
        public FireHazardZone[] hazards = new FireHazardZone[0];
        FireEvacuationMotor motor;
        public FireEvacuationMotor Motor => motor != null ? motor : motor = GetComponent<FireEvacuationMotor>();
        public bool Running { get; private set; }
        public bool Paused { get; set; }
        public bool debugSensors;
        public int Collisions { get; private set; }
        public int HazardEntries { get; private set; }
        public float Elapsed { get; private set; }
        public int DecisionCount { get; private set; }
        public int LastDiscreteAction => lastActionIndex;
        public Vector2 CurrentAction => action;
        public event Action ReachedSafety;
        public event Action<string> InferenceFailed;
        Vector2 action;
        float previousDistance;
        int tick;
        readonly bool[] lastAllowed = new bool[9];
        Vector3 lastMaskPosition;
        int lastActionIndex, traceMessages;
        bool trace;
        static readonly Vector2[] Directions =
        {
            Vector2.zero, Vector2.up, new Vector2(1, 1).normalized, Vector2.right,
            new Vector2(1, -1).normalized, Vector2.down, new Vector2(-1, -1).normalized,
            Vector2.left, new Vector2(-1, 1).normalized
        };

        public override void Initialize()
        {
            motor = GetComponent<FireEvacuationMotor>();
            MaxStep = 0; // Explicit termination records timeouts and metrics too.
            trace = FireEvacuationRuntime.Argument("--evacuation-trace") == "true";
        }
        public override void OnEpisodeBegin()
        {
            // The Academy may reset in gameplay. It must never reset the saved NPC transform.
            if (!training) return;
            environment.ResetEpisode();
            BeginEvacuation();
        }
        public void BeginEvacuation()
        {
            if (motor == null) motor = GetComponent<FireEvacuationMotor>();
            Running = safeZone != null;
            Elapsed = 0;
            DecisionCount = 0;
            Collisions = HazardEntries = tick = 0;
            traceMessages = 0;
            action = Vector2.zero;
            previousDistance = Distance();
        }
        public void StopEvacuation() { Running = false; action = Vector2.zero; Motor?.Stop(); }
        float Distance() => safeZone != null ? Vector3.ProjectOnPlane(safeZone.transform.position - transform.position, Vector3.up).magnitude : 0;
        public override void CollectObservations(VectorSensor sensor)
        {
            Vector3 delta = safeZone != null ? safeZone.transform.position - transform.position : Vector3.zero;
            Vector2 direction = new Vector2(delta.x, delta.z).normalized;
            sensor.AddObservation(direction);
            sensor.AddObservation(Mathf.Clamp01(Distance() / 40f));
            sensor.AddObservation(new Vector2(Motor.Velocity.x, Motor.Velocity.z) / Motor.speed);
            sensor.AddObservation(new Vector2(transform.forward.x, transform.forward.z));
            for (int i = 0; i < RayCount; i++)
            {
                Vector3 ray = Quaternion.Euler(0, i * 360f / RayCount, 0) * Vector3.forward;
                float obstacle = Motor.Sense(transform.position + Vector3.up * .7f, ray, SensorRange);
                float fire = SensorRange;
                foreach (var hazard in hazards)
                    if (hazard != null) fire = Mathf.Min(fire, hazard.RayDistance(transform.position, ray, SensorRange));
                sensor.AddObservation(obstacle / SensorRange);
                sensor.AddObservation(fire / SensorRange);
                if (debugSensors) Debug.DrawRay(transform.position + Vector3.up * .7f, ray * Mathf.Min(fire, obstacle), fire < obstacle ? Color.red : Color.cyan, .1f);
            }
        }
        public override void OnActionReceived(ActionBuffers actions)
        {
            if (!Running || Paused) { action = Vector2.zero; return; }
            DecisionCount++;
            if (discreteActions)
            {
                int index = actions.DiscreteActions[0];
                if (index < 0 || index >= Directions.Length)
                { StopEvacuation(); InferenceFailed?.Invoke("Invalid discrete action"); return; }
                action = Directions[index];
                lastActionIndex = index;
                return;
            }
            float x = actions.ContinuousActions[0], z = actions.ContinuousActions[1];
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z))
            { StopEvacuation(); InferenceFailed?.Invoke("Policy returned a non-finite action"); return; }
            action = Vector2.ClampMagnitude(new Vector2(x, z), 1);
        }
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            // Explicitly zero: a missing model must not silently masquerade as trained navigation.
            if (discreteActions) { var discrete = actionsOut.DiscreteActions; discrete[0] = 0; return; }
            var continuous = actionsOut.ContinuousActions;
            continuous[0] = continuous[1] = 0;
        }
        public override void WriteDiscreteActionMask(IDiscreteActionMask mask)
        {
            if (!discreteActions || !maskUnsafeActions) return;
            int rejected = 0;
            lastMaskPosition = transform.position;
            // Local validity only: no goal, waypoint, path search or preferred direction is used here.
            // The network selects among safe moves; wait is available when all moves are blocked.
            for (int i = 1; i < Directions.Length; i++)
            {
                Vector2 direction = Directions[i];
                Vector3 target = transform.position + new Vector3(direction.x, 0, direction.y) * (Motor.speed * Time.fixedDeltaTime * 5);
                // Cover the one-tick observation/action latency as well as the held action.
                bool legal = Motor.CanStep(transform.position, target, hazards, true, Motor.speed * Time.fixedDeltaTime);
                mask.SetActionEnabled(0, i, legal);
                lastAllowed[i] = legal;
                if (!legal) rejected++;
            }
            mask.SetActionEnabled(0, 0, rejected == 8);
            lastAllowed[0] = rejected == 8;
            if (training) Academy.Instance.StatsRecorder.Add("Evacuation/MaskedActionFraction", rejected / 8f);
        }
        void FixedUpdate()
        {
            if (!Running || Paused || (!training && UIState.IsMenuOpen) || Time.timeScale <= 0) { Motor?.Stop(); return; }
            // Even the heuristic benchmark must send decisions: ML-Agents clears its
            // terminal/reward bookkeeping on the first decision of a new episode.
            if (tick++ % 4 == 0)
            {
                try { RequestDecision(); }
                catch (Exception error) { StopEvacuation(); InferenceFailed?.Invoke(error.Message); return; }
            }
            if (training && environment != null && environment.Baseline)
                action = environment.WaypointAction();
            Motor.Move(action, Time.fixedDeltaTime, hazards, discreteActions && maskUnsafeActions);
            if (Motor.Blocked && discreteActions && maskUnsafeActions)
            {
                if (trace && traceMessages++ < 5)
                    Debug.LogWarning($"[EvacTrace] index={lastActionIndex}, allowed={lastAllowed[lastActionIndex]}, atMask={lastMaskPosition:F3}, now={transform.position:F3}, blocker={Motor.LastRejection}/{Motor.LastBlockingCollider?.name}");
                action = Vector2.zero;
                RequestDecision();
            }
            Elapsed += Time.fixedDeltaTime;
            if (Motor.Blocked) Collisions++;
            bool inFire = false;
            foreach (var hazard in hazards)
                if (hazard != null && hazard.Contains(transform.position, Motor.radius)) { inFire = true; break; }
            if (safeZone.Contains(transform.position) && !inFire)
            {
                if (training) Finish(true, false);
                else { StopEvacuation(); ReachedSafety?.Invoke(); }
                return;
            }
            if (!training) return;
            float distance = Distance();
            // Potential difference telescopes; oscillation cannot accumulate progress reward.
            AddReward((previousDistance - distance) * .2f - .001f);
            previousDistance = distance;
            if (Motor.Blocked) AddReward(-.005f);
            environment.TickHazards(Elapsed);
            if (inFire) { HazardEntries++; Finish(false, true); }
            else if (Elapsed >= environment.EpisodeTimeLimit) Finish(false, false);
        }
        void Finish(bool success, bool fire)
        {
            AddReward(success ? 1f : -1f);
            environment.Record(success, fire, Collisions, Elapsed, GetCumulativeReward());
            StopEvacuation();
            EndEpisode();
        }
    }
}
