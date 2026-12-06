using System;
using UnityEngine;

/// <summary>Lets the player take one leaf at a time from the ten-leaf bundle.</summary>
public class DongLeafBundleSource : Interactable, BanhIngredientCarry.ISource
{
    private const string LeafPrefix = "Dong leaf ";

    private int remainingLeaves;

    public int RemainingLeaves => remainingLeaves;

    private void Awake()
    {
        remainingLeaves = IngredientPreparationState.Prepared("dong_leaf");
        IngredientPreparationState.OnChanged += Refresh;
        UpdateVisuals();
    }

    private void Refresh()
    {
        remainingLeaves = IngredientPreparationState.Prepared("dong_leaf");
        UpdateVisuals();
    }

    public override string GetPrompt() => remainingLeaves > 0
        ? $"Bốc lá dong ({remainingLeaves} lá)"
        : "Bó lá dong đã hết";

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingLeaves <= 0)
            return;

        if (!IngredientPreparationState.TryTake("dong_leaf")) return;
        if (!BanhIngredientCarry.TryTake("dong_leaf", this))
            IngredientPreparationState.ReturnUnplaced("dong_leaf");
    }

    public SaveFileWrite CreateStockWrite() => IngredientPreparationState.CreateStockWrite();

    private void OnDestroy()
    {
        IngredientPreparationState.OnChanged -= Refresh;
        BanhIngredientCarry.ClearIfSource(this);
    }

    private void UpdateVisuals()
    {
        bool hasStock = remainingLeaves > 0;
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            string name = renderer.gameObject.name;
            if (name.StartsWith(LeafPrefix, StringComparison.Ordinal) &&
                name.Length >= LeafPrefix.Length + 2 &&
                int.TryParse(name.Substring(LeafPrefix.Length, 2), out int leafNumber))
            {
                renderer.enabled = hasStock && leafNumber <= remainingLeaves;
            }
            else if (name.StartsWith("Red tie around dong leaf stalks", StringComparison.Ordinal))
            {
                renderer.enabled = hasStock;
            }
            else renderer.enabled = hasStock;
        }
        foreach (var collider in GetComponentsInChildren<Collider>(true))
            collider.enabled = hasStock;
    }
}
