using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Imports the rigged character and makes a reusable Unity prefab.</summary>
public static class LongMongGaPrefabBuilder
{
    private const string Art = "Assets/Project/Art/Characters/Enemies/LongMongGa";
    private const string ModelPath = Art + "/LongMongGa.fbx";
    private const string TexturePath = Art + "/LongMongGa_Albedo.png";
    private const string MaterialPath = Art + "/LongMongGa.mat";
    private const string PrefabPath = "Assets/Project/Prefabs/Enemy/LongMongGa.prefab";
    private const string AnimationFolder = "Assets/Project/Animations/NPC";
    private const string ControllerPath = AnimationFolder + "/LongMongGaPatrol.controller";
    private const string WalkPath = "Assets/Project/Animations/Player/SourceFBX/Meshy_AI_Brown_Linen_Boy_biped_Animation_Walking_withSkin.fbx";
    private const string IdlePath = "Assets/Project/Animations/Player/SourceFBX/Standing Idle.fbx";

    [MenuItem("Tools/Tet Is Home/Assets/Build Long Mong Ga Prefab")]
    public static void Build()
    {
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("Missing LongMongGa.fbx");
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.SaveAndReimport();

        HumanDescription mapping = importer.humanDescription;
        var corrected = new List<HumanBone>();
        foreach (HumanBone bone in mapping.human)
        {
            if (bone.humanName == "LeftEye")
                continue;
            HumanBone mapped = bone;
            if (bone.humanName == "Neck" || bone.humanName == "Head" ||
                bone.humanName == "LeftHand")
                mapped.boneName = bone.humanName;
            corrected.Add(mapped);
        }
        mapping.human = corrected.ToArray();
        importer.humanDescription = mapping;
        importer.SaveAndReimport();

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (source == null || texture == null)
            throw new InvalidOperationException("Missing model or albedo texture");

        Avatar avatar = null;
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            if (asset is Avatar candidate)
                avatar = candidate;
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            Debug.LogWarning("LongMongGa: Unity could not build a valid Humanoid Avatar; using Generic rig.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.SaveAndReimport();
            source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidOperationException("Missing URP Lit shader");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "LongMongGa" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(material);

        AnimatorController controller = BuildController();

        GameObject root = new GameObject("LongMongGa");
        try
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * 1.7f;
            model.transform.localPosition = new Vector3(0, 0.85f, 0);

            SkinnedMeshRenderer[] renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("FBX contains no skinned mesh");
            foreach (SkinnedMeshRenderer renderer in renderers)
                renderer.sharedMaterial = material;

            Animator animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null)
                throw new InvalidOperationException("FBX contains no Animator");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.speed = 1.5f;
            agent.angularSpeed = 180f;
            agent.acceleration = 5f;
            agent.radius = 0.3f;
            agent.height = 1.7f;
            agent.stoppingDistance = 0.2f;
            root.AddComponent<MarketGangsterPatrol>();
            root.AddComponent<MarketGangsterFootGrounding>();
            root.AddComponent<MarketGangsterArmPose>();

            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.height = 1.7f;
            collider.radius = 0.3f;
            collider.center = new Vector3(0, 0.85f, 0);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Built " + PrefabPath + "; skinned meshes=" + renderers.Length +
                      "; rig=" + importer.animationType);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static AnimatorController BuildController()
    {
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null)
            return existing;
        if (!AssetDatabase.IsValidFolder(AnimationFolder))
            AssetDatabase.CreateFolder("Assets/Project/Animations", "NPC");
        AnimationClip idle = FindClip(IdlePath, "Idle");
        AnimationClip walking = FindClip(WalkPath, "Walking");
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idleState = machine.AddState("Idle");
        idleState.motion = idle;
        AnimatorState walkState = machine.AddState("Walking");
        walkState.motion = walking;
        machine.defaultState = idleState;
        AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
        toWalk.hasExitTime = false;
        toWalk.duration = 0.2f;
        toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
        AnimatorStateTransition toIdle = walkState.AddTransition(idleState);
        toIdle.hasExitTime = false;
        toIdle.duration = 0.2f;
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
        return controller;
    }

    private static AnimationClip FindClip(string path, string name)
    {
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && clip.name == name)
                return clip;
        throw new InvalidOperationException("Missing animation clip " + name + " at " + path);
    }

    [MenuItem("Tools/Tet Is Home/Assets/Fix Long Mong Ga Foot Height")]
    public static void AttachFootGrounding()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.GetComponent<MarketGangsterFootGrounding>() == null)
                root.AddComponent<MarketGangsterFootGrounding>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Attached foot grounding to " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [MenuItem("Tools/Tet Is Home/Assets/Fix Long Mong Ga Arm Pose")]
    public static void AttachArmPose()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.GetComponent<MarketGangsterArmPose>() == null)
                root.AddComponent<MarketGangsterArmPose>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Attached arm pose to " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
