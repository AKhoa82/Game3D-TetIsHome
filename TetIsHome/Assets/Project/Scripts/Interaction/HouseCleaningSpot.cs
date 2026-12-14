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

    public bool TryGetVisualPoint(Ray ray, out Vector3 point)
    {
        point = default;
        if (!isActiveAndEnabled || dirtVisual == null || !dirtVisual.activeInHierarchy ||
            !GetComponent<BoxCollider>().enabled) return false;
        if (visualRenderers == null) visualRenderers = dirtVisual.GetComponentsInChildren<Renderer>(true);
        if (visualRenderers.Length == 0) return false;
        var bounds = visualRenderers[0].bounds;
        foreach (var renderer in visualRenderers) bounds.Encapsulate(renderer.bounds);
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
        return sweep ? "Quét nhà" : "Lau bàn";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || gameObject.scene.name != "02_House" || !isActiveAndEnabled ||
            GameSession.Instance.Health <= 0 || UIState.BlocksGameplayInput || dirtVisual == null) return;
        var combat = player.GetComponent<PlayerCombat>();
        var movement = player.GetComponent<PlayerMovement>();
        if ((combat != null && (combat.IsCombatLocked || combat.IsAttacking || combat.IsDodging || combat.IsBlocking)) ||
            (movement != null && movement.IsMovementLocked)) return;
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
