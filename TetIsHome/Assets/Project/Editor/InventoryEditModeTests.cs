using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class InventoryEditModeTests
{
    private readonly List<Object> created = new List<Object>();
    private InventoryManager inventory;

    private ItemData Item(string id, int maxStack = 99, ItemType type = ItemType.Material)
    {
        var item = ScriptableObject.CreateInstance<ItemData>();
        item.id = id;
        item.displayName = id;
        item.maxStack = maxStack;
        item.type = type;
        created.Add(item);
        return item;
    }

    [SetUp]
    public void SetUp()
    {
        inventory = InventoryManager.Instance;
        inventory.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        inventory.Clear();
        foreach (var obj in created)
            if (obj) Object.DestroyImmediate(obj);
        created.Clear();
    }

    [Test]
    public void AddStacksSameItemIntoOneSlot()
    {
        var item = Item("test_la_dong");
        inventory.Add(item, 3);
        inventory.Add(item, 2);

        Assert.That(inventory.Count("test_la_dong"), Is.EqualTo(5));
        Assert.That(inventory.Slots.Count, Is.EqualTo(1));
    }

    [Test]
    public void AddSplitsWhenStackIsFull()
    {
        var item = Item("test_bao_li_xi", maxStack: 2);
        int added = inventory.Add(item, 5);

        Assert.That(added, Is.EqualTo(5));
        Assert.That(inventory.Slots.Count, Is.EqualTo(3));
    }

    [Test]
    public void AddStopsWhenInventoryIsFull()
    {
        var item = Item("test_full", maxStack: 1);
        bool fullRaised = false;
        inventory.OnInventoryFull += _ => fullRaised = true;

        int added = inventory.Add(item, inventory.Capacity + 3);

        Assert.That(added, Is.EqualTo(inventory.Capacity));
        Assert.That(fullRaised, Is.True);
        Assert.That(inventory.CanAdd(item), Is.False);
    }

    [Test]
    public void RemoveFailsWithoutEnoughItems()
    {
        var item = Item("test_gao");
        inventory.Add(item, 2);

        Assert.That(inventory.Remove("test_gao", 3), Is.False);
        Assert.That(inventory.Count("test_gao"), Is.EqualTo(2));
        Assert.That(inventory.Remove("test_gao", 2), Is.True);
        Assert.That(inventory.Slots.Count, Is.Zero);
    }

    [Test]
    public void OnlyConsumableCanBeUsed()
    {
        var quest = Item("test_quest", type: ItemType.Quest);
        var food = Item("test_food", type: ItemType.Consumable);
        inventory.Add(quest, 1);
        inventory.Add(food, 1);

        Assert.That(inventory.Use(quest), Is.False);
        Assert.That(inventory.Use(food), Is.True);
        Assert.That(inventory.Has("test_food"), Is.False);
        Assert.That(inventory.Has("test_quest"), Is.True);
    }

    [Test]
    public void SampleItemsHaveUniqueIdsAndNames()
    {
        var ids = new HashSet<string>();
        foreach (var item in Resources.LoadAll<ItemData>(ItemDatabase.ResourcesFolder))
        {
            Assert.That(string.IsNullOrEmpty(item.id), Is.False, item.name + " thieu id");
            Assert.That(string.IsNullOrEmpty(item.displayName), Is.False, item.name + " thieu ten");
            Assert.That(ids.Add(item.id), Is.True, "Trung id: " + item.id);
        }

        Assert.That(ids, Does.Contain("broom"));
    }

    // ------------------------------------------------------------------ luu / nap

    private const string TestSaveKey = "test_inventory_editmode";

    [Test]
    public void SaveDataRoundTripKeepsOrderAndCounts()
    {
        inventory.Add("dong_leaf", 5);
        inventory.Add("broom", 1);
        var data = inventory.CreateSaveData();

        inventory.Clear();
        inventory.LoadSaveData(data);

        Assert.That(inventory.Slots.Count, Is.EqualTo(2));
        Assert.That(inventory.Slots[0].item.id, Is.EqualTo("dong_leaf"));
        Assert.That(inventory.Count("dong_leaf"), Is.EqualTo(5));
        Assert.That(inventory.Count("broom"), Is.EqualTo(1));
    }

    [Test]
    public void LoadSkipsInvalidEntriesAndClampsToMaxStack()
    {
        var data = new InventorySaveData();
        data.items.Add(new SavedItemStack { id = "", count = 3 });
        data.items.Add(new SavedItemStack { id = "dong_leaf", count = 0 });
        data.items.Add(new SavedItemStack { id = "banh_chung", count = 999 });

        inventory.LoadSaveData(data);

        Assert.That(inventory.Slots.Count, Is.EqualTo(1));
        Assert.That(inventory.Count("banh_chung"), Is.EqualTo(ItemDatabase.Get("banh_chung").maxStack));
    }

    [Test]
    public void SaveSystemWritesAndReadsJsonFile()
    {
        try
        {
            var data = new InventorySaveData();
            data.items.Add(new SavedItemStack { id = "gao_nep", count = 2 });

            Assert.That(SaveSystem.Save(TestSaveKey, data), Is.True);
            Assert.That(SaveSystem.Exists(TestSaveKey), Is.True);
            Assert.That(SaveSystem.Save(TestSaveKey, data), Is.True, "Ghi de file cu");

            Assert.That(SaveSystem.TryLoad(TestSaveKey, out InventorySaveData loaded), Is.True);
            Assert.That(loaded.items[0].id, Is.EqualTo("gao_nep"));
            Assert.That(loaded.items[0].count, Is.EqualTo(2));
        }
        finally
        {
            SaveSystem.Delete(TestSaveKey);
        }
    }

    [Test]
    public void CorruptSaveFileIsIgnored()
    {
        try
        {
            System.IO.Directory.CreateDirectory(SaveSystem.SaveFolder);
            System.IO.File.WriteAllText(SaveSystem.PathFor(TestSaveKey), "{ day khong phai json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("bi hong"));

            Assert.That(SaveSystem.TryLoad(TestSaveKey, out InventorySaveData loaded), Is.False);
            Assert.That(loaded, Is.Null);
        }
        finally
        {
            SaveSystem.Delete(TestSaveKey);
        }
    }

    [Test]
    public void ProgressSaveKeepsPlayerPositionAndRotation()
    {
        try
        {
            var data = new ProgressSaveData
            {
                lastScene = "03_ResidentialArea",
                hasPosition = true,
                position = new Vector3(12.5f, 3f, -40.25f),
                rotationY = 135f
            };

            Assert.That(SaveSystem.Save(TestSaveKey, data), Is.True);
            Assert.That(SaveSystem.TryLoad(TestSaveKey, out ProgressSaveData loaded), Is.True);
            Assert.That(loaded.lastScene, Is.EqualTo("03_ResidentialArea"));
            Assert.That(loaded.hasPosition, Is.True);
            Assert.That(loaded.position, Is.EqualTo(new Vector3(12.5f, 3f, -40.25f)));
            Assert.That(loaded.rotationY, Is.EqualTo(135f));
        }
        finally
        {
            SaveSystem.Delete(TestSaveKey);
        }
    }

    [Test]
    public void MissingSaveFileReturnsFalse()
    {
        SaveSystem.Delete(TestSaveKey);
        Assert.That(SaveSystem.TryLoad(TestSaveKey, out InventorySaveData _), Is.False);
    }
}
