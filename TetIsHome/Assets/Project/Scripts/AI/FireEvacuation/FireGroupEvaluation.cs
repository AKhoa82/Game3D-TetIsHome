using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Unity.MLAgents.Policies;

namespace TetIsHome.FireEvacuation
{
    /// <summary>PPO-only held-out group benchmark. Never awards quests, coins or trust.</summary>
    public sealed class FireGroupEvaluation : MonoBehaviour
    {
        public FireTrainingEnvironment arena;
        public FireEvacuationAgent[] actors;
        public CapsuleCollider playerProxy;
        public int defaultGroups = 100;
        public float deadline = 120;
        int index, groups, seedBase = 40001, category, scenarioOffset;
        bool trace;
        bool recovery;
        FireEvacuationController[] adapters;
        float nextTrace;
        float time;
        bool[] started, done, succeeded;
        float[] delay, resultTime, stationary, minSeparation;
        int[] hazardEntries, stuckPeriods;
        Vector3[] progress, initialSpawns, boxPosition, boxScale;
        Vector3 proxyStart;
        StreamWriter csv;
        System.Random random;
        static readonly string[] Names = { "randomized", "narrow_passage", "head_on", "waiting_peer", "growing_fire", "player_block", "staggered" };
        void Start()
        {
            if (SceneManagerName() != FireEvacuationRuntime.GroupEvaluationScene || actors == null || actors.Length != 3)
            { Debug.LogError("Group evaluation requires its isolated three-agent scene."); enabled = false; return; }
            foreach (var behavior in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behavior != this && behavior.GetType().Assembly == typeof(GameSession).Assembly && behavior.GetType().Namespace != typeof(FireGroupEvaluation).Namespace)
                    behavior.enabled = false;
            groups = int.TryParse(FireEvacuationRuntime.Argument("--evacuation-group-count", "100"), out int count) ? count : defaultGroups;
            if (int.TryParse(FireEvacuationRuntime.Argument("--evacuation-evaluation-seed", "40001"), out int seed)) seedBase = seed;
            int.TryParse(FireEvacuationRuntime.Argument("--evacuation-group-offset", "0"), out scenarioOffset);
            trace = FireEvacuationRuntime.Argument("--evacuation-group-trace") == "true";
            recovery = FireEvacuationRuntime.Argument("--evacuation-group-recovery") == "true";
            Time.timeScale = 20; Application.targetFrameRate = -1;
            string output = FireEvacuationRuntime.Argument("--evacuation-group-output", "group-100.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            csv = new StreamWriter(output); csv.WriteLine("group_seed,scenario,npc,success,seconds,blocked_steps,hazard_entries,stuck_periods,min_peer_separation,decisions,fallback_used");
            int n = actors.Length;
            started = new bool[n]; done = new bool[n]; succeeded = new bool[n]; delay = new float[n]; resultTime = new float[n];
            stationary = new float[n]; minSeparation = new float[n]; hazardEntries = new int[n]; stuckPeriods = new int[n]; progress = new Vector3[n]; initialSpawns = new Vector3[n];
            boxPosition = arena.fixedObstacles.Select(b => b.transform.localPosition).ToArray();
            boxScale = arena.fixedObstacles.Select(b => b.transform.localScale).ToArray();
            adapters = new FireEvacuationController[n];
            for (int i = 0; i < n; i++)
            {
                int actor = i;
                if (!recovery) actors[i].ReachedSafety += () => Arrived(actor);
                else
                {
                    var adapter = actors[i].gameObject.AddComponent<FireEvacuationController>();
                    adapter.agent = actors[i]; adapter.safeZone = actors[i].safeZone;
                    adapter.EvaluationReachedSafety += () => Arrived(actor); adapters[i] = adapter;
                }
            }
            BeginGroup();
        }
        static string SceneManagerName() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        void BeginGroup()
        {
            time = 0; nextTrace = 10; category = (index + scenarioOffset) % Names.Length; random = new System.Random(seedBase + index);
            playerProxy.gameObject.SetActive(false);
            foreach (var actor in actors) { actor.StopEvacuation(); actor.enabled = false; actor.gameObject.SetActive(false); }
            if (recovery) foreach (var adapter in adapters) adapter.ResetResident();
            for (int j = 0; j < boxPosition.Length; j++)
            { arena.fixedObstacles[j].transform.localPosition = boxPosition[j]; arena.fixedObstacles[j].transform.localScale = boxScale[j]; }
            arena.PrepareGroupEpisode(seedBase + index, index + scenarioOffset);
            Vector3 start = actors[0].transform.position, goal = actors[0].safeZone.transform.position;
            if (category == 1 || category == 2)
            {
                arena.residentialGeometry.SetActive(false);
                foreach (var obstacle in arena.randomObstacles) obstacle.gameObject.SetActive(false);
                foreach (var fire in actors[0].hazards) fire.gameObject.SetActive(false);
                float width = 2f + (float)random.NextDouble() * .3f;
                for (int i = 4; i < 6; i++)
                {
                    var wall = arena.fixedObstacles[i]; wall.gameObject.SetActive(true);
                    // Fill the side areas to the arena boundary: crossing agents really
                    // must share the passage, rather than bypassing thin corridor walls.
                    wall.transform.localPosition = new Vector3((i == 4 ? -1 : 1) * (width * .5f + 5.65f), 1, 0);
                    wall.transform.localScale = new Vector3(11.3f, 2, 14);
                }
                start = arena.transform.position + Vector3.back * 8.7f; goal = arena.transform.position + Vector3.forward * 9;
            }
            Physics.SyncTransforms();
            Vector3 direction = (goal - start).normalized, side = new Vector3(direction.z, 0, -direction.x);
            var usedGoals = new System.Collections.Generic.List<Vector3>();
            var usedStarts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < actors.Length; i++)
            {
                Vector3 desiredGoal = goal + side * (i - 1) * 1.6f;
                Vector3 desiredStart = start + side * (i - 1) * 1.15f - direction * (i == 1 ? .7f : 0);
                if (category == 2 && i == 1) { desiredStart = goal; desiredGoal = start; }
                if (category == 3 && i == 1) desiredStart = start + direction * 1.3f;
                Vector3 slot = FindStand(actors[i].Motor, desiredGoal, start, usedGoals, 1.4f);
                actors[i].safeZone.transform.position = slot; usedGoals.Add(slot);
                Vector3 spawn = FindStand(actors[i].Motor, desiredStart, slot, usedStarts, .9f);
                actors[i].transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(slot - spawn)); usedStarts.Add(spawn);
                started[i] = done[i] = succeeded[i] = false; resultTime[i] = stationary[i] = 0; minSeparation[i] = 100;
                hazardEntries[i] = stuckPeriods[i] = 0; progress[i] = initialSpawns[i] = spawn;
                delay[i] = category == 6 ? i * 3 : category == 3 && i == 1 ? 6 : 0;
            }
            if (category == 5)
            {
                proxyStart = actors[0].transform.position + direction * 1.2f;
                playerProxy.transform.position = proxyStart; playerProxy.gameObject.SetActive(true);
            }
            foreach (var actor in actors) actor.gameObject.SetActive(true);
            Physics.SyncTransforms();
        }
        Vector3 FindStand(FireEvacuationMotor motor, Vector3 preferred, Vector3 otherEnd, System.Collections.Generic.List<Vector3> used, float spacing)
        {
            for (int ring = 0; ring < 9; ring++) for (int angle = 0; angle < (ring == 0 ? 1 : 16); angle++)
            {
                Vector3 candidate = preferred + Quaternion.Euler(0, angle * 22.5f, 0) * Vector3.forward * ring * .45f;
                if (!motor.GroundAt(candidate, out float y)) continue; candidate.y = y;
                if (used.Any(p => Vector3.Distance(p, candidate) < spacing) || actors[0].hazards.Any(h => h.Contains(candidate, .5f)) ||
                    !motor.CanStep(candidate, candidate + Vector3.right * .01f, actors[0].hazards, true) ||
                    !arena.GroupRouteExists(candidate, otherEnd)) continue;
                return candidate;
            }
            throw new InvalidOperationException("Cannot generate reachable group: seed=" + (seedBase + index) + " scenario=" + Names[category]);
        }
        void FixedUpdate()
        {
            if (csv == null || UIState.IsMenuOpen || Time.timeScale <= 0) return;
            time += Time.fixedDeltaTime;
            if (trace && time >= nextTrace)
            {
                nextTrace += 20;
                foreach (var actor in actors) Debug.Log($"[GroupTrace] seed={seedBase + index} t={time:F1} actor={actor.name} at={actor.transform.position:F3} goal={actor.safeZone.transform.position:F3} action={actor.CurrentAction} blocked={actor.Motor.LastRejection}");
            }
            if (category == 4)
            {
                float before = actors[0].hazards[0].radius;
                arena.TickHazards(time);
                if (actors[0].hazards[0].radius != before)
                    for (int i = 0; i < actors.Length; i++)
                        if (!arena.GroupRouteExists(initialSpawns[i], actors[i].safeZone.transform.position))
                        { actors[0].hazards[0].radius = before; break; }
            }
            if (category == 5 && time > 10)
            {
                playerProxy.transform.position = proxyStart + Vector3.right * Mathf.Min(3, (time - 10) * 2);
                Physics.SyncTransforms();
            }
            for (int i = 0; i < actors.Length; i++)
            {
                if (!started[i] && time >= delay[i])
                {
                    var behavior = actors[i].GetComponent<BehaviorParameters>();
                    if (behavior.Model == null || behavior.BehaviorType != BehaviorType.InferenceOnly) throw new InvalidOperationException("Evaluation requires a real inference model.");
                    if (recovery) adapters[i].BeginStandaloneEvaluation();
                    else { actors[i].enabled = true; actors[i].BeginEvacuation(); }
                    started[i] = true;
                }
                for (int j = 0; j < actors.Length; j++) if (i != j)
                    minSeparation[i] = Mathf.Min(minSeparation[i], Vector3.Distance(actors[i].transform.position, actors[j].transform.position));
                if (!started[i] || done[i]) continue;
                if (Vector3.Distance(progress[i], actors[i].transform.position) > .25f) { stationary[i] = 0; progress[i] = actors[i].transform.position; }
                else stationary[i] += Time.fixedDeltaTime;
                if (stationary[i] >= 10) { stuckPeriods[i]++; stationary[i] = 0; }
                if (actors[i].hazards.Any(h => h.Contains(actors[i].transform.position, actors[i].Motor.radius)))
                { hazardEntries[i]++; FinishActor(i, false); }
                else if (time >= deadline) FinishActor(i, false);
            }
            if (!done.All(x => x)) return;
            for (int i = 0; i < actors.Length; i++)
                csv.WriteLine(string.Join(",", seedBase + index, Names[category], i + 1, succeeded[i] ? 1 : 0,
                    resultTime[i].ToString("F3", CultureInfo.InvariantCulture), actors[i].Collisions + (recovery ? adapters[i].FallbackBlockedSteps : 0), hazardEntries[i], stuckPeriods[i],
                    minSeparation[i].ToString("F4", CultureInfo.InvariantCulture), actors[i].DecisionCount, recovery && adapters[i].UsedFallback ? 1 : 0));
            csv.Flush();
            if (++index >= groups) { csv.Dispose(); csv = null; Debug.Log("[FireGroupEvaluation] Completed " + groups + " actual PPO groups."); Application.Quit(0); return; }
            BeginGroup();
        }
        void Arrived(int i) { if (started[i] && !done[i]) FinishActor(i, true); }
        void FinishActor(int i, bool success)
        {
            if (!success) Debug.LogWarning($"[GroupTimeout] seed={seedBase + index} scenario={Names[category]} npc={i + 1} at={actors[i].transform.position:F3} goal={actors[i].safeZone.transform.position:F3} reason={(hazardEntries[i] > 0 ? "hazard" : "deadline")}");
            done[i] = true; succeeded[i] = success; resultTime[i] = Mathf.Max(0, time - delay[i]);
            actors[i].StopEvacuation(); actors[i].enabled = false;
            if (recovery) adapters[i].Stop();
        }
        void OnDestroy() { csv?.Dispose(); csv = null; }
    }
}
