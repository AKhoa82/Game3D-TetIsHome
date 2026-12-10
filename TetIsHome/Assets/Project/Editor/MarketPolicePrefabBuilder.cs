using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Builds the two market officers from the supplied rigged FBX files.</summary>
public static class MarketPolicePrefabBuilder
{
    private const string Art = "Assets/Project/Art/Characters/NPC/Police";
    private const string Prefabs = "Assets/Project/Resources/Police";
    private const string Animations = "Assets/Project/Animations/NPC";
    private const string WalkPath = "Assets/Project/Animations/Player/SourceFBX/Meshy_AI_Brown_Linen_Boy_biped_Animation_Walking_withSkin.fbx";
    private const string MarketScene = "Assets/Project/Scenes/04_Market/MapCho.unity";

    [MenuItem("Tools/Tet Is Home/Assets/Place Police In Open Market Scene")]
    public static void PlaceInOpenMarketScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != MarketScene) return;
        GameObject gate = GameObject.Find("Tet Market Festival Gate - South Entrance");
        MarketGangsterPatrol gangster = UnityEngine.Object.FindFirstObjectByType<MarketGangsterPatrol>();
        if (gate == null || gangster == null) return;
        bool wasDirty = scene.isDirty;
        bool placed = false;
        for (int number = 1; number <= 2; number++)
        {
            if (GameObject.Find("CongAn_" + number) != null) continue;
            if (!TryFindGuardPosition(gate, gangster.transform.position, number, out Vector3 position))
            {
                Debug.LogError("Cannot place police officer " + number + " next to the gate pillar.");
                continue;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/PoliceOfficer_" + number + ".prefab");
            if (prefab == null)
            {
                Debug.LogError("Missing police prefab " + number + ".");
                continue;
            }
            GameObject officer = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            officer.name = "CongAn_" + number;
            officer.transform.SetPositionAndRotation(position, Quaternion.identity);
            placed = true;
            Debug.Log("Placed " + officer.name + " beside the market gate at " + position);
        }
        if (placed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty)
                EditorSceneManager.SaveScene(scene);
        }
    }

    private static bool TryFindGuardPosition(GameObject gate, Vector3 target, int number, out Vector3 position)
    {
        position = Vector3.zero;
        BoxCollider[] pillars = gate.GetComponents<BoxCollider>();
        if (pillars.Length < 2) return false;
        BoxCollider pillar = number == 1
            ? (pillars[0].bounds.center.x < pillars[1].bounds.center.x ? pillars[0] : pillars[1])
            : (pillars[0].bounds.center.x > pillars[1].bounds.center.x ? pillars[0] : pillars[1]);
        for (int depth = 0; depth < 4; depth++)
        for (int shift = 0; shift < 3; shift++)
        {
            Vector3 candidate = pillar.bounds.center +
                gate.transform.forward * (pillar.bounds.extents.z + 0.9f + depth * 0.6f) +
                gate.transform.right * ((shift - 1) * 0.5f);
            candidate.y = gate.transform.position.y + 1f;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
            if (Vector3.Dot(hit.position - pillar.bounds.center, gate.transform.forward) <
                pillar.bounds.extents.z + 0.25f) continue;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, target, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;
            position = hit.position;
            return true;
        }
        return false;
    }

    [MenuItem("Tools/Tet Is Home/Assets/Build Market Police Prefabs")]
    public static void Build()
    {
        EnsureFolder("Assets/Project/Resources", "Police");
        EnsureFolder("Assets/Project/Animations", "NPC");
        BuildOfficer(1, "CongAn_1_animated_Run.png");
        BuildOfficer(2, "CongAn_2_animated_Run_.png");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void BuildOfficer(int number, string baseTextureName)
    {
        string basename = "CongAn_" + number + "_animated_Run";
        string modelPath = Art + "/" + basename + ".fbx";
        ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("Missing police FBX: " + modelPath);
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.SaveAndReimport();
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        if (clips.Length == 0)
            throw new InvalidOperationException("Police FBX has no animation take: " + modelPath);
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.loopTime = true;
            clip.loopPose = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        Avatar avatar = null;
        AnimationClip run = null;
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
        {
            if (asset is Avatar candidate) avatar = candidate;
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) run = clip;
        }
        if (source == null || avatar == null || !avatar.isValid || !avatar.isHuman || run == null)
            throw new InvalidOperationException("Police officer " + number + " needs a valid Humanoid Avatar and Run clip.");

        Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/" + baseTextureName);
        if (color == null)
            throw new InvalidOperationException("Missing police texture: " + baseTextureName);
        string normalPath = Art + "/" + basename + "_normal.png";
        TextureImporter normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidOperationException("URP Lit shader is unavailable.");
        string materialPath = Art + "/PoliceOfficer_" + number + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "PoliceOfficer_" + number };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", color);
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        material.SetFloat("_BumpScale", 0.45f);
        material.EnableKeyword("_NORMALMAP");
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.2f);
        EditorUtility.SetDirty(material);

        string alertPath = Art + "/CongAn_" + number + "_animated_Alert.fbx";
        ModelImporter alertImporter = AssetImporter.GetAtPath(alertPath) as ModelImporter;
        if (alertImporter == null)
            throw new InvalidOperationException("Missing police Alert animation: " + alertPath);
        alertImporter.materialImportMode = ModelImporterMaterialImportMode.None;
        alertImporter.animationType = ModelImporterAnimationType.Human;
        alertImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        alertImporter.importAnimation = true;
        alertImporter.SaveAndReimport();
        ModelImporterClipAnimation[] alertClips = alertImporter.defaultClipAnimations;
        if (alertClips.Length == 0)
            throw new InvalidOperationException("Police Alert FBX has no animation: " + alertPath);
        foreach (ModelImporterClipAnimation clip in alertClips)
        {
            clip.loopTime = true;
            clip.loopPose = true;
        }
        alertImporter.clipAnimations = alertClips;
        alertImporter.SaveAndReimport();
        AnimationClip alert = FindFirstClip(alertPath);
        AnimationClip walk = FindClip(WalkPath, "Walking");
        if (alert == null || walk == null)
            throw new InvalidOperationException("Missing Humanoid Alert or walk clip for police.");
        string controllerPath = Animations + "/PoliceOfficer_" + number + ".controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Returning", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idleState = machine.AddState("Idle");
            idleState.motion = alert;
            AnimatorState runState = machine.AddState("Run");
            runState.motion = run;
            AnimatorState walkState = machine.AddState("WalkBack");
            walkState.motion = walk;
            machine.defaultState = idleState;
            AnimatorStateTransition toRun = idleState.AddTransition(runState);
            toRun.hasExitTime = false;
            toRun.duration = 0.12f;
            toRun.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
            toRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Returning");
            AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.12f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Returning");
            AnimatorStateTransition toIdle = runState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
            AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
            walkToIdle.hasExitTime = false;
            walkToIdle.duration = 0.15f;
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
            AnimatorStateTransition walkToRun = walkState.AddTransition(runState);
            walkToRun.hasExitTime = false;
            walkToRun.duration = 0.12f;
            walkToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Returning");
        }
        else
        {
            bool found = false;
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name != "Idle") continue;
                child.state.motion = alert;
                EditorUtility.SetDirty(child.state);
                found = true;
                break;
            }
            if (!found)
                throw new InvalidOperationException("Police controller has no Idle state: " + controllerPath);
        }

        GameObject root = new GameObject("PoliceOfficer_" + number);
        try
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (number == 1 ? 0.82f : 0.72f);
            SkinnedMeshRenderer[] meshes = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (meshes.Length == 0)
                throw new InvalidOperationException("Police FBX " + number + " has no skinned mesh.");
            foreach (SkinnedMeshRenderer mesh in meshes)
            {
                Material[] materials = new Material[mesh.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                mesh.sharedMaterials = materials;
            }
            Animator animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.speed = 4.5f;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
            agent.radius = 0.32f;
            agent.height = 1.8f;
            agent.stoppingDistance = 0.5f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = number == 1 ? 30 : 70;
            agent.autoRepath = true;
            root.AddComponent<MarketGangsterFootGrounding>();
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.95f, 0f);
            collider.height = 1.9f;
            collider.radius = 0.35f;
            root.AddComponent<MarketPoliceInteractable>().Configure(number);
            string path = Prefabs + "/PoliceOfficer_" + number + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("Built " + path + ": Humanoid=" + avatar.isHuman + ", meshes=" + meshes.Length + ", run=" + run.name);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static AnimationClip FindClip(string path, string name)
    {
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && clip.name == name)
                return clip;
        return null;
    }

    private static AnimationClip FindFirstClip(string path)
    {
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        return null;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            AssetDatabase.CreateFolder(parent, name);
    }

    public static void Validate()
    {
        EditorSceneManager.OpenScene("Assets/Project/Scenes/04_Market/MapCho.unity");
        GameObject gate = GameObject.Find("Tet Market Festival Gate - South Entrance");
        MarketGangsterPatrol gangster = UnityEngine.Object.FindFirstObjectByType<MarketGangsterPatrol>();
        if (gate == null || gangster == null)
            throw new InvalidOperationException("Market gate or gangster is missing.");
        Debug.Log("POLICE VALIDATE gate=" + gate.transform.position + " gangster=" + gangster.transform.position);
        BoxCollider[] pillars = gate.GetComponents<BoxCollider>();
        if (pillars.Length != 2)
            throw new InvalidOperationException("Market gate needs two pillar colliders.");
        for (int number = 1; number <= 2; number++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/PoliceOfficer_" + number + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Missing officer prefab " + number);
            Animator animator = prefab.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || animator.runtimeAnimatorController == null)
                throw new InvalidOperationException("Invalid officer animation " + number);
            SkinnedMeshRenderer mesh = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            if (mesh == null || mesh.sharedMaterial == null || mesh.sharedMaterial.GetTexture("_BaseMap") == null)
                throw new InvalidOperationException("Missing officer material " + number);
            if (prefab.GetComponent<CapsuleCollider>() == null ||
                prefab.GetComponent<MarketPoliceInteractable>() == null ||
                prefab.GetComponent<MarketPoliceInteractable>().InteractionKey != KeyCode.E)
                throw new InvalidOperationException("Officer interaction is missing " + number);
            BoxCollider pillar = number == 1
                ? (pillars[0].bounds.center.x < pillars[1].bounds.center.x ? pillars[0] : pillars[1])
                : (pillars[0].bounds.center.x > pillars[1].bounds.center.x ? pillars[0] : pillars[1]);
            bool found = false;
            for (int depth = 0; depth < 4 && !found; depth++)
            for (int shift = 0; shift < 3 && !found; shift++)
            {
                Vector3 desired = pillar.bounds.center +
                    gate.transform.forward * (pillar.bounds.extents.z + 0.9f + depth * 0.6f) +
                    gate.transform.right * ((shift - 1) * 0.5f);
                desired.y = gate.transform.position.y + 1f;
                if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                if (Vector3.Dot(hit.position - pillar.bounds.center, gate.transform.forward) <
                    pillar.bounds.extents.z + 0.25f) continue;
                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(hit.position, gangster.transform.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                Debug.Log("POLICE VALIDATE officer=" + number + " pillar=" + pillar.bounds.center + " spawn=" + hit.position + " avatar=" + animator.avatar.name);
                found = true;
            }
            if (!found) throw new InvalidOperationException("Officer " + number + " cannot reach gangster from gate.");
        }
    }
}
