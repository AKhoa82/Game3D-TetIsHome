using System;
using UnityEngine;

/// <summary>
/// Displays prepared portions; a taken portion is saved when placed on the mat.
/// </summary>
public class BasketIngredientSource : Interactable, BanhIngredientCarry.ISource
{
    [SerializeField] private string itemId = "gao_nep";
    [SerializeField] private string itemName = "gạo nếp";
    [SerializeField, Min(1)] private int initialPortions = 5;

    private int remainingPortions;

    public int RemainingPortions => remainingPortions;
    public int InitialPortions => initialPortions;

    private void Awake()
    {
        remainingPortions = IngredientPreparationState.Prepared(itemId);
        IngredientPreparationState.OnChanged += Refresh;
        UpdateFillVisual();
    }

    private void Refresh()
    {
        remainingPortions = IngredientPreparationState.Prepared(itemId);
        UpdateFillVisual();
    }

    public override string GetPrompt()
    {
        return remainingPortions > 0
            ? $"Bốc {itemName} ({remainingPortions} phần)"
            : $"Thúng {itemName} đã hết";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingPortions <= 0)
            return;

        if (!IngredientPreparationState.TryTake(itemId)) return;
        if (!BanhIngredientCarry.TryTake(itemId, this))
            IngredientPreparationState.ReturnUnplaced(itemId);
    }

    public SaveFileWrite CreateStockWrite() => IngredientPreparationState.CreateStockWrite();

    private void OnDestroy()
    {
        IngredientPreparationState.OnChanged -= Refresh;
        BanhIngredientCarry.ClearIfSource(this);
    }

    private void UpdateFillVisual()
    {
        // Existing basket models have five fill meshes. Two rice portions share
        // each visible step when the basket holds ten portions.
        bool hasStock = remainingPortions > 0;
        int visibleStage = Mathf.Clamp(Mathf.CeilToInt(5f * remainingPortions / initialPortions), 0, 5);
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            string name = renderer.gameObject.name;
            if (!name.StartsWith("FillStage_", StringComparison.Ordinal))
            {
                renderer.enabled = hasStock;
                continue;
            }
            int position = "FillStage_".Length;
            if (position < name.Length && char.IsDigit(name[position]))
                renderer.enabled = hasStock && name[position] - '0' == visibleStage;
        }
        foreach (var collider in GetComponentsInChildren<Collider>(true))
            collider.enabled = hasStock;
    }
}
