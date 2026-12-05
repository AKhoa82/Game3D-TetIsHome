using System;
using UnityEngine;

/// <summary>A pot of separate pork portions. Each successful pickup removes one visible piece.</summary>
public class PorkBellyPotSource : Interactable
{
    [Serializable]
    private class StockSaveData
    {
        public int remaining;
        public int initial;
    }

    [SerializeField] private string saveId = "pork_belly_pot";
    [SerializeField, Min(1)] private int initialPieces = 60;

    private int remainingPieces;

    public int RemainingPieces => remainingPieces;
    public int InitialPieces => initialPieces;

    private string SaveKey => "pork_belly_pot_" + saveId;

    private void Awake()
    {
        remainingPieces = Mathf.Max(1, initialPieces);
        if (Application.isPlaying && SaveSystem.TryLoad(SaveKey, out StockSaveData saved))
        {
            // Earlier pots held 14 pieces. Preserve how many the player took
            // when upgrading an existing save to the larger sliced-meat pot.
            int savedInitial = saved.initial > 0 ? saved.initial : 14;
            int taken = Mathf.Clamp(savedInitial - saved.remaining, 0, savedInitial);
            remainingPieces = Mathf.Clamp(initialPieces - taken, 0, initialPieces);
        }
        UpdatePieces();
    }

    public override string GetPrompt()
    {
        return remainingPieces > 0
            ? $"Lấy thịt ba chỉ ({remainingPieces}/{initialPieces})"
            : "Nồi thịt ba chỉ đã hết";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || remainingPieces <= 0)
            return;

        // Keep the visible portion if the inventory cannot accept it.
        if (InventoryManager.Instance.Add("thit_ba_chi", 1, "Thịt ba chỉ") != 1)
            return;

        remainingPieces--;
        UpdatePieces();
        SaveSystem.Save(SaveKey, new StockSaveData { remaining = remainingPieces, initial = initialPieces });
    }

    private void UpdatePieces()
    {
        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (!part.name.StartsWith("PorkPiece_", StringComparison.Ordinal))
                continue;

            if (int.TryParse(part.name.Substring("PorkPiece_".Length), out int number))
                part.gameObject.SetActive(number <= remainingPieces);
        }
    }
}
