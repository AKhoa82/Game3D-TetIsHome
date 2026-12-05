using System;
using UnityEngine;

/// <summary>
/// One basket holds a finite number of ingredient portions. The visible fill
/// level and remaining stock are saved together after every successful pickup.
/// </summary>
public class BasketIngredientSource : Interactable
{
    [Serializable]
    private class StockSaveData
    {
        public int remaining;
    }

    [SerializeField] private string itemId = "gao_nep";
    [SerializeField] private string itemName = "gạo nếp";
    [SerializeField] private string saveId = "basket_sticky_rice";
    [SerializeField, Min(1)] private int initialPortions = 5;

    private int remainingPortions;

    public int RemainingPortions => remainingPortions;
    public int InitialPortions => initialPortions;

    private void Awake()
    {
        remainingPortions = Mathf.Max(1, initialPortions);
        if (Application.isPlaying && SaveSystem.TryLoad(SaveKey, out StockSaveData data))
            remainingPortions = Mathf.Clamp(data.remaining, 0, initialPortions);
        UpdateFillVisual();
    }

    public override string GetPrompt()
    {
        return remainingPortions > 0
            ? $"Bốc {itemName} ({remainingPortions}/{initialPortions})"
            : $"Thúng {itemName} đã hết";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingPortions <= 0)
            return;

        // Add returns zero when the bag is full. In that case stock stays put.
        int added = InventoryManager.Instance.Add(itemId, 1, itemName);
        if (added != 1)
            return;

        remainingPortions--;
        UpdateFillVisual();
        SaveSystem.Save(SaveKey, new StockSaveData { remaining = remainingPortions });
    }

    private string SaveKey => "basket_stock_" + saveId;

    private void UpdateFillVisual()
    {
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            string name = renderer.gameObject.name;
            if (!name.StartsWith("FillStage_", StringComparison.Ordinal))
                continue;
            int position = "FillStage_".Length;
            if (position < name.Length && char.IsDigit(name[position]))
                renderer.enabled = name[position] - '0' == remainingPortions;
        }
    }
}
