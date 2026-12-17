using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Physics-only outer fences derived from the saved terrain footprint. No mesh or runtime scripts.</summary>
public static class MapBoundarySetup
{
    public const string RootName = "MapBoundaryWalls";
    public const float Margin = 1f;
    public const float Thickness = 1f;
    public static readonly string[] ScenePaths = {
        "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity",
        "Assets/Project/Scenes/04_Market/MapCho.unity"
    };
    public static readonly string[] WallNames = { "West", "East", "South", "North" };

    public static Terrain Ground(Scene scene)
    {
        var terrains = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(true))
            .Where(t => t.terrainData != null && t.isActiveAndEnabled).ToArray();
        if (terrains.Length != 1) throw new InvalidOperationException("Expected one primary terrain in " + scene.name);
        var ground = terrains[0];
        if (Quaternion.Angle(ground.transform.rotation, Quaternion.identity) > .01f || (ground.transform.lossyScale - Vector3.one).sqrMagnitude > .0001f)
            throw new InvalidOperationException("Rotated/scaled terrain requires measured custom bounds.");
        return ground;
    }
    public static Bounds Interior(Terrain terrain)
    {
        var size = terrain.terrainData.size;
        return new Bounds(terrain.transform.position + size * .5f,
            new Vector3(size.x - Margin * 2, size.y, size.z - Margin * 2));
    }
    public static void ValidateApproaches(Scene scene, Terrain ground)
    {
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var player = all.Select(t => t.GetComponent<CharacterController>()).FirstOrDefault(c => c != null && c.GetComponent<PlayerMovement>() != null);
        if (player == null) throw new InvalidOperationException("Missing player capsule in " + scene.name);
        if (Physics.GetIgnoreLayerCollision(player.gameObject.layer, 0)) throw new InvalidOperationException("Default walls cannot collide with Player.");
        float clearance = player.radius * Mathf.Max(player.transform.lossyScale.x, player.transform.lossyScale.z) + .15f;
        var bounds = Interior(ground);
        bool Inside(Vector3 p) => p.x >= bounds.min.x + clearance && p.x <= bounds.max.x - clearance &&
            p.z >= bounds.min.z + clearance && p.z <= bounds.max.z - clearance;
        if (!Inside(player.transform.position)) throw new InvalidOperationException("Player starts outside safe walls: " + player.transform.position);
        foreach (var spawn in all.Select(t => t.GetComponent<SceneSpawnPoint>()).Where(s => s != null))
            if (!Inside(spawn.transform.position)) throw new InvalidOperationException("Spawn outside safe walls: " + spawn.SpawnId + " " + spawn.transform.position);
        foreach (var portal in all.Select(t => t.GetComponent<ScenePortal>()).Where(p => p != null))
        {
            Vector3 approach = portal.transform.position;
            approach.x = Mathf.Clamp(approach.x, bounds.min.x + clearance, bounds.max.x - clearance);
            approach.z = Mathf.Clamp(approach.z, bounds.min.z + clearance, bounds.max.z - clearance);
            approach.y = ground.SampleHeight(approach) + ground.transform.position.y;
            if (Vector3.Distance(approach, portal.transform.position) > portal.InteractDistance - .1f)
                throw new InvalidOperationException("Would obstruct portal approach: " + portal.name + " " + portal.transform.position);
        }
    }
    public static Transform Configure(Scene scene)
    {
        if (!ScenePaths.Contains(scene.path)) throw new InvalidOperationException("Refusing to change unrelated scene.");
        var ground = Ground(scene); ValidateApproaches(scene, ground);
        var roots = scene.GetRootGameObjects().Where(r => r.name == RootName).ToArray();
        if (roots.Length > 1) throw new InvalidOperationException("Duplicate boundary roots.");
        var root = roots.Length == 1 ? roots[0].transform : new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        root.SetPositionAndRotation(Vector3.zero, Quaternion.identity); root.localScale = Vector3.one; root.gameObject.SetActive(true);
        Vector3 origin = ground.transform.position, size = ground.terrainData.size;
        float bottom = origin.y - 3, top = origin.y + size.y + 8, middle = (bottom + top) * .5f, height = top - bottom;
        var interior = Interior(ground);
        Wall(root, "West", new Vector3(interior.min.x - Thickness * .5f, middle, interior.center.z), new Vector3(Thickness, height, size.z));
        Wall(root, "East", new Vector3(interior.max.x + Thickness * .5f, middle, interior.center.z), new Vector3(Thickness, height, size.z));
        Wall(root, "South", new Vector3(interior.center.x, middle, interior.min.z - Thickness * .5f), new Vector3(size.x, height, Thickness));
        Wall(root, "North", new Vector3(interior.center.x, middle, interior.max.z + Thickness * .5f), new Vector3(size.x, height, Thickness));
        Physics.SyncTransforms(); return root;
    }
    static void Wall(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var child = parent.Find(name);
        if (child == null) { child = new GameObject(name).transform; child.SetParent(parent, false); }
        if (child.GetComponents<Collider>().Length > 1 || child.GetComponent<Renderer>() != null)
            throw new InvalidOperationException("Unexpected geometry/components on boundary " + name);
        child.gameObject.layer = 0; child.gameObject.SetActive(true);
        child.SetPositionAndRotation(center, Quaternion.identity); child.localScale = Vector3.one;
        var collider = child.GetComponent<BoxCollider>(); if (collider == null) collider = child.gameObject.AddComponent<BoxCollider>();
        collider.center = Vector3.zero; collider.size = size; collider.isTrigger = false; collider.enabled = true;
    }
    [MenuItem("Tools/TetIsHome/Map Boundaries/Configure Market And Residential")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before setup.");
        Directory.CreateDirectory("../ML/.local/map-boundaries");
        foreach (string path in ScenePaths)
        {
            string backup = "../ML/.local/map-boundaries/" + Path.GetFileNameWithoutExtension(path) + ".before.unity";
            if (!File.Exists(backup)) File.Copy(path, backup);
            var scene = EditorSceneManager.OpenScene(path); Configure(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("[MapBoundary] Saved four physics-only outer walls in " + scene.name);
        }
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
