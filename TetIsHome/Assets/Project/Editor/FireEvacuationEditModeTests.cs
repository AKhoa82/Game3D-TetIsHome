using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TetIsHome.FireEvacuation;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

public sealed class FireEvacuationEditModeTests
{
    readonly List<GameObject> objects = new List<GameObject>();
    GameObject New(string name, Vector3 position)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        go.transform.position = position;
        objects.Add(go);
        return go;
    }
    [TearDown] public void Cleanup()
    {
        foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go);
        objects.Clear();
    }
    FireEvacuationMotor Motor()
    {
        var floor = New("TestGround", new Vector3(4000, -.1f, 4000));
        floor.AddComponent<BoxCollider>().size = new Vector3(20, .2f, 20);
        var go = New("TestNPC", new Vector3(4000, 0, 4000));
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.radius = .25f; capsule.height = 1.3f; capsule.center = Vector3.up * .65f;
        var motor = go.AddComponent<FireEvacuationMotor>();
        Physics.SyncTransforms();
        return motor;
    }
    [Test] public void MotorMovesSmoothlyAndDoesNotTeleport()
    {
        var motor = Motor();
        var before = motor.transform.position;
        motor.Move(Vector2.right, .02f);
        Assert.That(Vector3.Distance(before, motor.transform.position), Is.EqualTo(motor.speed * .02f).Within(.001));
    }
    [Test] public void CapsuleSweepStopsAtWall()
    {
        var motor = Motor();
        New("Wall", motor.transform.position + Vector3.right * .5f + Vector3.up).AddComponent<BoxCollider>().size = new Vector3(.2f, 2, 2);
        Physics.SyncTransforms();
        var before = motor.transform.position;
        motor.Move(Vector2.right, .2f);
        Assert.That(motor.Blocked, Is.True);
        Assert.That(motor.transform.position, Is.EqualTo(before));
    }
    [Test] public void MotorDoesNotWalkOffGround()
    {
        var motor = Motor();
        Assert.That(motor.CanStep(motor.transform.position, motor.transform.position + Vector3.right * 30, null, false), Is.False);
    }
    [Test] public void FallbackWillNotCrossFire()
    {
        var motor = Motor();
        var fire = New("Fire", motor.transform.position + Vector3.right * 2).AddComponent<FireHazardZone>();
        fire.radius = .6f;
        Assert.That(motor.CanStep(motor.transform.position, motor.transform.position + Vector3.right * 4, new[] { fire }, true), Is.False);
    }
    [Test] public void ExtinguishedHazardStopsAffectingSensors()
    {
        var fire = New("Fire", Vector3.zero).AddComponent<FireHazardZone>();
        Assert.That(fire.Contains(Vector3.zero), Is.True);
        fire.gameObject.SetActive(false);
        Assert.That(fire.Contains(Vector3.zero), Is.False);
        Assert.That(fire.RayDistance(Vector3.left * 3, Vector3.right, 8), Is.EqualTo(8));
    }
    [Test] public void HazardRayUsesGroundFootprint()
    {
        var fire = New("Fire", Vector3.zero).AddComponent<FireHazardZone>();
        fire.radius = 1;
        Assert.That(fire.RayDistance(Vector3.left * 4, Vector3.right, 8), Is.EqualTo(2.75f).Within(.001));
        Assert.That(fire.RayDistance(Vector3.left * 4, Vector3.left, 8), Is.EqualTo(8));
    }
    [Test] public void SafeZoneRequiresRealArrivalAndHeight()
    {
        var safe = New("Safe", Vector3.zero).AddComponent<FireSafeZone>();
        Assert.That(safe.Contains(Vector3.zero), Is.True);
        Assert.That(safe.Contains(Vector3.up * 4), Is.False);
        Assert.That(safe.Contains(Vector3.right * 3), Is.False);
    }
    [Test] public void NearbyFireBehindRayDoesNotBlockEscape()
    {
        var fire = New("Fire", Vector3.zero).AddComponent<FireHazardZone>();
        fire.radius = .6f;
        Vector3 from = new Vector3(.7f, 0, .6f);
        Assert.That(fire.RayDistance(from, Vector3.right, 8), Is.EqualTo(8));
        Assert.That(fire.Crosses(from, from + Vector3.right * .3f, .25f), Is.False);
        Assert.That(fire.Crosses(from, from + Vector3.left * .3f, .25f), Is.True);
    }
    FireEvacuationAgent Agent()
    {
        var motor = Motor();
        var behavior = motor.gameObject.AddComponent<BehaviorParameters>();
        behavior.BehaviorType = BehaviorType.HeuristicOnly;
        var agent = motor.gameObject.AddComponent<FireEvacuationAgent>();
        agent.safeZone = New("Safe", motor.transform.position + Vector3.right * 5).AddComponent<FireSafeZone>();
        return agent;
    }
    [Test] public void ObservationLayoutIsFixedFiniteAndNormalized()
    {
        var agent = Agent();
        var sensor = new VectorSensor(FireEvacuationAgent.ObservationCount);
        agent.CollectObservations(sensor);
        var observations = (IReadOnlyCollection<float>)typeof(VectorSensor).GetMethod("GetObservations", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sensor, null);
        Assert.That(observations.Count, Is.EqualTo(39));
        foreach (float value in observations) Assert.That(!float.IsNaN(value) && !float.IsInfinity(value) && Mathf.Abs(value) <= 1.001f, Is.True);
    }
    [Test] public void GameplayEpisodeResetNeverMovesSavedNPC()
    {
        var agent = Agent();
        var position = agent.transform.position;
        var rotation = Quaternion.Euler(0, 63, 0);
        agent.transform.rotation = rotation;
        agent.training = false;
        agent.OnEpisodeBegin();
        Assert.That(agent.transform.position, Is.EqualTo(position));
        Assert.That(Quaternion.Angle(agent.transform.rotation, rotation), Is.LessThan(.001));
    }
    sealed class Mask : IDiscreteActionMask
    {
        public readonly bool[] allowed = Enumerable.Repeat(true, 9).ToArray();
        public void SetActionEnabled(int branch, int actionIndex, bool enabled) { Assert.That(branch, Is.Zero); allowed[actionIndex] = enabled; }
    }
    [Test] public void LocalMaskAllowsMovementWithoutUsingGoalDirection()
    {
        var agent = Agent();
        agent.discreteActions = agent.maskUnsafeActions = true;
        var before = new Mask();
        agent.WriteDiscreteActionMask(before);
        Assert.That(before.allowed[0], Is.False);
        Assert.That(before.allowed.Skip(1).All(x => x), Is.True);
        agent.safeZone.transform.position += Vector3.left * 10;
        var after = new Mask();
        agent.WriteDiscreteActionMask(after);
        Assert.That(after.allowed, Is.EqualTo(before.allowed));
    }
    [Test] public void FullyBlockedMaskAlwaysRetainsWaitAction()
    {
        var agent = Agent();
        agent.discreteActions = agent.maskUnsafeActions = true;
        agent.hazards = new[] { New("Danger", agent.transform.position).AddComponent<FireHazardZone>() };
        var mask = new Mask();
        agent.WriteDiscreteActionMask(mask);
        Assert.That(mask.allowed[0], Is.True);
        Assert.That(mask.allowed.Skip(1).Any(x => x), Is.False);
    }
    [Test] public void AgentWaitsForExplicitRescueAndStopsOnPause()
    {
        var agent = Agent();
        Assert.That(agent.Running, Is.False);
        agent.BeginEvacuation();
        agent.Paused = true;
        var before = agent.transform.position;
        typeof(FireEvacuationAgent).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(agent, null);
        Assert.That(agent.transform.position, Is.EqualTo(before));
        agent.StopEvacuation();
        Assert.That(agent.Running, Is.False);
    }
    [Test] public void OldSaveDefaultsDoNotResetPoseOrGrantReward()
    {
        var save = JsonUtility.FromJson<FireIncidentSaveData>("{\"version\":1,\"rescueMoving\":true,\"rescuePosition\":{\"x\":4,\"y\":0,\"z\":7}}");
        Assert.That(save.evacuationUsedFallback, Is.False);
        Assert.That(save.rewardClaimed, Is.False);
        Assert.That(save.rescuePosition, Is.EqualTo(new Vector3(4, 0, 7)));
    }
    [Test] public void EvacuationSaveExtensionRoundTrips()
    {
        var save = new FireIncidentSaveData { evacuationMode = "Fallback", evacuationUsedFallback = true, evacuationFallbackReason = "stuck", rescueMoving = true, rescuePosition = new Vector3(2, 0, 5) };
        var restored = JsonUtility.FromJson<FireIncidentSaveData>(JsonUtility.ToJson(save));
        Assert.That(restored.evacuationMode, Is.EqualTo("Fallback"));
        Assert.That(restored.evacuationUsedFallback, Is.True);
        Assert.That(restored.rescuePosition, Is.EqualTo(save.rescuePosition));
    }
    [Test] public void UnauthorizedAdapterCannotCompleteRescue()
    {
        var incident = New("Incident", Vector3.zero).AddComponent<FireIncidentController>();
        var adapter = New("WrongAdapter", Vector3.zero).AddComponent<FireEvacuationController>();
        Assert.That(incident.TryCompleteEvacuation(adapter), Is.False);
        Assert.That(incident.IsNPCRescued, Is.False);
    }
    [Test] public void RescueRetainsEAndWaterRetainsF()
    {
        Assert.That(New("Rescue", Vector3.zero).AddComponent<FireRescueInteractable>().InteractionKey, Is.EqualTo(KeyCode.E));
        Assert.That(New("Well", Vector3.zero).AddComponent<WaterWellInteraction>().InteractionKey, Is.EqualTo(KeyCode.F));
    }
    [Test] public void TrainingSceneIsSeparateFromProductionBuildSettings()
    {
        Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(FireEvacuationSetup.ScenePath), Is.Not.Null);
        foreach (var scene in EditorBuildSettings.scenes) Assert.That(scene.path, Is.Not.EqualTo(FireEvacuationSetup.ScenePath));
    }
    [Test] public void TwoHundredSeededCurriculumResetsHaveReachableRoutes()
    {
        var scene = EditorSceneManager.OpenScene(FireEvacuationSetup.ScenePath, OpenSceneMode.Additive);
        try
        {
            var env = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FireTrainingEnvironment>(true)).First();
            for (int i = 0; i < 200; i++) Assert.DoesNotThrow(env.ResetEpisode, "Episode " + i);
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
}

// The full regression suite initializes the existing calligraphy CPU worker in
// Edit Mode. Dispose on the test runner's main thread before domain teardown,
// using its existing cleanup method; never alter that gameplay implementation.
[SetUpFixture]
public sealed class FireEvacuationRegressionCleanup
{
    [OneTimeTearDown]
    public void ReleaseIsolatedTestWorkers()
    {
        if (!FireEvacuationRuntime.IsTrainingSession) return;
        Type.GetType("CalligraphyClassifier, Assembly-CSharp")?
            .GetMethod("Release", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
    }
}
