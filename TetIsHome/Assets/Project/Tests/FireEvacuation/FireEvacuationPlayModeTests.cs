using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Reflection keeps the test assembly independent from Assembly-CSharp without
// moving the existing game's scripts into new assembly definitions.
public class FireEvacuationPlayModeTests
{
    readonly List<GameObject> objects = new List<GameObject>();
    static Type Runtime(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(a => a.GetType("TetIsHome.FireEvacuation." + name)).First(t => t != null);
    GameObject New(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        objects.Add(go);
        return go;
    }
    Component Motor()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(ground);
        ground.transform.position = new Vector3(5000, -.5f, 5000);
        ground.transform.localScale = new Vector3(20, 1, 20);
        var motor = New("Test evacuation actor", new Vector3(5000, 0, 5000)).AddComponent(Runtime("FireEvacuationMotor"));
        Physics.SyncTransforms();
        return motor;
    }
    static object Call(Component component, string name, params object[] args) =>
        component.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance).Invoke(component, args);
    static void Set(Component component, string name, object value) => component.GetType().GetField(name).SetValue(component, value);
    static void Move(Component motor, Vector2 direction, Array hazards = null) =>
        Call(motor, "Move", direction, Time.fixedDeltaTime, hazards, hazards != null);

    [UnityTearDown] public IEnumerator Cleanup()
    {
        foreach (var go in objects) if (go != null) UnityEngine.Object.Destroy(go);
        objects.Clear();
        yield return null;
    }
    [UnityTest] public IEnumerator RepeatedMotorStepsCannotCrossSolidWall()
    {
        var motor = Motor();
        var wall = New("Wall", motor.transform.position + Vector3.right);
        wall.AddComponent<BoxCollider>().size = new Vector3(.3f, 3, 4);
        Physics.SyncTransforms();
        for (int i = 0; i < 60; i++) { Move(motor, Vector2.right); yield return new WaitForFixedUpdate(); }
        Assert.That(motor.transform.position.x, Is.LessThan(5000.7f));
        Assert.That(motor.transform.position.y, Is.EqualTo(0).Within(.01f));
    }
    [UnityTest] public IEnumerator ExtinguishedHazardImmediatelyReleasesMovement()
    {
        var motor = Motor();
        var hazard = New("Fire", motor.transform.position + Vector3.right).AddComponent(Runtime("FireHazardZone"));
        Set(hazard, "radius", .5f);
        var hazards = Array.CreateInstance(hazard.GetType(), 1);
        hazards.SetValue(hazard, 0);
        for (int i = 0; i < 30; i++) Move(motor, Vector2.right, hazards);
        float blockedAt = motor.transform.position.x;
        Assert.That(blockedAt, Is.LessThan(5000.3f));
        ((Behaviour)hazard).enabled = false;
        for (int i = 0; i < 25; i++) { Move(motor, Vector2.right, hazards); yield return new WaitForFixedUpdate(); }
        Assert.That(motor.transform.position.x, Is.GreaterThan(blockedAt + .8f));
    }
    [UnityTest] public IEnumerator GameplayAgentDoesNotResetSavedPoseOrMoveBeforeRescue()
    {
        var motor = Motor();
        var agent = motor.gameObject.AddComponent(Runtime("FireEvacuationAgent"));
        Set(agent, "training", false);
        Vector3 saved = agent.transform.position;
        Call(agent, "OnEpisodeBegin");
        for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
        Assert.That(agent.transform.position, Is.EqualTo(saved));
        Assert.That(agent.GetType().GetProperty("Running").GetValue(agent), Is.False);
    }
    [UnityTest] public IEnumerator PausedAgentCannotApplyCachedMovement()
    {
        var motor = Motor();
        var agent = motor.gameObject.AddComponent(Runtime("FireEvacuationAgent"));
        var safe = New("Safe zone", motor.transform.position + Vector3.right * 5).AddComponent(Runtime("FireSafeZone"));
        Set(agent, "safeZone", safe);
        Call(agent, "BeginEvacuation");
        agent.GetType().GetProperty("Paused").SetValue(agent, true);
        agent.GetType().GetField("action", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(agent, Vector2.right);
        Vector3 before = agent.transform.position;
        for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
        Assert.That(agent.transform.position, Is.EqualTo(before));
        Call(agent, "StopEvacuation");
    }
    [UnityTest] public IEnumerator ThreeConcurrentMotorsCannotCrossEachOther()
    {
        var a = Motor();
        var b = New("Opposing resident", a.transform.position + Vector3.right * 2).AddComponent(Runtime("FireEvacuationMotor"));
        var c = New("Waiting resident", a.transform.position + Vector3.forward * 2).AddComponent(Runtime("FireEvacuationMotor"));
        for (int i = 0; i < 100; i++)
        {
            Move(a, Vector2.right); Move(b, Vector2.left); Move(c, Vector2.down);
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(a.transform.position, b.transform.position), Is.GreaterThanOrEqualTo(.539f));
            Assert.That(Vector3.Distance(a.transform.position, c.transform.position), Is.GreaterThanOrEqualTo(.539f));
            Assert.That(Vector3.Distance(b.transform.position, c.transform.position), Is.GreaterThanOrEqualTo(.539f));
        }
        Assert.That(a.transform.position.x, Is.LessThan(b.transform.position.x));
    }
    [UnityTest] public IEnumerator WaitingPeerBlocksMotionAndDisableReleasesIt()
    {
        var a = Motor();
        var b = New("Resident waiting for E", a.transform.position + Vector3.right).AddComponent(Runtime("FireEvacuationMotor"));
        Vector3 waiting = b.transform.position;
        for (int i = 0; i < 40; i++) { Move(a, Vector2.right); yield return new WaitForFixedUpdate(); }
        Assert.That(b.transform.position, Is.EqualTo(waiting));
        Assert.That(Vector3.Distance(a.transform.position, b.transform.position), Is.GreaterThan(.53f));
        float before = a.transform.position.x;
        b.gameObject.SetActive(false);
        for (int i = 0; i < 30; i++) { Move(a, Vector2.right); yield return new WaitForFixedUpdate(); }
        Assert.That(a.transform.position.x, Is.GreaterThan(before + 1));
    }
}
