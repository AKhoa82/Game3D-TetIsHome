using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class MatPlacementSpot : Interactable
{
    [SerializeField] private GameObject openMatPrefab;
    [SerializeField] private Vector3 matOffset = Vector3.zero;

    private BoxCollider targetCollider;
    private LineRenderer outline;
    private Material outlineMaterial;
    private GameObject placedMat;
    private GameObject storedCakes;
    private GameObject rollHandle;
    private WovenMatQuestState.Stage stage;

    public GameObject PlacedMat => placedMat;
    public GameObject FinishedCakePrefab => openMatPrefab != null
        ? openMatPrefab.GetComponentInChildren<BanhChungWorkstation>(true)?.FinishedCakePrefab
        : null;

    private void Awake()
    {
        targetCollider = GetComponent<BoxCollider>();
        // PlayerInteraction raycast deliberately ignores triggers.
        targetCollider.isTrigger = false;
        targetCollider.enabled = false;
    }

    private void Start()
    {
        BanhChungWorkstation.ReturnHeldToMatOnLoad();
        stage = WovenMatQuestState.Current;
        WovenMatQuestState.OnChanged += HandleStageChanged;
        if (stage == WovenMatQuestState.Stage.LaidOut)
            ShowOpenMat();
        else
            ShowStoredCakes();
        CreateOutline();
        BanhChungCookingPot.AttachToStove(this);
    }

    private void Update()
    {
        bool available = CanPlace() || BanhChungWorkstation.IsHoldingCake;
        targetCollider.enabled = available;
        if (outline != null)
            outline.enabled = CanPlace();
    }

    private bool CanPlace()
    {
        return placedMat == null && openMatPrefab != null &&
               stage == WovenMatQuestState.Stage.InKitchen &&
               QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) &&
               WovenMatQuestState.IsCarried;
    }

    public override string GetPrompt() => BanhChungWorkstation.IsHoldingCake
        ? "Đặt bánh lại cạnh chiếu" : "Trải chiếu ra sân";

    public override void Interact(GameObject player)
    {
        if (BanhChungWorkstation.IsHoldingCake)
        {
            if (BanhChungWorkstation.TryReturnCake() && placedMat == null)
            {
                if (storedCakes != null) Destroy(storedCakes);
                storedCakes = null;
                ShowStoredCakes();
            }
            return;
        }
        if (player == null || !CanPlace() || !WovenMatQuestState.TryPlace())
            return;

        stage = WovenMatQuestState.Stage.LaidOut;
        ShowOpenMat();
        targetCollider.enabled = false;
        if (outline != null)
            outline.enabled = false;
        QuestManager.Instance.Report(ObjectiveType.Custom, WovenMatQuestState.PlacedEvent);
    }

    private void ShowOpenMat()
    {
        if (placedMat != null || openMatPrefab == null) return;
        if (storedCakes != null) Destroy(storedCakes);
        storedCakes = null;
        placedMat = Instantiate(openMatPrefab, transform.position + matOffset,
            transform.rotation, transform);
        var handle = placedMat.GetComponentInChildren<MatRollHandle>(true);
        if (handle == null)
        {
            Debug.LogError("WovenMat_Open prefab thiếu MatRollHandle.", placedMat);
            return;
        }
        handle.gameObject.SetActive(true);
        handle.Initialize(this);
        rollHandle = handle.gameObject;
    }

    private void HandleStageChanged(WovenMatQuestState.Stage newStage)
    {
        stage = newStage;
        if (newStage == WovenMatQuestState.Stage.LaidOut)
            ShowOpenMat();
        else if (placedMat != null)
        {
            if (rollHandle != null) Destroy(rollHandle);
            Destroy(placedMat);
            placedMat = null;
            rollHandle = null;
            ShowStoredCakes();
        }
    }

    public bool HasIngredientsToLose()
    {
        if (placedMat == null) return false;
        var work = placedMat.GetComponentInChildren<BanhChungWorkstation>(true);
        return (IngredientSetPickup.IsPlaced && IngredientPreparationState.PreparedTotal() > 0) ||
            BanhIngredientCarry.ItemId != null ||
            (work != null && (work.CurrentStep > 0 || work.HasSpoiledCakes));
    }

    public bool TryRoll(GameObject player)
    {
        if (player == null || placedMat == null || stage != WovenMatQuestState.Stage.LaidOut)
            return false;
        if (player.GetComponent<PlayerSeating>()?.IsSitting == true)
        {
            InventoryUI.Instance?.ShowToast(null, "Hãy đứng dậy trước khi cuộn chiếu");
            return false;
        }
        if (IngredientSetPickup.IsCarried)
        {
            InventoryUI.Instance?.ShowToast(null, "Hãy bày bộ nguyên liệu ra chiếu trước khi dọn");
            return false;
        }
        if (BanhChungWorkstation.IsHoldingCake)
        {
            InventoryUI.Instance?.ShowToast(null, "Hãy đặt bánh xuống trước khi cuộn chiếu");
            return false;
        }
        var work = placedMat.GetComponentInChildren<BanhChungWorkstation>(true);
        var storage = FindFirstObjectByType<RolledMatPickup>();
        if (work == null || storage == null || storage.RolledModel == null) return false;
        bool discardPrepared = IngredientSetPickup.IsPlaced;
        if (!IngredientPreparationState.SaveRolledMatBatch(discardPrepared,
                WovenMatQuestState.CreateRolledWrite(),
                IngredientSetPickup.CreateRolledWrite(), work.CreateRolledWrite()))
        {
            InventoryUI.Instance?.ShowToast(null, "Chưa lưu được việc dọn chiếu, hãy thử lại");
            return false;
        }
        work.CompleteRoll();
        IngredientSetPickup.ReturnToKitchenAfterRoll();
        BanhIngredientCarry.DiscardHeldForMatRoll();
        WovenMatQuestState.CompleteRoll(storage.RolledModel);
        return true;
    }

    private void ShowStoredCakes()
    {
        if (storedCakes != null || openMatPrefab == null) return;
        float surface = transform.position.y + matOffset.y + 0.04f;
        var box = openMatPrefab.GetComponent<BoxCollider>();
        if (box != null)
            surface = transform.position.y + matOffset.y +
                (box.center.y + box.size.y * 0.5f) * openMatPrefab.transform.localScale.y;
        storedCakes = BanhChungWorkstation.CreateStoredCakeDisplay(openMatPrefab, transform,
            new Vector3(transform.position.x + matOffset.x, surface,
                transform.position.z + matOffset.z), transform.rotation);
    }

    private void CreateOutline()
    {
        var marker = new GameObject("MatPlacementOutline");
        marker.transform.SetParent(transform, false);
        outline = marker.AddComponent<LineRenderer>();
        outline.useWorldSpace = false;
        outline.loop = true;
        outline.positionCount = 4;
        outline.startWidth = 0.035f;
        outline.endWidth = 0.035f;
        outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            outlineMaterial = new Material(shader);
            outline.material = outlineMaterial;
        }
        outline.startColor = new Color(1f, 0.78f, 0.24f, 0.9f);
        outline.endColor = outline.startColor;
        float x = targetCollider.size.x * 0.5f;
        float z = targetCollider.size.z * 0.5f;
        const float y = 0.06f;
        outline.SetPosition(0, new Vector3(-x, y, -z));
        outline.SetPosition(1, new Vector3(x, y, -z));
        outline.SetPosition(2, new Vector3(x, y, z));
        outline.SetPosition(3, new Vector3(-x, y, z));
        outline.enabled = false;
    }

    private void OnDestroy()
    {
        WovenMatQuestState.OnChanged -= HandleStageChanged;
        if (outlineMaterial != null)
            Destroy(outlineMaterial);
    }
}
