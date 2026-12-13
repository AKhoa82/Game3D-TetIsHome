using UnityEngine;

public class RolledMatPickup : Interactable
{
    private Collider storageCollider;
    private GameObject rolledModel;
    private LineRenderer storageOutline;
    private Material outlineMaterial;

    public GameObject RolledModel => rolledModel;
    public override KeyCode InteractionKey => WovenMatQuestState.IsReturning ? KeyCode.E : KeyCode.F;

    private void Awake()
    {
        storageCollider = GetComponent<Collider>();
        if (transform.childCount > 0) rolledModel = transform.GetChild(0).gameObject;
    }

    private void Start()
    {
        WovenMatQuestState.ReturnLegacyInventoryMat();
        WovenMatQuestState.OnChanged += HandleMatChanged;
        CreateStorageOutline();
        Refresh();
    }

    public override string GetPrompt()
    {
        if (WovenMatQuestState.IsReturning) return "Cất chiếu";
        if (QuestManager.Instance != null && QuestManager.Instance.IsCompleted(WovenMatQuestState.QuestId))
            return "Chiếu đã cất";
        return QuestManager.Instance != null && QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)
            ? "Nhặt chiếu cuộn" : "Chưa mở nhiệm vụ Nồi bánh của bà";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || WovenMatQuestState.Current != WovenMatQuestState.Stage.InKitchen) return;
        if (WovenMatQuestState.IsReturning)
        {
            WovenMatQuestState.TryStore();
            return;
        }

        if (QuestManager.Instance == null || !QuestManager.Instance.IsActive(WovenMatQuestState.QuestId))
        {
            InventoryUI.Instance?.ShowToast(null,
                "Hoàn thành nhiệm vụ <color=#FFD86B>Đường về nhà</color> trước khi lấy chiếu");
            return;
        }

        if (rolledModel == null || !WovenMatQuestState.TryTake(rolledModel)) return;
        QuestManager.Instance.Report(ObjectiveType.Custom, WovenMatQuestState.PickedEvent);
        Refresh();
    }

    private void HandleMatChanged(WovenMatQuestState.Stage _) => Refresh();

    private void Refresh()
    {
        bool atHome = WovenMatQuestState.Current == WovenMatQuestState.Stage.InKitchen;
        bool carried = WovenMatQuestState.IsCarried;
        if (rolledModel != null) rolledModel.SetActive(atHome && !carried);
        if (storageCollider != null) storageCollider.enabled = atHome && (!carried || WovenMatQuestState.IsReturning);
        if (storageOutline != null) storageOutline.enabled = atHome && WovenMatQuestState.IsReturning;
    }

    private void CreateStorageOutline()
    {
        var marker = new GameObject("MatStorageOutline");
        marker.transform.SetParent(transform, false);
        storageOutline = marker.AddComponent<LineRenderer>();
        storageOutline.useWorldSpace = false;
        storageOutline.loop = true;
        storageOutline.positionCount = 4;
        storageOutline.startWidth = 0.035f;
        storageOutline.endWidth = 0.035f;
        storageOutline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            outlineMaterial = new Material(shader);
            storageOutline.material = outlineMaterial;
        }
        var color = new Color(1f, 0.78f, 0.24f, 0.9f);
        storageOutline.startColor = color;
        storageOutline.endColor = color;
        const float radius = 0.4f;
        const float y = 0.05f;
        storageOutline.SetPosition(0, new Vector3(-radius, y, -radius));
        storageOutline.SetPosition(1, new Vector3(radius, y, -radius));
        storageOutline.SetPosition(2, new Vector3(radius, y, radius));
        storageOutline.SetPosition(3, new Vector3(-radius, y, radius));
        storageOutline.enabled = false;
    }

    private void OnDestroy()
    {
        WovenMatQuestState.OnChanged -= HandleMatChanged;
        WovenMatQuestState.CancelCarry();
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }
}
