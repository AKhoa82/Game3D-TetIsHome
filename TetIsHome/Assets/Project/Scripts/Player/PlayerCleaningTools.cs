using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Explicit Inventory equipment. Cleaning commits through the existing quest transaction.</summary>
[DefaultExecutionOrder(250)]
[DisallowMultipleComponent]
public sealed class PlayerCleaningTools : MonoBehaviour
{
    public static PlayerCleaningTools Instance { get; private set; }
    public string HeldItemId { get; private set; }
    public bool IsHolding => !string.IsNullOrEmpty(HeldItemId);
    public bool IsCleaning { get; private set; }
    public static bool IsTool(string id) => id == "broom" || id == "cleaning_cloth";
    public static bool HoldsTool(GameObject player) => player != null && player.TryGetComponent(out PlayerCleaningTools tools) && tools.IsHolding;
    public static bool BlocksMovement(GameObject player) => player != null && player.TryGetComponent(out PlayerCleaningTools tools) && tools.IsCleaning;

    Animator animator;
    Transform upper, lower, hand, middle, index, little;
    PlayerCombat combat;
    PlayerMovement movement;
    InventoryManager inventory;
    CleaningToolVisuals visuals;
    GameObject held;
    Coroutine action;
    HouseCleaningSpot work;
    Vector3 workPoint;
    float elapsed, duration, armWeight;
    SeatedFootIK bodyIK;
    AnimatorCullingMode previousCulling;
    bool ownsCulling;
    bool goalCalibrated;
    Vector3 goalPositionOffset, requestedPalm;
    Quaternion goalRotationOffset;
    Vector3 handCorrection;

    public static PlayerCleaningTools ForPlayer()
    {
        var player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return null;
        return player.TryGetComponent(out PlayerCleaningTools tools) ? tools : player.gameObject.AddComponent<PlayerCleaningTools>();
    }
    void Awake()
    {
        Instance = this;
        combat = GetComponent<PlayerCombat>();
        movement = GetComponent<PlayerMovement>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
        {
            upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            bodyIK = animator.GetComponent<SeatedFootIK>();
            if (bodyIK != null) bodyIK.SetCleaningTools(this);
        }
        inventory = InventoryManager.Instance;
        inventory.OnChanged += CheckInventory;
        visuals = Resources.Load<CleaningToolVisuals>("HouseCleaning/CleaningToolVisuals");
    }
    public bool TryToggle(string itemId, out string message)
    {
        message = "";
        if (!IsTool(itemId)) return false;
        if (HeldItemId == itemId) { Clear(); message = "Đã cất dụng cụ."; return true; }
        if (gameObject.scene.name != "02_House" || SceneManager.GetActiveScene().name != "02_House")
        { message = "Dụng cụ dọn nhà được sử dụng trong nhà bà."; return false; }
        if (!inventory.Has(itemId)) { message = "Bạn chưa có dụng cụ này trong túi đồ."; return false; }
        if (!CanUseHands()) { message = "Chưa thể cầm dụng cụ lúc này. Hãy đứng dậy và cất vật đang cầm trước nhé."; return false; }
        if (upper == null || lower == null || hand == null || bodyIK == null || visuals == null || visuals.For(itemId) == null)
        { message = "Chưa thiết lập model dụng cụ hoặc tay Player. Kiểm tra Cleaning Tools Setup."; return false; }
        Clear();
        if (TryGetComponent(out BroomEquipment broom)) broom.StowForCleaning();
        HeldItemId = itemId;
        previousCulling = animator.cullingMode; ownsCulling = true;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        held = Instantiate(visuals.For(itemId));
        held.name = itemId == "broom" ? "HeldCleaningBroom" : "HeldCleaningCloth";
        SceneManager.MoveGameObjectToScene(held, gameObject.scene);
        // Imported rigs can have a 0.01/100 bone scale. Preserve the measured
        // world size rather than inheriting that scale from the wrist.
        held.transform.SetParent(hand, true);
        message = itemId == "broom" ? "Đã cầm chổi. Đến vết bẩn và nhấn E để quét." : "Đã cầm khăn lau. Đến vết bẩn trên bàn và nhấn E để lau.";
        return true;
    }
    bool CanUseHands()
    {
        if (!isActiveAndEnabled || GameSession.Instance.Health <= 0 || movement == null || !movement.isActiveAndEnabled || movement.IsMovementLocked)
            return false;
        if (combat != null && (!combat.enabled || combat.IsAttacking || combat.IsBlocking || combat.IsDodging || combat.IsCombatLockedBySystem)) return false;
        if (TryGetComponent(out PlayerSeating seating) && seating.IsSitting) return false;
        if (TryGetComponent(out PlayerWaterBucket bucket) && bucket.IsHolding) return false;
        return !WovenMatQuestState.IsCarried && BanhIngredientCarry.ItemId == null;
    }
    void CheckInventory() { if (IsHolding && !inventory.Has(HeldItemId)) Clear(); }
    void Update()
    {
        if (IsHolding) armWeight = Mathf.MoveTowards(armWeight, 1, Time.deltaTime / .2f);
        if (IsHolding && (GameSession.Instance.Health <= 0 || gameObject.scene.name != "02_House" ||
            movement == null || !movement.isActiveAndEnabled ||
            (TryGetComponent(out PlayerSeating seat) && seat.IsSitting) || WovenMatQuestState.IsCarried || BanhIngredientCarry.ItemId != null)) Clear();
    }
    public bool TryClean(HouseCleaningSpot spot, out string message)
    {
        message = "";
        if (IsCleaning || spot == null) return false;
        string required = QuestManager.HouseSpotTool(spot.SpotId);
        if (required == null) return false;
        if (HeldItemId != required || !inventory.Has(required))
        { message = required == "broom" ? "Mở Túi đồ, chọn Chổi rồi bấm Cầm trước khi quét nhé." : "Mở Túi đồ, chọn Khăn lau rồi bấm Cầm trước khi lau nhé."; return false; }
        if (!CanUseHands() || UIState.BlocksGameplayInput || !spot.CanWork(this)) return false;
        if (TryGetComponent(out CharacterController controller) && (!controller.enabled || !controller.isGrounded))
        { message = "Đứng vững trên sàn rồi hãy dọn nhé."; return false; }
        workPoint = spot.WorkPoint(transform.position);
        Vector3 requested = workPoint + Vector3.up * (required == "broom" ? visuals.broomGripHeight : .025f);
        float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
        if (Vector3.Distance(upper.position, requested) > reach + .15f)
        { message = "Đến gần vết bẩn hơn để thao tác nhé."; return false; }
        work = spot; duration = required == "broom" ? 1.8f : 1.6f; elapsed = 0;
        IsCleaning = true;
        action = StartCoroutine(Clean());
        return true;
    }
    IEnumerator Clean()
    {
        while (elapsed < duration)
        {
            if (work == null || !work.CanWork(this) || !inventory.Has(HeldItemId) || GameSession.Instance.Health <= 0)
            { CancelAction(); yield break; }
            if (!UIState.IsMenuOpen && Time.timeScale > 0) elapsed += Time.deltaTime;
            yield return null;
        }
        var completed = work;
        work = null; IsCleaning = false; action = null;
        completed.FinishWork(this);
    }
    void HandTarget(out Vector3 wristTarget, out Quaternion wristRotation, out Vector3 palmOffset)
    {
        float phase = IsCleaning ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .25f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((duration - elapsed) / .2f)) : 0;
        float wave = Mathf.Sin(elapsed * Mathf.PI * 4);
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Vector3 rest = hips.position + transform.right * .27f + transform.forward * .22f +
            Vector3.up * (HeldItemId == "broom" ? .2f : 0);
        Vector3 active = workPoint + transform.right * (wave * (HeldItemId == "broom" ? .14f : .07f)) +
            Vector3.up * (HeldItemId == "broom" ? visuals.broomGripHeight : .025f);
        Vector3 palmTarget = Vector3.Lerp(rest, active, phase);
        requestedPalm = palmTarget;
        // Derive the palm frame from the actual rig, instead of assuming Mixamo's local axes.
        Vector3 palm = middle != null ? Vector3.Lerp(hand.position, middle.position, .65f) : hand.position;
        Vector3 fingerDirection = middle != null ? middle.position - hand.position : hand.forward;
        Vector3 palmNormal = index != null && little != null ? Vector3.Cross(index.position - hand.position, little.position - hand.position).normalized : hand.up;
        if (palmNormal.sqrMagnitude < .1f) palmNormal = hand.up;
        Quaternion palmFrame = Quaternion.LookRotation(fingerDirection.normalized, palmNormal);
        Quaternion frameToHand = Quaternion.Inverse(palmFrame) * hand.rotation;
        Quaternion desiredFrame = Quaternion.LookRotation(transform.forward, HeldItemId == "broom" ? transform.right : Vector3.up);
        Quaternion desiredHand = desiredFrame * frameToHand;
        palmOffset = Quaternion.Inverse(hand.rotation) * (palm - hand.position);
        wristTarget = palmTarget - desiredHand * palmOffset;
        wristRotation = desiredHand;
    }
    public void ApplyHandIK(Animator source)
    {
        if (!IsHolding || source != animator || hand == null) return;
        if (IsCleaning)
        {
            var spine = source.GetBoneTransform(HumanBodyBones.Spine);
            float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .25f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((duration - elapsed) / .2f));
            if (spine != null && spine.parent != null)
            {
                Quaternion world = Quaternion.AngleAxis((HeldItemId == "broom" ? 10 : 20) * blend * armWeight, transform.right) * spine.rotation;
                source.SetBoneLocalRotation(HumanBodyBones.Spine, Quaternion.Inverse(spine.parent.rotation) * world);
            }
        }
        if (!goalCalibrated)
        {
            // Humanoid IK goals and exposed bone transforms can have different
            // reference frames. Measure that offset on this Avatar once.
            goalPositionOffset = Quaternion.Inverse(hand.rotation) * (source.GetIKPosition(AvatarIKGoal.RightHand) - hand.position);
            goalRotationOffset = Quaternion.Inverse(hand.rotation) * source.GetIKRotation(AvatarIKGoal.RightHand);
            goalCalibrated = true;
        }
        HandTarget(out Vector3 target, out Quaternion rotation, out _);
        source.SetIKPositionWeight(AvatarIKGoal.RightHand, armWeight);
        source.SetIKRotationWeight(AvatarIKGoal.RightHand, armWeight);
        source.SetIKHintPositionWeight(AvatarIKHint.RightElbow, .7f * armWeight);
        source.SetIKPosition(AvatarIKGoal.RightHand, target + rotation * goalPositionOffset + transform.TransformVector(handCorrection));
        source.SetIKRotation(AvatarIKGoal.RightHand, rotation * goalRotationOffset);
        source.SetIKHintPosition(AvatarIKHint.RightElbow, upper.position + transform.right * .35f - Vector3.up * .25f);
    }
    void LateUpdate()
    {
        if (!IsHolding || held == null || hand == null || animator == null || !animator.isActiveAndEnabled) return;
        Vector3 palm = middle != null ? Vector3.Lerp(hand.position, middle.position, .65f) : hand.position;
        Vector3 actualPalm = palm;
        // Bounded position feedback corrects small Avatar effector offsets using
        // the real solved hand, without moving PlayerRoot or scaling any bone.
        if (armWeight >= .99f && Time.deltaTime > 0)
            handCorrection = Vector3.ClampMagnitude(handCorrection + transform.InverseTransformVector(requestedPalm - actualPalm) * .35f, .15f);
        float phase = IsCleaning ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .25f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((duration - elapsed) / .2f)) : 0;
        float wave = Mathf.Sin(elapsed * Mathf.PI * 4);
        Quaternion toolRotation = Quaternion.LookRotation(transform.forward, Vector3.up);
        if (HeldItemId == "broom") toolRotation *= Quaternion.Euler(0, 0, wave * phase * 10);
        // The folded towel belongs below the palm skin, against the tabletop.
        held.transform.SetPositionAndRotation(actualPalm - (HeldItemId == "cleaning_cloth" ? Vector3.up * .012f : Vector3.zero), toolRotation);
    }
    void CancelAction() { IsCleaning = false; work = null; action = null; elapsed = 0; }
    public void Clear()
    {
        if (action != null) StopCoroutine(action);
        CancelAction(); HeldItemId = null; armWeight = 0; handCorrection = Vector3.zero;
        if (ownsCulling && animator != null) animator.cullingMode = previousCulling;
        ownsCulling = false;
        if (held != null) { held.SetActive(false); Destroy(held); }
        held = null;
    }
    void OnDisable() => Clear();
    void OnDestroy()
    {
        Clear();
        if (bodyIK != null) bodyIK.SetCleaningTools(null);
        if (inventory != null) inventory.OnChanged -= CheckInventory;
        if (Instance == this) Instance = null;
    }
}
