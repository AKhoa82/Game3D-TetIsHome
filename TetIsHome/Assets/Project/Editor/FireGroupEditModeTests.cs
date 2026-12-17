using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TetIsHome.FireEvacuation;
using Unity.MLAgents.Policies;
using UnityEngine;

public sealed class FireGroupEditModeTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<GameObject> objects = new List<GameObject>();
    readonly List<SaveFileWrite[]> writes = new List<SaveFileWrite[]>();
    FireIncidentController incident;
    FireEvacuationController[] people;
    GameObject[] fires;
    GameSession session, oldSession;
    VillageTrustManager trust, oldTrust;
    int menus, closed; float scale;
    bool accept;
    static FieldInfo Singleton(Type t) => t.GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
    static FieldInfo UI(string name) => typeof(UIState).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Private).SetValue(obj, value);
    static object Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, Private).Invoke(obj, args);
    GameObject New(string name) { var go = new GameObject(name) { hideFlags = HideFlags.DontSave }; objects.Add(go); return go; }
    [SetUp] public void Setup()
    {
        menus = (int)UI("openMenus").GetValue(null); closed = (int)UI("lastCloseFrame").GetValue(null); scale = Time.timeScale;
        UI("openMenus").SetValue(null, 0); UI("lastCloseFrame").SetValue(null, -1); Time.timeScale = 1;
        incident = New("Group incident fixture").AddComponent<FireIncidentController>();
        fires = new[] { New("Fire01"), New("Fire02"), New("Fire03") }; Set(incident, "firePoints", fires);
        oldSession = (GameSession)Singleton(typeof(GameSession)).GetValue(null); oldTrust = (VillageTrustManager)Singleton(typeof(VillageTrustManager)).GetValue(null);
        session = New("Group isolated session").AddComponent<GameSession>(); Singleton(typeof(GameSession)).SetValue(null, session);
        trust = New("Group isolated trust").AddComponent<VillageTrustManager>(); Set(trust, "autoSave", false); Singleton(typeof(VillageTrustManager)).SetValue(null, trust);
        trust.LoadSaveData(new VillageTrustSaveData { value = 50 }, false);
        people = new FireEvacuationController[3];
        for (int i = 0; i < 3; i++)
        {
            var actor = New("Resident" + i); actor.transform.position = new Vector3(i * 2, 0, 0);
            actor.AddComponent<FireEvacuationMotor>(); actor.AddComponent<BehaviorParameters>().BehaviorType = BehaviorType.HeuristicOnly;
            var agent = actor.AddComponent<FireEvacuationAgent>(); agent.training = false; agent.enabled = false;
            var person = New("Adapter" + i).AddComponent<FireEvacuationController>();
            person.incident = incident; person.agent = agent; person.persistentId = "resident:" + i; person.safeSlotId = "slot:" + i;
            person.spawnAnchor = New("Spawn" + i).transform; person.spawnAnchor.position = actor.transform.position;
            person.safeZone = New("Slot" + i).AddComponent<FireSafeZone>(); person.safeZone.transform.position = new Vector3(i * 2, 0, 10);
            agent.safeZone = person.safeZone; people[i] = person;
        }
        Set(incident, "residents", people); Set(incident, "rescueNPC", people[0].agent.gameObject);
        Set(incident, "incidentStateReady", true); accept = true; writes.Clear();
        Set(incident, "OutcomeWriterForTests", new Func<SaveFileWrite[], bool>(batch => { if (!accept) return false; writes.Add(batch); return true; }));
    }
    [TearDown] public void Cleanup()
    {
        foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go); objects.Clear();
        Singleton(typeof(GameSession)).SetValue(null, oldSession); Singleton(typeof(VillageTrustManager)).SetValue(null, oldTrust);
        UI("openMenus").SetValue(null, menus); UI("lastCloseFrame").SetValue(null, closed); Time.timeScale = scale;
    }
    void Safe(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Assert.That(incident.TryBeginResidentRescue(people[i].persistentId));
            people[i].agent.transform.position = people[i].safeZone.transform.position;
            Assert.That(incident.TryCompleteEvacuation(people[i]));
        }
    }
    FireIncidentSaveData Snapshot() => (FireIncidentSaveData)Call(incident, "CaptureSaveData");
    [Test] public void ThreeWaitAndEachInteractionStartsOnlyOne()
    {
        incident.StartIncident(); Assert.That(incident.WaitingResidents, Is.EqualTo(3)); Assert.That(people.All(p => !p.agent.Running));
        Assert.That(incident.TryBeginResidentRescue(people[1].persistentId)); Assert.That(incident.EvacuatingResidents, Is.EqualTo(1));
        Assert.That(people[0].State, Is.EqualTo(FireResidentState.WaitingForRescue)); Assert.That(people[2].State, Is.EqualTo(FireResidentState.WaitingForRescue));
        Assert.That(incident.TryBeginResidentRescue(people[0].persistentId)); Assert.That(incident.TryBeginResidentRescue(people[2].persistentId));
        Assert.That(incident.EvacuatingResidents, Is.EqualTo(3)); Assert.That(incident.TryBeginResidentRescue(people[1].persistentId), Is.False);
    }
    [Test] public void CompletionRequiresActualArrivalAndOnlyCountsOnce()
    {
        incident.StartIncident(); incident.TryBeginResidentRescue(people[0].persistentId);
        Assert.That(incident.TryCompleteEvacuation(people[0]), Is.False); SafeOther();
        Assert.That(incident.SafeResidents, Is.EqualTo(1)); Assert.That(incident.TryCompleteEvacuation(people[1]), Is.False);
        void SafeOther() { incident.TryBeginResidentRescue(people[1].persistentId); people[1].agent.transform.position = people[1].safeZone.transform.position; Assert.That(incident.TryCompleteEvacuation(people[1])); }
    }
    [Test] public void SafeArrivalInsideFireIsRejected()
    {
        incident.StartIncident(); incident.TryBeginResidentRescue(people[0].persistentId);
        var hazard = New("Active fire").AddComponent<FireHazardZone>(); hazard.transform.position = people[0].safeZone.transform.position;
        people[0].agent.hazards = new[] { hazard }; people[0].agent.transform.position = hazard.transform.position;
        Assert.That(incident.TryCompleteEvacuation(people[0]), Is.False);
    }
    [TestCase(0,35), TestCase(1,38), TestCase(2,42), TestCase(3,45)]
    public void TimeoutPenaltyIsGroupWideOnce(int safe, int expected)
    {
        incident.StartIncident(); Safe(safe); Call(incident, "FailIncident"); Call(incident, "FailIncident");
        Assert.That(trust.Value, Is.EqualTo(expected)); Assert.That(session.Coins, Is.Zero); Assert.That(writes.Count, Is.EqualTo(1));
        var outcome = JsonUtility.FromJson<FireIncidentSaveData>(writes[0].Single(w => w.key == "fire_incident").json);
        Assert.That(outcome.residents.Count(r => r.state == FireResidentState.Safe), Is.EqualTo(safe));
        Assert.That(outcome.residents.Count(r => r.state == FireResidentState.Affected), Is.EqualTo(3-safe));
    }
    [Test] public void ExtinguishedFiresDoNotCompleteUntilEveryPersonSafe()
    {
        incident.StartIncident(); Safe(2); foreach (var fire in fires) fire.SetActive(false); Call(incident, "CompleteIncident");
        Assert.That(incident.IsIncidentActive); Assert.That(writes.Count, Is.Zero);
    }
    [Test] public void AllSafeStillNeedsExtinguishedFireAndRewardIsNotMultiplied()
    {
        incident.StartIncident(); Safe(3); Call(incident, "CompleteIncident"); Assert.That(writes.Count, Is.Zero);
        foreach (var fire in fires) fire.SetActive(false); Call(incident, "CompleteIncident"); Call(incident, "CompleteIncident");
        Assert.That(session.Coins, Is.EqualTo(30)); Assert.That(trust.Value, Is.EqualTo(70)); Assert.That(writes.Count, Is.EqualTo(1));
    }
    [Test] public void FailedBatchDoesNotMutateGroupRewardsAndCanRetry()
    {
        incident.StartIncident(); Safe(3); foreach (var fire in fires) fire.SetActive(false); accept = false;
        UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "[FireIncident] Chua luu duoc ket qua; se thu lai."); Call(incident, "CompleteIncident");
        Assert.That(incident.IsIncidentActive); Assert.That(session.Coins, Is.Zero); Assert.That(trust.Value, Is.EqualTo(50));
        accept = true; Set(incident, "nextOutcomeAttemptAt", 0f); Call(incident, "CompleteIncident");
        Assert.That(session.Coins, Is.EqualTo(30)); Assert.That(writes.Count, Is.EqualTo(1));
    }
    [Test] public void JsonRoundTripPreservesDistinctIdsStatesPositionsAndModes()
    {
        incident.StartIncident(); Safe(1); incident.TryBeginResidentRescue(people[1].persistentId); people[1].agent.transform.rotation = Quaternion.Euler(0, 42, 0);
        var save = JsonUtility.FromJson<FireIncidentSaveData>(JsonUtility.ToJson(Snapshot()));
        people[0].ResetResident(); people[1].ResetResident(); people[2].ResetResident(); Call(incident, "RestoreResidents", save);
        Assert.That(people[0].State, Is.EqualTo(FireResidentState.Safe)); Assert.That(people[1].State, Is.EqualTo(FireResidentState.Evacuating));
        Assert.That(people[2].State, Is.EqualTo(FireResidentState.WaitingForRescue)); Assert.That(Quaternion.Angle(people[1].agent.transform.rotation, save.residents[1].rotation), Is.LessThan(.01f));
        Assert.That(save.residents.Select(r => r.persistentId).Distinct().Count(), Is.EqualTo(3));
    }
    [Test] public void ActiveLegacySaveMigratesFirstActorAndLeavesTwoWaiting()
    {
        var legacy = new FireIncidentSaveData { version = 1, status = FireIncidentStatus.Active, rescueMoving = true, rescuePosition = new Vector3(7,0,3), rescueRotation = Quaternion.Euler(0,65,0), remainingTime = 77 };
        Call(incident, "RestoreResidents", legacy);
        Assert.That(people[0].State, Is.EqualTo(FireResidentState.Evacuating)); Assert.That(people[0].agent.transform.position, Is.EqualTo(legacy.rescuePosition));
        Assert.That(people.Skip(1).All(p => p.State == FireResidentState.WaitingForRescue)); Assert.That(writes.Count, Is.Zero);
    }
    [TestCase(FireIncidentStatus.Completed), TestCase(FireIncidentStatus.Failed)]
    public void LegacyTerminalOutcomeDoesNotGrantRewardAgain(FireIncidentStatus status)
    {
        Call(incident, "RestoreResidents", new FireIncidentSaveData { version = 1, status = status, npcRescued = status == FireIncidentStatus.Completed, rewardClaimed = status == FireIncidentStatus.Completed });
        Assert.That(people.All(p => p.State == (status == FireIncidentStatus.Completed ? FireResidentState.Safe : FireResidentState.Affected)));
        Assert.That(writes.Count, Is.Zero); Assert.That(session.Coins, Is.Zero); Assert.That(trust.Value, Is.EqualTo(50));
    }
    [Test] public void ResetRestoresAllThreeSpawnsAndWaitingStates()
    {
        incident.StartIncident(); Safe(2); Call(incident, "ResetResidentGroup");
        Assert.That(people.All(p => p.State == FireResidentState.WaitingForRescue && !p.RescueWasStarted && !p.agent.gameObject.activeSelf));
        Assert.That(people.All(p => p.agent.transform.position == p.spawnAnchor.position));
    }
    [Test] public void DuplicatePersistentIdsAreRejected()
    {
        people[1].persistentId = people[0].persistentId;
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "[FireIncident] Missing/duplicate resident ID, actor, safe slot or owner. Refusing unsafe save.");
        Assert.That((bool)Call(incident, "ValidateResidentConfiguration"), Is.False);
    }
    [Test] public void InvalidResidentSaveDoesNotPassValidation()
    {
        incident.StartIncident(); var save = Snapshot();
        var valid = typeof(FireIncidentController).GetMethod("ValidResidents", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That((bool)valid.Invoke(null, new object[]{save.residents}));
        save.residents[1].persistentId = save.residents[0].persistentId; Assert.That((bool)valid.Invoke(null, new object[]{save.residents}), Is.False);
        save.residents[1].persistentId = "other"; save.residents[2].position.x = float.NaN; Assert.That((bool)valid.Invoke(null, new object[]{save.residents}), Is.False);
    }
    [Test] public void PeerSafetyUsesCurrentTransformsWithoutBroadphaseUpdate()
    {
        var floor = New("Peer fixture ground"); floor.transform.position = new Vector3(4000,-.1f,4000); floor.AddComponent<BoxCollider>().size = new Vector3(20,.2f,20);
        var a = people[0].agent.Motor; var b = people[1].agent.Motor;
        // MonoBehaviour.OnEnable is not dispatched in Edit Mode for runtime-only components.
        Call(a, "OnEnable"); Call(b, "OnEnable");
        a.transform.position = new Vector3(4000,0,4000); b.transform.position = new Vector3(4003,0,4000); Physics.SyncTransforms();
        b.transform.position = a.transform.position + Vector3.right * .7f;
        Assert.That(a.CanStep(a.transform.position, a.transform.position + Vector3.right * .3f, null, false), Is.False);
        Assert.That(a.LastRejection, Is.EqualTo(FireEvacuationMotor.Rejection.Peer));
        Assert.That(a.CanStep(a.transform.position, a.transform.position + Vector3.left * .1f, null, false));
    }
    FireResidentRoutine RoutineFixture()
    {
        var map = New("Village Walk Map").AddComponent<MarketWalkMap>();
        map.SetGrid(Vector3.one * -30, 1, 80, 80, Enumerable.Repeat((byte)2, 6400).ToArray());
        var routine = people[0].agent.gameObject.AddComponent<FireResidentRoutine>();
        routine.resident = people[0]; return routine;
    }
    [Test] public void DailyRoutineWaitsUntilOutcomeAndRequiresRescuedResident()
    {
        var routine = RoutineFixture(); incident.StartIncident(); Safe(1);
        Assert.That(routine.CanResume, Is.False, "Must wait for the fire to end.");
        Set(incident, "incidentStatus", FireIncidentStatus.Completed); Set(incident, "incidentActive", false);
        Assert.That(routine.CanResume, Is.True);
        people[0].SetState(FireResidentState.Affected); Assert.That(routine.CanResume, Is.False);
        people[0].SetState(FireResidentState.WaitingForRescue); Assert.That(routine.CanResume, Is.False);
    }
    [Test] public void DailyRoutineReusesVillageScheduleWithoutChangingOutcomeOrSpawningTwice()
    {
        var routine = RoutineFixture(); incident.StartIncident(); Safe(1);
        Set(incident, "incidentStatus", FireIncidentStatus.Completed); Set(incident, "incidentActive", false);
        Set(routine, "rested", 8f); Call(routine, "Update");
        Assert.That(routine.IsRoutineActive); Assert.That(routine.Villager.Wanders);
        Assert.That(routine.Villager.StayAtNight, Is.False); Assert.That(routine.Villager.Talkable, Is.False);
        Assert.That(routine.Villager.DefaultState, Is.EqualTo(NpcState.Patrol));
        Assert.That(people[0].agent.Running, Is.False);
        int committed = writes.Count;
        routine.ResetRoutine(); Set(routine, "rested", 8f); Call(routine, "Update");
        Assert.That(people[0].agent.GetComponents<NPCController>().Length, Is.EqualTo(1));
        Assert.That(people[0].State, Is.EqualTo(FireResidentState.Safe));
        Assert.That(writes.Count, Is.EqualTo(committed), "Ambient activity must not grant/save rewards.");
    }
    [Test] public void DailyRoutinePausesAndResetRestoresHiddenNightPresentation()
    {
        var routine = RoutineFixture(); incident.StartIncident(); Safe(1);
        Set(incident, "incidentStatus", FireIncidentStatus.Completed); Set(incident, "incidentActive", false);
        Set(routine, "rested", 8f); Call(routine, "Update");
        var body = people[0].agent.gameObject.AddComponent<BoxCollider>();
        Call(routine.Villager, "GoHome"); Call(routine, "Update");
        Assert.That(routine.IsAtHome); Assert.That(body.enabled, Is.False);
        Assert.That(people[0].agent.Motor.enabled, Is.False, "Hidden residents must not block peers.");
        Time.timeScale = 0; Call(routine, "Update"); Assert.That(routine.IsRoutineActive, Is.False);
        routine.ResetRoutine();
        Assert.That(routine.IsAtHome, Is.False); Assert.That(body.enabled);
        Assert.That(people[0].agent.Motor.enabled); Assert.That(routine.Villager.enabled, Is.False);
        Assert.That(routine.RestedSeconds, Is.Zero);
    }
    [Test] public void RoutineDoesNotTakeMovementControlDuringRestOrPause()
    {
        var routine = RoutineFixture(); incident.StartIncident(); Safe(1);
        Set(incident, "incidentStatus", FireIncidentStatus.Completed); Set(incident, "incidentActive", false);
        Call(routine, "Update"); Assert.That(routine.IsRoutineActive, Is.False);
        Time.timeScale = 0; Set(routine, "rested", 8f); Call(routine, "Update");
        Assert.That(routine.Villager, Is.Null);
        Time.timeScale = 1; Call(routine, "Update"); Assert.That(routine.IsRoutineActive);
    }
    [Test] public void RepeatedOrbitWithoutApproachingGoalIsDetected()
    {
        var monitor = new FireEvacuationProgress(); var goal = Vector3.forward * 20;
        monitor.Reset(Vector3.right * 2, goal); bool detected = false;
        for (int tick = 1; tick <= 600 && !detected; tick++)
        {
            float angle = tick * .1f * Mathf.PI / 4;
            detected = monitor.Observe(new Vector3(Mathf.Cos(angle) * 2, 0, Mathf.Sin(angle) * 2), goal, .1f, 20);
        }
        Assert.That(detected, Is.True);
    }
    [Test] public void NonRepeatingDetourAwayFromGoalIsNotCalledStuck()
    {
        var monitor = new FireEvacuationProgress(); var goal = Vector3.forward * 20; monitor.Reset(Vector3.zero, goal);
        for (int tick = 1; tick <= 400; tick++) Assert.That(monitor.Observe(Vector3.left * tick * .22f, goal, .1f, 20), Is.False);
    }
    [Test] public void ProgressAndGoalChangesResetLoopDetection()
    {
        var monitor = new FireEvacuationProgress(); var goal = Vector3.forward * 100; monitor.Reset(Vector3.zero, goal);
        for (int tick = 1; tick <= 600; tick++) Assert.That(monitor.Observe(Vector3.forward * tick * .05f, goal, .1f, 20), Is.False);
        Assert.That(monitor.Observe(Vector3.forward * 30, Vector3.back * 100, .1f, 20), Is.False);
        monitor.Reset(Vector3.zero, goal);
        for (int tick = 0; tick < 100; tick++) Assert.That(monitor.Observe(Vector3.zero, goal, 0, 20), Is.False);
    }
}
