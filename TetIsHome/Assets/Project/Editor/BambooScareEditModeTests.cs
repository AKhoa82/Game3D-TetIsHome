using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Isolated physics/navigation fixtures. No save/profile loading or scene saves.
public class BambooScareEditModeTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<GameObject> objects = new List<GameObject>();
    readonly Vector3 origin = new Vector3(10000, 100, 10000);
    Scene testScene, previousScene;
    bool openedScene;
    GameSession session, previousSession;
    InventoryManager inventory, previousInventory;
    CursorLockMode previousCursor;
    GameObject player;
    PlayerCombat combat;
    BambooStickEquipment equipment;
    WildDogAI dog;
    int previousMenus, previousCloseFrame;
    static FieldInfo UiField(string name) => typeof(UIState).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);

    static FieldInfo Singleton(Type type) => type.GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    static void State(WildDogAI target, WildDogAI.DogState state) => typeof(WildDogAI).GetProperty("State").SetValue(target, state);
    GameObject New(string name, Vector3 position)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
        go.transform.position = position;
        objects.Add(go);
        return go;
    }

    [SetUp] public void Setup()
    {
        previousScene = SceneManager.GetActiveScene();
        // Read the saved scene additively; all fixture objects are DontSave and it is never saved.
        const string scenePath = "Assets/Project/Scenes/05_Suburban/05_Suburban.unity";
        testScene = SceneManager.GetSceneByPath(scenePath);
        openedScene = !testScene.IsValid() || !testScene.isLoaded;
        if (openedScene) testScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(testScene);
        previousMenus = (int)UiField("openMenus").GetValue(null);
        previousCloseFrame = (int)UiField("lastCloseFrame").GetValue(null);
        UiField("openMenus").SetValue(null, 0); UiField("lastCloseFrame").SetValue(null, -1);
        previousSession = (GameSession)Singleton(typeof(GameSession)).GetValue(null);
        previousInventory = (InventoryManager)Singleton(typeof(InventoryManager)).GetValue(null);
        session = New("Scare test session", Vector3.zero).AddComponent<GameSession>();
        Singleton(typeof(GameSession)).SetValue(null, session);
        inventory = New("Scare test inventory", Vector3.zero).AddComponent<InventoryManager>();
        Singleton(typeof(InventoryManager)).SetValue(null, inventory);
        // Direct fixture data: do not call Inventory.Add, which can invoke gameplay/save callbacks.
        Get<List<InventorySlot>>(inventory, "slots").Add(new InventorySlot(
            AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Project/Resources/Items/Item_BambooStick.asset"), 1));
        player = New("Scare test player", origin);
        var controller = player.AddComponent<CharacterController>();
        controller.center = Vector3.up * .9f; controller.height = 1.8f; controller.radius = .3f;
        player.AddComponent<PlayerMovement>();
        combat = player.AddComponent<PlayerCombat>(); Call(combat, "Awake");
        equipment = player.AddComponent<BambooStickEquipment>(); Call(equipment, "Awake");
        Set(equipment, "isEquipped", true);
        previousCursor = Cursor.lockState; Cursor.lockState = CursorLockMode.Locked;
        dog = NewDog(Vector3.forward * 2f);
        Physics.SyncTransforms();
    }

    WildDogAI NewDog(Vector3 offset)
    {
        var go = New("Scare test dog", origin + offset);
        var collider = go.AddComponent<BoxCollider>(); collider.center = Vector3.up * .4f;
        collider.size = new Vector3(.5f, .8f, .8f);
        var agent = go.AddComponent<NavMeshAgent>(); agent.enabled = false;
        var health = go.AddComponent<EnemyHealth>(); Call(health, "Awake");
        var result = go.AddComponent<WildDogAI>(); Call(result, "Awake");
        Set(result, "startedPatrol", true); Set(result, "patrolPoints", Array.Empty<Transform>());
        Set(result, "player", player.GetComponent<PlayerMovement>());
        Set(result, "homePosition", go.transform.position);
        return result;
    }

    [TearDown] public void Cleanup()
    {
        Cursor.lockState = previousCursor;
        foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
        objects.Clear();
        Singleton(typeof(GameSession)).SetValue(null, previousSession);
        Singleton(typeof(InventoryManager)).SetValue(null, previousInventory);
        UiField("openMenus").SetValue(null, previousMenus); UiField("lastCloseFrame").SetValue(null, previousCloseFrame);
        if (previousScene.IsValid()) SceneManager.SetActiveScene(previousScene);
        if (openedScene && testScene.IsValid()) EditorSceneManager.CloseScene(testScene, true);
    }

    [Test] public void OffNavMeshDogDoesNotSpendStaminaOrConsumeBamboo()
    {
        Assert.IsFalse(equipment.TryScareDog());
        Assert.AreEqual(100, session.Stamina); Assert.AreEqual(1, inventory.Count("bamboo_stick"));
        Assert.AreEqual(WildDogAI.DogState.Patrol, dog.State);
        Assert.AreEqual(0, Get<float>(equipment, "nextScareTime"));
    }
    [TestCase("unequipped")][TestCase("missingItem")][TestCase("dead")]
    [TestCase("stamina")][TestCase("attack")][TestCase("dodge")][TestCase("block")]
    [TestCase("menu")][TestCase("movement")][TestCase("scene")][TestCase("cooldown")]
    public void PlayerGatesDoNotSpendResources(string gate)
    {
        Assert.IsTrue(equipment.IsEquipped);
        Assert.IsTrue(inventory.Has("bamboo_stick"));
        Assert.AreEqual(100, session.Health);
        bool menu = gate == "menu";
        switch (gate)
        {
            case "unequipped": Set(equipment, "isEquipped", false); break;
            case "missingItem": Get<List<InventorySlot>>(inventory, "slots").Clear(); break;
            case "dead": session.TakeDamage(100); break;
            case "stamina": session.UseStamina(91); break;
            case "attack": Set(combat, "nextAttackTime", Time.time + 1); break;
            case "dodge": Set(combat, "dodgeEndTime", Time.time + 1); break;
            case "block": typeof(PlayerCombat).GetProperty("IsBlocking").SetValue(combat, true); break;
            case "menu": UIState.OpenMenu(); break;
            case "movement": player.GetComponent<PlayerMovement>().enabled = false; break;
            case "scene":
                if (previousScene == testScene) Assert.Ignore("Run this scene gate test from a different active scene.");
                SceneManager.SetActiveScene(previousScene); break;
            case "cooldown": Set(equipment, "nextScareTime", Time.time + 1); break;
        }
        int before = session.Stamina;
        int bambooBefore = inventory.Count("bamboo_stick");
        int dogHpBefore = dog.GetComponent<EnemyHealth>().CurrentHealth;
        float cooldownBefore = Get<float>(equipment, "nextScareTime");
        try
        {
            // Assert the public operation, not an implementation helper. Edit Mode
            // cannot isolate every gate from cursor focus/live NavMesh eligibility;
            // successful input and individual gates also need Play Mode coverage.
            Assert.IsFalse(equipment.TryScareDog()); Assert.AreEqual(before, session.Stamina);
            Assert.AreEqual(bambooBefore, inventory.Count("bamboo_stick"));
            Assert.AreEqual(dogHpBefore, dog.GetComponent<EnemyHealth>().CurrentHealth);
            Assert.AreEqual(cooldownBefore, Get<float>(equipment, "nextScareTime"));
            Assert.AreEqual(WildDogAI.DogState.Patrol, dog.State);
        }
        finally { if (menu) UIState.CloseMenu(); }
    }
    [TestCase(WildDogAI.DogState.Calm)][TestCase(WildDogAI.DogState.Flee)][TestCase(WildDogAI.DogState.ReturnHome)]
    public void IneligibleDogsAreUnaffected(WildDogAI.DogState state)
    {
        State(dog, state); Assert.IsFalse(equipment.TryScareDog());
        Assert.AreEqual(100, session.Stamina); Assert.AreEqual(state, dog.State);
    }
    [Test] public void ApiRejectsUnnavigableDogWithoutChangingHpOrState()
    {
        Assert.IsFalse(dog.TryScare(player));
        Assert.AreEqual(dog.GetComponent<EnemyHealth>().MaxHealth, dog.GetComponent<EnemyHealth>().CurrentHealth);
        Assert.AreEqual(WildDogAI.DogState.Patrol, dog.State);
    }
    [Test] public void ScaredDogKeepsDamagedHpAndCannotAttackDuringFleeOrReturn()
    {
        dog.GetComponent<EnemyHealth>().TakeDamage(13); int hp = dog.GetComponent<EnemyHealth>().CurrentHealth;
        // Inject just the state to test lifecycle; Edit Mode cannot simulate a live agent.
        State(dog, WildDogAI.DogState.Flee);
        Set(dog, "fleeReason", Enum.Parse(typeof(WildDogAI).GetField("fleeReason", Private).FieldType, "Scared"));
        Assert.IsFalse((bool)Call(dog, "CanAttackPlayer"));
        dog.GetComponent<EnemyHealth>().TakeDamage(1);
        Assert.AreEqual(WildDogAI.DogState.Flee, dog.State);
        Set(dog, "recoverAt", Time.time - 1); Call(dog, "TickFlee");
        Assert.AreEqual(hp - 1, dog.GetComponent<EnemyHealth>().CurrentHealth);
        Assert.AreEqual(WildDogAI.DogState.ReturnHome, dog.State);
        Assert.IsFalse((bool)Call(dog, "CanAttackPlayer"));
        dog.GetComponent<EnemyHealth>().TakeDamage(1);
        Assert.AreEqual(WildDogAI.DogState.ReturnHome, dog.State);
        Call(dog, "TickReturnHome");
        Assert.AreEqual(WildDogAI.DogState.ReturnHome, dog.State);
        Assert.AreEqual(hp - 2, dog.GetComponent<EnemyHealth>().CurrentHealth);
    }
    [Test] public void DefeatedDogStillRestoresHealthAfterOldFleeDuration()
    {
        dog.GetComponent<EnemyHealth>().TakeDamage(1000);
        Assert.AreEqual(WildDogAI.DogState.Flee, dog.State);
        Set(dog, "recoverAt", Time.time - 1); Call(dog, "TickFlee");
        Assert.AreEqual(dog.GetComponent<EnemyHealth>().MaxHealth, dog.GetComponent<EnemyHealth>().CurrentHealth);
        Assert.AreEqual(WildDogAI.DogState.ReturnHome, dog.State);
    }
    [Test] public void AllFiveSceneDogsHaveAiFeedingAndAnExistingScareClipAvailable()
    {
        var scene = testScene;
        {
            var dogs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WildDogAI>(true)).ToArray();
            foreach (string name in new[] { "WildDog_Enemy", "WildDog_Enemy_02", "WildDog_Enemy_03", "WildDog_Enemy_04", "WildDog_Enemy_05" })
            {
                var target = dogs.Single(d => d.name == name);
                var audio = target.GetComponent<WildDogAudio>();
                Debug.Log(name + ": local scare audio=" + (audio != null) + "; uses shared fallback=" + (audio == null));
                if (audio != null)
                {
                    var clip = (AudioClip)new SerializedObject(audio).FindProperty("scaredClip").objectReferenceValue;
                    Assert.IsNotNull(clip, name); Assert.AreEqual("scare_dog", clip.name);
                }
                Assert.IsTrue(WildDogAudio.HasScareClip());
                Assert.IsNotNull(target.GetComponent<DogFeedingInteraction>(), name);
            }
        }
    }
}
