using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TetIsHome.FireEvacuation;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using TMPro;
using System.Collections.Generic;
using UnityEditor.Build.Reporting;

public static class FireMultiNpcSetup
{
    public const string ScenePath = FireEvacuationSetup.Residential;
    static readonly string LogFolder = "../ML/logs";
    const string AssetFolder = "Assets/Project/AI/FireEvacuation/Residents";
    public const string EvaluationScene = "Assets/Project/AI/FireEvacuation/AI_Evaluation_FireRescueGroup.unity";
    static T Component<T>(GameObject obj) where T : Component
    { var existing = obj.GetComponent<T>(); return existing != null ? existing : obj.AddComponent<T>(); }
    static Transform Child(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing;
        var obj = new GameObject(name); obj.transform.SetParent(parent, false); return obj.transform;
    }
    static void Assign(UnityEngine.Object owner, string field, UnityEngine.Object reference)
    {
        var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = reference; data.ApplyModifiedPropertiesWithoutUndo();
    }
    static T Read<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object => new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;
    static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Inspect Multi NPC Sources")]
    public static void Inspect()
    {
        Guard(); Directory.CreateDirectory(LogFolder);
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var incident = all.Select(t => t.GetComponent<FireIncidentController>()).First(c => c != null);
        var lines = new System.Collections.Generic.List<string>();
        foreach (string field in new[] { "rescueNPC", "npcSafe", "npcAffected", "rescueWaypoint" })
        {
            var reference = Read<GameObject>(incident, field);
            Transform transform = reference != null ? reference.transform : Read<Transform>(incident, field);
            if (transform != null) lines.Add(field + " " + transform.name + " " + transform.position.ToString("F3"));
        }
        foreach (var npc in all.Select(t => t.GetComponent<NPCController>()).Where(n => n != null))
        {
            var animator = npc.GetComponentInChildren<Animator>(true);
            var renderers = npc.GetComponentsInChildren<Renderer>(true);
            lines.Add($"NPC {npc.name} | id={npc.NpcId} | pos={npc.transform.position:F3} | animator={animator?.name} | human={animator?.isHuman} | avatar={animator?.avatar?.name} | controller={AssetDatabase.GetAssetPath(animator?.runtimeAnimatorController)}");
            foreach (var r in renderers) lines.Add($"  RENDER {r.name} {r.bounds}");
        }
        foreach (var point in all.Select(t => t.GetComponent<FireHazardZone>()).Where(h => h != null))
            lines.Add($"FIRE {point.name} center={point.WorldCenter:F3} radius={point.radius:F3}");
        foreach (var t in all.Where(t => t.GetComponent<WaterWellInteraction>() != null || t.GetComponent<FireRescueInteractable>() != null))
            lines.Add($"INTERACTION {t.name} {t.position:F3} parent={t.parent?.name}");
        foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Project/Art/Characters/NPC" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) lines.Add("MODEL " + path);
        }
        File.WriteAllLines(LogFolder + "/multi-npc-inspection.txt", lines);
        Debug.Log("[FireMultiNpc] Sources inspected: " + LogFolder + "/multi-npc-inspection.txt");
    }

    [MenuItem("Tools/TetIsHome/Fire Evacuation/Configure Three Residents")]
    public static void Apply()
    {
        Guard(); Directory.CreateDirectory(LogFolder); Directory.CreateDirectory(AssetFolder);
        Directory.CreateDirectory("../ML/.local/backups");
        if (!File.Exists("../ML/.local/backups/Residential.before-group.unity"))
            File.Copy(ScenePath, "../ML/.local/backups/Residential.before-group.unity");
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var incident = all.Select(t => t.GetComponent<FireIncidentController>()).First(c => c != null);
        var primary = incident.GetComponent<FireEvacuationController>();
        if (primary == null || primary.agent == null) throw new InvalidOperationException("Existing working NPC 01 is required.");
        var woman = all.Select(t => t.GetComponent<NPCController>()).First(n => n != null && n.NpcId == "dan_lang_chi_ao_do");
        var man = all.Select(t => t.GetComponent<NPCController>()).First(n => n != null && n.NpcId == "dan_lang_chu_ao_nau");
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(FireEvacuationSetup.ModelPath);
        if (model == null) throw new InvalidOperationException("Missing trained ONNX.");
        var layout = Child(incident.transform, "EvacuationLayout");
        var hosts = Child(incident.transform, "AdditionalRescueResidents");
        var actors = new[] { primary.agent.gameObject, Actor("Resident02_Woman", woman, hosts), Actor("Resident03_Man", man, hosts) };
        var controllers = new[] { primary, Component<FireEvacuationController>(actors[1]), Component<FireEvacuationController>(actors[2]) };
        var hazards = primary.agent.hazards;
        Vector3 originalSpawn = primary.spawnAnchor != null ? primary.spawnAnchor.position : actors[0].transform.position;
        Vector3 originalSafe = primary.safeZone.transform.position;
        var used = new List<Vector3>();
        var report = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            var actor = actors[i]; var adapter = controllers[i];
            var motor = Component<FireEvacuationMotor>(actor);
            motor.animator = actor.GetComponentInChildren<Animator>(true);
            if (motor.animator == null || !motor.animator.isHuman) throw new InvalidOperationException("Invalid Humanoid: " + actor.name);
            motor.animator.applyRootMotion = false;
            motor.speed = 1.5f; motor.avoidPeers = true;
            if (i > 0)
            {
                var head = motor.animator.GetBoneTransform(HumanBodyBones.Head);
                motor.height = Mathf.Clamp(head.position.y - actor.transform.position.y + .15f, 1.3f, 2f);
                motor.radius = .27f;
                var body = Component<CapsuleCollider>(actor); body.height = motor.height; body.radius = motor.radius;
                body.center = Vector3.up * (motor.height * .5f); body.isTrigger = false;
            }
            adapter.incident = incident; adapter.persistentId = "residential.fire.resident." + (i + 1).ToString("00");
            adapter.displayName = i == 0 ? "Bé gái áo hồng" : i == 1 ? "Người phụ nữ" : "Người đàn ông";
            adapter.debugAI = false; adapter.stuckSeconds = 10;
            adapter.spawnAnchor = Child(layout, "Spawn_" + (i + 1).ToString("00"));
            Vector3 preference = i == 0 ? originalSpawn : i == 1
                ? hazards[0].WorldCenter + Vector3.right * 4 : originalSpawn + Vector3.right * 4 + Vector3.back * 5;
            preference.y = originalSpawn.y;
            Vector3 spawn = i == 0 ? originalSpawn : FindPosition(motor, preference, originalSafe, hazards, used);
            if (!CanReach(motor, spawn, originalSafe, hazards)) throw new InvalidOperationException("No measured safe route for " + actor.name);
            adapter.spawnAnchor.SetPositionAndRotation(spawn, Quaternion.LookRotation(new Vector3(originalSafe.x - spawn.x, 0, originalSafe.z - spawn.z)));
            actor.transform.SetPositionAndRotation(spawn, adapter.spawnAnchor.rotation);
            used.Add(spawn);
            FireEvacuationSetup.Behavior(actor, false, model, true);
            adapter.agent = Component<FireEvacuationAgent>(actor);
            adapter.agent.training = false; adapter.agent.discreteActions = adapter.agent.maskUnsafeActions = true;
            adapter.agent.enabled = false; adapter.agent.hazards = hazards;
            adapter.safeSlotId = "residential.fire.safe." + (i + 1).ToString("00");
            var slot = i == 0 ? primary.safeZone.transform : Child(layout, "SafeSlot_" + (i + 1).ToString("00"));
            adapter.safeZone = Component<FireSafeZone>(slot.gameObject); adapter.safeZone.radius = .35f;
            adapter.agent.safeZone = adapter.safeZone;
            var interaction = Component<FireRescueInteractable>(actor);
            Assign(interaction, "incident", incident);
            var interactData = new SerializedObject(interaction); interactData.FindProperty("residentId").stringValue = adapter.persistentId; interactData.ApplyModifiedPropertiesWithoutUndo();
            Component<FireEvacuationDiagnostics>(i == 0 ? incident.gameObject : actor).controller = adapter;
            if (i > 0)
            {
                var trigger = actor.GetComponent<BoxCollider>();
                if (trigger == null) trigger = actor.AddComponent<BoxCollider>();
                trigger.isTrigger = true; trigger.size = new Vector3(.7f, motor.height, .7f); trigger.center = Vector3.up * motor.height * .5f;
            }
            actor.SetActive(false);
            EditorUtility.SetDirty(adapter); EditorUtility.SetDirty(adapter.agent); EditorUtility.SetDirty(motor);
            report.Add(adapter.persistentId + " | " + adapter.displayName + " | spawn=" + spawn.ToString("F3") + " | height=" + motor.height.ToString("F3"));
        }
        var assignedSlots = new List<Vector3>();
        for (int i = 0; i < controllers.Length; i++)
        {
            var adapter = controllers[i];
            Vector3 preference = originalSafe + (i == 1 ? Vector3.forward * 1.6f : i == 2 ? Vector3.right * 1.6f : Vector3.zero);
            Vector3 slot = i == 0 ? originalSafe : FindPosition(adapter.agent.Motor, preference, originalSpawn, hazards, assignedSlots, 1.5f);
            adapter.safeZone.transform.position = slot; assignedSlots.Add(slot);
            if (!CanReach(adapter.agent.Motor, adapter.spawnAnchor.position, slot, hazards)) throw new InvalidOperationException("No safe path to personal slot.");
            report[i] += " | safe=" + slot.ToString("F3");
            EditorUtility.SetDirty(adapter.safeZone);
        }
        var serialized = new SerializedObject(incident); var array = serialized.FindProperty("residents"); array.arraySize = controllers.Length;
        for (int i = 0; i < controllers.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = controllers[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var hud = Read<FireIncidentHUD>(incident, "hud");
        if (hud != null)
        {
            var text = Read<TMP_Text>(hud, "npcStatusText");
            if (text != null)
            {
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(42, text.rectTransform.rect.height));
                text.enableAutoSizing = true; text.fontSizeMin = 14; text.fontSizeMax = 18;
                text.text = "Người dân: 0/3"; EditorUtility.SetDirty(text);
            }
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        File.WriteAllLines(LogFolder + "/multi-npc-layout.txt", report);
        Validate();
    }
    static GameObject Actor(string name, NPCController source, Transform parent)
    {
        var existing = parent.Find(name); if (existing != null) return existing.gameObject;
        string path = AssetFolder + "/" + name + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                var animator = source.GetComponentInChildren<Animator>(true);
                var visual = UnityEngine.Object.Instantiate(animator.gameObject, root.transform);
                visual.name = "Model"; visual.transform.localPosition = animator.transform.localPosition;
                visual.transform.localRotation = Quaternion.identity; visual.transform.localScale = animator.transform.lossyScale;
                foreach (var script in visual.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var nav in visual.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) UnityEngine.Object.DestroyImmediate(nav);
                visual.GetComponent<Animator>().applyRootMotion = false;
                prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        actor.transform.SetParent(parent, false); actor.name = name; return actor;
    }
    static bool OutsideFire(Vector3 point, FireHazardZone[] hazards, float clearance)
    {
        foreach (var h in hazards)
        {
            Vector3 gap = point - h.WorldCenter; gap.y = 0;
            if (gap.magnitude < h.radius + clearance + .2f) return false;
        }
        return true;
    }
    static Vector3 FindPosition(FireEvacuationMotor motor, Vector3 preferred, Vector3 goal, FireHazardZone[] hazards, List<Vector3> used, float separation = 1.2f)
    {
        for (int ring = 0; ring <= 8; ring++)
        for (int step = 0; step < (ring == 0 ? 1 : 16); step++)
        {
            Vector3 p = preferred + Quaternion.Euler(0, step * 22.5f, 0) * Vector3.forward * ring * .5f;
            if (!motor.GroundAt(p, out float y)) continue; p.y = y;
            if (used.Any(other => Vector3.Distance(other, p) < separation) || !OutsideFire(p, hazards, motor.radius)) continue;
            if (motor.CanStep(p, p + Vector3.right * .01f, hazards, false) && CanReach(motor, p, goal, hazards)) return p;
        }
        throw new InvalidOperationException("No terrain/collider-verified placement near " + preferred);
    }
    public static bool CanReach(FireEvacuationMotor motor, Vector3 from, Vector3 goal, FireHazardZone[] hazards)
    {
        const float cell = .6f;
        var end = new Vector2Int(Mathf.RoundToInt((goal.x - from.x) / cell), Mathf.RoundToInt((goal.z - from.z) / cell));
        int half = Mathf.Max(Mathf.Abs(end.x), Mathf.Abs(end.y)) + 8;
        var queue = new Queue<Vector2Int>(); var seen = new HashSet<Vector2Int>();
        queue.Enqueue(Vector2Int.zero); seen.Add(Vector2Int.zero);
        Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        int visits = 0;
        while (queue.Count > 0 && visits++ < 5000)
        {
            var node = queue.Dequeue();
            Vector3 a = from + new Vector3(node.x * cell, 0, node.y * cell);
            if (!motor.GroundAt(a, out float ay)) continue; a.y = ay;
            if (Vector3.Distance(a, goal) < .8f && motor.CanStep(a, goal, hazards, false)) return true;
            foreach (var direction in directions)
            {
                var next = node + direction;
                if (Mathf.Abs(next.x) > half || Mathf.Abs(next.y) > half || seen.Contains(next)) continue;
                Vector3 b = from + new Vector3(next.x * cell, 0, next.y * cell);
                if (!OutsideFire(b, hazards, motor.radius) || !motor.CanStep(a, b, hazards, false)) continue;
                seen.Add(next); queue.Enqueue(next);
            }
        }
        return false;
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Validate Three Residents")]
    public static void Validate()
    {
        var incident = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        if (incident == null || !incident.HasResidentGroup || incident.TotalResidents != 3) throw new InvalidOperationException("Expected three residents.");
        var ids = new HashSet<string>();
        var slotIds = new HashSet<string>();
        var sharedModel = incident.Residents[0].agent.GetComponent<BehaviorParameters>().Model;
        foreach (var r in incident.Residents)
        {
            var p = r.agent.GetComponent<BehaviorParameters>();
            if (!ids.Add(r.persistentId) || !slotIds.Add(r.safeSlotId) || r.spawnAnchor == null || r.safeZone == null || r.debugAI ||
                p.Model != sharedModel ||
                p.Model == null || p.BehaviorType != BehaviorType.InferenceOnly || p.BrainParameters.VectorObservationSize != 39 ||
                p.BrainParameters.ActionSpec.BranchSizes.Length != 1 || p.BrainParameters.ActionSpec.BranchSizes[0] != 9 ||
                r.agent.training || r.agent.enabled || r.agent.GetComponent<UnityEngine.AI.NavMeshAgent>() != null)
                throw new InvalidOperationException("Invalid ID/policy/movement configuration: " + r.name);
            if (r.agent.GetComponentsInChildren<NPCController>(true).Length != 0) throw new InvalidOperationException("Quest/wander controller leaked into rescue clone.");
        }
        foreach (var a in incident.Residents) foreach (var b in incident.Residents)
            if (a != b && Vector3.Distance(a.safeZone.transform.position, b.safeZone.transform.position) < 1.4f)
                throw new InvalidOperationException("Safe slots overlap.");
        foreach (var root in incident.gameObject.scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0) throw new InvalidOperationException("Missing script: " + t.name);
        FireBucketSetup.Validate(incident.gameObject.scene);
        Debug.Log("[FireMultiNpc] PASS: 3 distinct residents, shared real ONNX, independent inference, unique IDs/slots, no quest-controller clones or missing scripts, bucket references intact.");
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Create Group Evaluation Scene")]
    public static void CreateEvaluation()
    {
        Guard();
        var sourceScene = EditorSceneManager.OpenScene(ScenePath);
        var incident = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        Validate();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(FireEvacuationSetup.EnvironmentPath);
        var environment = (GameObject)PrefabUtility.InstantiatePrefab(template, scene);
        PrefabUtility.UnpackPrefabInstance(environment, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        environment.name = "GroupEvaluationArena"; environment.transform.position = Vector3.zero;
        var arena = environment.GetComponent<FireTrainingEnvironment>();
        arena.enabled = false; arena.arenaIndex = 0;
        var original = arena.agent;
        var evaluation = Component<FireGroupEvaluation>(environment); evaluation.arena = arena;
        evaluation.actors = new FireEvacuationAgent[incident.TotalResidents];
        for (int i = 0; i < incident.TotalResidents; i++)
        {
            var source = incident.Residents[i].agent;
            var actor = UnityEngine.Object.Instantiate(source.gameObject, environment.transform);
            actor.name = "EvaluationResident_" + (i + 1); actor.transform.localPosition = Vector3.zero;
            foreach (var mono in actor.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(mono is FireEvacuationAgent) && !(mono is FireEvacuationMotor) && !(mono is BehaviorParameters)) UnityEngine.Object.DestroyImmediate(mono);
            var agent = actor.GetComponent<FireEvacuationAgent>();
            agent.training = false; agent.environment = null; agent.enabled = false;
            agent.hazards = original.hazards;
            agent.safeZone = Child(environment.transform, "GroupSafeSlot_" + (i + 1)).gameObject.AddComponent<FireSafeZone>();
            agent.safeZone.radius = .35f;
            agent.Motor.speed = 2.2f;
            agent.GetComponentInChildren<Animator>(true).cullingMode = AnimatorCullingMode.AlwaysAnimate;
            evaluation.actors[i] = agent;
        }
        arena.agent = evaluation.actors[0];
        UnityEngine.Object.DestroyImmediate(original.gameObject);
        var proxy = Child(environment.transform, "PlayerColliderProxy").gameObject;
        evaluation.playerProxy = Component<CapsuleCollider>(proxy); evaluation.playerProxy.radius = .35f;
        evaluation.playerProxy.height = 1.8f; evaluation.playerProxy.center = Vector3.up * .9f; proxy.SetActive(false);
        var camera = Child(environment.transform, "EvaluationCamera").gameObject.AddComponent<Camera>();
        camera.transform.position = new Vector3(22, 24, -25); camera.transform.LookAt(Vector3.zero);
        var light = Child(environment.transform, "EvaluationLight").gameObject.AddComponent<Light>();
        light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50, -35, 0);
        EditorSceneManager.SaveScene(scene, EvaluationScene);
        EditorSceneManager.CloseScene(sourceScene, false);
        AssetDatabase.SaveAssets();
        Debug.Log("[FireMultiNpc] Isolated group evaluation scene saved; main build scenes unchanged.");
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Build Group Evaluation Player")]
    public static void BuildEvaluation()
    {
        Guard(); Directory.CreateDirectory("../ML/builds/group");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { EvaluationScene }, locationPathName = "../ML/builds/group/FireGroupEvaluation.exe",
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development | BuildOptions.CompressWithLz4
        });
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Group evaluation build failed: " + report.summary.result);
        Debug.Log("[FireMultiNpc] Group evaluation build succeeded: " + report.summary.totalSize + " bytes.");
    }
}
