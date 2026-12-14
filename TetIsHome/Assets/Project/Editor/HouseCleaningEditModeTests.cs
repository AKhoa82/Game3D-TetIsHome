using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class HouseCleaningEditModeTests
{
    QuestManager quests;
    InventoryManager inventory;
    VillageTrustManager trust;
    GameSession session;
    QuestSaveData beforeQuests;
    InventorySaveData beforeInventory;
    VillageTrustSaveData beforeTrust;
    int beforeCoins;
    bool ownsSession;
    List<SaveFileWrite> committed;
    static readonly string[] Spots = { "sweep_01", "sweep_02", "sweep_03", "wipe_01", "wipe_02" };
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance; inventory = InventoryManager.Instance; trust = VillageTrustManager.Instance;
        beforeQuests = quests.CreateSaveData(); beforeInventory = inventory.CreateSaveData(); beforeTrust = trust.CreateSaveData();
        ownsSession = UnityEngine.Object.FindFirstObjectByType<GameSession>() == null;
        session = GameSession.Instance; beforeCoins = session.Coins;
        if (ownsSession) session.gameObject.hideFlags = HideFlags.HideAndDontSave;
        typeof(GameSession).GetProperty("Coins").SetValue(session, 100);
        quests.ResetAll(); inventory.Clear(); trust.LoadSaveData(new VillageTrustSaveData { value = 50 }, false); trust.HookQuests();
        quests.StartQuest(QuestManager.HouseCleaningQuestId); committed = null;
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll(); inventory.LoadSaveData(beforeInventory); quests.LoadSaveData(beforeQuests); trust.LoadSaveData(beforeTrust, false);
        typeof(GameSession).GetProperty("Coins").SetValue(session, beforeCoins);
        typeof(GameSession).GetField("dirty", Private).SetValue(session, false);
        if (ownsSession) UnityEngine.Object.DestroyImmediate(session.gameObject);
    }

    void Tools(bool box = true)
    {
        inventory.Add("broom", 1); inventory.Add("cleaning_cloth", 1); if (box) inventory.Add("storage_box", 1);
    }
    HouseCleaningResult Clean(string id, bool accept = true)
    {
        Func<SaveFileWrite[], bool> persist = writes => { if (accept) committed = writes.ToList(); return accept; };
        return (HouseCleaningResult)typeof(QuestManager).GetMethod("TryCleanHouseSpot", Private,
            null, new[] { typeof(string), typeof(Func<SaveFileWrite[], bool>) }, null).Invoke(quests, new object[] { id, persist });
    }
    int Progress(string target)
    {
        var p = quests.Get(QuestManager.HouseCleaningQuestId);
        return p.GetProgress(p.Quest.objectives.FindIndex(o => o.targetId == target));
    }
    T Saved<T>(string key) => JsonUtility.FromJson<T>(committed.Single(w => w.key == key).json);

    [Test]
    public void CollectingOriginalThreeItemsNoLongerFinishesBeforeCleaning()
    {
        Tools(); Assert.That(quests.IsActive(QuestManager.HouseCleaningQuestId), Is.True);
        Assert.That(Progress(QuestManager.SweepTarget), Is.Zero); Assert.That(Progress(QuestManager.WipeTarget), Is.Zero);
        Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(trust.Value, Is.EqualTo(50));
    }

    [TestCase("sweep_01")]
    [TestCase("sweep_02")]
    [TestCase("sweep_03")]
    [TestCase("wipe_01")]
    [TestCase("wipe_02")]
    public void EachSpotSavesItsOwnIdAndDoesNotConsumeToolsOrCountTwice(string id)
    {
        Tools(); Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.Success));
        Assert.That(quests.IsHouseSpotCleaned(id), Is.True);
        Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.AlreadyCleaned));
        Assert.That(inventory.Count("broom"), Is.EqualTo(1)); Assert.That(inventory.Count("cleaning_cloth"), Is.EqualTo(1));
        Assert.That(Progress(id.StartsWith("sweep") ? QuestManager.SweepTarget : QuestManager.WipeTarget), Is.EqualTo(1));
        Assert.That(Saved<QuestSaveData>("quests").quests.Single(q => q.id == QuestManager.HouseCleaningQuestId).completedTargets, Is.EqualTo(new[] { id }));
        Assert.That(trust.Value, Is.EqualTo(50));
    }

    [TestCase("sweep_01", "cleaning_cloth")]
    [TestCase("wipe_01", "broom")]
    public void MissingCorrectToolDoesNotChangeProgress(string id, string wrongTool)
    {
        inventory.Add(wrongTool, 1);
        Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.MissingTool));
        Assert.That(quests.IsHouseSpotCleaned(id), Is.False); Assert.That(committed, Is.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SaveFailurePreservesSpotInventoryAndRewardsAndAllowsRetry(bool lastSpot)
    {
        Tools(); if (lastSpot) foreach (string id in Spots.Take(4)) Clean(id);
        string bag = JsonUtility.ToJson(inventory.CreateSaveData()), progress = JsonUtility.ToJson(quests.CreateSaveData());
        Assert.That(Clean("wipe_02", false), Is.EqualTo(HouseCleaningResult.SaveFailed));
        Assert.That(JsonUtility.ToJson(inventory.CreateSaveData()), Is.EqualTo(bag));
        Assert.That(JsonUtility.ToJson(quests.CreateSaveData()), Is.EqualTo(progress));
        Assert.That(quests.IsHouseSpotCleaned("wipe_02"), Is.False);
        Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(Clean("wipe_02"), Is.EqualTo(HouseCleaningResult.Success));
    }

    [Test]
    public void AllFiveInAnyOrderCommitExistingTwentyCoinsAndFiveTrustOnce()
    {
        Tools(); foreach (string id in Spots.Reverse()) Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.Success));
        Assert.That(Progress(QuestManager.SweepTarget), Is.EqualTo(3)); Assert.That(Progress(QuestManager.WipeTarget), Is.EqualTo(2));
        Assert.That(quests.IsCompleted(QuestManager.HouseCleaningQuestId), Is.True);
        Assert.That(session.Coins, Is.EqualTo(120)); Assert.That(trust.Value, Is.EqualTo(55));
        Assert.That(Saved<SessionSaveData>("session").coins, Is.EqualTo(120)); Assert.That(Saved<VillageTrustSaveData>("trust").value, Is.EqualTo(55));
        foreach (string id in Spots) Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.AlreadyCleaned));
        Assert.That(session.Coins, Is.EqualTo(120)); Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void PartialSnapshotRoundTripKeepsIndependentSpotsAndCounts()
    {
        Tools(); Clean("sweep_02"); Clean("wipe_01");
        var saved = Saved<QuestSaveData>("quests"); quests.ResetAll(); quests.LoadSaveData(saved);
        Assert.That(quests.IsHouseSpotCleaned("sweep_02"), Is.True); Assert.That(quests.IsHouseSpotCleaned("wipe_01"), Is.True);
        Assert.That(quests.IsHouseSpotCleaned("sweep_01"), Is.False);
        Assert.That(Progress(QuestManager.SweepTarget), Is.EqualTo(1)); Assert.That(Progress(QuestManager.WipeTarget), Is.EqualTo(1));
        Assert.That(Clean("sweep_02"), Is.EqualTo(HouseCleaningResult.AlreadyCleaned));
    }

    [Test]
    public void CompletedSaveRestoresCleanHouseWithoutAwardingAgain()
    {
        Tools(); foreach (string id in Spots) Clean(id);
        var saved = Saved<QuestSaveData>("quests"); quests.ResetAll(); quests.LoadSaveData(saved);
        foreach (string id in Spots) Assert.That(Clean(id), Is.EqualTo(HouseCleaningResult.AlreadyCleaned));
        Assert.That(session.Coins, Is.EqualTo(120)); Assert.That(trust.Value, Is.EqualTo(55));
    }

    [TestCase(QuestState.Active)]
    [TestCase(QuestState.Completed)]
    public void LegacySavesKeepTheirStateWithoutDeletingItemsOrAwardingAgain(QuestState state)
    {
        Tools(); var old = new QuestSaveData();
        old.quests.Add(new SavedQuest { id = QuestManager.HouseCleaningQuestId, state = state, progress = new[] { 1, 1, 1 } });
        quests.LoadSaveData(old);
        Assert.That(quests.GetState(QuestManager.HouseCleaningQuestId), Is.EqualTo(state));
        Assert.That(quests.IsHouseSpotCleaned("sweep_01"), Is.EqualTo(state == QuestState.Completed));
        Assert.That(inventory.Count("broom"), Is.EqualTo(1)); Assert.That(trust.Value, Is.EqualTo(50)); Assert.That(session.Coins, Is.EqualTo(100));
    }

    [Test]
    public void BadOrDuplicateSavedIdsCannotInflateCounts()
    {
        var data = new QuestSaveData(); data.quests.Add(new SavedQuest { id = QuestManager.HouseCleaningQuestId,
            state = QuestState.Active, completedTargets = new List<string> { "sweep_01", "sweep_01", "not_a_spot" }, progress = new[] { 0, 0, 0, 99, 99 } });
        quests.LoadSaveData(data);
        Assert.That(Progress(QuestManager.SweepTarget), Is.EqualTo(1)); Assert.That(Progress(QuestManager.WipeTarget), Is.Zero);
        Assert.That(quests.Report(ObjectiveType.Custom, QuestManager.SweepTarget, 3), Is.False);
        Assert.That(quests.SetCustomObjectiveProgress(QuestManager.HouseCleaningQuestId, QuestManager.WipeTarget, 2), Is.False);
        Assert.That(quests.CompleteQuest(QuestManager.HouseCleaningQuestId), Is.False);
    }

    [Test]
    public void OriginalStorageBoxRequirementStillAppliesWhenCleaningFirst()
    {
        Tools(false); foreach (string id in Spots) Clean(id);
        Assert.That(quests.IsActive(QuestManager.HouseCleaningQuestId), Is.True); Assert.That(session.Coins, Is.EqualTo(100));
        // Prepare the late box arrival without publishing Inventory events into a real save.
        var slots = (List<InventorySlot>)typeof(InventoryManager).GetField("slots", Private).GetValue(inventory);
        slots.Add(new InventorySlot(Resources.Load<ItemData>("Items/Item_StorageBox"), 1));
        var p = quests.Get(QuestManager.HouseCleaningQuestId);
        var values = (int[])typeof(QuestProgress).GetField("progress", Private).GetValue(p);
        values[p.Quest.objectives.FindIndex(o => o.targetId == "storage_box")] = 1;
        Func<SaveFileWrite[], bool> persist = writes => { committed = writes.ToList(); return true; };
        bool accepted = (bool)typeof(QuestManager).GetMethod("CommitTurnIn", Private).Invoke(quests, new object[] { p, persist });
        Assert.That(accepted, Is.True); Assert.That(quests.IsCompleted(QuestManager.HouseCleaningQuestId), Is.True);
        Assert.That(session.Coins, Is.EqualTo(120)); Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void VisualRefreshHidesOnlyCleanSpotAndResetMakesItDirtyAgain()
    {
        var go = new GameObject("Cleaning test visual");
        try
        {
            var collider = go.AddComponent<BoxCollider>(); collider.isTrigger = true;
            var spot = go.AddComponent<HouseCleaningSpot>(); var dirt = new GameObject("DirtVisual"); dirt.transform.SetParent(go.transform);
            var so = new SerializedObject(spot); so.FindProperty("spotId").stringValue = "sweep_01";
            so.FindProperty("dirtVisual").objectReferenceValue = dirt; so.ApplyModifiedPropertiesWithoutUndo();
            spot.RefreshState(); Assert.That(dirt.activeSelf, Is.True); Assert.That(collider.enabled, Is.True);
            Tools(); Clean("sweep_01"); spot.RefreshState(); Assert.That(dirt.activeSelf, Is.False); Assert.That(collider.enabled, Is.False);
            quests.ResetAll(); spot.RefreshState(); Assert.That(dirt.activeSelf, Is.True);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void InactiveQuestAndUnknownIdsCannotBeCleaned()
    {
        Assert.That(Clean("unknown"), Is.EqualTo(HouseCleaningResult.InvalidSpot));
        quests.ResetAll(); Assert.That(Clean("sweep_01"), Is.EqualTo(HouseCleaningResult.QuestInactive));
    }
}
