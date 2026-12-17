using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MapBoundaryEditModeTests
{
    [TestCase(0)] [TestCase(1)]
    public void SavedOuterWallsAreSolidContinuousAndPreservePortalAccess(int index)
    {
        WithScene(index, scene =>
        {
            var root = scene.GetRootGameObjects().Single(r => r.name == MapBoundarySetup.RootName);
            var walls = root.GetComponentsInChildren<BoxCollider>(true);
            Assert.That(walls.Length, Is.EqualTo(4)); Assert.That(root.GetComponentsInChildren<Renderer>().Length, Is.Zero);
            Assert.That(root.GetComponentsInChildren<Rigidbody>().Length, Is.Zero);
            var ground = MapBoundarySetup.Ground(scene); var bounds = MapBoundarySetup.Interior(ground);
            foreach (var wall in walls)
            {
                Assert.That(wall.enabled && wall.gameObject.activeInHierarchy && !wall.isTrigger);
                Assert.That(Physics.GetIgnoreLayerCollision(LayerMask.NameToLayer("Player"), wall.gameObject.layer), Is.False);
                Assert.That(wall.bounds.min.y, Is.LessThan(ground.transform.position.y));
                Assert.That(wall.bounds.max.y, Is.GreaterThan(ground.transform.position.y + ground.terrainData.size.y + 3));
            }
            var west = root.transform.Find("West").GetComponent<BoxCollider>().bounds;
            var east = root.transform.Find("East").GetComponent<BoxCollider>().bounds;
            var south = root.transform.Find("South").GetComponent<BoxCollider>().bounds;
            var north = root.transform.Find("North").GetComponent<BoxCollider>().bounds;
            Assert.That(west.Intersects(north) && west.Intersects(south) && east.Intersects(north) && east.Intersects(south), "Corners must overlap.");
            Assert.That(west.max.x, Is.EqualTo(bounds.min.x).Within(.001));
            Assert.That(east.min.x, Is.EqualTo(bounds.max.x).Within(.001));
            Assert.That(south.max.z, Is.EqualTo(bounds.min.z).Within(.001));
            Assert.That(north.min.z, Is.EqualTo(bounds.max.z).Within(.001));
            Assert.DoesNotThrow(() => MapBoundarySetup.ValidateApproaches(scene, ground));
        });
    }
    [TestCase(0)] [TestCase(1)]
    public void SetupIsIdempotentAndDoesNotMovePortalsOrSpawns(int index)
    {
        WithScene(index, scene =>
        {
            var landmarks = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.GetComponent<ScenePortal>() != null || t.GetComponent<SceneSpawnPoint>() != null || t.GetComponent<PlayerMovement>() != null).ToArray();
            var poses = landmarks.Select(t => t.localToWorldMatrix).ToArray();
            var first = MapBoundarySetup.Configure(scene); var refs = first.GetComponentsInChildren<BoxCollider>();
            var second = MapBoundarySetup.Configure(scene);
            Assert.That(second, Is.SameAs(first)); Assert.That(second.childCount, Is.EqualTo(4));
            Assert.That(second.GetComponentsInChildren<BoxCollider>(), Is.EqualTo(refs));
            for (int i = 0; i < landmarks.Length; i++) Assert.That(landmarks[i].localToWorldMatrix, Is.EqualTo(poses[i]));
        });
    }
    static void WithScene(int index, System.Action<Scene> check)
    {
        string path = MapBoundarySetup.ScenePaths[index]; var scene = SceneManager.GetSceneByPath(path); bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try { check(scene); } finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}
