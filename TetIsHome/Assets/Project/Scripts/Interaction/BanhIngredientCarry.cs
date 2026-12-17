using UnityEngine;

/// <summary>A portion taken from a source is held only in memory until placed.</summary>
public static class BanhIngredientCarry
{
    public interface ISource
    {
        SaveFileWrite CreateStockWrite();
    }

    private static string itemId;
    private static ISource source;
    private static Object sourceObject;

    public static string ItemId => sourceObject != null ? itemId : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Clear();

    public static bool TryTake(string id, ISource from)
    {
        if (ItemId != null || WovenMatQuestState.IsCarried || BanhChungWorkstation.IsHoldingCake ||
            !BanhChungRecipe.IsIngredient(id) || from == null ||
            !(from is Object unityObject) || unityObject == null)
            return false;

        InventoryUI.Instance?.ClearHeldIngredient();
        itemId = id;
        source = from;
        sourceObject = unityObject;
        BanhIngredientHandVisual.ShowOnPlayer(itemId);
        return true;
    }

    public static bool TryPlace(SaveFileWrite workstationWrite)
    {
        if (ItemId == null || source == null || workstationWrite == null ||
            !SaveSystem.SaveBatch(source.CreateStockWrite(), workstationWrite))
            return false;

        Clear();
        BanhIngredientHandVisual.ShowOnPlayer(null);
        return true;
    }

    public static void ClearIfSource(ISource from)
    {
        if (!ReferenceEquals(source, from))
            return;
        IngredientPreparationState.ReturnUnplaced(itemId);
        Clear();
        BanhIngredientHandVisual.ShowOnPlayer(null);
    }

    // Used after a durable roll-up save. Do not return the portion to its source.
    public static void DiscardHeldForMatRoll()
    {
        if (ItemId == null) return;
        Clear();
        BanhIngredientHandVisual.ShowOnPlayer(null);
    }

    private static void Clear()
    {
        itemId = null;
        source = null;
        sourceObject = null;
    }
}
