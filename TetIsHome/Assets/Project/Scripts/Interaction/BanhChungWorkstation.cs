using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Places each ingredient on the mat in order, then displays finished cakes beside it.</summary>
[RequireComponent(typeof(BoxCollider))]
public class BanhChungWorkstation : Interactable
{
    private const string SaveKey = "banh_chung_workstation";

    [Serializable]
    private class WorkSaveData
    {
        public int version = 1;
        public int step;
        public int finished;
    }

    [SerializeField] private WovenMatSeat seat;
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private GameObject ricePrefab;
    [SerializeField] private GameObject beanPrefab;
    [SerializeField] private GameObject porkPrefab;
    [SerializeField] private GameObject finishedCakePrefab;

    private BoxCollider targetCollider;
    private WorkSaveData state = new WorkSaveData();
    private GameObject visuals;

    public int CurrentStep => state.step;
    public int FinishedCakes => state.finished;

    private void Awake()
    {
        targetCollider = GetComponent<BoxCollider>();
        targetCollider.isTrigger = false;
        targetCollider.enabled = false;
        if (SaveSystem.TryLoad(SaveKey, out WorkSaveData saved) && saved.version == 1)
        {
            state.step = Mathf.Clamp(saved.step, 0, BanhChungRecipe.StepItems.Length);
            state.finished = Mathf.Clamp(saved.finished, 0, BanhChungRecipe.CakesForQuest);
        }
    }

    private void Start()
    {
        RebuildVisuals();
        SyncQuestProgress();
    }

    private void Update()
    {
        bool available = IngredientSetPickup.IsPlaced && seat != null && seat.IsOccupied &&
            state.finished < BanhChungRecipe.CakesForQuest &&
            (state.step == BanhChungRecipe.StepItems.Length ||
             InventoryUI.Instance?.EquippedIngredientId != null);
        targetCollider.enabled = available;
    }

    public override string GetPrompt()
    {
        if (state.step == BanhChungRecipe.StepItems.Length)
            return "Gói bánh";
        return "Đặt nguyên liệu";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || seat == null ||
            !seat.IsOccupiedBy(player.GetComponent<PlayerSeating>()) ||
            !IngredientSetPickup.IsPlaced ||
            state.finished >= BanhChungRecipe.CakesForQuest)
            return;

        if (state.step == BanhChungRecipe.StepItems.Length)
            WrapCake();
        else
            PlaceNextIngredient();
    }

    private void PlaceNextIngredient()
    {
        string itemId = InventoryUI.Instance?.EquippedIngredientId;
        if (itemId == null)
            return;

        bool correct = itemId == BanhChungRecipe.StepItems[state.step];
        var next = new WorkSaveData { step = state.step + (correct ? 1 : 0),
            finished = state.finished };
        bool placed;
        if (BanhIngredientCarry.ItemId == itemId)
        {
            placed = BanhIngredientCarry.TryPlace(SaveFileWrite.Create(SaveKey, next));
            if (placed)
                state = next;
        }
        else
        {
            if (!InventoryManager.Instance.Has(itemId))
                return;
            var costs = new List<ItemReward> { new ItemReward { itemId = itemId, amount = 1 } };
            placed = InventoryManager.Instance.ExchangeAndPersist(costs, new List<ItemReward>(),
                inventory => SaveSystem.SaveBatch(
                    SaveFileWrite.Create(InventoryManager.SaveKey, inventory),
                    SaveFileWrite.Create(SaveKey, next)),
                () => state = next);
        }
        if (placed)
        {
            InventoryUI.Instance?.ClearHeldIngredient();
            if (correct)
            {
                RebuildVisuals();
                SyncQuestProgress();
            }
            else
            {
                InventoryUI.Instance?.ShowToast(null,
                    "<color=#FF8C73>Sai thứ tự, nguyên liệu sai đã mất. Hãy xem lại cách làm</color>");
            }
        }
    }

    private void WrapCake()
    {
        var next = new WorkSaveData { step = 0, finished = state.finished + 1 };
        if (!SaveSystem.Save(SaveKey, next))
            return;

        state = next;
        RebuildVisuals();
        SyncQuestProgress();
        InventoryUI.Instance?.ShowToast(null,
            $"Đã gói {state.finished}/{BanhChungRecipe.CakesForQuest} bánh chưng");
    }

    private void SyncQuestProgress()
    {
        if (state.finished == 0 && state.step == 0)
            return;
        var quest = QuestManager.Instance.Get(WovenMatQuestState.QuestId);
        if (quest == null || quest.State != QuestState.Active)
            return;
        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            var objective = quest.Quest.objectives[i];
            if (objective.type != ObjectiveType.Custom)
                continue;
            if (objective.targetId == BanhChungRecipe.LeafPlacedEvent)
            {
                if (quest.GetProgress(i) == 0)
                    QuestManager.Instance.Report(ObjectiveType.Custom,
                        BanhChungRecipe.LeafPlacedEvent);
                continue;
            }
            if (objective.targetId != BanhChungRecipe.WrappedEvent)
                continue;
            int missing = state.finished - quest.GetProgress(i);
            if (missing > 0)
                QuestManager.Instance.Report(ObjectiveType.Custom,
                    BanhChungRecipe.WrappedEvent, missing);
            return;
        }
    }

    private void RebuildVisuals()
    {
        if (visuals != null)
            Destroy(visuals);

        var mat = seat != null ? seat.transform : transform.parent;
        if (mat == null)
            return;
        float surfaceY = seat != null ? seat.SurfaceY : mat.position.y;
        visuals = new GameObject("BanhChungVisuals");
        visuals.transform.SetParent(mat.parent, false);
        visuals.transform.SetPositionAndRotation(
            new Vector3(mat.position.x, surfaceY, mat.position.z), mat.rotation);

        for (int i = 0; i < state.finished; i++)
            AddFinishedCake(i);
        for (int i = 0; i < state.step; i++)
            AddIngredientVisual(i);
    }

    private void AddIngredientVisual(int step)
    {
        GameObject prefab = step < 2 ? leafPrefab :
            step == 2 || step == 7 ? ricePrefab :
            step == 3 || step == 6 ? beanPrefab : porkPrefab;
        if (prefab == null)
            return;

        var piece = Instantiate(prefab, visuals.transform);
        piece.name = "Layer_" + (step + 1) + "_" + BanhChungRecipe.StepItems[step];
        Vector3 position;
        float angle = 0f;
        switch (step)
        {
            // The leaf mesh center is 0.033 m ahead of its prefab origin.
            // Offset both origins so their centers overlap at right angles.
            case 0: position = new Vector3(0.48f, 0.003f, -0.033f); break;
            case 1: position = new Vector3(0.447f, 0.007f, 0f); angle = 90f; break;
            // Each later layer sinks slightly into the one below it.
            case 2: position = new Vector3(0.48f, 0.018f, 0f); break;
            case 3: position = new Vector3(0.48f, 0.044f, 0f); break;
            case 4: position = new Vector3(0.43f, 0.078f, 0f); break;
            case 5: position = new Vector3(0.53f, 0.078f, 0f); break;
            case 6: position = new Vector3(0.48f, 0.086f, 0f); break;
            default: position = new Vector3(0.48f, 0.112f, 0f); break;
        }
        piece.transform.localPosition = position;
        piece.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
        foreach (var collider in piece.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var interaction in piece.GetComponentsInChildren<Interactable>(true))
            interaction.enabled = false;
    }

    private void AddFinishedCake(int index)
    {
        if (finishedCakePrefab == null)
            return;
        var cake = Instantiate(finishedCakePrefab, visuals.transform, false);
        cake.name = "BanhChung_Finished_" + (index + 1);
        cake.transform.localPosition = new Vector3(-0.94f + index * 0.47f, 0f, -1.12f);
        cake.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
    }

    private void OnDestroy()
    {
        if (visuals != null)
            Destroy(visuals);
    }
}
