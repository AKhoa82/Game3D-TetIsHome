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
        public FireResidentState State { get; private set; } = FireResidentState.WaitingForRescue;
        public bool RescueWasStarted { get; private set; }
        public float EvacuationSeconds { get; private set; }
        public bool debugAI;
        [Min(5)] public float stuckSeconds = 10;
        public string Mode { get; private set; } = "Idle";
        public bool UsedFallback { get; private set; }
        public string FallbackReason { get; private set; } = "";
        bool started, reached;
        Vector3 lastProgress;
        float stalled, nextPath;
        readonly List<Vector3> fallbackPath = new List<Vector3>();
        int pathIndex;
        NPCController[] otherControllers;
        bool[] otherEnabled;

        void Start()
        {
            if (incident == null || agent == null || safeZone == null) { enabled = false; return; }
            agent.ReachedSafety += OnSafety;
            agent.InferenceFailed += UseFallback;
            incident.StateChanged += Sync;
            Sync();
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
            if (!started || agent.Paused) { agent.Motor?.Stop(); return; }
            EvacuationSeconds += Time.deltaTime;
            if (Mode == "PPO")
            {
                if ((agent.transform.position - lastProgress).sqrMagnitude > .25f)
                { lastProgress = agent.transform.position; stalled = 0; }
                else stalled += Time.deltaTime;
                if (stalled >= stuckSeconds) UseFallback("PPO made less than 0.5m progress for " + stuckSeconds + " seconds");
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
            agent.Motor.Move(new Vector2(delta.x, delta.z).normalized, Time.deltaTime, agent.hazards, true);
            if (agent.Motor.Blocked) nextPath = 0;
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
            reached = incident.TryCompleteEvacuation(this);
        }
        public void Stop()
        {
            if (!started) return;
            started = false;
            agent.StopEvacuation();
            agent.enabled = false;
            if (otherControllers != null)
                for (int i = 0; i < otherControllers.Length; i++)
                    if (otherControllers[i] != null && (!incident.HasResidentGroup || State == FireResidentState.WaitingForRescue)) otherControllers[i].enabled = otherEnabled[i];
            Mode = "Idle";
        }
        public void SetState(FireResidentState state)
        {
            State = state;
            if (state == FireResidentState.Evacuating || state == FireResidentState.Safe) RescueWasStarted = true;
        }
        public void ResetResident()
        {
            Stop(); State = FireResidentState.WaitingForRescue; RescueWasStarted = false;
            EvacuationSeconds = 0; UsedFallback = false; FallbackReason = "";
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
}
