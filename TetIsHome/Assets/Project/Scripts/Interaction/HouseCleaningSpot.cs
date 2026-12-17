using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class HouseCleaningSpot : Interactable
{
    [SerializeField] string spotId;
    [SerializeField] GameObject dirtVisual;
    [SerializeField] ParticleSystem dustEffect;
    BoxCollider target;
    QuestManager quests;
    Renderer[] visualRenderers;
    public string SpotId => spotId;
    public override KeyCode InteractionKey => KeyCode.E;

    public bool TryGetVisualBounds(out Bounds bounds)
    {
        bounds = default;
        if (dirtVisual == null || !dirtVisual.activeInHierarchy) return false;
        if (visualRenderers == null) visualRenderers = dirtVisual.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        foreach (var renderer in visualRenderers)
        {
            if (renderer == null) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    public bool TryGetVisualPoint(Ray ray, out Vector3 point)
    {
        point = default;
        if (!isActiveAndEnabled || dirtVisual == null || !dirtVisual.activeInHierarchy ||
            !GetComponent<BoxCollider>().enabled) return false;
        if (!TryGetVisualBounds(out var bounds)) return false;
        if (!new Plane(Vector3.up, bounds.center).Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance);
        // Small aim tolerance, restricted to the stain itself rather than the whole table.
        return Mathf.Abs(point.x - bounds.center.x) <= bounds.extents.x + .06f &&
               Mathf.Abs(point.z - bounds.center.z) <= bounds.extents.z + .06f;
    }

    void Awake() { target = GetComponent<BoxCollider>(); target.isTrigger = true; }
    void OnEnable()
    {
        if (!Application.isPlaying) return;
        quests = QuestManager.Instance;
        quests.OnChanged += RefreshState;
        RefreshState();
    }
    void OnDisable() { if (quests != null) quests.OnChanged -= RefreshState; }

    public void RefreshState()
    {
        if (target == null) target = GetComponent<BoxCollider>();
        if (quests == null) quests = QuestManager.Instance;
        bool valid = QuestManager.IsHouseSpotId(spotId) && dirtVisual != null;
        bool clean = valid && quests.IsHouseSpotCleaned(spotId);
        if (!clean && dustEffect != null && dustEffect.isPlaying)
            dustEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (dirtVisual != null) dirtVisual.SetActive(!clean);
        target.enabled = valid && !clean && quests.IsActive(QuestManager.HouseCleaningQuestId);
    }

    public override string GetPrompt()
    {
        bool sweep = QuestManager.HouseSpotTool(spotId) == "broom";
        if (!InventoryManager.Instance.Has(sweep ? "broom" : "cleaning_cloth"))
            return sweep ? "Cần nhặt chổi để quét nhà" : "Cần nhặt khăn lau để lau bàn";
        if (PlayerCleaningTools.Instance == null || PlayerCleaningTools.Instance.HeldItemId != (sweep ? "broom" : "cleaning_cloth"))
            return sweep ? "Mở Túi đồ và cầm chổi để quét" : "Mở Túi đồ và cầm khăn để lau";
        if (PlayerCleaningTools.Instance.IsCleaning) return "Đang dọn dẹp...";
        return sweep ? "Quét nhà" : "Lau bàn";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || gameObject.scene.name != "02_House" || !isActiveAndEnabled ||
            GameSession.Instance.Health <= 0 || UIState.BlocksGameplayInput || dirtVisual == null) return;
        var combat = player.GetComponent<PlayerCombat>();
        var movement = player.GetComponent<PlayerMovement>();
        if ((combat != null && (combat.IsCombatLockedBySystem || combat.IsAttacking || combat.IsDodging || combat.IsBlocking)) ||
            (movement != null && movement.IsMovementLocked)) return;
        var tools = player.GetComponent<PlayerCleaningTools>();
        if (tools == null)
        {
            GuideHUD.Instance.ShowSubtitle(new GuideLine("", GetPrompt() + "."));
            return;
        }
        if (!tools.TryClean(this, out string message) && !string.IsNullOrEmpty(message))
            GuideHUD.Instance.ShowSubtitle(new GuideLine("", message));
    }

    public Vector3 WorkPoint(Vector3 player)
    {
        if (!TryGetVisualBounds(out var bounds)) return transform.position;
        Vector3 point = bounds.ClosestPoint(player);
        if (QuestManager.HouseSpotTool(spotId) == "cleaning_cloth")
        {
            // Wipe the reachable edge of this table. The original stain can be
            // near its centre, beyond arm reach behind the existing solid collider.
            Collider support = null;
            float area = 0;
            foreach (var surface in FindObjectsByType<HouseCleaningSurface>(FindObjectsSortMode.None))
                if (surface.Supports(this) && surface.TryGetComponent(out Collider candidate))
                {
                    float candidateArea = candidate.bounds.size.x * candidate.bounds.size.z;
                    // The dining set also has chairs carrying this look-target
                    // proxy. Choose its main tabletop, not a chair's bounds.
                    if (candidateArea > area) { support = candidate; area = candidateArea; }
                }
            if (support != null)
            {
                point = support.ClosestPoint(player);
                Vector3 inward = bounds.center - point; inward.y = 0;
                point += inward.normalized * .04f;
            }
        }
        point.y = bounds.max.y;
        return point;
    }

    public bool CanWork(PlayerCleaningTools tools) => tools != null && tools.gameObject.scene == gameObject.scene && isActiveAndEnabled &&
        gameObject.scene.name == "02_House" && dirtVisual != null && dirtVisual.activeInHierarchy &&
        QuestManager.Instance.IsActive(QuestManager.HouseCleaningQuestId) && !QuestManager.Instance.IsHouseSpotCleaned(spotId);

    public void FinishWork(PlayerCleaningTools tools)
    {
        if (!CanWork(tools) || tools.HeldItemId != QuestManager.HouseSpotTool(spotId) || GameSession.Instance.Health <= 0) return;
        var result = QuestManager.Instance.TryCleanHouseSpot(spotId);
        if (result == HouseCleaningResult.Success)
        {
            RefreshState();
            if (dustEffect != null) dustEffect.Play();
        }
        else if (result == HouseCleaningResult.MissingTool)
            GuideHUD.Instance.ShowSubtitle(new GuideLine("", GetPrompt() + "."));
        else if (result == HouseCleaningResult.SaveFailed)
            GuideHUD.Instance.ShowSubtitle(new GuideLine("", "Chưa lưu được lần dọn này. Hãy thử lại nhé!"));
    }
}
