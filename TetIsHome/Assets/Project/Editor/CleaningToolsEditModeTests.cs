using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class CleaningToolsEditModeTests
{
    GameObject player;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [TearDown] public void Cleanup() { if (player != null) UnityEngine.Object.DestroyImmediate(player); }
    PlayerCleaningTools Tools()
    {
        player = new GameObject("Cleaning tools test");
        return player.AddComponent<PlayerCleaningTools>();
    }
    static void Set(object target, string property, object value) => target.GetType().GetProperty(property).SetValue(target, value);

    [TestCase("broom", true)] [TestCase("cleaning_cloth", true)]
    [TestCase("banh_chung", false)] [TestCase("chieu_cuon", false)] [TestCase(null, false)]
    public void OnlyTheTwoCleaningItemsExposeEquipment(string id, bool expected) => Assert.That(PlayerCleaningTools.IsTool(id), Is.EqualTo(expected));

    [Test] public void HeldResourcesHaveNoGameplayOrPhysicsComponents()
    {
        var data = Resources.Load<CleaningToolVisuals>("HouseCleaning/CleaningToolVisuals");
        Assert.That(data, Is.Not.Null);
        foreach (var id in new[] { "broom", "cleaning_cloth" })
        {
            var prefab = data.For(id); Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<Renderer>(true).Length, Is.GreaterThan(0));
            Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(prefab.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
            Assert.That(prefab.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
        }
    }
    [Test] public void CarryingLocksCombatButNotWalkingAndCleaningLocksWalking()
    {
        var tools = Tools();
        var movement = player.AddComponent<PlayerMovement>();
        var combat = player.AddComponent<PlayerCombat>();
        Set(tools, "HeldItemId", "broom");
        Assert.That(combat.IsCombatLocked, Is.True);
        Assert.That(movement.IsMovementLocked, Is.False);
        Set(tools, "IsCleaning", true);
        Assert.That(movement.IsMovementLocked, Is.True);
        Set(tools, "IsCleaning", false);
        Assert.That(movement.IsMovementLocked, Is.False);
    }
    [Test] public void ClearingDoesNotReleaseOtherSystemsLocks()
    {
        var tools = Tools();
        var movement = player.AddComponent<PlayerMovement>();
        var combat = player.AddComponent<PlayerCombat>();
        movement.SetMovementLocked(true); combat.SetCombatLocked(true);
        Set(tools, "HeldItemId", "cleaning_cloth"); Set(tools, "IsCleaning", true);
        tools.Clear();
        Assert.That(tools.IsHolding || tools.IsCleaning, Is.False);
        Assert.That(movement.IsMovementLocked && combat.IsCombatLocked, Is.True);
        movement.SetMovementLocked(false); combat.SetCombatLocked(false);
        Assert.That(movement.IsMovementLocked || combat.IsCombatLocked, Is.False);
    }
    [Test] public void HoldingWrongToolCannotBeginOrCommitWork()
    {
        var tools = Tools();
        var target = new GameObject("Wipe spot test");
        try
        {
            var spot = target.AddComponent<HouseCleaningSpot>();
            typeof(HouseCleaningSpot).GetField("spotId", Private).SetValue(spot, "wipe_01");
            Set(tools, "HeldItemId", "broom");
            Assert.That(tools.TryClean(spot, out _), Is.False);
            Assert.That(tools.IsCleaning, Is.False);
        }
        finally { UnityEngine.Object.DestroyImmediate(target); }
    }
    [Test] public void MissingTargetCannotStartAnAction()
    {
        var tools = Tools();
        Assert.That(tools.TryClean(null, out _), Is.False);
        Assert.That(tools.IsCleaning, Is.False);
    }
}
