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

    public enum Stage { InKitchen, InInventory, LaidOut }

    [Serializable]
    private class SaveData { public Stage stage; }

    public static Stage Current
    {
        get
        {
            if (SaveSystem.TryLoad(SaveKey, out SaveData data) &&
                data.stage >= Stage.InKitchen && data.stage <= Stage.LaidOut)
                return data.stage;
            return InventoryManager.Instance.Has(ItemId) ? Stage.InInventory : Stage.InKitchen;
        }
    }

    public static void Set(Stage stage)
    {
        SaveSystem.Save(SaveKey, new SaveData { stage = stage });
        OnChanged?.Invoke(stage);
    }
}
