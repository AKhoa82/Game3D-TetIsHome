using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents.Policies;

namespace TetIsHome.FireEvacuation
{
    /// <summary>Gameplay movement adapter; only FireIncidentController can complete/save/reward rescue.</summary>
    public sealed class FireEvacuationController : MonoBehaviour
    {
        public FireIncidentController incident;
        public FireEvacuationAgent agent;
        public FireSafeZone safeZone;
        public string persistentId = "fire:resident:01";
        public string displayName = "Người dân";
        public string safeSlotId;
        public Transform spawnAnchor;
        [Header("Life after rescue")]
        public bool resumeDailyRoutine = true;
        [Min(6)] public float routineRestSeconds = 8;
        FireResidentRoutine dailyRoutine;
        public FireResidentState State { get; private set; } = FireResidentState.WaitingForRescue;
        public bool RescueWasStarted { get; private set; }
        public float EvacuationSeconds { get; private set; }
        public bool debugAI;
        [Min(5)] public float stuckSeconds = 10;
        [Min(10)] public float loopRecoverySeconds = 20;
        public string Mode { get; private set; } = "Idle";
        public bool UsedFallback { get; private set; }
        public string FallbackReason { get; private set; } = "";
        bool started, reached;
        bool standaloneEvaluation, wired;
        public event System.Action EvaluationReachedSafety;
        public int FallbackBlockedSteps { get; private set; }
        readonly FireEvacuationProgress progress = new FireEvacuationProgress();
        Vector3 lastProgress;
        float stalled, nextPath;
        readonly List<Vector3> fallbackPath = new List<Vector3>();
        int pathIndex;
        NPCController[] otherControllers;
        bool[] otherEnabled;

        void Start()
        {
            if (standaloneEvaluation) return;
            if (incident == null || agent == null || safeZone == null) { enabled = false; return; }
            if (incident.OwnsResident(this))
            {
                dailyRoutine = agent.GetComponent<FireResidentRoutine>();
                if (dailyRoutine == null) dailyRoutine = agent.gameObject.AddComponent<FireResidentRoutine>();
                dailyRoutine.resident = this;
            }
            WireAgent();
            incident.StateChanged += Sync;
            Sync();
        }
        void WireAgent()
        {
            if (wired) return;
            wired = true;
            agent.ReachedSafety += OnSafety;
            agent.InferenceFailed += UseFallback;
        }
        /// <summary>Runs the exact gameplay recovery adapter in the isolated benchmark only; no rewards/saves.</summary>
        public void BeginStandaloneEvaluation()
        {
            if (!FireEvacuationRuntime.IsTrainingSession || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != FireEvacuationRuntime.GroupEvaluationScene || incident != null)
                throw new System.InvalidOperationException("Standalone evacuation is restricted to the isolated evaluation scene.");
            standaloneEvaluation = true; enabled = true; WireAgent(); SetState(FireResidentState.Evacuating); Begin();
        }
        void Sync()
        {
            bool shouldRun = incident.HasResidentGroup ? incident.IsResidentEvacuating(this) :
                incident.IsIncidentActive && incident.IsNPCMoving && !incident.IsNPCRescued;
            if (shouldRun)
            { if (!started) Begin(); }
            else Stop();
        }
        void Begin()
        {
            started = true;
            reached = false;
            lastProgress = agent.transform.position;
            stalled = 0;
            progress.Reset(agent.transform.position, safeZone.transform.position);
            otherControllers = agent.GetComponentsInChildren<NPCController>(true);
            otherEnabled = new bool[otherControllers.Length];
            for (int i = 0; i < otherControllers.Length; i++)
            { otherEnabled[i] = otherControllers[i].enabled; otherControllers[i].enabled = false; }
            var nav = agent.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (nav != null && nav.enabled)
            {
                Mode = "ConfigurationError";
                Debug.LogError("[FireEvacuation] Conflicting active NavMeshAgent; refusing two movement owners.", this);
                return;
            }
            var behavior = agent.GetComponent<BehaviorParameters>();
            if (UsedFallback || behavior.Model == null)
            { UseFallback(UsedFallback ? FallbackReason : "No trained ONNX model assigned"); return; }
            Mode = "PPO";
            behavior.BehaviorType = BehaviorType.InferenceOnly;
            agent.training = false;
            agent.enabled = true;
            agent.BeginEvacuation();
            Debug.Log("[FireEvacuation] Người dân đang tìm đường an toàn (PPO).", this);
        }
        public void RestoreMode(string savedMode, string reason, bool fallback)
        {
            UsedFallback = fallback;
            FallbackReason = reason ?? "";
        }
        void Update()
        {
            if (agent == null) return;
            agent.Paused = UIState.IsMenuOpen || Time.timeScale <= 0 || !started;
            agent.debugSensors = debugAI;
            if (!started || agent.Paused)
            {
                if (UIState.IsMenuOpen || Time.timeScale <= 0 || dailyRoutine == null || !dailyRoutine.IsRoutineActive)
                    agent.Motor?.Stop();
                return;
            }
            EvacuationSeconds += Time.deltaTime;
            if (Mode == "PPO")
            {
                if ((agent.transform.position - lastProgress).sqrMagnitude > .25f)
                { lastProgress = agent.transform.position; stalled = 0; }
                else stalled += Time.deltaTime;
                if (stalled >= stuckSeconds) UseFallback("PPO made less than 0.5m progress for " + stuckSeconds + " seconds");
                else if (progress.Observe(agent.transform.position, safeZone.transform.position, Time.deltaTime, loopRecoverySeconds))
                    UseFallback("PPO revisited the same area without approaching safety for " + loopRecoverySeconds + " seconds");
            }
            else if (Mode == "Fallback" || Mode == "Waiting") TickFallback();
        }
        void UseFallback(string reason)
        {
            UsedFallback = true;
            FallbackReason = reason;
            Mode = "Fallback";
            agent.StopEvacuation();
            agent.enabled = false;
            fallbackPath.Clear();
            nextPath = 0;
            Debug.LogWarning("[FireEvacuation] Fallback: " + reason + ". Chỉ đi theo tuyến không có lửa; chờ nếu bị chặn.", this);
        }
        public void ReportInferenceError(string reason)
        {
            if (started && Mode == "PPO") UseFallback("Inference error: " + reason);
        }
        void TickFallback()
        {
            if (safeZone.Contains(agent.transform.position)) { OnSafety(); return; }
            if (Time.time >= nextPath)
            { nextPath = Time.time + 2; FindSafeFallback(); pathIndex = 0; }
            if (pathIndex >= fallbackPath.Count) { Mode = "Waiting"; agent.Motor.Stop(); return; }
            Mode = "Fallback";
            Vector3 delta = fallbackPath[pathIndex] - agent.transform.position;
            delta.y = 0;
            if (delta.magnitude < .2f) { pathIndex++; return; }
            // Clamp at the current path node, including long frames/time-accelerated evaluation.
            float stepTime = Mathf.Min(Time.deltaTime, delta.magnitude / Mathf.Max(.01f, agent.Motor.speed));
            agent.Motor.Move(new Vector2(delta.x, delta.z).normalized, stepTime, agent.hazards, true);
            if (agent.Motor.Blocked) { FallbackBlockedSteps++; nextPath = 0; }
        }
        void FindSafeFallback()
        {
            fallbackPath.Clear();
            // Safety planner never provides observations or actions to PPO.
            const float cell = .8f;
            Vector3 origin = agent.transform.position, goal = safeZone.transform.position;
            int half = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(origin, goal) / cell) + 8, 12, 64);
            int width = half * 2 + 1;
            Vector2Int source = new Vector2Int(half, half);
            Vector2Int destination = new Vector2Int(half + Mathf.RoundToInt((goal.x - origin.x) / cell), half + Mathf.RoundToInt((goal.z - origin.z) / cell));
            var open = new List<Vector2Int>();
            var closed = new HashSet<Vector2Int>();
            var costs = new Dictionary<Vector2Int, int>();
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            open.Add(source);
            parent[source] = source;
            costs[source] = 0;
            Vector2Int[] directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            int visited = 0;
            bool found = false;
            while (open.Count > 0 && visited++ < 2000)
            {
                int best = 0, bestScore = int.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    var node = open[i];
                    int score = costs[node] + Mathf.Abs(node.x - destination.x) + Mathf.Abs(node.y - destination.y);
                    if (score < bestScore) { best = i; bestScore = score; }
                }
                var p = open[best];
                open.RemoveAt(best);
                if (p == destination) { found = true; break; }
                closed.Add(p);
                Vector3 from = origin + new Vector3((p.x - half) * cell, 0, (p.y - half) * cell);
                if (agent.Motor.GroundAt(from, out float fy)) from.y = fy;
                foreach (var direction in directions)
                {
                    var n = p + direction;
                    if (n.x < 0 || n.y < 0 || n.x >= width || n.y >= width || closed.Contains(n)) continue;
                    int candidateCost = costs[p] + 1;
                    if (costs.TryGetValue(n, out int knownCost) && candidateCost >= knownCost) continue;
                    Vector3 to = origin + new Vector3((n.x - half) * cell, 0, (n.y - half) * cell);
                    if (!agent.Motor.CanStep(from, to, agent.hazards, true)) continue;
                    parent[n] = p;
                    costs[n] = candidateCost;
                    if (!open.Contains(n)) open.Add(n);
                }
            }
            if (!found) return;
            var cursor = destination;
            while (cursor != source)
            {
                Vector3 point = origin + new Vector3((cursor.x - half) * cell, 0, (cursor.y - half) * cell);
                if (agent.Motor.GroundAt(point, out float y)) point.y = y;
                fallbackPath.Add(point);
                cursor = parent[cursor];
            }
            fallbackPath.Reverse();
            Vector3 last = fallbackPath.Count > 0 ? fallbackPath[fallbackPath.Count - 1] : origin;
            if (!agent.Motor.CanStep(last, goal, agent.hazards, true)) fallbackPath.Clear();
            else fallbackPath.Add(goal);
        }
        void OnSafety()
        {
            if (reached || !started || !safeZone.Contains(agent.transform.position)) return;
            foreach (var hazard in agent.hazards) if (hazard != null && hazard.Contains(agent.transform.position, agent.Motor.radius)) return;
            if (standaloneEvaluation)
            {
                reached = true; SetState(FireResidentState.Safe); Stop(); EvaluationReachedSafety?.Invoke();
            }
            else reached = incident.TryCompleteEvacuation(this);
        }
        public void Stop()
        {
            if (!started) return;
            started = false;
            agent.StopEvacuation();
            agent.enabled = false;
            if (otherControllers != null)
                for (int i = 0; i < otherControllers.Length; i++)
                    if (otherControllers[i] != null && (incident == null || !incident.HasResidentGroup || State == FireResidentState.WaitingForRescue)) otherControllers[i].enabled = otherEnabled[i];
            Mode = "Idle";
        }
        public void SetState(FireResidentState state)
        {
            State = state;
            if (state == FireResidentState.Evacuating || state == FireResidentState.Safe) RescueWasStarted = true;
        }
        public void ResetResident()
        {
            dailyRoutine?.ResetRoutine();
            Stop(); State = FireResidentState.WaitingForRescue; RescueWasStarted = false;
            EvacuationSeconds = 0; UsedFallback = false; FallbackReason = "";
            FallbackBlockedSteps = 0;
            if (agent == null) return;
            agent.StopEvacuation(); agent.enabled = false;
            if (spawnAnchor != null) agent.transform.SetPositionAndRotation(spawnAnchor.position, spawnAnchor.rotation);
            agent.gameObject.SetActive(false);
        }
        public FireResidentSaveData CaptureResident() => new FireResidentSaveData
        {
            persistentId = persistentId, state = State,
            position = agent != null ? agent.transform.position : Vector3.zero,
            rotation = agent != null ? agent.transform.rotation : Quaternion.identity,
            startedEvacuation = RescueWasStarted, reachedSafety = State == FireResidentState.Safe,
            mode = Mode, usedFallback = UsedFallback, fallbackReason = FallbackReason,
            safeSlotId = safeSlotId, elapsedSeconds = EvacuationSeconds
        };
        public void RestoreResident(FireResidentSaveData data)
        {
            dailyRoutine?.ResetRoutine();
            Stop(); State = data.state; RescueWasStarted = data.startedEvacuation;
            EvacuationSeconds = data.elapsedSeconds;
            RestoreMode(data.mode, data.fallbackReason, data.usedFallback);
            if (agent != null)
            {
                agent.StopEvacuation(); agent.enabled = false;
                agent.transform.SetPositionAndRotation(data.position, data.rotation);
            }
        }
        void OnDisable() { Stop(); }
        void OnDestroy()
        {
            if (incident != null) incident.StateChanged -= Sync;
            if (agent != null) { agent.ReachedSafety -= OnSafety; agent.InferenceFailed -= UseFallback; }
        }
    }

    /// <summary>Bounded local history: detects orbiting, but permits a new, non-repeating detour away from the goal.</summary>
    public sealed class FireEvacuationProgress
    {
        readonly Vector3[] positions = new Vector3[32];
        readonly float[] timestamps = new float[32];
        int count, next;
        float elapsed, sampleAt, bestDistance, noProgress;
        Vector3 previousGoal;
        public void Reset(Vector3 position, Vector3 goal)
        {
            count = 1; next = 1; elapsed = noProgress = 0; sampleAt = 1;
            positions[0] = position; timestamps[0] = 0; previousGoal = goal;
            bestDistance = Vector3.Distance(position, goal);
        }
        public bool Observe(Vector3 position, Vector3 goal, float deltaTime, float timeout)
        {
            if (deltaTime <= 0) return false;
            if ((goal - previousGoal).sqrMagnitude > .25f) { Reset(position, goal); return false; }
            elapsed += deltaTime;
            float distance = Vector3.Distance(position, goal);
            if (distance < bestDistance - .25f) { bestDistance = distance; noProgress = 0; }
            else noProgress += deltaTime;
            bool repeating = false;
            if (noProgress >= Mathf.Max(10, timeout))
                for (int i = 0; i < count; i++)
                    if (elapsed - timestamps[i] >= 6 && (position - positions[i]).sqrMagnitude < .75f * .75f)
                    { repeating = true; break; }
            if (elapsed >= sampleAt)
            {
                positions[next] = position; timestamps[next] = elapsed;
                next = (next + 1) % positions.Length; count = Mathf.Min(count + 1, positions.Length); sampleAt = elapsed + 1;
            }
            return repeating;
        }
    }
}
