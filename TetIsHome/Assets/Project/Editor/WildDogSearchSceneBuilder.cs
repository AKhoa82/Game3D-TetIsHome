using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;

public static class WildDogSearchSceneBuilder
{
    const string ScenePath = "Assets/Project/AI/WildDogSearch/WildDogSearchTraining.unity";

    [MenuItem("TetIsHome/AI/Build Wild Dog Search Training Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var arena = new GameObject("WildDogSearchArena");
        var environment = arena.AddComponent<WildDogSearchTraining>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(arena.transform);
        floor.transform.position = new Vector3(0f, -0.2f, 0f);
        floor.transform.localScale = new Vector3(22f, 0.4f, 22f);
        for (int i = 0; i < 4; i++)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Boundary" + i;
            wall.transform.SetParent(arena.transform);
            wall.transform.position = i < 2 ? new Vector3(i == 0 ? -11f : 11f, 1f, 0f) :
                new Vector3(0f, 1f, i == 2 ? -11f : 11f);
            wall.transform.localScale = i < 2 ? new Vector3(0.5f, 2f, 22f) : new Vector3(22f, 2f, 0.5f);
        }
        for (int i = 0; i < 3; i++)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "SightBlocker" + i;
            wall.transform.SetParent(arena.transform);
            wall.transform.position = new Vector3((i - 1) * 5f, 1f, i % 2 == 0 ? 0f : 3f);
            wall.transform.localScale = new Vector3(1f, 2f, 5f);
        }
        var surface = arena.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        System.IO.Directory.CreateDirectory("Assets/Project/AI/WildDogSearch");
        if (surface.navMeshData == null) throw new System.Exception("Training arena has no NavMesh data");
        const string navPath = "Assets/Project/AI/WildDogSearch/TrainingNavMesh.asset";
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);

        var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        target.name = "HiddenPlayerTarget";
        target.transform.position = new Vector3(5f, 1f, 5f);
        environment.target = target.transform;

        var dog = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dog.name = "TrainingDog";
        dog.transform.position = new Vector3(-5f, 0f, -5f);
        var motor = dog.AddComponent<NavMeshAgent>();
        motor.speed = 3.5f;
        motor.angularSpeed = 540f;
        motor.stoppingDistance = 0.2f;
        var behavior = dog.AddComponent<BehaviorParameters>();
        behavior.BehaviorName = "WildDogSearch";
        behavior.BrainParameters.VectorObservationSize = 14;
        behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(9);
        behavior.BehaviorType = BehaviorType.Default;
        var agent = dog.AddComponent<WildDogSearchAgent>();
        agent.trainingMode = true;
        agent.training = environment;

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Built " + ScenePath);
    }

    [MenuItem("TetIsHome/AI/Build Wild Dog Search Player")]
    public static void BuildPlayer()
    {
        Build();
        System.IO.Directory.CreateDirectory("../ML/builds");
        var result = BuildPipeline.BuildPlayer(new[] { ScenePath }, "../ML/builds/WildDogSearch.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception("Wild dog training build failed: " + result.summary.result);
        Debug.Log("Built wild dog training player");
    }
}
