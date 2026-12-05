using System;
using UnityEngine;

/// <summary>
/// One basket holds a finite number of ingredient portions. The visible fill
/// level changes on pickup; stock is saved only when that portion is placed.
/// </summary>
public class BasketIngredientSource : Interactable, BanhIngredientCarry.ISource
{
    [Serializable]
    private class StockSaveData
    {
        public int remaining;
        public int initial;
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
        {
            int oldInitial = data.initial > 0 ? data.initial : 5;
            int taken = Mathf.Clamp(oldInitial - data.remaining, 0, oldInitial);
            remainingPortions = Mathf.Clamp(initialPortions - taken, 0, initialPortions);
        }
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

        if (!BanhIngredientCarry.TryTake(itemId, this))
            return;

        remainingPortions--;
        UpdateFillVisual();
    }

    public SaveFileWrite CreateStockWrite() => SaveFileWrite.Create(SaveKey, new StockSaveData
        {
            remaining = remainingPortions,
            initial = initialPortions
        });

    private void OnDestroy() => BanhIngredientCarry.ClearIfSource(this);

    private string SaveKey => "basket_stock_" + saveId;

    private void UpdateFillVisual()
    {
        // Existing basket models have five fill meshes. Two rice portions share
        // each visible step when the basket holds ten portions.
        int visibleStage = Mathf.CeilToInt(5f * remainingPortions / initialPortions);
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            string name = renderer.gameObject.name;
            if (!name.StartsWith("FillStage_", StringComparison.Ordinal))
                continue;
            int position = "FillStage_".Length;
            if (position < name.Length && char.IsDigit(name[position]))
                renderer.enabled = name[position] - '0' == visibleStage;
        }
    }
}
