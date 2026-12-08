using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

// No native agent simulation or real save/profile loading. These tests verify the
// visual lifecycle and serialized scene setup; actual feeding/AI needs Play Mode.
public class DogFeedingEditModeTests
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    readonly List<GameObject> objects=new List<GameObject>();
    readonly Vector3 origin=new Vector3(10000,100,10000);
    WildDogAI dog;DogFeedingVisual visual;GameObject floor;
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Private).SetValue(target,value);
    static T Get<T>(object target,string name)=>(T)target.GetType().GetField(name,Private).GetValue(target);
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Private).Invoke(target,args);
    GameObject Food=>Get<GameObject>(visual,"currentFood");
    [SetUp] public void Setup()
    {
        floor=new GameObject("Food visual test floor"){hideFlags=HideFlags.DontSave};objects.Add(floor);floor.transform.position=origin-Vector3.up*.1f;floor.AddComponent<BoxCollider>().size=new Vector3(12,.2f,12);
        dog=Object.Instantiate(AssetDatabase.LoadAssetAtPath<WildDogAI>("Assets/Project/Prefabs/Enemy/WildDog.prefab"),origin,Quaternion.identity);objects.Add(dog.gameObject);
        dog.GetComponent<NavMeshAgent>().enabled=false;
        Call(dog.GetComponent<EnemyHealth>(),"Awake");Call(dog,"Awake");Set(dog,"animator",null);
        visual=dog.GetComponent<DogFeedingVisual>();Call(visual,"Awake");Physics.SyncTransforms();
    }
    void Eating()
    {
        typeof(WildDogAI).GetProperty("State").SetValue(dog,WildDogAI.DogState.Calm);
        Set(dog,"eatingUntil",Time.time+2);Set(dog,"calmUntil",Time.time+30);
    }
    [TearDown] public void Cleanup()
    {
        if(visual!=null)visual.ClearFood();foreach(var go in objects)if(go!=null)Object.DestroyImmediate(go);objects.Clear();
    }
    [Test] public void FoodOnlySpawnsWhileActuallyEating()
    {
        visual.ShowFood(2);Assert.IsNull(Food);Eating();visual.ShowFood(2);Assert.IsNotNull(Food);
    }
    [Test] public void RendererBottomIsAtGroundOffsetInFrontOfDog()
    {
        Eating();visual.ShowFood(2);Assert.IsNotNull(Food);var point=Get<Transform>(visual,"foodSpawnPoint");
        Assert.That(Food.transform.position.x,Is.EqualTo(point.position.x).Within(.002f));Assert.That(Food.transform.position.z,Is.EqualTo(point.position.z).Within(.002f));
        var renderers=Food.GetComponentsInChildren<Renderer>();Assert.IsNotEmpty(renderers);
        Assert.That(renderers.Min(r=>r.bounds.min.y),Is.EqualTo(origin.y+.01f).Within(.002f));
        Assert.That(Get<float>(visual,"removeFoodAt")-Time.time,Is.EqualTo(2).Within(.01f));
        Call(visual,"LateUpdate");Assert.IsNotNull(Food);
    }
    [Test] public void ReplacingFoodDoesNotLeaveAnOldInstance()
    {
        Eating();visual.ShowFood(2);var first=Food;visual.ShowFood(2);Assert.IsTrue(first==null);Assert.IsNotNull(Food);
    }
    [Test] public void ExpiredMealRemovesFoodWithoutRemovingCalm()
    {
        Eating();visual.ShowFood(2);Set(dog,"eatingUntil",Time.time-.01f);Call(visual,"LateUpdate");
        Assert.IsNull(Food);Assert.AreEqual(WildDogAI.DogState.Calm,dog.State);Assert.That(Get<float>(dog,"calmUntil"),Is.GreaterThan(Time.time));
    }
    [Test] public void DamageCancelsCalmTimersAndFoodEvenWithoutNavigation()
    {
        Eating();visual.ShowFood(2);dog.GetComponent<EnemyHealth>().TakeDamage(1);
        Assert.AreNotEqual(WildDogAI.DogState.Calm,dog.State);Assert.IsFalse(dog.IsEating);Assert.AreEqual(0,Get<float>(dog,"eatingUntil"));Assert.IsNull(Food);
    }
    [Test] public void LethalDamagePreservesFleeAndRemovesFood()
    {
        Eating();visual.ShowFood(2);dog.GetComponent<EnemyHealth>().TakeDamage(1000);
        Assert.AreEqual(WildDogAI.DogState.Flee,dog.State);Assert.IsNull(Food);
    }
    [Test] public void DisableVisualOrAiRemovesFood()
    {
        Eating();visual.ShowFood(2);Call(visual,"OnDisable");Assert.IsNull(Food);
        visual.ShowFood(2);Call(dog,"OnDisable");Assert.IsNull(Food);Assert.AreNotEqual(WildDogAI.DogState.Calm,dog.State);
    }
    [Test] public void CalmStateCannotAttackPlayer()
    {
        Eating();Assert.IsFalse((bool)Call(dog,"CanAttackPlayer"));
    }
    [Test] public void MissingReferenceAndGroundAreDiagnosedWithoutFloatingFood()
    {
        Eating();var point=Get<Transform>(visual,"foodSpawnPoint");Set(visual,"foodSpawnPoint",null);
        LogAssert.Expect(LogType.Warning,new Regex("Missing Food Prefab or Food Spawn Point"));visual.ShowFood(2);Assert.IsNull(Food);
        Set(visual,"foodSpawnPoint",point);floor.GetComponent<Collider>().enabled=false;Physics.SyncTransforms();
        LogAssert.Expect(LogType.Warning,new Regex("No ground below FoodSpawnPoint"));visual.ShowFood(2);Assert.IsNull(Food);
    }
    [Test] public void SavedSceneHasFiveUniqueFeedingSetupsAndTestPickup()
    {
        var scene=SceneManager.GetSceneByPath(DogFeedingSceneSetup.ScenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(DogFeedingSceneSetup.ScenePath,OpenSceneMode.Additive);
        try
        {
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();Assert.AreEqual(1,all.Count(t=>t.name=="TEST_DogFoodPickUp"));var points=new HashSet<Transform>();
            foreach(var name in new[]{"WildDog_Enemy","WildDog_Enemy_02","WildDog_Enemy_03","WildDog_Enemy_04","WildDog_Enemy_05"})
            {
                var go=all.Single(t=>t.name==name).gameObject;Assert.AreEqual(1,go.GetComponents<DogFeedingVisual>().Length);Assert.AreEqual(1,go.GetComponents<DogFeedingInteraction>().Length);
                Assert.AreEqual(1,go.GetComponentsInChildren<Transform>(true).Count(t=>t.name=="FoodSpawnPoint"));
                var v=new SerializedObject(go.GetComponent<DogFeedingVisual>());var p=(Transform)v.FindProperty("foodSpawnPoint").objectReferenceValue;
                Assert.IsTrue(points.Add(p));Assert.AreEqual(go.transform,p.parent);Assert.AreEqual(new Vector3(0,.05f,.8f),p.localPosition);Assert.AreEqual(Quaternion.identity,p.localRotation);Assert.AreEqual(Vector3.one,p.localScale);
                Assert.AreEqual(DogFeedingSceneSetup.FoodPath,AssetDatabase.GetAssetPath(v.FindProperty("foodPrefab").objectReferenceValue));Assert.AreEqual(.01f,v.FindProperty("groundOffset").floatValue);
                Assert.AreEqual("dog_food",new SerializedObject(go.GetComponent<DogFeedingInteraction>()).FindProperty("foodItemId").stringValue);
                var a=new SerializedObject(go.GetComponent<WildDogAI>());Assert.AreEqual(2,a.FindProperty("eatingDuration").floatValue);Assert.AreEqual(30,a.FindProperty("calmDuration").floatValue);Assert.AreEqual(3,a.FindProperty("feedingDistance").floatValue);
            }
        }finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }
}
