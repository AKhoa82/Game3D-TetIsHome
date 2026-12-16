using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Policies;

namespace TetIsHome.FireEvacuation
{
    /// <summary>Seeded navigation benchmark. Connectivity checks never provide a route to the Agent.</summary>
    public sealed class FireTrainingEnvironment : MonoBehaviour
    {
        public FireEvacuationAgent agent;
        public Transform start;
        public Transform fixedWaypoint;
        public BoxCollider[] randomObstacles;
        public BoxCollider[] fixedObstacles;
        public GameObject residentialGeometry;
        public BoxCollider[] residentialObstacles;
        public Vector3 residentialStart;
        public Vector3 residentialGoal;
        public Vector3 residentialWaypoint;
        public Vector3[] residentialFires;
        public int arenaIndex;
        public int baseSeed = 42817;
        public bool Baseline { get; private set; }
        public bool Evaluation { get; private set; }
        public float EpisodeTimeLimit { get; private set; } = 35f;
        System.Random random;
        int episodes, episodeSeed, waypointStage;
        int evaluationSeedStart = 30001;
        int completed, successful;
        static int totalCompleted, totalSuccessful;
        float spreadAt;
        bool spreading;
        string output;
        readonly List<Vector4> obstacleRectangles = new List<Vector4>(128);
        readonly List<Vector3> fireCircles = new List<Vector3>(3);
        readonly bool[,] visited = new bool[49, 49];
        readonly Queue<Vector2Int> connectivityQueue = new Queue<Vector2Int>(2401);
        static readonly int[] DX = { 1, -1, 0, 0 }, DZ = { 0, 0, 1, -1 };
        static float Range(System.Random r, float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTotals() { totalCompleted = totalSuccessful = 0; }

        void Start()
        {
            if (arenaIndex != 0) return;
            if (!FireEvacuationRuntime.IsTrainingSession)
                throw new InvalidOperationException("Training must use the dedicated scene or --fire-evacuation-training.");
            // Global gameplay bootstraps run independently of scenes in this project.
            // Disable their updates in the isolated training player; any lifecycle save is sandboxed.
            foreach (var behavior in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behavior.GetType().Assembly == typeof(FireTrainingEnvironment).Assembly &&
                    behavior.GetType().Namespace != typeof(FireTrainingEnvironment).Namespace)
                    behavior.enabled = false;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (Evaluation) Time.timeScale = 20;
        }

        void Awake()
        {
            string mode = FireEvacuationRuntime.Argument("--evacuation-evaluate");
            Evaluation = mode.Length > 0;
            if (Evaluation) EpisodeTimeLimit = 120f;
            Baseline = mode == "waypoint";
            if (Evaluation) int.TryParse(FireEvacuationRuntime.Argument("--evacuation-evaluation-seed", "30001"), out evaluationSeedStart);
            if (!Evaluation) int.TryParse(FireEvacuationRuntime.Argument("--evacuation-episode-offset", "0"), out episodes);
            if (Evaluation && arenaIndex != 0) { gameObject.SetActive(false); return; }
            output = FireEvacuationRuntime.Argument("--evacuation-output", Path.Combine(Application.temporaryCachePath, "fire-evaluation.csv"));
            if (Evaluation)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
                File.WriteAllText(output, "method,seed,success,collision_steps,hazard_entries,seconds,reward,fallback\n");
                var behavior = agent.GetComponent<BehaviorParameters>();
                behavior.BehaviorType = Baseline ? BehaviorType.HeuristicOnly : BehaviorType.InferenceOnly;
                if (!Baseline && behavior.Model == null)
                {
                    Debug.LogError("PPO evaluation refused: no ONNX model assigned.");
                    Application.Quit(2);
                    gameObject.SetActive(false);
                }
            }
        }
        public void ResetEpisode()
        {
            episodeSeed = Evaluation ? evaluationSeedStart + episodes : baseSeed + arenaIndex * 1000003 + episodes;
            random = new System.Random(episodeSeed);
            episodes++;
            waypointStage = 0;
            spreading = false;
            spreadAt = Range(random, 5, 15);
            // Curriculum changes geometry, not observation/reward semantics.
            float difficulty = Evaluation ? 1f : Mathf.Clamp01((episodes - 10) / 150f);
            bool residential = residentialGeometry != null && episodes % 4 == 0;
            if (residentialGeometry != null) residentialGeometry.SetActive(residential);
            // Boundary fences remain; only generic houses are replaced by the measured scene footprint.
            for (int i = 4; i < fixedObstacles.Length; i++) fixedObstacles[i].gameObject.SetActive(!residential);
            for (int attempt = 0; attempt < 100; attempt++)
            {
                agent.transform.localPosition = new Vector3(Range(random, -10, -5), 0, Range(random, -10, -6));
                agent.transform.rotation = Quaternion.Euler(0, Range(random, 0, 360), 0);
                agent.safeZone.transform.localPosition = new Vector3(Range(random, 5, 10), 0, Range(random, 6, 10));
                start.localPosition = agent.transform.localPosition;
                fixedWaypoint.localPosition = new Vector3(-8, 0, 8);
                if (residential)
                {
                    agent.transform.localPosition = residentialStart + new Vector3(Range(random, -.2f, .2f), 0, Range(random, -.2f, .2f));
                    agent.safeZone.transform.localPosition = residentialGoal;
                    start.localPosition = agent.transform.localPosition;
                    fixedWaypoint.localPosition = residentialWaypoint;
                }
                else
                {
                    if (!Evaluation)
                    {
                        float reach = Mathf.Lerp(.08f, 1f, Mathf.Clamp01((episodes - 1) / 100f));
                        agent.safeZone.transform.localPosition = Vector3.Lerp(agent.transform.localPosition, agent.safeZone.transform.localPosition, reach);
                    }
                    Quaternion rotation = Quaternion.Euler(0, random.Next(4) * 90, 0);
                    agent.transform.localPosition = rotation * agent.transform.localPosition;
                    agent.safeZone.transform.localPosition = rotation * agent.safeZone.transform.localPosition;
                    fixedWaypoint.localPosition = rotation * fixedWaypoint.localPosition;
                    start.localPosition = agent.transform.localPosition;
                }
                for (int i = 0; i < randomObstacles.Length; i++)
                {
                    var obstacle = randomObstacles[i];
                    obstacle.gameObject.SetActive(!residential && i < Mathf.CeilToInt(difficulty * randomObstacles.Length));
                    obstacle.transform.localPosition = new Vector3(Range(random, -7, 7), 1, Range(random, -5, 5));
                    obstacle.transform.localScale = new Vector3(Range(random, 1.5f, 4f), 2, Range(random, 1.5f, 4f));
                }
                for (int i = 0; i < agent.hazards.Length; i++)
                {
                    var hazard = agent.hazards[i];
                    hazard.transform.localPosition = new Vector3(Range(random, -7, 7), 0, Range(random, -5, 6));
                    hazard.radius = Range(random, .8f, 1.7f);
                    if (residential && i < residentialFires.Length) hazard.transform.localPosition = residentialFires[i];
                    hazard.gameObject.SetActive(i < Mathf.CeilToInt(difficulty * agent.hazards.Length));
                }
                Physics.SyncTransforms();
                if (Reachable()) return;
            }
            // Fail loudly instead of quietly training on an unreachable/fabricated scenario.
            string failure = $"No reachable scenario after 100 attempts: arena={arenaIndex}, seed={episodeSeed}, residential={residential}, start={start.localPosition}, goal={agent.safeZone.transform.localPosition}";
            Debug.LogError(failure);
            agent.StopEvacuation();
            enabled = false;
            if (Application.isPlaying && Application.isBatchMode) Application.Quit(3);
            throw new InvalidOperationException(failure);
        }
        bool Occupied(int x, int z)
        {
            float px = x * .5f - 12, pz = z * .5f - 12;
            foreach (var rectangle in obstacleRectangles)
                if (px >= rectangle.x && px <= rectangle.y && pz >= rectangle.z && pz <= rectangle.w) return true;
            foreach (var fire in fireCircles)
            {
                float deltaX = px - fire.x, deltaZ = pz - fire.y;
                if (deltaX * deltaX + deltaZ * deltaZ < fire.z) return true;
            }
            return false;
        }
        void CacheBox(BoxCollider box)
        {
            if (box == null || !box.gameObject.activeInHierarchy) return;
            Bounds b = box.bounds;
            Vector3 origin = transform.position;
            if (origin.y + .65f < b.min.y || origin.y + .65f > b.max.y) return;
            obstacleRectangles.Add(new Vector4(b.min.x - origin.x - .3f, b.max.x - origin.x + .3f,
                b.min.z - origin.z - .3f, b.max.z - origin.z + .3f));
        }
        void CacheGeometry()
        {
            obstacleRectangles.Clear();
            fireCircles.Clear();
            foreach (var box in fixedObstacles) CacheBox(box);
            foreach (var box in randomObstacles) CacheBox(box);
            if (residentialGeometry != null && residentialGeometry.activeInHierarchy)
                foreach (var box in residentialObstacles) CacheBox(box);
            foreach (var hazard in agent.hazards)
            {
                if (hazard == null || !hazard.Burning) continue;
                Vector3 relative = hazard.WorldCenter - transform.position;
                fireCircles.Add(new Vector3(relative.x, relative.z, (hazard.radius + .6f) * (hazard.radius + .6f)));
            }
        }
        public void PrepareGroupEpisode(int seed, int scenarioIndex)
        {
            Evaluation = true; Baseline = false; EpisodeTimeLimit = 120;
            episodes = scenarioIndex % 4; evaluationSeedStart = seed - episodes;
            ResetEpisode();
        }
        public bool GroupRouteExists(Vector3 from, Vector3 goal) => CheckConnectivity(from - transform.position, goal - transform.position);
        bool Reachable() => CheckConnectivity(start.localPosition, agent.safeZone.transform.localPosition);
        bool CheckConnectivity(Vector3 a, Vector3 b)
        {
            // Cache native Collider.bounds once per scenario, rather than once per BFS node.
            CacheGeometry();
            // Use the scenario's initial spawn, so hazard schedules do not depend on the tested policy.
            int sx = Mathf.RoundToInt(a.x * 2) + 24, sz = Mathf.RoundToInt(a.z * 2) + 24;
            int gx = Mathf.RoundToInt(b.x * 2) + 24, gz = Mathf.RoundToInt(b.z * 2) + 24;
            if (Occupied(sx, sz) || Occupied(gx, gz)) return false;
            Array.Clear(visited, 0, visited.Length);
            var queue = connectivityQueue;
            queue.Clear();
            queue.Enqueue(new Vector2Int(sx, sz));
            visited[sx, sz] = true;
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                if (p.x == gx && p.y == gz) return true;
                for (int i = 0; i < 4; i++)
                {
                    int x = p.x + DX[i], z = p.y + DZ[i];
                    if (x < 1 || x > 47 || z < 1 || z > 47 || visited[x, z] || Occupied(x, z)) continue;
                    visited[x, z] = true;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
            return false;
        }
        public void ExportOccupancy(string path)
        {
            CacheGeometry();
            using (var writer = new StreamWriter(path))
            {
                writer.WriteLine("x,z,blocked");
                for (int z = 0; z < 49; z++) for (int x = 0; x < 49; x++)
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", x * .5f - 12, z * .5f - 12, Occupied(x, z) ? 1 : 0));
            }
        }
        public void TickHazards(float seconds)
        {
            if (spreading || seconds < spreadAt || agent.hazards.Length == 0) return;
            // Grow only if the resulting layout remains reachable. Roll back otherwise.
            var hazard = agent.hazards[0];
            float radius = hazard.radius;
            hazard.radius += .5f;
            if (!Reachable()) hazard.radius = radius;
            spreading = true;
        }
        public Vector2 WaypointAction()
        {
            Vector3 point = waypointStage == 0 ? fixedWaypoint.position : agent.safeZone.transform.position;
            Vector3 delta = point - agent.transform.position;
            delta.y = 0;
            if (delta.magnitude < .15f) waypointStage = 1;
            return new Vector2(delta.x, delta.z).normalized;
        }
        public void Record(bool success, bool fire, int collisions, float seconds, float reward)
        {
            completed++;
            if (success) successful++;
            totalCompleted++;
            if (success) totalSuccessful++;
            var stats = Academy.Instance.StatsRecorder;
            stats.Add("Evacuation/SuccessRate", success ? 1 : 0);
            stats.Add("Evacuation/CollisionSteps", collisions);
            stats.Add("Evacuation/HazardEntryRate", fire ? 1 : 0);
            stats.Add("Evacuation/Seconds", seconds);
            stats.Add("Evacuation/SuccessCount", totalSuccessful, StatAggregationMethod.MostRecent);
            stats.Add("Evacuation/FailureCount", totalCompleted - totalSuccessful, StatAggregationMethod.MostRecent);
            if (!Evaluation) return;
            File.AppendAllText(output, string.Join(",", Baseline ? "waypoint" : "ppo", episodeSeed, success ? 1 : 0,
                collisions, fire ? 1 : 0, seconds.ToString("F4", CultureInfo.InvariantCulture), reward.ToString("F6", CultureInfo.InvariantCulture), 0) + "\n");
            if (completed >= 100)
            {
                Application.Quit();
            }
        }
    }
}
