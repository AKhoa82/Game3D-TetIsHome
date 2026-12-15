using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public class PlayerInteractionEditModeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> objects = new List<GameObject>();
    // Outside the village while keeping camera matrix precision stable in headless mode.
    private readonly Vector3 origin = new Vector3(300, 100, 300);
    private PlayerInteraction interaction;
    private PlayerMovement movement;
    private Camera camera;
    private TMP_Text prompt;
    private GameSession previousSession;
    private GameSession session;
    private CursorLockMode previousLock;
    private bool previousVisibility;
    private static FieldInfo SessionField => typeof(GameSession).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    private static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    private static void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);

    private GameObject Create(string name, Vector3 position)
    {
        var obj = new GameObject(name);
        obj.hideFlags = HideFlags.DontSave;
        obj.transform.position = position;
        objects.Add(obj);
        return obj;
    }

    private PickupItem Item(float distance = 2)
    {
        var obj = Create("Interaction test item", origin + new Vector3(0, 1, distance));
        obj.AddComponent<BoxCollider>().size = Vector3.one * 0.5f;
        return obj.AddComponent<PickupItem>();
    }

    private object Detect()
    {
        Physics.SyncTransforms();
        Call(interaction, "DetectInteractable");
        return Get(interaction, "currentInteractable");
    }

    [SetUp]
    public void SetUp()
    {
        previousLock = Cursor.lockState;
        previousVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        previousSession = (GameSession)SessionField.GetValue(null);
        session = Create("Interaction test session", Vector3.zero).AddComponent<GameSession>();
        SessionField.SetValue(null, session);
        var player = Create("Interaction test player", origin);
        movement = player.AddComponent<PlayerMovement>();
        interaction = player.AddComponent<PlayerInteraction>();
        camera = Create("Interaction test camera", origin + Vector3.up).AddComponent<Camera>();
        camera.nearClipPlane = 0.1f;
        camera.aspect = 1f;
        camera.farClipPlane = 100;
        prompt = Create("Interaction test text", origin).AddComponent<TextMeshPro>();
        Set(interaction, "playerCamera", camera);
        Set(interaction, "interactionText", prompt);
        Call(interaction, "Start");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in objects)
            if (obj) UnityEngine.Object.DestroyImmediate(obj);
        objects.Clear();
        SessionField.SetValue(null, previousSession);
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
    }

    [Test]
    public void NearbyItemShowsVietnamesePrompt()
    {
        var item = Item();
        Assert.That(Detect(), Is.SameAs(item));
        Assert.That(prompt.enabled, Is.True);
        Assert.That(prompt.text, Is.EqualTo("[F] Nhặt Chổi"));
    }

    [Test]
    public void DistantItemIsNotInteractable()
    {
        Item(5);
        Assert.That(Detect(), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void SolidWallBlocksItem()
    {
        Item();
        Create("Wall", origin + new Vector3(0, 1, 1)).AddComponent<BoxCollider>();
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void TriggerDoesNotBlockItem()
    {
        var item = Item();
        Create("Trigger", origin + new Vector3(0, 1, 1)).AddComponent<BoxCollider>().isTrigger = true;
        Assert.That(Detect(), Is.SameAs(item));
    }

    private HouseCleaningSpot CleaningTarget()
    {
        var go = Create("Cleaning interaction target", origin + new Vector3(0, 1, 2));
        var collider = go.AddComponent<BoxCollider>(); collider.isTrigger = true; collider.size = Vector3.one * .5f;
        var spot = go.AddComponent<HouseCleaningSpot>();
        Set(spot, "spotId", "sweep_01");
        return spot;
    }

    [Test]
    public void FireTriggerUsesExistingSingleFPrompt()
    {
        var fire = Create("Fire look target", origin + new Vector3(0, 1, 2));
        fire.AddComponent<BoxCollider>().isTrigger = true;
        var incident = Create("Fire look controller", origin + Vector3.up * 10).AddComponent<FireIncidentController>();
        var interactionTarget = fire.AddComponent<FirePointInteraction>();
        Set(interactionTarget, "incident", incident);
        Assert.That(Detect(), Is.SameAs(interactionTarget));
        Assert.That(prompt.text, Is.EqualTo("[F] Cần lấy nước tại giếng"));
        Set(incident, "hasWater", true);
        Assert.That(Detect(), Is.SameAs(interactionTarget));
        Assert.That(prompt.text, Is.EqualTo("[F] Tạt nước"));
    }

    [Test]
    public void SolidWallStillBlocksFireTrigger()
    {
        var fire = Create("Fire behind wall", origin + new Vector3(0, 1, 2));
        fire.AddComponent<BoxCollider>().isTrigger = true;
        fire.AddComponent<FirePointInteraction>();
        Create("Wall before fire", origin + new Vector3(0, 1, 1)).AddComponent<BoxCollider>();
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void CleaningTriggerShowsEInteractionWithoutASolidCollider()
    {
        var spot = CleaningTarget();
        Assert.That(Detect(), Is.SameAs(spot));
        Assert.That(prompt.text, Does.StartWith("[E] "));
        Assert.That(spot.GetComponent<BoxCollider>().isTrigger, Is.True);
    }

    [Test]
    public void SolidWallStillBlocksCleaningTrigger()
    {
        CleaningTarget();
        Create("Wall before cleaning", origin + new Vector3(0, 1, 1)).AddComponent<BoxCollider>();
        Assert.That(Detect(), Is.Null);
    }

    private HouseCleaningSpot TableStain()
    {
        var spot = CleaningTarget(); spot.transform.position = origin + new Vector3(0, 1.15f, 2);
        var dirt = GameObject.CreatePrimitive(PrimitiveType.Cube); objects.Add(dirt);
        UnityEngine.Object.DestroyImmediate(dirt.GetComponent<Collider>());
        dirt.transform.position = origin + new Vector3(0, .6f, 2); dirt.transform.localScale = new Vector3(.25f, .005f, .25f);
        Set(spot, "dirtVisual", dirt);
        var table = Create("Oversized table solid collider", origin + new Vector3(0, .5f, 2));
        table.AddComponent<BoxCollider>().size = new Vector3(2, 1, 1);
        var surface = table.AddComponent<HouseCleaningSurface>(); Set(surface, "spot", spot);
        camera.transform.position = origin + new Vector3(0, 2, -2);
        camera.transform.LookAt(dirt.transform.position);
        return spot;
    }

    [Test]
    public void TableColliderCanResolveAStainBelowItsBoxTop()
    {
        var spot = TableStain();
        Assert.That(Detect(), Is.SameAs(spot));
    }

    [Test]
    public void AimingAtAnotherPartOfTableDoesNotOfferCleaning()
    {
        TableStain(); camera.transform.LookAt(origin + new Vector3(.7f, .6f, 2));
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void ChildColliderFindsParentInteraction()
    {
        var item = Item();
        UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
        var child = Create("Visual collider", item.transform.position);
        child.transform.SetParent(item.transform, true);
        child.AddComponent<BoxCollider>();
        Assert.That(Detect(), Is.SameAs(item));
    }

    [Test]
    public void DisabledInteractableIsIgnored()
    {
        Item().enabled = false;
        Assert.That(Detect(), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void ThirdPersonRayIgnoresPlayerBody()
    {
        var item = Item();
        camera.transform.position = origin + new Vector3(0, 1, -3);
        // PlayerMovement already requires a CharacterController; it starts at the root.
        var controller = movement.GetComponent<CharacterController>();
        controller.height = 1.8f;
        controller.center = Vector3.up * 0.9f;
        controller.radius = 0.3f;
        var detected = Detect();
        var ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        string details = "Player=" + movement.transform.position + "; camera=" + camera.transform.position + "; ray=" + ray;
        foreach (var hit in Physics.RaycastAll(ray, 20, ~0, QueryTriggerInteraction.Ignore))
            details += "; hit=" + hit.collider.name + " dist=" + hit.distance + " self=" + hit.transform.IsChildOf(movement.transform);
        Assert.That(detected, Is.SameAs(item), details);
    }

    [Test]
    public void ItemBehindPlayerWallIsNotInteractable()
    {
        Item();
        // Camera sees around/through this wall, but the player-to-item ray must not.
        camera.transform.position = origin + new Vector3(2, 1, 0);
        camera.transform.LookAt(origin + new Vector3(0, 1, 2));
        var wall = Create("Wall between player and item", origin + new Vector3(0, 1, 1)).AddComponent<BoxCollider>();
        wall.size = new Vector3(0.4f, 2, 0.2f);
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void DisableClearsPromptAndTarget()
    {
        Item();
        Detect();
        Call(interaction, "OnDisable");
        Assert.That(Get(interaction, "currentInteractable"), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void LookingAwayClearsPreviousPrompt()
    {
        Item();
        Detect();
        camera.transform.rotation = Quaternion.Euler(0, 90, 0);
        Assert.That(Detect(), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void LayerMaskExcludesTarget()
    {
        var item = Item();
        item.gameObject.layer = 6;
        Set(interaction, "raycastMask", (LayerMask)1);
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void RaycastRangeIsRespected()
    {
        Item();
        Set(interaction, "raycastDistance", 0.5f);
        Assert.That(Detect(), Is.Null);
    }

    [Test]
    public void NoPromptReferenceStillAllowsDetection()
    {
        var item = Item();
        Set(interaction, "interactionText", null);
        Assert.That(Detect(), Is.SameAs(item));
    }

    [Test]
    public void DeathHidesInteraction()
    {
        Item();
        session.TakeDamage(session.MaxHealth);
        Call(interaction, "Update");
        Assert.That(Get(interaction, "currentInteractable"), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void RespawnWaitHidesInteraction()
    {
        Item();
        movement.enabled = false;
        Call(interaction, "Update");
        Assert.That(Get(interaction, "currentInteractable"), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void UnlockedCursorHidesInteraction()
    {
        Item();
        Cursor.lockState = CursorLockMode.None;
        Call(interaction, "Update");
        Assert.That(Get(interaction, "currentInteractable"), Is.Null);
        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void PickupHidesObject()
    {
        var item = Item();
        item.Interact(interaction.gameObject);
        Assert.That(item.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void InactivePickupCannotBeCollectedTwice()
    {
        var item = Item();
        item.Interact(interaction.gameObject);
        int count = 0;
        Application.LogCallback handler = (message, stack, type) => { if (message.StartsWith("Đã nhặt:")) count++; };
        Application.logMessageReceived += handler;
        try { item.Interact(interaction.gameObject); }
        finally { Application.logMessageReceived -= handler; }
        Assert.That(count, Is.Zero);
    }

    [Test]
    public void DoorToggleUpdatesPromptAndTargetRotation()
    {
        var obj = Create("Door", origin + Vector3.forward * 2);
        obj.transform.localRotation = Quaternion.Euler(0, 30, 0);
        var door = obj.AddComponent<DoorInteraction>();
        Call(door, "Awake");
        Assert.That(door.GetPrompt(), Is.EqualTo("Mở cửa"));
        door.Interact(interaction.gameObject);
        Assert.That(door.GetPrompt(), Is.EqualTo("Đóng cửa"));
        Assert.That(Quaternion.Angle((Quaternion)Get(door, "openRotation"), Quaternion.Euler(0, 120, 0)), Is.LessThan(0.01f));
        door.Interact(interaction.gameObject);
        Assert.That(door.GetPrompt(), Is.EqualTo("Mở cửa"));
    }

    [TestCase("Pickup_Broom")]
    [TestCase("Pickup_CleaningCloth")]
    [TestCase("Pickup_StorageBox")]
    public void PickupPrefabHasValidComponentAndSolidCollider(string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/QuestItems/" + name + ".prefab");
        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.GetComponents<PickupItem>().Length, Is.EqualTo(1));
        Assert.That(Array.Exists(prefab.GetComponentsInChildren<Collider>(), c => c.enabled && !c.isTrigger), Is.True);
        Assert.That(prefab.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0));
    }

    [Test]
    public void PromptFontCanRenderVietnameseThroughDynamicFallback()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        Assert.That(font, Is.Not.Null);
        foreach (char character in "[F] Nhặt Chổi Khăn lau Thùng đồ Mở cửa Đóng cửa")
            Assert.That(font.HasCharacter(character, true, true), Is.True, "Missing glyph: " + character);
    }
}
