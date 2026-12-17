using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Places a walking gangster and bakes the market's walkable area.</summary>
public static class MarketGangsterSetup
{
    private const string ScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const string PrefabPath = "Assets/Project/Prefabs/Enemy/LongMongGa.prefab";
    private const string NavMeshPath = "Assets/Project/Scenes/04_Market/MarketGangsterNavMesh.asset";

    // Central market lanes, away from stalls and the outer terrain edge.
    private static readonly Vector2[] Route =
    {
        new Vector2(4f, -26f), new Vector2(11f, -17f),
        new Vector2(13f, -7f), new Vector2(13f, 6f),
        new Vector2(3f, 15f), new Vector2(-11f, 16f),
        new Vector2(-17f, 7f), new Vector2(-18f, -7f),
        new Vector2(-7f, -23f)
    };

    [MenuItem("Tools/Tet Is Home/Market/Place Walking Gangster")]
    public static void Build()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (GameObject.Find("LongMongGa_MarketPatrol") != null)
            throw new InvalidOperationException("Market gangster already exists; existing scene was not changed.");

        Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (terrain == null || prefab == null)
            throw new InvalidOperationException("Market terrain or LongMongGa prefab is missing.");

        GameObject root = new GameObject("LongMongGa_MarketPatrol");
        NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.center = new Vector3(0f, 5f, 0f);
        surface.size = new Vector3(130f, 60f, 110f);
        surface.BuildNavMesh();
        if (surface.navMeshData == null || NavMesh.CalculateTriangulation().vertices.Length == 0)
            throw new InvalidOperationException("Market NavMesh bake produced no walkable area.");
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != null)
            throw new InvalidOperationException("Market NavMesh asset already exists; refusing to overwrite it.");
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);

        var points = new Transform[Route.Length];
        for (int i = 0; i < Route.Length; i++)
        {
            Vector2 route = Route[i];
            Vector3 probe = new Vector3(route.x,
                terrain.SampleHeight(new Vector3(route.x, 0f, route.y)) + terrain.transform.position.y,
                route.y);
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ||
                Vector2.Distance(new Vector2(hit.position.x, hit.position.z), route) > 2.5f ||
                Mathf.Abs(hit.position.y - probe.y) > 0.8f)
                throw new InvalidOperationException("Patrol point " + i + " is outside a market lane: " + probe);
            var marker = new GameObject("PatrolPoint_" + (i + 1).ToString("00"));
            marker.transform.SetParent(root.transform);
            marker.transform.position = hit.position;
            points[i] = marker.transform;
        }

        float routeLength = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 from = points[i].position;
            Vector3 to = points[(i + 1) % points.Length].position;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("No complete path between market patrol points " +
                                                    (i + 1) + " and " + ((i + 1) % points.Length + 1));
            for (int corner = 1; corner < path.corners.Length; corner++)
                routeLength += Vector3.Distance(path.corners[corner - 1], path.corners[corner]);
        }

        GameObject gangster = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        gangster.name = "GiangHo_Cho";
        gangster.transform.SetParent(root.transform);
        gangster.transform.position = points[0].position;
        MarketGangsterPatrol patrol = gangster.GetComponent<MarketGangsterPatrol>();
        NavMeshAgent agent = gangster.GetComponent<NavMeshAgent>();
        Animator animator = gangster.GetComponentInChildren<Animator>();
        if (patrol == null || agent == null || animator == null || animator.runtimeAnimatorController == null)
            throw new InvalidOperationException("Gangster prefab lacks patrol, navigation, or animation setup.");
        patrol.Configure(points);
        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Placed walking market gangster: " + points.Length + " patrol points, " +
                  routeLength.ToString("F1") + " m route, " +
                  NavMesh.CalculateTriangulation().vertices.Length + " NavMesh vertices.");
    }

    [MenuItem("Tools/Tet Is Home/Market/Validate Walking Gangster")]
    public static void Validate()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject root = GameObject.Find("LongMongGa_MarketPatrol");
        if (root == null)
            throw new InvalidOperationException("Market gangster group was not saved.");
        NavMeshSurface surface = root.GetComponent<NavMeshSurface>();
        if (surface == null || surface.navMeshData == null ||
            AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != surface.navMeshData)
            throw new InvalidOperationException("Market NavMesh asset is missing or disconnected.");
        MarketGangsterPatrol patrol = root.GetComponentInChildren<MarketGangsterPatrol>();
        if (patrol == null)
            throw new InvalidOperationException("Market gangster patrol script is missing.");
        var serialized = new SerializedObject(patrol);
        SerializedProperty points = serialized.FindProperty("patrolPoints");
        if (points == null || points.arraySize != Route.Length)
            throw new InvalidOperationException("Market patrol waypoints were not saved.");
        Animator animator = patrol.GetComponentInChildren<Animator>();
        NavMeshAgent agent = patrol.GetComponent<NavMeshAgent>();
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman ||
            animator.runtimeAnimatorController == null || agent == null)
            throw new InvalidOperationException("Market gangster animation or navigation is incomplete.");
        if (patrol.GetComponent<MarketGangsterArmPose>() == null ||
            animator.GetBoneTransform(HumanBodyBones.LeftShoulder) == null ||
            animator.GetBoneTransform(HumanBodyBones.RightShoulder) == null ||
            animator.GetBoneTransform(HumanBodyBones.LeftHand) == null ||
            animator.GetBoneTransform(HumanBodyBones.RightHand) == null)
            throw new InvalidOperationException("Market gangster arm rig is incomplete.");
        if (NavMesh.CalculateTriangulation().vertices.Length == 0)
            throw new InvalidOperationException("Saved market NavMesh is empty.");
        Debug.Log("Validated walking market gangster: Humanoid Avatar, Animator Controller, " +
                  Route.Length + " patrol points, saved NavMesh.");
    }
}
