using System;
using UnityEngine;

public static class WovenMatQuestState
{
    public static event Action<Stage> OnChanged;
    public const string ItemId = "chieu_cuon";
    public const string QuestId = "noi_banh";
    public const string PickedEvent = "chieu_da_nhat";
    public const string PlacedEvent = "chieu_da_trai";
    private const string SaveKey = "woven_mat_house";

    // InInventory is kept only to read saves created before the mat was hand-carried.
    public enum Stage { InKitchen, InInventory, LaidOut }

    public static bool IsCarried { get; private set; }
    public static bool IsReturning { get; private set; }

    [Serializable]
    private class SaveData { public Stage stage; }

    public static Stage Current
    {
        get
        {
            if (SaveSystem.TryLoad(SaveKey, out SaveData data) &&
                data.stage == Stage.LaidOut)
                return Stage.LaidOut;
            return Stage.InKitchen;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCarry()
    {
        IsCarried = false;
        IsReturning = false;
        OnChanged = null;
    }

    public static void ReturnLegacyInventoryMat()
    {
        var inventory = InventoryManager.Instance;
        int count = inventory.Count(ItemId);
        if (count > 0 && inventory.Remove(ItemId, count))
            inventory.SaveToDisk();
        if (SaveSystem.TryLoad(SaveKey, out SaveData data) && data.stage == Stage.InInventory)
            SaveSystem.Save(SaveKey, new SaveData { stage = Stage.InKitchen });
    }

    public static bool TryTake(GameObject rolledModel)
    {
        if (Current != Stage.InKitchen || IsCarried || rolledModel == null ||
            BanhIngredientCarry.ItemId != null || BanhChungWorkstation.IsHoldingCake)
            return false;
        InventoryUI.Instance?.ClearHeldIngredient();
        IsCarried = true;
        IsReturning = false;
        RolledMatHandVisual.ShowOnPlayer(rolledModel);
        return true;
    }

    public static bool TryPlace()
    {
        if (!IsCarried || !SaveSystem.Save(SaveKey, new SaveData { stage = Stage.LaidOut }))
            return false;
        IsCarried = false;
        IsReturning = false;
        RolledMatHandVisual.ClearOnPlayer();
        OnChanged?.Invoke(Stage.LaidOut);
        return true;
    }

    public static SaveFileWrite CreateRolledWrite() =>
        SaveFileWrite.Create(SaveKey, new SaveData { stage = Stage.InKitchen });

    // The rolled mat is held only in memory. A reload returns it to the kitchen.
    public static void CompleteRoll(GameObject rolledModel)
    {
        IsCarried = true;
        IsReturning = true;
        RolledMatHandVisual.ShowOnPlayer(rolledModel);
        OnChanged?.Invoke(Stage.InKitchen);
    }

    public static bool TryStore()
    {
        if (!IsCarried || !IsReturning || Current != Stage.InKitchen) return false;
        IsCarried = false;
        IsReturning = false;
        RolledMatHandVisual.ClearOnPlayer();
        OnChanged?.Invoke(Stage.InKitchen);
        return true;
    }

    public static void CancelCarry()
    {
        if (!IsCarried)
            return;
        IsCarried = false;
        IsReturning = false;
        RolledMatHandVisual.ClearOnPlayer();
    }
}
