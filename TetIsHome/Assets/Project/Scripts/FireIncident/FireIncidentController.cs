using System;
using System.Collections.Generic;
using UnityEngine;

public partial class FireIncidentController : MonoBehaviour
{
    [Header("Random Event Settings")]
    [SerializeField] private int incidentDay = 29;
    [SerializeField] private float minDelay = 30f;
    [SerializeField] private float maxDelay = 90f;

    [Header("Fire Points")]
    [SerializeField] private GameObject[] firePoints;

    [Header("NPC References")]
    [SerializeField] private GameObject rescueNPC;
    [SerializeField] private GameObject npcSafe;
    [SerializeField] private GameObject npcAffected;

    [Header("NPC Rescue Settings")]
    [SerializeField] private Transform rescueWaypoint;
    [SerializeField] private Animator rescueAnimator;
    [SerializeField] private float rescueMoveSpeed = 1.5f;
    [SerializeField] private float rescueRotationSpeed = 540f;
    [SerializeField] private TetIsHome.FireEvacuation.FireEvacuationController evacuation;

    [Header("Failed Visuals")]
    [SerializeField] private GameObject failedVisuals;

    [Header("UI Reference")]
    [SerializeField] private FireIncidentHUD hud;

    [Header("Incident Settings")]
    [SerializeField] private float duration = 120f;

    // ==================================================
    // SAVE SETTINGS
    // ==================================================

    private const string SaveKey = "fire_incident";

    private const float IncidentSaveInterval = 1f;

    private const string HouseRewardKey =
        "event:cuu_nha:khu_12";

    private const string FireRewardKey =
        "event:dap_lua:khu_12";

    private const string FailureKey =
        "event:chay_that_bai:khu_12";

    private FireIncidentStatus incidentStatus =
        FireIncidentStatus.NotStarted;

    private bool rewardClaimed;
    private bool incidentStateReady;

    private float nextIncidentSaveAt;
    private float nextOutcomeAttemptAt;

    // ==================================================
    // INCIDENT STATE
    // ==================================================

    private float randomDelay;
    private float remainingTime;

    private bool incidentStarted;
    private bool incidentActive;

    private bool hasWater;
    private bool npcRescued;
    private bool rescueMoving;

    private int rescueStage;

    private UnityEngine.Object waterActionOwner;
    private GameObject waterActionTarget;

    private readonly HashSet<GameObject> extinguishedPoints =
        new HashSet<GameObject>();

    public event Action StateChanged;
    // Not serialized. Tests replace only the outcome writer, never the player's save files.
    internal Func<SaveFileWrite[], bool> OutcomeWriterForTests;

    public bool IsIncidentActive => incidentActive;
    public bool HasFinishedIncident => incidentStatus == FireIncidentStatus.Completed || incidentStatus == FireIncidentStatus.Failed;
    public bool HasWater => hasWater;
    public bool IsPouring => waterActionOwner != null;

    public bool IsNPCRescued => HasResidentGroup ? SafeResidents == TotalResidents : npcRescued;
    public bool IsNPCMoving => HasResidentGroup ? EvacuatingResidents > 0 : rescueMoving;

    public bool CanRescueNPC => HasResidentGroup
        ? incidentActive && remainingTime > 0 && !IsPouring && WaitingResidents > 0
        :
        incidentActive &&
        remainingTime > 0f &&
        !npcRescued &&
        !rescueMoving &&
        !IsPouring &&
        rescueNPC != null &&
        rescueNPC.activeInHierarchy &&
        rescueWaypoint != null &&
        rescueAnimator != null &&
        npcSafe != null;

    // ==================================================
    // UNITY LIFECYCLE
    // ==================================================

    private void Start()
    {
        InitializeIncident();
        if (!enabled) return;

        LoadIncidentState();

        incidentStateReady = enabled;

        nextIncidentSaveAt =
            Time.unscaledTime + IncidentSaveInterval;

        if (incidentStateReady && !incidentStarted)
            SaveIncidentState();
    }

    private void Update()
    {
        if (!incidentStateReady || UIState.IsMenuOpen)
            return;

        if (!incidentStarted)
        {
            CheckRandomIncident();
        }
        else if (incidentActive)
        {
            UpdateTimer();
        }
    }

    private void LateUpdate()
    {
        if (!incidentStateReady)
            return;

        if (incidentStatus != FireIncidentStatus.NotStarted &&
            incidentStatus != FireIncidentStatus.Active)
        {
            return;
        }

        if (Time.unscaledTime < nextIncidentSaveAt)
            return;

        nextIncidentSaveAt =
            Time.unscaledTime + IncidentSaveInterval;

        SaveIncidentState();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveIncidentState();
    }

    private void OnApplicationQuit()
    {
        SaveIncidentState();
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
            return;

        // Luu truoc khi don dep trang thai.
        SaveIncidentState();

        incidentStateReady = false;
        incidentActive = false;
        rescueMoving = false;

        hasWater = false;
        waterActionOwner = null;
        waterActionTarget = null;

        SetAllFires(false);

        if (hud != null)
            hud.SetVisible(false);

        StateChanged?.Invoke();
    }

    // ==================================================
    // NEW GAME
    // ==================================================

    public static void PrepareForNewGame()
    {
        foreach (var controller in UnityEngine.Object
            .FindObjectsByType<FireIncidentController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None))
        {
            controller.incidentStateReady = false;
            controller.enabled = false;
        }
    }

    // ==================================================
    // INITIALIZE
    // ==================================================

    private void InitializeIncident()
    {
        if (!ValidateResidentConfiguration()) { enabled = false; return; }
        incidentStatus = FireIncidentStatus.NotStarted;

        rewardClaimed = false;

        incidentStarted = false;
        incidentActive = false;

        hasWater = false;
        npcRescued = false;
        rescueMoving = false;
        rescueStage = 0;

        waterActionOwner = null;
        waterActionTarget = null;

        extinguishedPoints.Clear();

        remainingTime = duration;

        randomDelay = UnityEngine.Random.Range(
            Mathf.Max(0f, minDelay),
            Mathf.Max(minDelay, maxDelay)
        );

        SetAllFires(false);

        if (rescueNPC != null)
            rescueNPC.SetActive(false);

        if (npcSafe != null)
            npcSafe.SetActive(false);

        if (npcAffected != null)
            npcAffected.SetActive(false);

        if (failedVisuals != null)
            failedVisuals.SetActive(false);

        if (hud != null)
            hud.SetVisible(false);

        ResetResidentGroup();
        StateChanged?.Invoke();

        Debug.Log(
            "[FireIncident] Random delay: " +
            randomDelay.ToString("F1") +
            " seconds"
        );
    }

    // ==================================================
    // RANDOM FIRE EVENT
    // ==================================================

    private void CheckRandomIncident()
    {
        var clock = DayNightManager.Instance;

        if (clock == null || clock.Day != incidentDay)
            return;

        if (clock.CurrentPhase != DayNightManager.Phase.Day)
            return;

        randomDelay -= Time.deltaTime;

        if (randomDelay <= 0f)
            StartIncident();
    }

    public void StartIncident()
    {
        if (incidentStarted ||
            !enabled ||
            (Application.isPlaying && !incidentStateReady))
        {
            return;
        }

        incidentStatus = FireIncidentStatus.Active;

        incidentStarted = true;
        incidentActive = true;

        remainingTime = duration;

        SetAllFires(false);

        if (firePoints != null &&
            firePoints.Length > 0 &&
            firePoints[0] != null)
        {
            firePoints[0].SetActive(true);
        }

        if (rescueNPC != null)
            rescueNPC.SetActive(true);

        ShowResidentGroup();

        if (hud != null)
            hud.SetVisible(true);

        RefreshHUD();

        PublishProgress();

        Debug.Log("[FireIncident] Su co chay bat dau!");
    }

    // ==================================================
    // TIMER
    // ==================================================

    private void UpdateTimer()
    {
        // Kiem tra thanh cong truoc khi giam thoi gian.
        if (npcRescued && GetBurningCount() == 0)
        {
            CompleteIncident();
            return;
        }

        float previousTime = remainingTime;

        remainingTime = Mathf.Max(
            0f,
            remainingTime - Time.deltaTime
        );

        if (remainingTime > 0f)
        {
            UpdateFireSpread(previousTime);

            UpdateRescueMovement();

            if (npcRescued && GetBurningCount() == 0)
            {
                CompleteIncident();
                return;
            }
        }

        RefreshHUD();

        if (remainingTime <= 0f)
            FailIncident();
    }

    // ==================================================
    // FIRE SPREAD
    // ==================================================

    private void UpdateFireSpread(float previousTime)
    {
        float previousElapsed = duration - previousTime;

        float elapsedTime = duration - remainingTime;

        // Sau 30 giay: FirePoint_01 -> FirePoint_02.
        if (previousElapsed < 30f && elapsedTime >= 30f)
        {
            TrySpreadFire(0, 1);
        }

        // Sau 60 giay: FirePoint_02 -> FirePoint_03.
        if (previousElapsed < 60f && elapsedTime >= 60f)
        {
            TrySpreadFire(1, 2);
        }
    }

    private void TrySpreadFire(
        int sourceIndex,
        int targetIndex)
    {
        if (firePoints == null ||
            firePoints.Length <= targetIndex)
        {
            return;
        }

        GameObject source = firePoints[sourceIndex];

        GameObject target = firePoints[targetIndex];

        if (source == null || target == null)
            return;

        if (source.activeSelf &&
            !target.activeSelf &&
            !extinguishedPoints.Contains(source) &&
            !extinguishedPoints.Contains(target))
        {
            target.SetActive(true);

            PublishProgress();

            Debug.Log(
                "[FireIncident] Lua lan sang " +
                target.name
            );
        }
    }

    public bool IsBurning(GameObject point)
    {
        return incidentActive &&
               remainingTime > 0f &&
               point != null &&
               firePoints != null &&
               Array.IndexOf(firePoints, point) >= 0 &&
               point.activeInHierarchy &&
               !extinguishedPoints.Contains(point);
    }

    // ==================================================
    // WATER COLLECTION
    // ==================================================

    public bool TryCollectWater()
    {
        if (!incidentActive ||
            remainingTime <= 0f ||
            hasWater ||
            IsPouring ||
            UIState.BlocksGameplayInput ||
            Time.timeScale <= 0f)
        {
            return false;
        }

        hasWater = true;

        RefreshHUD();

        PublishProgress();

        Debug.Log(
            "[FireIncident] Da lay nuoc tu gieng!"
        );

        return true;
    }

    // ==================================================
    // WATER SPLASH
    // ==================================================

    public bool TryBeginSplash(
        GameObject point,
        UnityEngine.Object owner)
    {
        if (owner == null ||
            !hasWater ||
            IsPouring ||
            !IsBurning(point) ||
            UIState.BlocksGameplayInput ||
            Time.timeScale <= 0f)
        {
            return false;
        }

        waterActionOwner = owner;

        waterActionTarget = point;

        StateChanged?.Invoke();

        return true;
    }

    public bool TryFinishSplash(
        GameObject point,
        UnityEngine.Object owner)
    {
        if (owner == null ||
            waterActionOwner != owner ||
            waterActionTarget != point ||
            !hasWater ||
            !IsBurning(point) ||
            UIState.IsMenuOpen ||
            Time.timeScale <= 0f)
        {
            return false;
        }

        extinguishedPoints.Add(point);

        hasWater = false;

        waterActionOwner = null;
        waterActionTarget = null;

        // Tat lua, khoi, anh sang va collider.
        point.SetActive(false);

        RefreshHUD();

        PublishProgress();

        return true;
    }

    public void CancelSplash(
        UnityEngine.Object owner,
        bool discardWater = false)
    {
        if (waterActionOwner != null &&
            waterActionOwner != owner)
        {
            return;
        }

        waterActionOwner = null;
        waterActionTarget = null;

        bool waterChanged =
            discardWater && hasWater;

        if (discardWater)
            hasWater = false;

        RefreshHUD();

        if (waterChanged)
            PublishProgress();
        else
            StateChanged?.Invoke();
    }

    // ==================================================
    // NPC RESCUE
    // ==================================================

    public bool TryBeginRescue()
    {
        // Compatibility API targets NPC 01 only; it never starts the whole group.
        if (HasResidentGroup) return TryBeginResidentRescue(residents[0].persistentId);
        if (!CanRescueNPC ||
            UIState.BlocksGameplayInput ||
            Time.timeScale <= 0f ||
            (evacuation != null && (!evacuation.isActiveAndEnabled || evacuation.agent == null || evacuation.safeZone == null)))
        {
            return false;
        }

        rescueMoving = true;

        rescueStage = 0;

        rescueAnimator.SetFloat("Speed", 1f);

        PublishProgress();

        Debug.Log(
            "[FireIncident] Bat dau cuu NPC!"
        );

        return true;
    }

    private void UpdateRescueMovement()
    {
        if (HasResidentGroup) return;
        if (!rescueMoving || !incidentActive)
            return;

        // Adapter is the exclusive movement owner when configured.
        if (evacuation != null)
            return;

        Transform target = rescueStage == 0
            ? rescueWaypoint
            : npcSafe.transform;

        Transform npcTransform =
            rescueNPC.transform;

        Vector3 targetPosition = target.position;

        Vector3 direction =
            targetPosition - npcTransform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation =
                Quaternion.LookRotation(direction);

            npcTransform.rotation =
                Quaternion.RotateTowards(
                    npcTransform.rotation,
                    targetRotation,
                    rescueRotationSpeed * Time.deltaTime
                );
        }

        npcTransform.position =
            Vector3.MoveTowards(
                npcTransform.position,
                targetPosition,
                rescueMoveSpeed * Time.deltaTime
            );

        if (Vector3.Distance(
                npcTransform.position,
                targetPosition) <= 0.05f)
        {
            if (rescueStage == 0)
            {
                rescueStage = 1;

                SaveIncidentState();
            }
            else
            {
                FinishRescue();
            }
        }
    }

    public bool TryCompleteEvacuation(TetIsHome.FireEvacuation.FireEvacuationController source)
    {
        if (HasResidentGroup) return CompleteResident(source);
        if (source == null || source != evacuation || !incidentActive || !rescueMoving || npcRescued ||
            remainingTime <= 0 || rescueNPC == null || source.agent == null || source.safeZone == null ||
            !source.safeZone.Contains(rescueNPC.transform.position)) return false;
        foreach (var hazard in source.agent.hazards)
            if (hazard != null && hazard.Contains(rescueNPC.transform.position, source.agent.Motor.radius)) return false;
        FinishRescue();
        return true;
    }

    private void FinishRescue()
    {
        rescueMoving = false;
        npcRescued = true;

        if (rescueAnimator != null)
            rescueAnimator.SetFloat("Speed", 0f);

        if (rescueNPC != null)
            rescueNPC.SetActive(false);

        if (npcSafe != null)
            npcSafe.SetActive(true);

        if (npcAffected != null)
            npcAffected.SetActive(false);

        RefreshHUD();

        PublishProgress();

        Debug.Log(
            "[FireIncident] Da cuu NPC an toan!"
        );
    }

    // ==================================================
    // SUCCESS AND FAILURE
    // ==================================================

    private void CompleteIncident()
    {
        if (!incidentActive ||
            !npcRescued ||
            GetBurningCount() != 0)
        {
            return;
        }

        TryCommitOutcome(true);
    }

    private void FailIncident()
    {
        if (!incidentActive)
            return;

        TryCommitOutcome(false);
    }

    // ==================================================
    // REWARDS AND PENALTIES
    // ==================================================

    private void TryCommitOutcome(bool success)
    {
        if (!incidentStateReady ||
            Time.unscaledTime < nextOutcomeAttemptAt)
        {
            return;
        }

        nextOutcomeAttemptAt =
            Time.unscaledTime + IncidentSaveInterval;

        var data = CaptureSaveData();

        data.status = success
            ? FireIncidentStatus.Completed
            : FireIncidentStatus.Failed;

        data.rewardClaimed = success;

        data.hasWater = false;
        data.rescueMoving = false;

        data.burningPoints = new string[0];
        if (HasResidentGroup) data.residents = CaptureResidents(!success);

        var trust = VillageTrustManager.Instance;

        string reason = success
            ? "Xử lý sự cố cháy thành công"
            : npcRescued
                ? "Cứu được người dân nhưng chưa dập hết lửa"
                : "Không xử lý được sự cố cháy";
        if (!success && HasResidentGroup)
            reason = "Cứu được " + SafeResidents + "/" + TotalResidents + " người; chưa xử lý xong sự cố cháy";

        VillageTrustSaveData trustData;

        if (success)
        {
            trustData = trust.CreateEventSaveData(
                (
                    HouseRewardKey,
                    VillageTrustEvents.EventPoints,
                    "Cứu nhà dân"
                ),
                (
                    FireRewardKey,
                    VillageTrustEvents.EventPoints,
                    "Dập lửa"
                )
            );
        }
        else
        {
            int penalty = HasResidentGroup ? FailureTrustPenalty(SafeResidents, TotalResidents) : npcRescued ? -5 : -15;

            trustData = trust.CreateEventSaveData(
                (
                    FailureKey,
                    penalty,
                    reason
                )
            );
        }

        int trustDelta =
            trustData.value - trust.Value;

        var trustWrite = SaveFileWrite.Create(
            VillageTrustManager.SaveKey,
            trustData
        );

        int coins =
            success && !rewardClaimed ? 30 : 0;

        bool saved;

        if (success)
        {
            // Luu xu, niem tin va ket qua trong
            // cung mot giao dich.
            saved =
                GameSession.Instance.TryAddCoinsAndSaveBatchUsing(
                    coins,
                    SaveKey,
                    data,
                    OutcomeWriterForTests ?? SaveSystem.SaveBatch,
                    trustWrite
                );
        }
        else
        {
            saved = (OutcomeWriterForTests ?? SaveSystem.SaveBatch)(new[] {
                SaveFileWrite.Create(SaveKey, data),
                trustWrite
            });
        }

        if (!saved)
        {
            Debug.LogWarning(
                "[FireIncident] Chua luu duoc ket qua; se thu lai."
            );

            return;
        }

        // Chi cap nhat trang thai sau khi luu thanh cong.
        incidentStatus = data.status;

        rewardClaimed = data.rewardClaimed;

        incidentActive = false;
        rescueMoving = false;

        hasWater = false;

        waterActionOwner = null;
        waterActionTarget = null;

        trust.ApplyCommittedEventSaveData(
            trustData,
            reason
        );

        SetAllFires(false);

        if (rescueNPC != null)
            rescueNPC.SetActive(false);

        if (npcSafe != null)
            npcSafe.SetActive(npcRescued);

        if (npcAffected != null)
        {
            npcAffected.SetActive(
                !success && !npcRescued
            );
        }

        if (failedVisuals != null)
            failedVisuals.SetActive(!success);

        ApplyResidentOutcome(data);

        if (hud != null)
            hud.SetVisible(false);

        StateChanged?.Invoke();

        Debug.Log(
            "[FireIncident] Niem tin thay doi: " +
            trustDelta
        );

        if (success)
        {
            if (coins > 0)
            {
                Debug.Log(
                    "[FireIncident] Nhan thuong 30 xu!"
                );
            }

            Debug.Log(
                "[FireIncident] Xu ly su co chay thanh cong!"
            );
        }
        else
        {
            Debug.Log(
                "[FireIncident] Het thoi gian!"
            );
        }
    }

    // ==================================================
    // SAVE INCIDENT STATE
    // ==================================================

    private bool SaveIncidentState()
    {
        if (!Application.isPlaying ||
            !incidentStateReady ||
            (incidentStatus != FireIncidentStatus.NotStarted &&
             incidentStatus != FireIncidentStatus.Active))
        {
            return false;
        }

        // Tranh ghi sai du lieu khi scene dang unload.
        if (incidentActive)
        {
            if (HasResidentGroup)
                foreach (var resident in residents)
                    if (resident == null || resident.agent == null || resident.safeZone == null) return false;
            if (firePoints == null ||
                firePoints.Length == 0 ||
                rescueNPC == null)
            {
                return false;
            }

            foreach (var point in firePoints)
            {
                if (point == null)
                    return false;
            }
        }

        return SaveSystem.Save(
            SaveKey,
            CaptureSaveData()
        );
    }

    private void PublishProgress()
    {
        SaveIncidentState();

        StateChanged?.Invoke();
    }

    private FireIncidentSaveData CaptureSaveData()
    {
        var burning = new List<string>();

        var extinguished = new List<string>();

        if (firePoints != null)
        {
            foreach (GameObject point in firePoints)
            {
                if (point == null)
                    continue;

                if (point.activeSelf)
                    burning.Add(point.name);

                if (extinguishedPoints.Contains(point))
                    extinguished.Add(point.name);
            }
        }

        return new FireIncidentSaveData
        {
            version = HasResidentGroup ? 2 : 1,

            status = incidentStatus,
            configuredDuration = duration,
            residents = HasResidentGroup ? CaptureResidents() : null,

            randomDelay = Mathf.Max(0f, randomDelay),

            remainingTime = remainingTime,

            hasWater = hasWater,

            npcRescued = npcRescued,

            rescueMoving = rescueMoving,

            rescueStage = rescueStage,

            rescuePosition = rescueNPC != null
                ? rescueNPC.transform.position
                : Vector3.zero,

            rescueRotation = rescueNPC != null
                ? rescueNPC.transform.rotation
                : Quaternion.identity,

            burningPoints = burning.ToArray(),

            extinguishedPoints = extinguished.ToArray(),

            rewardClaimed = rewardClaimed,
            evacuationMode = evacuation != null ? evacuation.Mode : "",
            evacuationFallbackReason = evacuation != null ? evacuation.FallbackReason : "",
            evacuationUsedFallback = evacuation != null && evacuation.UsedFallback
        };
    }

    // ==================================================
    // LOAD INCIDENT STATE
    // ==================================================

    private void LoadIncidentState()
    {
        if (!SaveSystem.Exists(SaveKey))
            return;

        bool loaded = SaveSystem.TryLoad(
            SaveKey,
            out FireIncidentSaveData data,
            () => new FireIncidentSaveData
            {
                version = -1,

                status = (FireIncidentStatus)(-1),

                randomDelay = float.NaN,

                remainingTime = float.NaN,

                burningPoints = null,

                extinguishedPoints = null
            }
        );

        if (!loaded ||
            data == null ||
            (data.version != 1 && data.version != 2) ||
            (data.version == 2 && (!ValidResidents(data.residents) || !IsFinite(data.configuredDuration) || data.configuredDuration <= 0 ||
                (data.status == FireIncidentStatus.Completed && Array.Exists(data.residents, r => r.state != FireResidentState.Safe)))) ||
            !Enum.IsDefined(
                typeof(FireIncidentStatus),
                data.status
            ) ||
            data.burningPoints == null ||
            data.extinguishedPoints == null ||
            !IsFinite(data.remainingTime) ||
            !IsFinite(data.randomDelay) ||
            !HasValidSavedPoints(data) ||
            data.rewardClaimed !=
                (data.status == FireIncidentStatus.Completed) ||
            (data.status == FireIncidentStatus.Completed &&
             !data.npcRescued) ||
            (data.version == 1 && data.status == FireIncidentStatus.Active &&
             !data.npcRescued &&
             !HasValidRescueTransform(data)))
        {
            Debug.LogError(
                "[FireIncident] Du lieu luu khong hop le!"
            );

            incidentStarted = true;

            enabled = false;

            return;
        }

        incidentStatus = data.status;

        rewardClaimed = data.rewardClaimed;

        incidentStarted =
            incidentStatus != FireIncidentStatus.NotStarted;

        incidentActive =
            incidentStatus == FireIncidentStatus.Active;

        randomDelay =
            Mathf.Max(0f, data.randomDelay);

        if (data.version >= 2) duration = data.configuredDuration;
        else if (HasResidentGroup && data.status == FireIncidentStatus.Active)
            duration = Mathf.Max(120f, data.remainingTime); // v1 scene budget; retain spread elapsed and remaining time.

        remainingTime = Mathf.Clamp(
            data.remainingTime,
            0f,
            duration
        );

        // Xo nuoc la trang thai runtime.
        // Nguoi choi se lay lai nuoc sau khi load.
        hasWater = false;

        if (incidentActive && data.hasWater)
        {
            Debug.Log(
                "[FireIncident] Hay lay lai nuoc tai gieng."
            );
        }

        npcRescued = data.npcRescued;

        if (evacuation != null)
            evacuation.RestoreMode(data.evacuationMode, data.evacuationFallbackReason, data.evacuationUsedFallback);

        rescueMoving =
            incidentActive &&
            !npcRescued &&
            data.rescueMoving &&
            rescueNPC != null &&
            rescueWaypoint != null &&
            rescueAnimator != null &&
            npcSafe != null;

        rescueStage = Mathf.Clamp(
            data.rescueStage,
            0,
            1
        );

        waterActionOwner = null;

        waterActionTarget = null;

        extinguishedPoints.Clear();

        SetAllFires(false);

        // Khoi phuc cac diem dang chay.
        if (firePoints != null)
        {
            foreach (GameObject point in firePoints)
            {
                if (point == null)
                    continue;

                if (Array.IndexOf(
                    data.extinguishedPoints,
                    point.name) >= 0)
                {
                    extinguishedPoints.Add(point);
                }

                bool burning =
                    incidentActive &&
                    !extinguishedPoints.Contains(point) &&
                    Array.IndexOf(
                        data.burningPoints,
                        point.name
                    ) >= 0;

                point.SetActive(burning);
            }
        }

        // Khoi phuc NPC dang can cuu.
        if (rescueNPC != null)
        {
            if (incidentActive && !npcRescued)
            {
                rescueNPC.transform.SetPositionAndRotation(
                    data.rescuePosition,
                    data.rescueRotation
                );
            }

            rescueNPC.SetActive(
                incidentActive && !npcRescued
            );
        }

        // Khoi phuc animation di chuyen.
        if (rescueAnimator != null &&
            rescueAnimator.isActiveAndEnabled)
        {
            rescueAnimator.SetFloat(
                "Speed",
                rescueMoving ? 1f : 0f
            );
        }

        // Khoi phuc NPC an toan.
        if (npcSafe != null)
        {
            npcSafe.SetActive(
                incidentStarted && npcRescued
            );
        }

        // Khoi phuc NPC gap nan.
        if (npcAffected != null)
        {
            npcAffected.SetActive(
                incidentStatus == FireIncidentStatus.Failed &&
                !npcRescued
            );
        }

        // Khoi phuc hau qua su co.
        if (failedVisuals != null)
        {
            failedVisuals.SetActive(
                incidentStatus == FireIncidentStatus.Failed
            );
        }

        // Khoi phuc HUD.
        if (hud != null)
            hud.SetVisible(incidentActive);

        RefreshHUD();

        RestoreResidents(data);
        RefreshHUD();
        StateChanged?.Invoke();

        Debug.Log(
            "[FireIncident] Da khoi phuc trang thai: " +
            incidentStatus
        );
    }

    // ==================================================
    // VALIDATE SAVE DATA
    // ==================================================

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) &&
               !float.IsInfinity(value);
    }

    private bool HasValidRescueTransform(
        FireIncidentSaveData data)
    {
        Vector3 position = data.rescuePosition;

        Quaternion rotation = data.rescueRotation;

        return IsFinite(position.x) &&
               IsFinite(position.y) &&
               IsFinite(position.z) &&
               IsFinite(rotation.x) &&
               IsFinite(rotation.y) &&
               IsFinite(rotation.z) &&
               IsFinite(rotation.w) &&
               Quaternion.Dot(rotation, rotation) >= 0.0001f;
    }

    private bool HasValidSavedPoints(
        FireIncidentSaveData data)
    {
        var names = new HashSet<string>();

        if (firePoints != null)
        {
            foreach (var point in firePoints)
            {
                if (point != null &&
                    !names.Add(point.name))
                {
                    return false;
                }
            }
        }

        var seen = new HashSet<string>();

        foreach (string pointName in data.burningPoints)
        {
            if (!names.Contains(pointName) ||
                !seen.Add(pointName))
            {
                return false;
            }
        }

        foreach (string pointName in data.extinguishedPoints)
        {
            if (!names.Contains(pointName) ||
                !seen.Add(pointName))
            {
                return false;
            }
        }

        return true;
    }

    // ==================================================
    // HUD
    // ==================================================

    private void RefreshHUD()
    {
        if (hud == null)
            return;

        hud.UpdateStatus(
            remainingTime,
            duration,
            GetBurningCount(),
            hasWater,
            npcRescued
        );
        if (HasResidentGroup)
            hud.SetResidentProgress(SafeResidents, TotalResidents, EvacuatingResidents);
        else if (rescueMoving && evacuation != null)
            hud.SetEvacuationStatus(evacuation.Mode == "Waiting");
    }

    // ==================================================
    // FIRE UTILITIES
    // ==================================================

    private int GetBurningCount()
    {
        int count = 0;

        if (firePoints == null)
            return count;

        foreach (GameObject point in firePoints)
        {
            if (point != null && point.activeSelf)
                count++;
        }

        return count;
    }

    private void SetAllFires(bool active)
    {
        if (firePoints == null)
            return;

        foreach (GameObject point in firePoints)
        {
            if (point != null)
                point.SetActive(active);
        }
    }
}
