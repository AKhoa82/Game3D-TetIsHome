using System;
using System.IO;
using System.Linq;
using System.Text;
using TetIsHome.FireEvacuation;
using Unity.InferenceEngine;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FireEvacuationSetup
{
    public const string Root = "Assets/Project/AI/FireEvacuation";
    public const string ScenePath = Root + "/AI_Training_FireRescue.unity";
    public const string Residential = "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
    public const string ModelPath = Root + "/FireEvacuation.onnx";
    public const string AgentPath = Root + "/FireEvacuationAgent.prefab";
    public const string EnvironmentPath = Root + "/FireTrainingEnvironment.prefab";

    static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before setup.");
        Directory.CreateDirectory(Root);
    }
    static T Component<T>(GameObject go) where T : Component
    { var existing = go.GetComponent<T>(); return existing != null ? existing : go.AddComponent<T>(); }
    static T Reference<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object =>
        new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;
    static void Assign(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(owner);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    static FireIncidentController Incident(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(r => r.GetComponentsInChildren<FireIncidentController>(true)).Single();

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Inspect Residential Geometry")]
    public static void Inspect()
    {
        Guard();
        var scene = EditorSceneManager.OpenScene(Residential, OpenSceneMode.Single);
        var incident = Incident(scene);
        var npc = Reference<GameObject>(incident, "rescueNPC");
        var safe = Reference<GameObject>(incident, "npcSafe");
        var waypoint = Reference<Transform>(incident, "rescueWaypoint");
        var animator = Reference<Animator>(incident, "rescueAnimator");
        var report = new StringBuilder();
        report.AppendLine($"NPC={npc.transform.position:F3}, safe={safe.transform.position:F3}, waypoint={waypoint.position:F3}");
        report.AppendLine($"Animator={animator.name}, controller={AssetDatabase.GetAssetPath(animator.runtimeAnimatorController)}, human={animator.isHuman}, rootMotion={animator.applyRootMotion}");
        foreach (var col in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true)))
        {
            if (!col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy) continue;
            var b = col.bounds;
            if (b.SqrDistance(npc.transform.position) > 45 * 45) continue;
            report.AppendLine($"{Hierarchy(col.transform)} | {col.GetType().Name} | layer={LayerMask.LayerToName(col.gameObject.layer)} | center={b.center:F3} | size={b.size:F3}");
        }
        Directory.CreateDirectory("../ML/logs");
        File.WriteAllText("../ML/logs/residential-geometry.txt", report.ToString());
        Debug.Log(report.ToString().Split('\n')[0]);
    }
    static string Hierarchy(Transform t) => t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;
    static GameObject Empty(string name, Transform parent, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go;
    }
    static BoxCollider Box(string name, Transform parent, Vector3 position, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Training_" + name.Split('_')[0] + ".mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            AssetDatabase.CreateAsset(material, Root + "/Training_" + name.Split('_')[0] + ".mat");
        }
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go.GetComponent<BoxCollider>();
    }
    internal static void Behavior(GameObject go, bool training, ModelAsset model, bool discrete = false)
    {
        var behavior = Component<BehaviorParameters>(go);
        behavior.BehaviorName = "FireEvacuation";
        behavior.BrainParameters.VectorObservationSize = FireEvacuationAgent.ObservationCount;
        behavior.BrainParameters.NumStackedVectorObservations = 1;
        behavior.BrainParameters.ActionSpec = discrete ? ActionSpec.MakeDiscrete(9) : ActionSpec.MakeContinuous(2);
        behavior.BehaviorType = training ? BehaviorType.Default : (model != null ? BehaviorType.InferenceOnly : BehaviorType.HeuristicOnly);
        behavior.Model = model;
        behavior.InferenceDevice = InferenceDevice.Burst;
        behavior.UseChildSensors = false;
        behavior.DeterministicInference = false;
    }
    static bool ModelIsDiscrete(ModelAsset model)
    {
        var graph = ModelLoader.Load(model);
        bool discrete = graph.outputs.Any(output => output.name == "discrete_actions");
        bool continuous = graph.outputs.Any(output => output.name == "continuous_actions");
        if (discrete == continuous) throw new InvalidOperationException("Expected a PPO model with exactly one supported action space.");
        return discrete;
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Create Training Assets")]
    public static void CreateTraining()
    {
        Guard();
        var source = EditorSceneManager.OpenScene(Residential, OpenSceneMode.Single);
        var incident = Incident(source);
        var npc = Reference<GameObject>(incident, "rescueNPC");
        var actualSafe = Reference<GameObject>(incident, "npcSafe");
        var actualWaypoint = Reference<Transform>(incident, "rescueWaypoint");
        Vector3 origin = (npc.transform.position + actualSafe.transform.position) * .5f;
        origin.y = 0;
        Vector3 measuredStart = npc.transform.position - origin;
        Vector3 measuredGoal = actualSafe.transform.position - origin;
        Vector3 measuredWaypoint = actualWaypoint.position - origin;
        var fireArray = new SerializedObject(incident).FindProperty("firePoints");
        Vector3[] measuredFires = Enumerable.Range(0, fireArray.arraySize).Select(i =>
        {
            var point = (GameObject)fireArray.GetArrayElementAtIndex(i).objectReferenceValue;
            var box = point.GetComponent<BoxCollider>();
            Vector3 position = (box != null ? point.transform.TransformPoint(box.center) : point.transform.position) - origin;
            position.y = 0;
            return position;
        }).ToArray();
        var proxy = new GameObject("MeasuredResidentialGeometry");
        // Rasterize real ground-level collider footprints; merge adjacent cells into boxes.
        // Sampling is conservative (clearance), and is only environment geometry, never a policy route.
        var candidates = source.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true))
            .Where(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy && !(c is TerrainCollider) &&
                !c.transform.IsChildOf(npc.transform) && !c.transform.IsChildOf(actualSafe.transform) &&
                c.bounds.max.y > .35f && c.bounds.min.y < 1.3f && c.bounds.size.x < 24 && c.bounds.size.z < 24).ToArray();
        const int cells = 48;
        const float resolution = .5f;
        bool[,] occupied = new bool[cells, cells];
        for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                Bounds cellBounds = new Bounds(origin + new Vector3(-12 + (x + .5f) * resolution, .7f, -12 + (z + .5f) * resolution), new Vector3(resolution, 1.2f, resolution));
                occupied[x, z] = candidates.Any(c => c.bounds.Intersects(cellBounds));
            }
        int proxyCount = 0;
        for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                if (!occupied[x, z]) continue;
                int endX = x + 1;
                while (endX < cells && occupied[endX, z]) endX++;
                int endZ = z + 1;
                while (endZ < cells && Enumerable.Range(x, endX - x).All(ix => occupied[ix, endZ])) endZ++;
                for (int iz = z; iz < endZ; iz++) for (int ix = x; ix < endX; ix++) occupied[ix, iz] = false;
                Box("Measured_" + proxyCount++, proxy.transform, new Vector3(-12 + (x + endX) * resolution * .5f, .75f, -12 + (z + endZ) * resolution * .5f),
                    new Vector3((endX - x) * resolution, 1.5f, (endZ - z) * resolution), new Color(.45f, .3f, .18f));
            }
        PrefabUtility.SaveAsPrefabAsset(proxy, Root + "/ResidentialCollisionTemplate.prefab");
        UnityEngine.Object.DestroyImmediate(proxy);
        var clone = UnityEngine.Object.Instantiate(npc);
        clone.name = "FireEvacuationAgent";
        clone.SetActive(false);
        clone.transform.SetParent(null);
        clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var previousAgent in clone.GetComponentsInChildren<FireEvacuationAgent>(true)) UnityEngine.Object.DestroyImmediate(previousAgent);
        foreach (var script in clone.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
        var motor = Component<FireEvacuationMotor>(clone);
        motor.animator = clone.GetComponentInChildren<Animator>(true);
        motor.animator.applyRootMotion = false;
        var existingModel = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        bool discretePolicy = existingModel == null || ModelIsDiscrete(existingModel);
        Behavior(clone, true, existingModel, discretePolicy);
        var agent = Component<FireEvacuationAgent>(clone);
        agent.discreteActions = discretePolicy;
        agent.maskUnsafeActions = discretePolicy;
        agent.training = true;
        PrefabUtility.SaveAsPrefabAsset(clone, AgentPath);
        UnityEngine.Object.DestroyImmediate(clone);

        var trainingScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var environmentRoot = new GameObject("FireTrainingEnvironment");
        var env = environmentRoot.AddComponent<FireTrainingEnvironment>();
        env.residentialGeometry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/ResidentialCollisionTemplate.prefab"), trainingScene);
        env.residentialGeometry.transform.SetParent(environmentRoot.transform, false);
        env.residentialObstacles = env.residentialGeometry.GetComponentsInChildren<BoxCollider>(true);
        env.residentialStart = measuredStart;
        env.residentialGoal = measuredGoal;
        env.residentialWaypoint = measuredWaypoint;
        env.residentialFires = measuredFires;
        Box("Ground", environmentRoot.transform, new Vector3(0, -.1f, 0), new Vector3(26, .2f, 26), new Color(.32f, .28f, .17f));
        var boundaries = new[]
        {
            Box("Fence_N", environmentRoot.transform, new Vector3(0, 1, 13), new Vector3(26, 2, .3f), Color.gray),
            Box("Fence_S", environmentRoot.transform, new Vector3(0, 1, -13), new Vector3(26, 2, .3f), Color.gray),
            Box("Fence_E", environmentRoot.transform, new Vector3(13, 1, 0), new Vector3(.3f, 2, 26), Color.gray),
            Box("Fence_W", environmentRoot.transform, new Vector3(-13, 1, 0), new Vector3(.3f, 2, 26), Color.gray),
            Box("House_01", environmentRoot.transform, new Vector3(-3, 1, -1), new Vector3(3, 2, 6), new Color(.6f, .3f, .18f)),
            Box("House_02", environmentRoot.transform, new Vector3(4, 1, 3), new Vector3(3, 2, 5), new Color(.6f, .3f, .18f))
        };
        env.fixedObstacles = boundaries;
        env.randomObstacles = Enumerable.Range(0, 3).Select(i => Box("Obstacle_" + i, environmentRoot.transform,
            new Vector3(0, 1, 0), Vector3.one * 2, new Color(.4f, .45f, .25f))).ToArray();
        var agentGO = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AgentPath), trainingScene);
        agentGO.transform.SetParent(environmentRoot.transform, false);
        env.agent = agentGO.GetComponent<FireEvacuationAgent>();
        env.agent.environment = env;
        env.agent.training = true;
        env.agent.enabled = true;
        env.start = Empty("EpisodeStart", environmentRoot.transform, new Vector3(-8, 0, -8)).transform;
        env.fixedWaypoint = Empty("FixedWaypointBaseline", environmentRoot.transform, new Vector3(-8, 0, 8)).transform;
        env.agent.safeZone = Empty("SafeZone", environmentRoot.transform, new Vector3(8, 0, 8)).AddComponent<FireSafeZone>();
        env.agent.hazards = Enumerable.Range(0, 3).Select(i =>
        {
            var fire = Empty("FireHazard_0" + (i + 1), environmentRoot.transform, new Vector3(i * 3, 0, 0));
            var hazard = fire.AddComponent<FireHazardZone>();
            var visual = Box("Flame_" + i, fire.transform, new Vector3(0, .35f, 0), new Vector3(1.8f, .7f, 1.8f), Color.red);
            UnityEngine.Object.DestroyImmediate(visual);
            return hazard;
        }).ToArray();
        agentGO.SetActive(true);
        PrefabUtility.SaveAsPrefabAsset(environmentRoot, EnvironmentPath);
        UnityEngine.Object.DestroyImmediate(environmentRoot);
        for (int i = 0; i < 8; i++)
        {
            var arena = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath), trainingScene);
            arena.name = "TrainingArena_" + i;
            arena.transform.position = new Vector3(i % 4 * 40, 0, i / 4 * 40);
            arena.GetComponent<FireTrainingEnvironment>().arenaIndex = i;
        }
        var camera = new GameObject("TrainingCamera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(40, 65, -15), Quaternion.Euler(65, 0, 0));
        var light = new GameObject("TrainingLight").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(55, -30, 0);
        EditorSceneManager.SaveScene(trainingScene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[FireEvacuationSetup] Training scene saved; eight independent seeded arenas, no production build-settings changes.");
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Build Training Player")]
    public static void BuildTraining()
    {
        Guard();
        string destination = FireEvacuationRuntime.Argument("--evacuation-build-output", "../ML/builds/FireTraining.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination)));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = destination,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Training player build failed: " + report.summary.result);
        Debug.Log("[FireEvacuationSetup] Training build succeeded: " + report.summary.totalSize + " bytes");
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Integrate Trained Model")]
    public static void IntegrateTrainedModel()
    {
        Guard();
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (model == null) throw new InvalidOperationException("A real imported ONNX model is required before integration.");
        var scene = EditorSceneManager.OpenScene(Residential, OpenSceneMode.Single);
        var incident = Incident(scene);
        var npc = Reference<GameObject>(incident, "rescueNPC");
        var safeNPC = Reference<GameObject>(incident, "npcSafe");
        var animator = Reference<Animator>(incident, "rescueAnimator");
        if (npc.GetComponent<UnityEngine.AI.NavMeshAgent>() != null) throw new InvalidOperationException("Review conflicting NavMeshAgent before integration.");
        var adapter = Component<FireEvacuationController>(incident.gameObject);
        adapter.incident = incident;
        Component<FireEvacuationDiagnostics>(incident.gameObject).controller = adapter;
        var safeObject = incident.transform.Find("EvacuationSafeZone");
        if (safeObject == null) safeObject = Empty("EvacuationSafeZone", incident.transform, Vector3.zero).transform;
        safeObject.position = safeNPC.transform.position;
        adapter.safeZone = Component<FireSafeZone>(safeObject.gameObject);
        var motor = Component<FireEvacuationMotor>(npc);
        motor.animator = animator;
        motor.speed = new SerializedObject(incident).FindProperty("rescueMoveSpeed").floatValue;
        var body = npc.GetComponent<CapsuleCollider>();
        if (body != null)
        {
            motor.radius = body.radius * Mathf.Max(npc.transform.lossyScale.x, npc.transform.lossyScale.z);
            motor.height = body.height * npc.transform.lossyScale.y;
        }
        animator.applyRootMotion = false;
        bool discrete = ModelIsDiscrete(model);
        Behavior(npc, false, model, discrete);
        adapter.agent = Component<FireEvacuationAgent>(npc);
        adapter.agent.discreteActions = discrete;
        adapter.agent.maskUnsafeActions = discrete;
        adapter.agent.training = false;
        adapter.agent.enabled = false;
        adapter.agent.safeZone = adapter.safeZone;
        var firePoints = new SerializedObject(incident).FindProperty("firePoints");
        adapter.agent.hazards = new FireHazardZone[firePoints.arraySize];
        for (int i = 0; i < firePoints.arraySize; i++)
        {
            var point = (GameObject)firePoints.GetArrayElementAtIndex(i).objectReferenceValue;
            var hazard = Component<FireHazardZone>(point);
            hazard.incident = incident;
            hazard.firePoint = point;
            var box = point.GetComponent<BoxCollider>();
            hazard.localCenter = box != null ? box.center : Vector3.zero;
            hazard.radius = box != null ? Mathf.Max(box.size.x * point.transform.lossyScale.x, box.size.z * point.transform.lossyScale.z) * .5f + .25f : 1.4f;
            adapter.agent.hazards[i] = hazard;
        }
        Assign(incident, "evacuation", adapter);
        // Persist the final policy mode after all required components/references exist.
        var policySerialized = new SerializedObject(npc.GetComponent<BehaviorParameters>());
        policySerialized.FindProperty("m_BehaviorType").enumValueIndex = (int)BehaviorType.InferenceOnly;
        policySerialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(npc.GetComponent<BehaviorParameters>());
        EditorUtility.SetDirty(adapter.agent);
        EditorUtility.SetDirty(adapter);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[FireEvacuationSetup] Imported ONNX assigned, inference-only. Rescue starts only through E/incident state.");
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Prepare Evaluation Player")]
    public static void PrepareEvaluationBuild()
    {
        Guard();
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (model == null) throw new InvalidOperationException("Cannot evaluate without an imported trained model.");
        var contents = PrefabUtility.LoadPrefabContents(AgentPath);
        try
        {
            bool discrete = ModelIsDiscrete(model);
            contents.GetComponent<FireEvacuationAgent>().discreteActions = discrete;
            contents.GetComponent<FireEvacuationAgent>().maskUnsafeActions = discrete;
            Behavior(contents, true, model, discrete);
            PrefabUtility.SaveAsPrefabAsset(contents, AgentPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();
        BuildTraining();
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Validate Integration")]
    public static void ValidateIntegration()
    {
        Guard();
        var scene = EditorSceneManager.OpenScene(Residential, OpenSceneMode.Single);
        var incident = Incident(scene);
        var adapter = Reference<FireEvacuationController>(incident, "evacuation");
        if (adapter == null || adapter.incident != incident || adapter.agent == null || adapter.safeZone == null)
            throw new InvalidOperationException("Missing evacuation reference.");
        var behavior = adapter.agent.GetComponent<BehaviorParameters>();
        if (behavior.Model == null || behavior.BehaviorType != BehaviorType.InferenceOnly ||
            behavior.BrainParameters.VectorObservationSize != FireEvacuationAgent.ObservationCount ||
            (adapter.agent.discreteActions ? behavior.BrainParameters.ActionSpec.NumDiscreteActions != 1 : behavior.BrainParameters.ActionSpec.NumContinuousActions != 2) || adapter.agent.training || adapter.agent.enabled)
            throw new InvalidOperationException("Wrong inference/activation configuration.");
        if (adapter.agent.hazards.Length != 3 || adapter.agent.hazards.Any(h => h == null || h.incident != incident || h.firePoint != h.gameObject))
            throw new InvalidOperationException("Invalid live fire sensors.");
        if (adapter.agent.GetComponent<UnityEngine.AI.NavMeshAgent>() != null)
            throw new InvalidOperationException("Second movement owner on rescue NPC.");
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                    throw new InvalidOperationException("Missing script: " + Hierarchy(t));
        FireBucketSetup.Validate(scene);
        Debug.Log("[FireEvacuationSetup] PASS: imported ONNX, inference-only, 39 observations, matching action spec, E-gated disabled agent, 3 live hazards, one movement owner, existing bucket/rescue references intact.");
    }

    public static void DiagnoseTraining()
    {
        Guard();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var env = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FireTrainingEnvironment>(true)).First();
        try
        {
            for (int i = 0; i < 8; i++)
            {
                env.ResetEpisode();
                Vector3 before = env.agent.transform.position;
                env.agent.Motor.Move(Vector2.right, .02f);
                Debug.Log($"Scenario {i}: start={before}, end={env.agent.transform.position}, blocked={env.agent.Motor.Blocked}");
            }
        }
        finally { env.ExportOccupancy("../ML/logs/training-occupancy.csv"); }
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Build Unmasked Pretraining Player")]
    public static void BuildDiscreteExperiment()
    {
        Guard();
        var contents = PrefabUtility.LoadPrefabContents(AgentPath);
        try
        {
            contents.GetComponent<FireEvacuationAgent>().discreteActions = true;
            contents.GetComponent<FireEvacuationAgent>().maskUnsafeActions = false;
            Behavior(contents, true, null, true);
            PrefabUtility.SaveAsPrefabAsset(contents, AgentPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();
        BuildTraining();
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Build Safety Training Player")]
    public static void BuildMaskedTraining()
    {
        Guard();
        var contents = PrefabUtility.LoadPrefabContents(AgentPath);
        try
        {
            var agent = contents.GetComponent<FireEvacuationAgent>();
            agent.discreteActions = true;
            agent.maskUnsafeActions = true;
            Behavior(contents, true, null, true);
            PrefabUtility.SaveAsPrefabAsset(contents, AgentPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();
        BuildTraining();
    }
    public static void BuildGameSmoke()
    {
        Guard();
        Directory.CreateDirectory("../ML/builds/game");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = "../ML/builds/game/TetIsHome.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development | BuildOptions.CompressWithLz4
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Gameplay build failed: " + report.summary.result);
        File.WriteAllText("../ML/logs/game-build-result.json", JsonUtility.ToJson(new GameBuildResult
        { succeeded = true, bytes = report.summary.totalSize, seconds = report.summary.totalTime.TotalSeconds }, true));
    }
    [Serializable] sealed class GameBuildResult { public bool succeeded; public ulong bytes; public double seconds; }
}
