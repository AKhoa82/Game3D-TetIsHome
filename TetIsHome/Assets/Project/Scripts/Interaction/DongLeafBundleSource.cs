using System;
using UnityEngine;

/// <summary>Lets the player take one leaf at a time from the ten-leaf bundle.</summary>
public class DongLeafBundleSource : Interactable, BanhIngredientCarry.ISource
{
    private const string SaveKey = "dong_leaf_bundle_stock";
    private const string LeafPrefix = "Dong leaf ";
    private const int InitialLeaves = 10;

    [Serializable]
    private class StockSaveData
    {
        public int remaining;
        public int initial;
    }

    private int remainingLeaves = InitialLeaves;

    public int RemainingLeaves => remainingLeaves;

    private void Awake()
    {
        if (Application.isPlaying && SaveSystem.TryLoad(SaveKey, out StockSaveData saved))
        {
            int oldInitial = saved.initial > 0 ? saved.initial : 6;
            int taken = Mathf.Clamp(oldInitial - saved.remaining, 0, oldInitial);
            remainingLeaves = Mathf.Clamp(InitialLeaves - taken, 0, InitialLeaves);
        }
        UpdateVisuals();
    }

    public override string GetPrompt() => remainingLeaves > 0
        ? $"Bốc lá dong ({remainingLeaves}/{InitialLeaves})"
        : "Bó lá dong đã hết";

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingLeaves <= 0)
            return;

        if (!BanhIngredientCarry.TryTake("dong_leaf", this))
            return;

        remainingLeaves--;
        UpdateVisuals();
    }

    public SaveFileWrite CreateStockWrite() => SaveFileWrite.Create(SaveKey, new StockSaveData
        {
            remaining = remainingLeaves,
            initial = InitialLeaves
        });

    private void OnDestroy() => BanhIngredientCarry.ClearIfSource(this);

    private void UpdateVisuals()
    {
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            string name = renderer.gameObject.name;
            if (name.StartsWith(LeafPrefix, StringComparison.Ordinal) &&
                name.Length >= LeafPrefix.Length + 2 &&
                int.TryParse(name.Substring(LeafPrefix.Length, 2), out int leafNumber))
            {
                renderer.enabled = leafNumber <= remainingLeaves;
            }
            else if (name.StartsWith("Red tie around dong leaf stalks", StringComparison.Ordinal))
            {
                renderer.enabled = remainingLeaves > 0;
            }
        }
    }
}
