
using UnityEngine;
public class PickupItem : Interactable
{
    [Header("Item Settings")]
    [SerializeField] private string itemName = "Chổi";
    [SerializeField] private string itemID = "broom";
    [SerializeField, Min(1)] private int quantity = 1;
    [SerializeField, HideInInspector] private string persistentId;

    private int originalQuantity;
    private bool originalActiveSelf;
    private bool initialized;
    private bool collecting;
    private bool hiddenByWorldState;

    public string PersistentId => persistentId;

#if UNITY_EDITOR
    // Uses the serialized scene component ID, never the item's type or runtime instance ID.
    public bool AssignEditorPersistentId()
    {
        var scene = gameObject.scene;
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path) ||
            !scene.path.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase)) return false;
        var id = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if ((int)id.identifierType != 2 || id.targetObjectId == 0 ||
            id.assetGUID.ToString() == "00000000000000000000000000000000") return false;
        persistentId = "pickup:" + id;
        return true;
    }

    private void OnValidate()
    {
        if (!Application.isPlaying) AssignEditorPersistentId();
    }
#endif

    private void Awake()
    {
        ApplyWorldState();
    }

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        originalQuantity = quantity;
        originalActiveSelf = gameObject.activeSelf;
#if UNITY_EDITOR
        if (string.IsNullOrWhiteSpace(persistentId)) AssignEditorPersistentId();
#endif
    }

    public bool ApplyWorldState()
    {
        Initialize();
        if (!WorldState.TryGetRemaining(this, originalQuantity, out int remaining)) return false;
        quantity = remaining;
        if (remaining == 0)
        {
            hiddenByWorldState = true;
            gameObject.SetActive(false);
        }
        return true;
    }

    public void ResetWorldState()
    {
        Initialize();
        quantity = originalQuantity;
        if (!hiddenByWorldState) return;
        hiddenByWorldState = false;
        gameObject.SetActive(originalActiveSelf);
    }

    private void OnDestroy()
    {
        WorldState.Unregister(this);
    }

    public override string GetPrompt()
    {
        return "Nhặt " + itemName;
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || collecting ||
            !ApplyWorldState() || quantity <= 0)
            return;

        collecting = true;
        try
        {
            int remaining = quantity;
            int added = InventoryManager.Instance.AddAndPersist(itemID, quantity, itemName,
                (inventory, received) => WorldState.CommitPickup(this, remaining - received, inventory));
            if (added > 0)
                Debug.Log("Đã nhặt: " + itemName + " | ID: " + itemID + " | Số lượng: " + added);
        }
        finally
        {
            // Also synchronize visibility if a quest/UI event throws after commit.
            ApplyWorldState();
            collecting = false;
        }
    }
}
