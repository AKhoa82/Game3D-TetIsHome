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
    private WovenMatQuestState.Stage stage;

    private void Awake()
    {
        targetCollider = GetComponent<BoxCollider>();
        // PlayerInteraction raycast deliberately ignores triggers.
        targetCollider.isTrigger = false;
        targetCollider.enabled = false;
    }

    private void Start()
    {
        stage = WovenMatQuestState.Current;
        WovenMatQuestState.OnChanged += HandleStageChanged;
        if (stage == WovenMatQuestState.Stage.LaidOut)
            ShowOpenMat();
        CreateOutline();
    }

    private void Update()
    {
        bool available = CanPlace();
        targetCollider.enabled = available;
        if (outline != null)
            outline.enabled = available;
    }

    private bool CanPlace()
    {
        return placedMat == null && openMatPrefab != null &&
               stage == WovenMatQuestState.Stage.InInventory &&
               QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) &&
               InventoryManager.Instance.Has(WovenMatQuestState.ItemId) &&
               InventoryUI.Instance != null && InventoryUI.Instance.IsEquipped(WovenMatQuestState.ItemId);
    }

    public override string GetPrompt() => "Trải chiếu ra sân";

    public override void Interact(GameObject player)
    {
        if (player == null || !CanPlace() ||
            !InventoryManager.Instance.Remove(WovenMatQuestState.ItemId, 1))
            return;

        WovenMatQuestState.Set(WovenMatQuestState.Stage.LaidOut);
        stage = WovenMatQuestState.Stage.LaidOut;
        ShowOpenMat();
        targetCollider.enabled = false;
        if (outline != null)
            outline.enabled = false;
        QuestManager.Instance.Report(ObjectiveType.Custom, WovenMatQuestState.PlacedEvent);
    }

    private void ShowOpenMat()
    {
        if (placedMat == null && openMatPrefab != null)
            placedMat = Instantiate(openMatPrefab, transform.position + matOffset,
                transform.rotation, transform);
    }

    private void HandleStageChanged(WovenMatQuestState.Stage newStage)
    {
        stage = newStage;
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
