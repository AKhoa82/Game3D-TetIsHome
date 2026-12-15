using UnityEngine;

[DefaultExecutionOrder(50), DisallowMultipleComponent]
public sealed class PlayerWaterBucket : MonoBehaviour
{
    [SerializeField] FireIncidentController incident;
    [SerializeField] GameObject bucketPrefab;
    [SerializeField] Transform bucketHoldPoint;
    [SerializeField] Animator animator;
    [SerializeField] BucketArmIK armIK;
    [SerializeField] BucketWaterEffects effects;
    [SerializeField] Material waterMaterial;
    [SerializeField] Vector3 gripInBucket;
    [SerializeField] Vector3 rimInBucket;
    [SerializeField] float waterDiameter = .27f;
    [SerializeField] float waterHeight = .29f;
    [SerializeField] Quaternion wristRotation = Quaternion.identity;
    const float ReleaseTime = .45f, FlightTime = .42f, FinishTime = 1.4f;
    PlayerCombat combat;
    PlayerMovement movement;
    GameObject bucket, surface;
    FirePointInteraction target;
    Vector3 impact;
    Quaternion facing;
    bool ownsCombatLock, ownsMovementLock, emitted, committed;
    float elapsed, poseWeight, impactAt, finishAt = FinishTime;
    public bool IsPouring { get; private set; }
    public bool IsHolding => bucket != null;
    public float PoseWeight => poseWeight;
    public Quaternion WristRotation => transform.rotation * Quaternion.AngleAxis(PourAngle, Vector3.right) * wristRotation;
    float PourAngle => IsPouring ? 78f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .5f, elapsed)) *
        (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(finishAt - .4f, finishAt, elapsed))) : 0;

    void Awake()
    {
        combat = GetComponent<PlayerCombat>(); movement = GetComponent<PlayerMovement>();
        if (incident != null) incident.StateChanged += OnIncidentChanged;
        if (armIK != null) armIK.Initialize(this);
    }
    bool CanUse() => isActiveAndEnabled && gameObject.scene.name == "03_ResidentialArea" &&
        GameSession.Instance.Health > 0 && !UIState.BlocksGameplayInput && Time.timeScale > 0f &&
        movement != null && movement.isActiveAndEnabled && !movement.IsMovementLocked &&
        combat != null && combat.isActiveAndEnabled && !combat.IsAttacking && !combat.IsBlocking && !combat.IsDodging &&
        (!combat.IsCombatLocked || ownsCombatLock) && !IsPouring;

    public bool TryCollectWater(FireIncidentController controller, WaterWellInteraction well)
    {
        if (incident == null || controller != incident || well == null || !CanUse() ||
            !incident.IsIncidentActive || incident.HasWater || !InReach(well.transform, well.GetComponent<Collider>()?.bounds.center ?? well.transform.position)) return false;
        if (!BuildBucket()) return false;
        if (!incident.TryCollectWater()) { RemoveBucket(); return false; }
        LockCombat();
        return true;
    }
    bool BuildBucket()
    {
        if (bucket != null) return true;
        if (bucketPrefab == null || bucketHoldPoint == null || animator == null || !animator.isHuman || armIK == null || !armIK.HasGripPose || waterMaterial == null || effects == null || !effects.IsConfigured)
        { Debug.LogWarning("[FireBucket] Thiếu prefab, bone tay/IK hoặc material nước. Chạy Configure Fire Bucket.", this); return false; }
        bucket = Instantiate(bucketPrefab, bucketHoldPoint, false);
        bucket.name = "HeldWaterBucket";
        bucket.transform.localPosition = -gripInBucket;
        bucket.transform.localRotation = Quaternion.identity;
        foreach (var c in bucket.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in bucket.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.useGravity = false; rb.detectCollisions = false; }
        foreach (var t in bucket.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        surface = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        surface.name = "BucketWaterSurface"; surface.layer = 2;
        surface.transform.SetParent(bucket.transform, false);
        surface.transform.localPosition = new Vector3(gripInBucket.x, waterHeight, gripInBucket.z);
        surface.transform.localScale = new Vector3(waterDiameter, .0015f, waterDiameter);
        var collider = surface.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
        surface.GetComponent<Renderer>().sharedMaterial = waterMaterial;
        return true;
    }
    public bool TrySplash(FirePointInteraction fire)
    {
        var body = GetComponent<CharacterController>();
        if (body != null && !body.isGrounded) return false;
        if (fire == null || fire.Incident != incident || !IsHolding || effects == null || !CanUse() ||
            !InReach(fire.transform, fire.ImpactPosition) || !incident.TryBeginSplash(fire.gameObject, this)) return false;
        target = fire; impact = fire.ImpactPosition; elapsed = 0; emitted = committed = false;
        Vector3 forward = impact - transform.position; forward.y = 0;
        facing = forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward) : transform.rotation;
        impactAt = float.PositiveInfinity; finishAt = FinishTime;
        IsPouring = true;
        movement.SetMovementLocked(true); ownsMovementLock = true;
        return true;
    }
    bool InReach(Transform hitTarget, Vector3 point)
    {
        Vector3 origin = transform.position + Vector3.up;
        var collider = hitTarget.GetComponent<Collider>();
        Vector3 nearest = collider != null ? collider.ClosestPoint(origin) : point;
        if (hitTarget.gameObject.scene != gameObject.scene || Vector3.Distance(origin, nearest) > 3f) return false;
        Vector3 direction = point - origin;
        foreach (var hit in Physics.RaycastAll(origin, direction.normalized, direction.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(hitTarget) && hit.transform != hitTarget) return false;
        return true;
    }
    void Update()
    {
        if (bucket == null)
        {
            if (IsPouring || ownsCombatLock) Cancel(true);
            return;
        }
        if (incident == null || !incident.IsIncidentActive || GameSession.Instance.Health <= 0 ||
            movement == null || !movement.isActiveAndEnabled || combat == null || !combat.isActiveAndEnabled ||
            (IsPouring && effects == null) ||
            (!IsPouring && movement.IsMovementLocked))
        { Cancel(true); return; }
        if (UIState.IsMenuOpen || Time.timeScale <= 0f) return;
        bool withdrawing = IsPouring && committed && elapsed >= finishAt - .3f;
        poseWeight = Mathf.MoveTowards(poseWeight, withdrawing ? 0 : 1, Time.deltaTime * 6f);
        if (withdrawing) bucket.SetActive(false);
        if (!IsPouring) return;
        elapsed += Time.deltaTime;
        if (!emitted) transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, Time.deltaTime * 720f);
        if (target == null || (!committed && !incident.IsBurning(target.gameObject))) { Cancel(false); return; }
        if (!emitted && elapsed >= ReleaseTime)
        {
            if (!InReach(target.transform, impact)) { Cancel(false); return; }
            emitted = true; if (surface != null) surface.SetActive(false);
            effects.Launch(bucket.transform.TransformPoint(rimInBucket), impact, FlightTime);
            // A long frame must not emit and extinguish in the same Update.
            impactAt = elapsed + FlightTime;
            finishAt = Mathf.Max(FinishTime, impactAt + .35f);
        }
        if (emitted && !committed && elapsed >= impactAt)
        {
            committed = incident.TryFinishSplash(target.gameObject, this);
            if (!committed) { Cancel(false); return; }
            effects.SteamAt(impact);
        }
        if (elapsed >= finishAt)
        {
            IsPouring = false; target = null;
            UnlockMovement(); RemoveBucket(); UnlockCombat();
        }
    }
    public Vector3 HandTarget(Transform shoulder, float armLength)
    {
        Vector3 carry = shoulder.position - transform.up * armLength * .78f + transform.right * .22f + transform.forward * .03f;
        Vector3 pour = shoulder.position + transform.forward * armLength * .65f + transform.right * armLength * .50f - transform.up * armLength * .15f;
        float lift = IsPouring ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .38f, elapsed)) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(finishAt - .4f, finishAt, elapsed))) : 0;
        return Vector3.Lerp(carry, pour, lift);
    }
    void LockCombat() { if (!combat.IsCombatLocked) { combat.SetCombatLocked(true); ownsCombatLock = true; } }
    void UnlockCombat() { if (ownsCombatLock && combat != null) combat.SetCombatLocked(false); ownsCombatLock = false; }
    void UnlockMovement() { if (ownsMovementLock && movement != null) movement.SetMovementLocked(false); ownsMovementLock = false; }
    void OnIncidentChanged()
    {
        if (incident == null || !incident.IsIncidentActive) Cancel(true);
        else if (!incident.HasWater && !IsPouring) { RemoveBucket(); UnlockCombat(); }
    }
    void Cancel(bool discard)
    {
        bool hadAction = IsPouring || bucket != null;
        IsPouring = false; target = null;
        if (effects != null) effects.Clear();
        UnlockMovement();
        if (discard || incident == null || !incident.HasWater) { RemoveBucket(); UnlockCombat(); }
        else if (surface != null) surface.SetActive(true);
        // Clear the reservation after local state to avoid reentrant event cleanup.
        if (hadAction && incident != null) incident.CancelSplash(this, discard);
    }
    void RemoveBucket()
    {
        if (bucket != null) { bucket.SetActive(false); Destroy(bucket); }
        bucket = surface = null; poseWeight = 0;
    }
    void OnDisable() => Cancel(true);
    void OnDestroy() { if (incident != null) incident.StateChanged -= OnIncidentChanged; }
}
