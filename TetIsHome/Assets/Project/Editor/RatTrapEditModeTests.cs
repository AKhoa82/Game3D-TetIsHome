using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public class RatTrapEditModeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> objects = new List<GameObject>();
    private readonly Vector3 origin = new Vector3(10000,100,10000);
    private RatTrap trap;
    private NavMeshDataInstance navigation;
    private static void Call(object target,string method,params object[] args) => target.GetType().GetMethod(method,Private).Invoke(target,args);
    private static T Get<T>(object target,string name) => (T)target.GetType().GetField(name,Private).GetValue(target);
    [SetUp] public void Setup() => trap = NewTrap(Quaternion.identity);
    private RatTrap NewTrap(Quaternion rotation)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<RatTrap>("Assets/Project/Prefabs/Traps/RatTrap.prefab");
        var instance=UnityEngine.Object.Instantiate(prefab,origin,rotation);objects.Add(instance.gameObject);Call(instance,"Awake");Physics.SyncTransforms();return instance;
    }
    private HouseRatAI Rat(Vector3 local)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<HouseRatAI>("Assets/Project/Prefabs/Enemy/HouseRat.prefab");
        var rat=UnityEngine.Object.Instantiate(prefab,trap.transform.TransformPoint(local),trap.transform.rotation);objects.Add(rat.gameObject);
        Call(rat.GetComponent<EnemyHealth>(),"Awake");Call(rat,"Awake");return rat;
    }
    private void Touch(HouseRatAI rat,Vector3 local)
    {
        rat.transform.SetPositionAndRotation(trap.transform.TransformPoint(local),trap.transform.rotation);Physics.SyncTransforms();
        Call(trap,"TryCatchRat",rat.GetComponent<BoxCollider>());
    }
    private Vector3 Approach => new Vector3(Get<float>(trap,"entranceCenterX"),0,Get<float>(trap,"entranceZ")-.17f);
    private Vector3 Inside => new Vector3(0,0,trap.CaptureBounds.center.z);
    [TearDown] public void Cleanup(){if(navigation.valid)navigation.Remove();foreach(var go in objects)if(go!=null)UnityEngine.Object.DestroyImmediate(go);objects.Clear();Physics.SyncTransforms();}

    [Test] public void MeshDoorOpensAndClosesAboveFloor()
    {
        var gate=Get<Transform>(trap,"gate");var opened=gate.localRotation;Assert.Greater(Quaternion.Angle(opened,Quaternion.identity),90);
        for(int i=0;i<=20;i++)
        {
            gate.localRotation=Quaternion.Slerp(opened,Quaternion.identity,i/20f);
            foreach(var r in gate.GetComponentsInChildren<MeshRenderer>())
                Assert.GreaterOrEqual(RatTrapSetup.LocalBounds(trap.transform,r).min.y,-.001f);
        }
        Assert.Less(trap.CageBounds.size.y,.5f);Assert.Greater(trap.CageBounds.size.z,.3f);
    }
    [Test] public void OutsideAndPartlyInsideAreNotCaught()
    {
        var rat=Rat(Approach);Touch(rat,Approach);Assert.IsFalse(trap.HasCaughtRat);
        var partial=Inside;partial.z=trap.CaptureBounds.min.z+.03f;Touch(rat,partial);Assert.IsFalse(trap.HasCaughtRat);
    }
    [Test] public void OutsideAtSideDoesNotCaptureButFullyInsideDoes()
    {
        var rat=Rat(Inside+Vector3.right);Touch(rat,Inside+Vector3.right);Assert.IsFalse(trap.HasCaughtRat);
        Touch(rat,Inside);Assert.IsTrue(trap.HasCaughtRat);
    }
    [Test] public void OffCentreApproachIsCapturedOnceBodyIsInside()
    {
        var offset=Vector3.right*.13f;var rat=Rat(Approach+offset);
        Touch(rat,Approach+offset);Touch(rat,Inside+offset);Assert.IsTrue(trap.HasCaughtRat);
    }
    [Test] public void FastAgentCrossingBetweenUpdatesStopsInside()
    {
        var rat=Rat(new Vector3(0,0,-.16f));Touch(rat,new Vector3(0,0,-.16f));
        Touch(rat,new Vector3(0,0,.16f));Assert.IsTrue(trap.HasCaughtRat);
        Assert.IsTrue((bool)typeof(RatTrap).GetMethod("IsBodyInside",Private).Invoke(trap,new object[]{rat.GetComponent<BoxCollider>()}));
    }
    [Test] public void PhysicsQueryFindsInsideRatWithoutEarlierTriggerCallback()
    {
        var rat=Rat(Inside);Physics.SyncTransforms();Call(trap,"FixedUpdate");Assert.IsTrue(trap.HasCaughtRat);
    }
    [Test] public void CaptureConfirmationIsLoggedOnlyOnce()
    {
        int count=0;Application.LogCallback listener=(message,stack,type)=>{if(message=="[RatTrap] Đã bắt được chuột!")count++;};
        Application.logMessageReceived+=listener;
        try{var rat=Rat(Inside);Touch(rat,Inside);Touch(rat,Inside);Call(trap,"FixedUpdate");Assert.AreEqual(1,count);}
        finally{Application.logMessageReceived-=listener;}
    }
    [Test] public void CaptureIncrementsTwoRatQuestOnlyOnce()
    {
        var quests=QuestManager.Instance;
        var quest=ScriptableObject.CreateInstance<QuestData>();quest.id="test_rat_trap_capture";quest.title="test";
        quest.objectives=new List<QuestObjective>{new QuestObjective{type=ObjectiveType.Defeat,targetId="chuot",amount=2}};
        var method=typeof(QuestWorldEvents).GetMethod("OnRatDrivenAway",BindingFlags.Static|BindingFlags.NonPublic);
        var hook=(Action<HouseRatAI>)Delegate.CreateDelegate(typeof(Action<HouseRatAI>),method);
        HouseRatAI.AnyDrivenAway+=hook;
        try
        {
            Assert.IsTrue(quests.StartQuest(quest));var rat=Rat(Inside);Touch(rat,Inside);Touch(rat,Inside);rat.Capture();
            Assert.AreEqual(1,quests.Get(quest.id).GetProgress(0));Assert.IsTrue(quests.IsActive(quest.id));
        }
        finally{HouseRatAI.AnyDrivenAway-=hook;quests.ResetAll();UnityEngine.Object.DestroyImmediate(quest);}
    }
    [Test] public void CaptureIsOnceAndRatRemainsInsideWithoutNavigationOrCollisions()
    {
        var rat=Rat(Approach);int events=0;Action<HouseRatAI> listener=r=>{if(r==rat)events++;};HouseRatAI.AnyDrivenAway+=listener;
        try
        {
            Touch(rat,Approach);Touch(rat,Inside);Touch(rat,Inside);rat.Capture();
            Assert.IsTrue(trap.HasCaughtRat);Assert.AreEqual(1,events);Assert.AreEqual(HouseRatAI.RatState.Captured,rat.State);
            Assert.IsFalse(rat.GetComponent<NavMeshAgent>().enabled);Assert.IsFalse(rat.enabled);
            Assert.IsTrue(rat.transform.IsChildOf(trap.transform));Assert.IsNotEmpty(rat.GetComponentsInChildren<Renderer>());
            foreach(var c in rat.GetComponentsInChildren<Collider>())Assert.IsFalse(c.enabled);
        }finally{HouseRatAI.AnyDrivenAway-=listener;}
    }
    [Test] public void SecondRatIsNotCapturedByOccupiedTrap()
    {
        var first=Rat(Approach);Touch(first,Approach);Touch(first,Inside);
        Assert.IsTrue(trap.HasCaughtRat);
        var second=Rat(Approach);Touch(second,Approach);Touch(second,Inside);Assert.AreNotEqual(HouseRatAI.RatState.Captured,second.State);
    }
    [Test] public void FortyFiveDegreeTrapUsesBodyBoxRatherThanWorldAabb()
    {
        trap.transform.rotation=Quaternion.Euler(0,45,0);var rat=Rat(Approach);Touch(rat,Approach);Touch(rat,Inside);Assert.IsTrue(trap.HasCaughtRat);
    }
    [Test] public void NewTrapAfterRetrievalCanCaptureAgain()
    {
        var first=Rat(Approach);Touch(first,Approach);Touch(first,Inside);UnityEngine.Object.DestroyImmediate(trap.gameObject);Assert.IsTrue(first==null);
        trap=NewTrap(Quaternion.identity);var second=Rat(Approach);Touch(second,Approach);Touch(second,Inside);Assert.IsTrue(trap.HasCaughtRat);
    }
    [Test] public void ColliderFiltersKeepPlayerSolidAndRatDefaultPassable()
    {
        var solid=trap.SolidCollider;int player=LayerMask.NameToLayer("Player");
        Assert.IsFalse(solid.isTrigger);Assert.IsTrue(trap.GetComponent<BoxCollider>().isTrigger);
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(solid.gameObject.layer,player));
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(solid.gameObject.layer,0));
        Assert.AreNotEqual(0,solid.excludeLayers.value & 1);Assert.AreEqual(0,solid.excludeLayers.value & (1<<player));
        Assert.That(Vector3.Distance(solid.size,trap.CageBounds.size),Is.LessThan(.001f));
        Assert.IsEmpty(trap.GetComponentsInChildren<NavMeshObstacle>());
    }
    [Test] public void CharacterControllerCannotWalkThroughSolidCage()
    {
        var player=new GameObject("Solid test player");objects.Add(player);player.layer=LayerMask.NameToLayer("Player");player.transform.position=origin+Vector3.back;
        var cc=player.AddComponent<CharacterController>();cc.height=1.8f;cc.center=Vector3.up*.9f;cc.radius=.2f;Physics.SyncTransforms();
        // Multiple small steps also exercise walking rather than teleporting a transform.
        for(int i=0;i<40;i++)cc.Move(Vector3.forward*.05f);
        Assert.Less(trap.transform.InverseTransformPoint(player.transform.position).z,trap.CageBounds.min.z);
    }
    [Test] public void MeshOpeningIsClearDownToTheFloor()
    {
        foreach(var r in trap.GetComponentsInChildren<MeshRenderer>())
        {
            if(r.transform.parent.name!="bars_GEO")continue;
            var probe=r.gameObject.AddComponent<MeshCollider>();probe.sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;Physics.SyncTransforms();
            foreach(float height in new[]{.02f,.06f,.12f,.20f})
            {
                var ray=new Ray(trap.transform.TransformPoint(new Vector3(0,height,-1)),trap.transform.forward);
                if(probe.Raycast(ray,out var hit,2))Assert.Greater(trap.transform.InverseTransformPoint(hit.point).z,0,"Front sill blocks entrance at "+height);
            }
        }
    }
    [Test] public void PlacementUsesRatNavMeshAndRejectsOccupiedFootprint()
    {
        // Isolated runtime NavMesh, not a bake or modification of the house scene.
        var floor=new GameObject("Trap test floor");objects.Add(floor);floor.transform.position=origin-Vector3.up*.1f;var floorBox=floor.AddComponent<BoxCollider>();floorBox.size=new Vector3(12,.2f,12);
        var rat=AssetDatabase.LoadAssetAtPath<HouseRatAI>("Assets/Project/Prefabs/Enemy/HouseRat.prefab");var agent=rat.GetComponent<NavMeshAgent>();
        var settings=NavMesh.GetSettingsByID(agent.agentTypeID);
        var sources=new List<NavMeshBuildSource>{new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,size=floorBox.size,transform=floor.transform.localToWorldMatrix,area=0}};
        var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(origin,new Vector3(12,3,12)),Vector3.zero,Quaternion.identity);
        Assert.IsNotNull(data);navigation=NavMesh.AddNavMeshData(data);
        var player=new GameObject("Trap test player");objects.Add(player);player.layer=LayerMask.NameToLayer("Player");player.transform.position=origin+Vector3.up*.1f;
        var cc=player.AddComponent<CharacterController>();cc.height=1.8f;cc.center=Vector3.up*.9f;cc.radius=.2f;
        var placement=player.AddComponent<PlayerRatTrapPlacement>();Call(placement,"Awake");
        typeof(PlayerRatTrapPlacement).GetField("trapPrefab",Private).SetValue(placement,AssetDatabase.LoadAssetAtPath<RatTrap>("Assets/Project/Prefabs/Traps/RatTrap.prefab"));
        typeof(PlayerRatTrapPlacement).GetField("ratPrefab",Private).SetValue(placement,rat);
        Physics.SyncTransforms();cc.Move(Vector3.down*.3f);Assert.IsTrue(cc.isGrounded);
        // Move the pre-existing trap fixture out of the placement area.
        trap.transform.position=origin+Vector3.left*4;Physics.SyncTransforms();
        Call(placement,"PlaceTrap");var placed=Get<RatTrap>(placement,"activeTrap");
        Assert.IsNotNull(placed,"Expected a supported, empty rat-NavMesh location to accept a trap.");objects.Add(placed.gameObject);
        typeof(PlayerRatTrapPlacement).GetField("activeTrap",Private).SetValue(placement,null);
        UnityEngine.Object.DestroyImmediate(placed.gameObject);
        var obstacle=new GameObject("Trap footprint obstacle");objects.Add(obstacle);obstacle.transform.position=origin+new Vector3(.2f,.3f,1.5f);obstacle.AddComponent<BoxCollider>().size=new Vector3(.1f,.5f,.1f);Physics.SyncTransforms();
        Call(placement,"PlaceTrap");Assert.IsNull(Get<RatTrap>(placement,"activeTrap"));
        navigation.Remove();UnityEngine.Object.DestroyImmediate(data);
    }
}
