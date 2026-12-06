using System;
using UnityEngine;

/// <summary>A pot of separate pork portions. Pickup hides one piece until placement.</summary>
public class PorkBellyPotSource : Interactable, BanhIngredientCarry.ISource
{
    [SerializeField, Min(1)] private int initialPieces = 10;

    private int remainingPieces;

    public int RemainingPieces => remainingPieces;
    public int InitialPieces => initialPieces;

    private void Awake()
    {
        remainingPieces = IngredientPreparationState.Prepared("thit_ba_chi");
        IngredientPreparationState.OnChanged += Refresh;
        UpdatePieces();
    }

    private void Refresh()
    {
        remainingPieces = IngredientPreparationState.Prepared("thit_ba_chi");
        UpdatePieces();
    }

    public override string GetPrompt()
    {
        return remainingPieces > 0
            ? $"Lấy thịt ba chỉ ({remainingPieces} miếng)"
            : "Nồi thịt ba chỉ đã hết";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingPieces <= 0)
            return;

        if (!IngredientPreparationState.TryTake("thit_ba_chi")) return;
        if (!BanhIngredientCarry.TryTake("thit_ba_chi", this))
            IngredientPreparationState.ReturnUnplaced("thit_ba_chi");
    }

    public SaveFileWrite CreateStockWrite() => IngredientPreparationState.CreateStockWrite();

    private void OnDestroy()
    {
        IngredientPreparationState.OnChanged -= Refresh;
        BanhIngredientCarry.ClearIfSource(this);
    }

    private void UpdatePieces()
    {
        bool hasStock = remainingPieces > 0;
        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (!part.name.StartsWith("PorkPiece_", StringComparison.Ordinal))
                continue;

            if (int.TryParse(part.name.Substring("PorkPiece_".Length), out int number))
                part.gameObject.SetActive(number <= remainingPieces);
        }
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            renderer.enabled = hasStock;
        foreach (var collider in GetComponentsInChildren<Collider>(true))
            collider.enabled = hasStock;
    }
}
