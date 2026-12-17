using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerVitalsEditModeTests
{
    [TestCase(typeof(PlayerHealth))]
    [TestCase(typeof(PlayerStamina))]
    public void VitalsRejectDuplicateComponents(Type type)
        => Assert.That(Attribute.IsDefined(type, typeof(DisallowMultipleComponent), true));

    [Test] public void HouseHasOneEnabledHealthAndStaminaWithOriginalSettings()
    {
        const string path = "Assets/Project/Scenes/02_House/02_House.unity";
        var scene = SceneManager.GetSceneByPath(path); bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var players = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerMovement>(true)).ToArray();
            Assert.That(players.Length, Is.EqualTo(1)); var root = players[0].gameObject;
            var health = root.GetComponents<PlayerHealth>(); var stamina = root.GetComponents<PlayerStamina>();
            Assert.That(health.Length, Is.EqualTo(1)); Assert.That(stamina.Length, Is.EqualTo(1));
            Assert.That(health[0].enabled && stamina[0].enabled);
            Assert.That(PrefabUtility.IsAddedComponentOverride(health[0]), Is.False, "Keep the original prefab health component.");
            Assert.That(PrefabUtility.IsAddedComponentOverride(stamina[0]), Is.False, "Keep the original prefab stamina component.");
            Assert.That(root.GetComponents<CharacterController>().Length, Is.EqualTo(1));
            using (var data = new SerializedObject(health[0]))
                Assert.That(data.FindProperty("respawnDelay").floatValue, Is.EqualTo(2));
            using (var data = new SerializedObject(stamina[0]))
            {
                Assert.That(data.FindProperty("sprintCostPerSecond").floatValue, Is.EqualTo(15));
                Assert.That(data.FindProperty("regenPerSecond").floatValue, Is.EqualTo(10));
                Assert.That(data.FindProperty("minStaminaToRestart").intValue, Is.EqualTo(25));
            }
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}
