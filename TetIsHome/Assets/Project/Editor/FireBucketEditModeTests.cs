using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// Isolated fixtures: no GameSession, Inventory, save loading, scene saves or quest changes.
public class FireBucketEditModeTests
{
    readonly List<GameObject> objects = new List<GameObject>();
    FireIncidentController controller;
    GameObject[] points;
    GameObject owner, otherOwner;
    int menus, closeFrame;
    float scale;
    GameSession session, previousSession;
    VillageTrustManager trust, previousTrust;
    bool acceptOutcome;
    readonly List<SaveFileWrite[]> outcomes = new List<SaveFileWrite[]>();
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static FieldInfo Singleton(System.Type type)=>type.GetField("instance",BindingFlags.Static|BindingFlags.NonPublic);
    static FieldInfo UI(string name)=>typeof(UIState).GetField(name,BindingFlags.Static|BindingFlags.NonPublic);
    static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Private).SetValue(obj,value);
    static void Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Private).Invoke(obj,args);
    GameObject New(string name){var go=new GameObject(name){hideFlags=HideFlags.DontSave};objects.Add(go);return go;}
    [SetUp] public void Setup()
    {
        menus=(int)UI("openMenus").GetValue(null);closeFrame=(int)UI("lastCloseFrame").GetValue(null);scale=Time.timeScale;
        UI("openMenus").SetValue(null,0);UI("lastCloseFrame").SetValue(null,-1);Time.timeScale=1;
        controller=New("Fire controller fixture").AddComponent<FireIncidentController>();
        points=new[]{New("fire01"),New("fire02"),New("fire03")};foreach(var p in points)p.AddComponent<BoxCollider>();
        Set(controller,"firePoints",points);owner=New("bucket owner");otherOwner=New("other owner");
        previousSession=(GameSession)Singleton(typeof(GameSession)).GetValue(null);
        previousTrust=(VillageTrustManager)Singleton(typeof(VillageTrustManager)).GetValue(null);
        session=New("Isolated fire session").AddComponent<GameSession>();Singleton(typeof(GameSession)).SetValue(null,session);
        trust=New("Isolated fire trust").AddComponent<VillageTrustManager>();Set(trust,"autoSave",false);Singleton(typeof(VillageTrustManager)).SetValue(null,trust);
        trust.LoadSaveData(new VillageTrustSaveData{value=50},false);
        Set(controller,"incidentStateReady",true);acceptOutcome=true;outcomes.Clear();
        Set(controller,"OutcomeWriterForTests",new System.Func<SaveFileWrite[],bool>(writes=>{if(!acceptOutcome)return false;outcomes.Add(writes);return true;}));
    }
    [TearDown] public void Cleanup()
    {
        foreach(var obj in objects)if(obj!=null)Object.DestroyImmediate(obj);objects.Clear();
        Singleton(typeof(GameSession)).SetValue(null,previousSession);Singleton(typeof(VillageTrustManager)).SetValue(null,previousTrust);
        UI("openMenus").SetValue(null,menus);UI("lastCloseFrame").SetValue(null,closeFrame);Time.timeScale=scale;
    }
    void StartWithWater(){controller.StartIncident();Assert.That(controller.TryCollectWater(),Is.True);}
    [Test] public void CannotCollectBeforeIncident()=>Assert.That(controller.TryCollectWater(),Is.False);
    [Test] public void OneBucketCannotBeCollectedTwice(){StartWithWater();Assert.That(controller.TryCollectWater(),Is.False);Assert.That(controller.HasWater,Is.True);}
    [Test] public void StartOnlyIgnitesFirstPoint(){controller.StartIncident();Assert.That(points[0].activeSelf);Assert.That(points[1].activeSelf,Is.False);Assert.That(points[2].activeSelf,Is.False);}
    [Test] public void ReservingSplashDoesNotConsumeOrExtinguish()
    {StartWithWater();Assert.That(controller.TryBeginSplash(points[0],owner));Assert.That(controller.HasWater);Assert.That(points[0].activeSelf);Assert.That(controller.IsPouring);}
    [Test] public void SpamOrAnotherOwnerCannotReserveAgain()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);Assert.That(controller.TryBeginSplash(points[0],owner),Is.False);Assert.That(controller.TryBeginSplash(points[0],otherOwner),Is.False);}
    [Test] public void ArrivalConsumesExactlyOneAndDisablesOnlyTarget()
    {
        StartWithWater();points[1].SetActive(true);controller.TryBeginSplash(points[0],owner);
        Assert.That(controller.TryFinishSplash(points[0],owner));Assert.That(controller.HasWater,Is.False);
        Assert.That(points[0].activeInHierarchy,Is.False);Assert.That(points[0].GetComponent<BoxCollider>().gameObject.activeInHierarchy,Is.False);
        Assert.That(points[1].activeSelf);Assert.That(controller.TryFinishSplash(points[0],owner),Is.False);
    }
    [Test] public void WrongOwnerOrTargetCannotConsumeWater()
    {StartWithWater();points[1].SetActive(true);controller.TryBeginSplash(points[0],owner);Assert.That(controller.TryFinishSplash(points[1],owner),Is.False);Assert.That(controller.TryFinishSplash(points[0],otherOwner),Is.False);Assert.That(controller.HasWater);}
    [Test] public void UnregisteredOrUnlitFireCannotReserve()
    {StartWithWater();Assert.That(controller.TryBeginSplash(points[1],owner),Is.False);Assert.That(controller.TryBeginSplash(otherOwner,owner),Is.False);Assert.That(controller.TryBeginSplash(points[0],null),Is.False);}
    [Test] public void CancelBeforeImpactKeepsWaterAndAllowsRetry()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);controller.CancelSplash(owner);Assert.That(controller.HasWater);Assert.That(controller.IsPouring,Is.False);Assert.That(controller.TryBeginSplash(points[0],owner));}
    [Test] public void AnotherOwnerCannotCancelReservation()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);controller.CancelSplash(otherOwner,true);Assert.That(controller.HasWater);Assert.That(controller.IsPouring);}
    [Test] public void DeathOrDisableCleanupDiscardsWater()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);controller.CancelSplash(owner,true);Assert.That(controller.HasWater,Is.False);Assert.That(controller.IsPouring,Is.False);}
    [Test] public void FailureCancelsFlightAndTurnsOffAllFires()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);Call(controller,"FailIncident");Assert.That(controller.HasWater,Is.False);Assert.That(controller.IsIncidentActive,Is.False);Assert.That(controller.TryFinishSplash(points[0],owner),Is.False);foreach(var p in points)Assert.That(p.activeSelf,Is.False);}
    [Test] public void ExtinguishedSourceDoesNotSpread()
    {StartWithWater();controller.TryBeginSplash(points[0],owner);controller.TryFinishSplash(points[0],owner);Call(controller,"TrySpreadFire",0,1);Assert.That(points[1].activeSelf,Is.False);}
    [Test] public void OriginalSpreadThresholdsRemainThirtyAndSixtySeconds()
    {
        controller.StartIncident();Set(controller,"remainingTime",91f);Call(controller,"UpdateFireSpread",120f);Assert.That(points[1].activeSelf,Is.False);
        Set(controller,"remainingTime",89f);Call(controller,"UpdateFireSpread",91f);Assert.That(points[1].activeSelf);
        Set(controller,"remainingTime",59f);Call(controller,"UpdateFireSpread",89f);Assert.That(points[2].activeSelf);
    }
    [Test] public void NewBucketCanExtinguishAnotherPoint()
    {StartWithWater();points[1].SetActive(true);controller.TryBeginSplash(points[0],owner);controller.TryFinishSplash(points[0],owner);Assert.That(controller.TryCollectWater());Assert.That(controller.TryBeginSplash(points[1],owner));Assert.That(controller.TryFinishSplash(points[1],owner));}
    [Test] public void MenuAndPausePreventCollectionAndCommit()
    {
        controller.StartIncident();UIState.OpenMenu();Assert.That(controller.TryCollectWater(),Is.False);UI("openMenus").SetValue(null,0);
        Assert.That(controller.TryCollectWater());controller.TryBeginSplash(points[0],owner);Time.timeScale=0;
        Assert.That(controller.TryFinishSplash(points[0],owner),Is.False);Assert.That(controller.HasWater);
        Time.timeScale=1;UIState.OpenMenu();Assert.That(controller.TryFinishSplash(points[0],owner),Is.False);Assert.That(controller.HasWater);
    }
    [Test] public void MenuFreezesIncidentTimer()
    {controller.StartIncident();Set(controller,"remainingTime",100f);UIState.OpenMenu();Call(controller,"Update");Assert.That((float)typeof(FireIncidentController).GetField("remainingTime",Private).GetValue(controller),Is.EqualTo(100f));}
    [TestCase(.3f),TestCase(.42f),TestCase(.6f)] public void BallisticStreamReachesChosenTarget(float time)
    {
        Vector3 from=new Vector3(.4f,1.2f,.3f),to=new Vector3(1.2f,1.3f,2.8f);
        Vector3 velocity=BucketWaterEffects.LaunchVelocity(from,to,time);
        Assert.That(Vector3.Distance(from+velocity*time+Physics.gravity*time*time*.5f,to),Is.LessThan(.0001f));
    }

    [Test] public void SavedSceneHasValidRigGripAndWaterReferences()
    {
        const string path="Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);bool opened=!scene.IsValid()||!scene.isLoaded;
        if(opened)scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path,UnityEditor.SceneManagement.OpenSceneMode.Additive);
        try { Assert.DoesNotThrow(()=>FireBucketSetup.Validate(scene)); }
        finally { if(opened)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true); }
    }

    [Test] public void WellPromptFollowsIncidentAndWaterState()
    {
        var well=New("Well fixture").AddComponent<WaterWellInteraction>();Set(well,"incident",controller);Call(well,"Start");
        Assert.That(well.enabled,Is.False);controller.StartIncident();Assert.That(well.enabled);
        controller.TryCollectWater();Assert.That(well.enabled,Is.False);
        controller.CancelSplash(owner,true);Assert.That(well.enabled);
        Call(controller,"FailIncident");Assert.That(well.enabled,Is.False);
    }

    ParticleSystem Particle(string name)
    {
        var ps=New(name).AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=2;main.startSpeed=0;main.gravityModifier=1;main.playOnAwake=false;
        var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;return ps;
    }
    [Test] public void NativeParticleSimulationReachesFireInWorldSpace()
    {
        var ps=Particle("Native trajectory fixture");ps.transform.position=new Vector3(100,100,100);
        Vector3 from=new Vector3(.4f,1.2f,.3f),target=new Vector3(1.2f,1.3f,2.8f);const float time=.42f;
        ps.Play();
        ps.Emit(new ParticleSystem.EmitParams{position=from,velocity=BucketWaterEffects.LaunchVelocity(from,target,time),startLifetime=2},1);
        Assert.That(ps.particleCount,Is.EqualTo(1),"Emission must be initialized before simulating travel.");
        ps.Simulate(time,false,false,true);var particles=new ParticleSystem.Particle[1];Assert.That(ps.GetParticles(particles),Is.EqualTo(1));
        // Native fixed-step integration can display a particle one step behind the analytic centre.
        float stepTravel=(BucketWaterEffects.LaunchVelocity(from,target,time)+Physics.gravity*time).magnitude*Time.fixedDeltaTime;
        Assert.That(Vector3.Distance(particles[0].position,target),Is.LessThan(stepTravel+.03f));
        Assert.That(new Bounds(target,new Vector3(1.5f,1.6f,1.5f)).Contains(particles[0].position),Is.True,
            "The visible water must already be inside the actual FirePoint-sized volume at impact.");
    }
    [Test] public void MenuPausesWaterParticlesAndCleanupClearsThem()
    {
        var water=Particle("Water fixture");var steam=Particle("Steam fixture");
        var fx=New("FX fixture").AddComponent<BucketWaterEffects>();Set(fx,"water",water);Set(fx,"steam",steam);
        water.Play();water.Emit(1);UIState.OpenMenu();Call(fx,"Update");Assert.That(water.isPaused);
        UI("openMenus").SetValue(null,0);Call(fx,"Update");Assert.That(water.isPaused,Is.False);
        fx.Clear();Assert.That(water.particleCount,Is.Zero);Assert.That(steam.particleCount,Is.Zero);
    }

    FireIncidentSaveData Outcome() => JsonUtility.FromJson<FireIncidentSaveData>(
        System.Array.Find(outcomes[outcomes.Count-1],w=>w.key=="fire_incident").json);
    void ReadyToComplete()
    {
        controller.StartIncident();foreach(var p in points)p.SetActive(false);Set(controller,"npcRescued",true);
    }
    [Test] public void CompletionRequiresRescueAndAllFiresExtinguished()
    {
        controller.StartIncident();Call(controller,"CompleteIncident");Assert.That(controller.IsIncidentActive);Assert.That(session.Coins,Is.Zero);
        Set(controller,"npcRescued",true);Call(controller,"CompleteIncident");Assert.That(controller.IsIncidentActive);
        points[0].SetActive(false);Call(controller,"CompleteIncident");Assert.That(controller.IsIncidentActive,Is.False);Assert.That(session.Coins,Is.EqualTo(30));
    }
    [Test] public void SuccessfulOutcomeBatchesCoinsTrustAndCompletionOnce()
    {
        ReadyToComplete();Call(controller,"CompleteIncident");
        Assert.That(outcomes.Count,Is.EqualTo(1));Assert.That(outcomes[0].Length,Is.EqualTo(3));
        Assert.That(Outcome().status,Is.EqualTo(FireIncidentStatus.Completed));Assert.That(Outcome().rewardClaimed);
        Assert.That(session.Coins,Is.EqualTo(30));Assert.That(trust.Value,Is.EqualTo(70));
        var savedSession=JsonUtility.FromJson<SessionSaveData>(System.Array.Find(outcomes[0],w=>w.key==GameSession.SaveKey).json);
        var savedTrust=JsonUtility.FromJson<VillageTrustSaveData>(System.Array.Find(outcomes[0],w=>w.key==VillageTrustManager.SaveKey).json);
        Assert.That(savedSession.coins,Is.EqualTo(30));Assert.That(savedTrust.value,Is.EqualTo(70));Assert.That(savedTrust.awarded.Count,Is.EqualTo(2));
        Call(controller,"CompleteIncident");Assert.That(outcomes.Count,Is.EqualTo(1));Assert.That(session.Coins,Is.EqualTo(30));Assert.That(trust.Value,Is.EqualTo(70));
    }
    [Test] public void FailedOutcomeWriteKeepsProgressAndCanRetryWithoutDuplicateReward()
    {
        ReadyToComplete();acceptOutcome=false;
        UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,"[FireIncident] Chua luu duoc ket qua; se thu lai.");
        Call(controller,"CompleteIncident");Assert.That(controller.IsIncidentActive);Assert.That(session.Coins,Is.Zero);Assert.That(trust.Value,Is.EqualTo(50));Assert.That(outcomes.Count,Is.Zero);
        acceptOutcome=true;Set(controller,"nextOutcomeAttemptAt",0f);Call(controller,"CompleteIncident");
        Assert.That(session.Coins,Is.EqualTo(30));Assert.That(trust.Value,Is.EqualTo(70));Assert.That(outcomes.Count,Is.EqualTo(1));
    }
    [TestCase(false,35),TestCase(true,45)] public void FailureAppliesConfiguredPenaltyOnlyOnce(bool rescued,int expectedTrust)
    {
        StartWithWater();Set(controller,"npcRescued",rescued);Call(controller,"FailIncident");
        Assert.That(trust.Value,Is.EqualTo(expectedTrust));Assert.That(session.Coins,Is.Zero);Assert.That(Outcome().status,Is.EqualTo(FireIncidentStatus.Failed));
        Assert.That(Outcome().rewardClaimed,Is.False);Assert.That(controller.HasWater,Is.False);
        Call(controller,"FailIncident");Assert.That(outcomes.Count,Is.EqualTo(1));Assert.That(trust.Value,Is.EqualTo(expectedTrust));
    }
    [Test] public void SaveSnapshotRoundTripRetainsExactFireAndRescueProgress()
    {
        StartWithWater();points[1].SetActive(true);controller.TryBeginSplash(points[0],owner);controller.TryFinishSplash(points[0],owner);
        Set(controller,"remainingTime",73.5f);Set(controller,"rescueMoving",true);Set(controller,"rescueStage",1);
        var npc=New("NPC snapshot fixture");npc.transform.position=new Vector3(1,2,3);npc.transform.rotation=Quaternion.Euler(0,42,0);Set(controller,"rescueNPC",npc);
        var snapshot=(FireIncidentSaveData)controller.GetType().GetMethod("CaptureSaveData",Private).Invoke(controller,null);
        var saved=JsonUtility.FromJson<FireIncidentSaveData>(JsonUtility.ToJson(snapshot));
        Assert.That(saved.remainingTime,Is.EqualTo(73.5f));Assert.That(saved.burningPoints,Is.EquivalentTo(new[]{"fire02"}));
        Assert.That(saved.extinguishedPoints,Is.EquivalentTo(new[]{"fire01"}));Assert.That(saved.rescueMoving);Assert.That(saved.rescueStage,Is.EqualTo(1));Assert.That(saved.rescuePosition,Is.EqualTo(npc.transform.position));
    }
    [Test] public void SavedPointValidationRejectsUnknownOrOverlappingNames()
    {
        var data=new FireIncidentSaveData{burningPoints=new[]{"fire01"},extinguishedPoints=new[]{"fire01"}};
        var method=controller.GetType().GetMethod("HasValidSavedPoints",Private);
        Assert.That((bool)method.Invoke(controller,new object[]{data}),Is.False);
        data.extinguishedPoints=new[]{"unknown"};Assert.That((bool)method.Invoke(controller,new object[]{data}),Is.False);
        data.extinguishedPoints=new[]{"fire02"};Assert.That((bool)method.Invoke(controller,new object[]{data}),Is.True);
    }
    [Test] public void RescueRequiresReferencesAndIsBlockedDuringPourOrMenu()
    {
        controller.StartIncident();Assert.That(controller.CanRescueNPC,Is.False);
        Set(controller,"rescueNPC",New("Rescue NPC fixture"));Set(controller,"npcSafe",New("Safe fixture"));
        Set(controller,"rescueWaypoint",New("Waypoint fixture").transform);Set(controller,"rescueAnimator",New("Rescue animator fixture").AddComponent<Animator>());
        Assert.That(controller.CanRescueNPC);UIState.OpenMenu();Assert.That(controller.TryBeginRescue(),Is.False);UI("openMenus").SetValue(null,0);
        controller.TryCollectWater();controller.TryBeginSplash(points[0],owner);Assert.That(controller.CanRescueNPC,Is.False);
        controller.CancelSplash(owner);Set(controller,"rescueMoving",true);Assert.That(controller.CanRescueNPC,Is.False);
        Set(controller,"rescueMoving",false);Set(controller,"npcRescued",true);Assert.That(controller.CanRescueNPC,Is.False);
    }
    [Test] public void SessionRewardWriteFailureDoesNotMutateCoinsOrVitals()
    {
        session.AddCoins(10);session.TakeDamage(20);session.UseStamina(5);
        Assert.That(SessionBatch(writes=>false),Is.False);
        Assert.That(session.Coins,Is.EqualTo(10));Assert.That(session.Health,Is.EqualTo(80));Assert.That(session.Stamina,Is.EqualTo(95));
    }
    [Test] public void RewardSnapshotDoesNotPersistZeroHealthOrHealRuntime()
    {
        session.TakeDamage(100);SaveFileWrite[] captured=null;
        Assert.That(SessionBatch(writes=>{captured=writes;return true;}));
        var data=JsonUtility.FromJson<SessionSaveData>(System.Array.Find(captured,w=>w.key==GameSession.SaveKey).json);
        Assert.That(data.health,Is.EqualTo(100));Assert.That(session.Health,Is.Zero);Assert.That(session.Coins,Is.EqualTo(30));
    }
    [Test] public void TrustEventSnapshotDoesNotAwardRepeatedKeys()
    {
        var saved=TrustSnapshot();Assert.That(trust.Value,Is.EqualTo(50));
        Call(trust,"ApplyCommittedEventSaveData",saved,"Fire");var repeated=TrustSnapshot();
        Assert.That(repeated.value,Is.EqualTo(70));Assert.That(repeated.awarded.Count,Is.EqualTo(2));Assert.That(trust.Value,Is.EqualTo(70));
    }
    bool SessionBatch(System.Func<SaveFileWrite[],bool> writer) => (bool)typeof(GameSession)
        .GetMethod("TryAddCoinsAndSaveBatchUsing",Private).MakeGenericMethod(typeof(FireIncidentSaveData))
        .Invoke(session,new object[]{30,"fire_incident",new FireIncidentSaveData(),writer,new SaveFileWrite[0]});
    VillageTrustSaveData TrustSnapshot() => (VillageTrustSaveData)typeof(VillageTrustManager)
        .GetMethod("CreateEventSaveData",Private).Invoke(trust,new object[]{new[]{("house",10,"House"),("fire",10,"Fire")}});
}
