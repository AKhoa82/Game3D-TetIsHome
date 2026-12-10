using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class MarketProtectionSaveData
{
    public int version = 1;
    public bool firstPurchaseDone;
    public int phase;
    public string victimShopId;
    public bool discountAvailable;
    public bool rewardClaimed;
}

/// <summary>One market protection incident per save. The first completed purchase starts the
/// fallback route if the patrolling gangster could not see the buyer.</summary>
public sealed class MarketProtectionEvent : MonoBehaviour
{
    private enum Phase { None, WaitForShopClose, Approaching, Confronting, Fighting, PoliceCalled, RewardPending, Complete }

    public const string SaveKey = "market_protection";
    public static MarketProtectionEvent Instance { get; private set; }

    [SerializeField, Min(1f)] private float sightDistance = 8f;
    [SerializeField, Range(20f, 180f)] private float sightAngle = 120f;
    [SerializeField, Min(1f)] private float rescueDistance = 5f;
    [SerializeField, Min(5f)] private float policeChaseRadius = 24f;
    [SerializeField, Min(1f)] private float policeReturnRadius = 18f;
    [SerializeField, Min(1f)] private float policeResponseDelay = 3f;
    [SerializeField, Min(5f)] private float policeResponseTimeout = 60f;

    private static MarketProtectionSaveData data;
    private MarketGangsterPatrol patrol;
    private NavMeshAgent gangsterAgent;
    private Animator gangsterAnimator;
    private EnemyHealth gangsterHealthComponent;
    private PlayerMovement player;
    private PlayerCombat playerCombat;
    private ShopNPC victim;
    private readonly GameObject[] police = new GameObject[2];
    private readonly NavMeshAgent[] policeAgents = new NavMeshAgent[2];
    private readonly Animator[] policeAnimators = new Animator[2];
    private readonly Vector3[] policeGatePositions = new Vector3[2];
    private readonly Vector3[] policeLastProgressPositions = new Vector3[2];
    private readonly Vector3[] policeDetours = new Vector3[2];
    private readonly float[] policeLastProgressTimes = new float[2];
    private readonly float[] policeDetourUntil = new float[2];
    private readonly float[] policeNextPathAt = new float[2];
    private TextMesh marker;
    private float nextAttackAt;
    private float nextPathAt;
    private float nextShopSearchAt;
    private float policeArriveAt;
    private float policeResponseDeadline;
    private float nextPoliceSpawnAttemptAt;
    private float policeReturnAt;
    private bool policeReturning;
    private float chaseStartAt;
    private bool returningToShop;
    private float approachStartedAt;
    private bool attackPending;
    private float attackHitAt;
    private float attackAnimationUntil;
    private bool fleeing;
    private float retreatAt;
    private float nextRetreatPathAt;
    private MarketGangsterHealthBar gangsterHealthBar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Instance = null;
        data = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<MarketProtectionEvent>() == null)
            new GameObject("MarketProtectionEvent").AddComponent<MarketProtectionEvent>();
    }

    public static void ResetForNewGame()
    {
        data = new MarketProtectionSaveData();
        if (Instance != null)
            Instance.RefreshScene(SceneManager.GetActiveScene());
    }

    private static MarketProtectionSaveData Data
    {
        get
        {
            if (data == null && !SaveSystem.TryLoad(SaveKey, out data))
                data = new MarketProtectionSaveData();
            return data;
        }
    }

    private static Phase CurrentPhase => (Phase)Data.phase;

    public static Transform WaypointTarget => Instance != null && Instance.victim != null &&
        CurrentPhase != Phase.PoliceCalled &&
        CurrentPhase >= Phase.Confronting && CurrentPhase <= Phase.RewardPending
            ? Instance.victim.transform : null;

    public static string WaypointName => CurrentPhase == Phase.RewardPending
        ? "Nhận quà từ người bán" : "Cứu gian hàng";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        RefreshScene(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        SetEscapeCombatLock(false);
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (gangsterHealthComponent != null)
            gangsterHealthComponent.Died -= OnGangsterDefeated;
        if (Instance == this)
            Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            RefreshScene(scene);
    }

    private void RefreshScene(Scene scene)
    {
        SetEscapeCombatLock(false);
        fleeing = false;
        attackPending = false;
        returningToShop = false;
        policeReturning = false;
        if (gangsterHealthComponent != null)
            gangsterHealthComponent.Died -= OnGangsterDefeated;
        for (int i = 0; i < police.Length; i++)
        {
            if (police[i] != null)
            {
                if (police[i].scene != scene)
                    Destroy(police[i]);
                else if (policeAgents[i] != null && policeAgents[i].isOnNavMesh)
                {
                    policeAgents[i].ResetPath();
                    policeAgents[i].Warp(policeGatePositions[i]);
                }
            }
            police[i] = null;
            policeAgents[i] = null;
            policeAnimators[i] = null;
        }
        if (marker != null)
            Destroy(marker.gameObject);
        marker = null;
        patrol = FindFirstObjectByType<MarketGangsterPatrol>();
        player = GameProgress.FindPlayer(scene);
        playerCombat = player != null ? player.GetComponent<PlayerCombat>() : null;
        gangsterAgent = patrol != null ? patrol.GetComponent<NavMeshAgent>() : null;
        gangsterAnimator = patrol != null ? patrol.GetComponentInChildren<Animator>() : null;
        gangsterHealthComponent = patrol != null ? patrol.GetComponent<EnemyHealth>() : null;
        gangsterHealthBar = patrol != null ? patrol.GetComponent<MarketGangsterHealthBar>() : null;
        victim = FindVictim(Data.victimShopId);

        if (patrol == null)
            return;

        RegisterMarketCrowd(scene);
        if (gangsterAgent != null)
        {
            gangsterAgent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            gangsterAgent.avoidancePriority = 50;
            gangsterAgent.autoRepath = true;
        }
        SpawnPoliceAtGate();

        if (CurrentPhase == Phase.Complete || CurrentPhase == Phase.RewardPending)
        {
            var interaction = patrol.GetComponent<MarketGangsterInteractable>();
            if (interaction != null) interaction.enabled = false;
            patrol.enabled = true;
            if (CurrentPhase == Phase.RewardPending)
                ShowMarker();
            return;
        }

        if (CurrentPhase >= Phase.WaitForShopClose)
        {
            // In-motion positions and attack windups are not persisted. Resume safely at the stall.
            if (CurrentPhase != Phase.WaitForShopClose)
                SetPhase(Phase.WaitForShopClose);
        }
    }

    private static ShopNPC FindVictim(string shopId)
    {
        if (string.IsNullOrEmpty(shopId)) return null;
        foreach (ShopNPC npc in FindObjectsByType<ShopNPC>(FindObjectsSortMode.None))
            if (npc.Shop != null && npc.Shop.shopId == shopId)
                return npc;
        return null;
    }

    private void RegisterMarketCrowd(Scene scene)
    {
        if (player != null)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            AddCrowdObstacle(player.gameObject,
                controller != null ? controller.radius : 0.4f,
                controller != null ? controller.height : 1.8f,
                controller != null ? controller.center : new Vector3(0f, 0.9f, 0f));
        }
        foreach (NPCController npc in FindObjectsByType<NPCController>(FindObjectsSortMode.None))
            if (npc.gameObject.scene == scene)
                AddCrowdObstacle(npc.gameObject, 0.4f, 1.8f, new Vector3(0f, 0.9f, 0f));
        foreach (ShopNPC npc in FindObjectsByType<ShopNPC>(FindObjectsSortMode.None))
            if (npc.gameObject.scene == scene && npc.GetComponentInParent<NPCController>() == null)
                AddCrowdObstacle(npc.gameObject, 0.4f, 1.8f, new Vector3(0f, 0.9f, 0f));
    }

    private static void AddCrowdObstacle(GameObject person, float radius, float height, Vector3 center)
    {
        if (person.GetComponent<NavMeshAgent>() != null) return;
        NavMeshObstacle obstacle = person.GetComponent<NavMeshObstacle>();
        if (obstacle == null) obstacle = person.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Capsule;
        obstacle.radius = radius;
        obstacle.height = height;
        obstacle.center = center;
        obstacle.carving = false;
    }

    public static bool IsShopBlocked(ShopData shop)
    {
        return shop != null && shop.shopId == Data.victimShopId &&
               CurrentPhase >= Phase.Approaching && CurrentPhase <= Phase.PoliceCalled;
    }

    public static string BlockedShopPrompt
    {
        get
        {
            switch (CurrentPhase)
            {
                case Phase.Approaching: return "Giang hồ đang tới quầy";
                case Phase.Fighting: return "Đánh đuổi giang hồ";
                case Phase.PoliceCalled: return "Chờ công an tới";
                default: return "Giúp người bán thoát khỏi giang hồ";
            }
        }
    }

    public static bool HasRewardAtShop(ShopData shop)
    {
        return shop != null && shop.shopId == Data.victimShopId &&
               CurrentPhase == Phase.RewardPending;
    }

    public static int GetBuyPrice(ShopData shop, int normalPrice)
    {
        if (shop == null || normalPrice <= 0 || !Data.discountAvailable ||
            shop.shopId != Data.victimShopId)
            return normalPrice;
        return Mathf.Max(1, normalPrice - Mathf.Max(1, (normalPrice + 9) / 10));
    }

    public static MarketProtectionSaveData DataAfterTrade(ShopData shop, bool buying)
    {
        MarketProtectionSaveData current = Data;
        return new MarketProtectionSaveData
        {
            version = current.version,
            firstPurchaseDone = current.firstPurchaseDone,
            phase = current.phase,
            victimShopId = current.victimShopId,
            rewardClaimed = current.rewardClaimed,
            discountAvailable = current.discountAvailable &&
                !(buying && shop != null && shop.shopId == current.victimShopId)
        };
    }

    public static void ApplySuccessfulPurchase(ShopData shop)
    {
        if (shop != null && shop.shopId == Data.victimShopId)
            Data.discountAvailable = false;
    }

    /// <summary>The first successful purchase starts the incident after the trade is saved.</summary>
    public void OnPurchaseCompleted(ShopData shop)
    {
        if (patrol == null || Data.firstPurchaseDone || CurrentPhase != Phase.None)
            return;
        Data.firstPurchaseDone = true;
        ShopNPC purchasedFrom = shop == null ? null : FindVictim(shop.shopId);
        victim = purchasedFrom != null && CanSeePurchase(purchasedFrom) &&
            TryApproachPoint(purchasedFrom, out _)
                ? purchasedFrom : FindNearestReachableShop();
        if (victim == null)
        {
            SaveSystem.Save(SaveKey, Data);
            return;
        }
        Data.victimShopId = victim.Shop.shopId;
        SetPhase(Phase.WaitForShopClose);
    }

    private bool CanSeePurchase(ShopNPC shop)
    {
        if (player == null || patrol == null) return false;
        Vector3 eye = patrol.transform.position + Vector3.up * 1.45f;
        Vector3 target = player.transform.position + Vector3.up * 1.2f;
        Vector3 delta = target - eye;
        if (delta.magnitude > sightDistance ||
            Vector3.Angle(patrol.transform.forward, new Vector3(delta.x, 0, delta.z)) > sightAngle * 0.5f)
            return false;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(patrol.transform) ||
                hit.collider.transform.IsChildOf(player.transform))
                continue;
            return false;
        }
        return true;
    }

    private ShopNPC FindNearestReachableShop()
    {
        if (gangsterAgent == null || !gangsterAgent.isOnNavMesh) return null;
        ShopNPC closest = null;
        float bestDistance = float.MaxValue;
        foreach (ShopNPC npc in FindObjectsByType<ShopNPC>(FindObjectsSortMode.None))
        {
            if (!npc.isActiveAndEnabled || npc.Shop == null || !TryApproachPoint(npc, out Vector3 point))
                continue;
            var path = new NavMeshPath();
            if (!gangsterAgent.CalculatePath(point, path) || path.status != NavMeshPathStatus.PathComplete)
                continue;
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++)
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (length >= bestDistance) continue;
            bestDistance = length;
            closest = npc;
        }
        return closest;
    }

    private bool TryApproachPoint(ShopNPC shop, out Vector3 point)
    {
        point = Vector3.zero;
        if (gangsterAgent == null || !gangsterAgent.isOnNavMesh || shop == null) return false;
        float best = 6f; // Do not stage the scene from a different street or isolated NavMesh island.
        for (int radius = 0; radius <= 6; radius += 2)
        for (int angle = 0; angle < 360; angle += 30)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector3 sample = shop.transform.position +
                new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians)) * radius;
            if (!NavMesh.SamplePosition(sample, out NavMeshHit hit, 1.5f, gangsterAgent.areaMask))
                continue;
            float separation = Vector3.Distance(hit.position, shop.transform.position);
            if (separation >= best) continue;
            var path = new NavMeshPath();
            if (!gangsterAgent.CalculatePath(hit.position, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            best = separation;
            point = hit.position;
        }
        return best < 6f;
    }

    private void BeginApproach()
    {
        victim = FindVictim(Data.victimShopId);
        if (victim == null || gangsterAgent == null || !gangsterAgent.isOnNavMesh)
            return;
        if (!TryApproachPoint(victim, out Vector3 point))
            return;
        patrol.enabled = false;
        gangsterAgent.isStopped = false;
        gangsterAgent.stoppingDistance = 0.75f;
        if (!gangsterAgent.SetDestination(point)) return;
        approachStartedAt = Time.time;
        SetPhase(Phase.Approaching);
        victim.enabled = false;
    }

    private void Update()
    {
        if (patrol == null || player == null || gangsterAgent == null)
            return;

        if (CurrentPhase == Phase.None && Data.firstPurchaseDone && Time.time >= nextShopSearchAt)
        {
            nextShopSearchAt = Time.time + 5f;
            victim = FindNearestReachableShop();
            if (victim != null)
            {
                Data.victimShopId = victim.Shop.shopId;
                SetPhase(Phase.WaitForShopClose);
            }
        }

        if (CurrentPhase == Phase.WaitForShopClose && Time.timeScale > 0f && !UIState.IsMenuOpen)
            BeginApproach();
        else if (CurrentPhase == Phase.Approaching)
        {
            SetMoving(true);
            if (gangsterAgent.isOnNavMesh && !gangsterAgent.pathPending &&
                gangsterAgent.remainingDistance <= gangsterAgent.stoppingDistance + 0.5f)
                ArrivedAtShop();
            else if (Time.time - approachStartedAt > 30f && Time.time >= nextPathAt)
            {
                // A blocked path must not leave the shop permanently locked.
                nextPathAt = Time.time + 3f;
                if (TryApproachPoint(victim, out Vector3 point))
                    gangsterAgent.SetDestination(point);
            }
        }
        else if (CurrentPhase == Phase.Fighting || CurrentPhase == Phase.PoliceCalled)
            TickThreat();

        if (CurrentPhase == Phase.PoliceCalled)
            TickPolice();
        if (policeReturning)
            TickPoliceReturn();
        if (fleeing)
            TickRetreat();
        if (marker != null && Camera.main != null)
            marker.transform.rotation = Camera.main.transform.rotation;
    }

    private void ArrivedAtShop()
    {
        gangsterAgent.ResetPath();
        SetMoving(false);
        SetPhase(Phase.Confronting);
        victim.enabled = true;
        if (patrol.GetComponent<MarketGangsterInteractable>() == null)
            patrol.gameObject.AddComponent<MarketGangsterInteractable>();
        ShowMarker();
        if (Vector3.Distance(player.transform.position, victim.transform.position) <= 12f)
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Giang hồ", "Muốn bán hàng ở đây thì phải nộp tiền bảo kê!"));
        else
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người dân", "Giang hồ đã tới gian hàng! Hãy tới giúp người bán!", 5f));
    }

    private void ShowMarker()
    {
        if (victim == null || marker != null) return;
        var go = new GameObject("MarketProtectionMarker");
        go.transform.position = victim.transform.position + Vector3.up * 2.6f;
        marker = go.AddComponent<TextMesh>();
        marker.text = "!";
        marker.fontSize = 80;
        marker.characterSize = 0.055f;
        marker.anchor = TextAnchor.MiddleCenter;
        marker.color = new Color(1f, 0.72f, 0.1f);
    }

    private void SetPhase(Phase phase)
    {
        Data.phase = (int)phase;
        SetEscapeCombatLock(phase == Phase.PoliceCalled);
        SaveSystem.Save(SaveKey, Data);
        if (phase == Phase.Confronting)
            QuestManager.Instance.StartQuest("bao_ke_cho");
    }

    private void SetEscapeCombatLock(bool locked)
    {
        if (playerCombat == null && player != null)
            playerCombat = player.GetComponent<PlayerCombat>();
        if (playerCombat != null)
            playerCombat.SetCombatLocked(locked);
    }

    private void SetMoving(bool moving)
    {
        if (gangsterAnimator != null)
            gangsterAnimator.SetBool("Moving", moving);
    }

    public void InteractAtShop(ShopNPC shop)
    {
        if (shop == null || shop.Shop == null || shop.Shop.shopId != Data.victimShopId)
            return;
        if (CurrentPhase == Phase.RewardPending)
        {
            OfferReward();
            return;
        }
        if (CurrentPhase == Phase.Approaching)
            return;
        if (CurrentPhase == Phase.Fighting)
        {
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Chuột trái để đánh, Q đánh mạnh, chuột phải đỡ, Ctrl để né!"));
            return;
        }
        if (CurrentPhase == Phase.PoliceCalled)
        {
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Công an đang tới. Cháu giữ khoảng cách với hắn nhé!"));
            return;
        }
        if (CurrentPhase != Phase.Confronting ||
            Vector3.Distance(player.transform.position, shop.transform.position) > rescueDistance)
            return;
        ShowConfrontation();
    }

    private void ShowConfrontation()
    {
        DialogueUI.Play(
            new[] { new GuideLine("Giang hồ", "Quầy này phải nộp tiền bảo kê. Đừng xen vào!") },
            new List<DialogueChoice>
            {
                new DialogueChoice("Đánh đuổi giang hồ"),
                new DialogueChoice("Gọi công an")
            },
            choice =>
            {
                if (choice == 0) BeginFight();
                else if (choice == 1) CallPolice();
            });
    }

    public void InteractAtGangster()
    {
        if (patrol != null && player != null && CurrentPhase == Phase.Confronting &&
            Vector3.Distance(player.transform.position, patrol.transform.position) <= rescueDistance)
            ShowConfrontation();
    }

    private void BeginFight()
    {
        if (CurrentPhase != Phase.Confronting) return;
        if (gangsterHealthComponent == null)
            gangsterHealthComponent = patrol.gameObject.AddComponent<EnemyHealth>();
        gangsterHealthComponent.RestoreFullHealth();
        gangsterHealthComponent.Died -= OnGangsterDefeated;
        gangsterHealthComponent.Died += OnGangsterDefeated;
        if (gangsterHealthBar == null)
            gangsterHealthBar = patrol.gameObject.AddComponent<MarketGangsterHealthBar>();
        gangsterHealthBar.Show();
        nextAttackAt = Time.time + 0.8f;
        attackPending = false;
        attackAnimationUntil = 0f;
        SetPhase(Phase.Fighting);
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Cẩn thận! Hãy đánh đuổi hắn khỏi quầy!"));
    }

    private void TickThreat()
    {
        if (!gangsterAgent.isOnNavMesh || GameSession.Instance.Health <= 0 || UIState.IsMenuOpen)
            return;
        bool policeChase = CurrentPhase == Phase.PoliceCalled;
        if (policeChase)
        {
            if (Time.time < chaseStartAt)
            {
                gangsterAgent.ResetPath();
                SetMoving(false);
                return;
            }
            if (victim != null)
            {
                float distanceFromShop = Vector3.Distance(player.transform.position, victim.transform.position);
                if (distanceFromShop > policeChaseRadius)
                    returningToShop = true;
                else if (distanceFromShop < Mathf.Min(policeReturnRadius, policeChaseRadius - 1f))
                    returningToShop = false;
            }
            if (returningToShop)
            {
                attackPending = false;
                TickReturnToShop();
                return;
            }
        }
        Vector3 delta = player.transform.position - patrol.transform.position;
        delta.y = 0f;
        if (attackPending && Time.time >= attackHitAt)
        {
            attackPending = false;
            if (delta.magnitude <= 2f)
                player.GetComponent<PlayerCombat>()?.ReceiveDamage(8, patrol.transform.position);
        }
        if (Time.time < attackAnimationUntil)
        {
            gangsterAgent.ResetPath();
            SetMoving(false);
            return;
        }
        if (!policeChase && delta.magnitude > 12f)
        {
            gangsterAgent.ResetPath();
            SetMoving(false);
            return;
        }
        if (delta.magnitude > 1.65f)
        {
            if (Time.time >= nextPathAt)
            {
                gangsterAgent.SetDestination(player.transform.position);
                nextPathAt = Time.time + 0.4f;
            }
            SetMoving(true);
            return;
        }
        gangsterAgent.ResetPath();
        SetMoving(false);
        if (delta.sqrMagnitude > 0.01f)
            patrol.transform.rotation = Quaternion.RotateTowards(patrol.transform.rotation,
                Quaternion.LookRotation(delta), 360f * Time.deltaTime);
        if (Time.time < nextAttackAt) return;
        nextAttackAt = Time.time + 1.8f;
        attackPending = true;
        attackHitAt = Time.time + 0.25f;
        attackAnimationUntil = Time.time + 0.65f;
        gangsterAnimator?.SetTrigger("LightAttack");
        patrol.GetComponent<MarketGangsterArmPose>()?.PlayAttack(0.7f);
    }

    private void TickReturnToShop()
    {
        if (victim == null)
            return;
        if (Vector3.Distance(patrol.transform.position, victim.transform.position) <= 2f)
        {
            gangsterAgent.ResetPath();
            SetMoving(false);
            return;
        }
        if (Time.time >= nextPathAt)
        {
            if (TryApproachPoint(victim, out Vector3 point))
                gangsterAgent.SetDestination(point);
            nextPathAt = Time.time + 0.8f;
        }
        SetMoving(gangsterAgent.velocity.sqrMagnitude > 0.02f);
    }

    private void CallPolice()
    {
        if (CurrentPhase != Phase.Confronting) return;
        returningToShop = false;
        attackPending = false;
        nextPathAt = Time.time;
        chaseStartAt = Time.time + 0.7f;
        nextAttackAt = Time.time + 1.8f;
        policeArriveAt = Time.time + policeResponseDelay;
        policeResponseDeadline = Time.time + Mathf.Max(policeResponseTimeout, policeResponseDelay + 5f);
        nextPoliceSpawnAttemptAt = policeArriveAt;
        policeReturning = false;
        for (int i = 0; i < police.Length; i++)
        {
            ResetPoliceNavigation(i);
            if (policeAnimators[i] != null)
                policeAnimators[i].SetBool("Returning", false);
            SetPoliceInteractionEnabled(i, false);
        }
        if (gangsterAgent != null && gangsterAgent.isOnNavMesh)
            gangsterAgent.ResetPath();
        SetMoving(false);
        patrol.GetComponent<MarketGangsterArmPose>()?.Threaten(0.7f);
        SetPhase(Phase.PoliceCalled);
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Giang hồ", "Mày dám gọi công an phá chuyện của tao à? Liệu hồn đấy!", 2f));
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người chơi", "Công an đang tới! Mau chạy và giữ khoảng cách với hắn!", 3f));
    }

    private void TickPolice()
    {
        if (Time.time >= policeResponseDeadline)
        {
            FailPoliceResponse();
            return;
        }
        if (Time.time < policeArriveAt || UIState.IsMenuOpen || Time.timeScale <= 0f)
            return;
        if (victim == null || patrol == null)
        {
            FailPoliceResponse();
            return;
        }
        if (police[0] == null || police[1] == null)
        {
            if (Time.time < nextPoliceSpawnAttemptAt)
                return;
            nextPoliceSpawnAttemptAt = Time.time + 1f;
            SpawnPoliceAtGate();
            if (police[0] == null || police[1] == null)
                return;
        }
        bool officerArrived = true;
        for (int i = 0; i < police.Length; i++)
        {
            NavMeshAgent agent = policeAgents[i];
            if (agent == null || !agent.isOnNavMesh)
            {
                RecreatePoliceAtGate(i);
                return;
            }
            Vector3 target = FindPoliceDestination(i);
            bool arrived = MovePoliceTowards(i, target, 1.8f);
            officerArrived &= arrived;
            SetPoliceWalking(i, !arrived && agent.velocity.sqrMagnitude > 0.04f);
        }
        if (officerArrived)
            ResolveIncident("Công an", "Dừng lại! Anh không được quấy rối người bán hàng.");
    }

    private void FailPoliceResponse()
    {
        if (CurrentPhase != Phase.PoliceCalled) return;
        SendPoliceHome(0f);
        attackPending = false;
        returningToShop = true;
        if (gangsterAgent != null && gangsterAgent.isOnNavMesh)
            gangsterAgent.ResetPath();
        SetMoving(false);
        SetPhase(Phase.WaitForShopClose);
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người dân", "Công an chưa tìm được đường tới quầy. Hãy thử gọi lại khi hắn quay về.", 3f));
    }

    private void SpawnPoliceAtGate()
    {
        GameObject gate = GameObject.Find("Tet Market Festival Gate - South Entrance");
        if (gate == null) return;
        for (int i = 0; i < police.Length; i++)
        {
            if (police[i] != null) continue;
            string officerName = "CongAn_" + (i + 1);
            GameObject existing = GameObject.Find(officerName);
            if (existing != null && existing.scene == gate.scene)
                police[i] = existing;
            else
            {
                if (!TryFindGatePosition(gate, i, out Vector3 spawn))
                    continue;
                string resource = "Police/PoliceOfficer_" + (i + 1);
                GameObject prefab = Resources.Load<GameObject>(resource);
                if (prefab == null)
                {
                    Debug.LogError("Missing police prefab: Resources/" + resource);
                    continue;
                }
                police[i] = Instantiate(prefab, spawn, Quaternion.LookRotation(Vector3.forward));
                police[i].name = officerName;
            }
            policeAgents[i] = police[i].GetComponent<NavMeshAgent>();
            if (policeAgents[i] == null || !policeAgents[i].isOnNavMesh)
            {
                Debug.LogError("Police officer is not on the market NavMesh: " + police[i].name);
                Destroy(police[i]);
                police[i] = null;
                policeAgents[i] = null;
                continue;
            }
            if (patrol != null && !HasCompletePolicePath(policeAgents[i], patrol.transform.position))
            {
                if (!TryFindConnectedGatePosition(policeAgents[i], patrol.transform.position, out Vector3 connected) ||
                    !policeAgents[i].Warp(connected))
                {
                    Debug.LogError("Police officer has no NavMesh route from the gate to the market: " + police[i].name);
                    Destroy(police[i]);
                    police[i] = null;
                    policeAgents[i] = null;
                    continue;
                }
            }
            policeGatePositions[i] = policeAgents[i].transform.position;
            // The officers start side by side. Give one the right of way at narrow gaps.
            policeAgents[i].obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            policeAgents[i].avoidancePriority = i == 0 ? 30 : 70;
            policeAgents[i].autoRepath = true;
            ResetPoliceNavigation(i);
            policeAnimators[i] = police[i].GetComponentInChildren<Animator>();
            SetPoliceWalking(i, false);
            if (policeAnimators[i] != null)
                policeAnimators[i].Play("Idle", 0, i == 0 ? 0f : 0.5f);
            SetPoliceInteractionEnabled(i, CurrentPhase != Phase.PoliceCalled && !policeReturning);
        }
    }

    private void RecreatePoliceAtGate(int index)
    {
        if (police[index] != null) Destroy(police[index]);
        police[index] = null;
        policeAgents[index] = null;
        policeAnimators[index] = null;
        SpawnPoliceAtGate();
    }

    private static bool HasCompletePolicePath(NavMeshAgent agent, Vector3 destination)
    {
        NavMeshPath path = new NavMeshPath();
        return agent.CalculatePath(destination, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    private static bool TryFindConnectedGatePosition(NavMeshAgent agent, Vector3 destination, out Vector3 connected)
    {
        Vector3 origin = agent.transform.position;
        Vector3 inward = destination - origin;
        inward.y = 0f;
        inward.Normalize();
        for (float distance = 0.5f; distance <= 5f; distance += 0.5f)
        {
            Vector3 probe = origin + inward * distance;
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 0.5f, agent.areaMask))
                continue;
            NavMeshPath path = new NavMeshPath();
            if (NavMesh.CalculatePath(hit.position, destination, agent.areaMask, path) &&
                path.status == NavMeshPathStatus.PathComplete)
            {
                connected = hit.position;
                return true;
            }
        }
        connected = origin;
        return false;
    }

    private void SetPoliceWalking(int index, bool walking)
    {
        Animator animator = policeAnimators[index];
        if (animator == null) return;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == "Moving" && parameter.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool("Moving", walking);
                return;
            }
            if (parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float)
            {
                animator.SetFloat("Speed", walking ? 1f : 0f);
                return;
            }
        }
    }

    private Vector3 FindPoliceDestination(int index)
    {
        Vector3 desired = patrol.transform.position + new Vector3(index == 0 ? -1.3f : 1.3f, 0f, -0.4f);
        int areaMask = gangsterAgent != null ? gangsterAgent.areaMask : NavMesh.AllAreas;
        return NavMesh.SamplePosition(desired, out NavMeshHit hit, 2.5f, areaMask) ? hit.position : desired;
    }

    private void ResetPoliceNavigation(int index)
    {
        policeLastProgressPositions[index] = policeAgents[index] != null
            ? policeAgents[index].transform.position : Vector3.zero;
        policeLastProgressTimes[index] = Time.time;
        policeDetourUntil[index] = 0f;
        policeNextPathAt[index] = 0f;
    }

    private bool MovePoliceTowards(int index, Vector3 goal, float arrivalDistance)
    {
        NavMeshAgent agent = policeAgents[index];
        Vector3 position = agent.transform.position;
        if (!agent.pathPending && Vector3.Distance(position, goal) <= arrivalDistance)
        {
            if (agent.hasPath) agent.ResetPath();
            ResetPoliceNavigation(index);
            return true;
        }

        if (Vector3.Distance(position, policeLastProgressPositions[index]) >= 0.4f)
        {
            policeLastProgressPositions[index] = position;
            policeLastProgressTimes[index] = Time.time;
        }

        bool detouring = policeDetourUntil[index] > Time.time &&
            Vector3.Distance(position, policeDetours[index]) > 0.7f;
        if (!detouring && policeDetourUntil[index] > 0f)
        {
            policeDetourUntil[index] = 0f;
            policeNextPathAt[index] = 0f;
        }

        if (Time.time - policeLastProgressTimes[index] >= 1.5f &&
            !agent.pathPending && Vector3.Distance(position, goal) > arrivalDistance + 0.5f)
        {
            if (TryFindPoliceDetour(index, goal, out Vector3 detour))
            {
                policeDetours[index] = detour;
                policeDetourUntil[index] = Time.time + 3f;
                agent.SetDestination(detour);
                detouring = true;
            }
            else
            {
                // Force a fresh NavMesh path if local avoidance cannot resolve the blockage.
                agent.ResetPath();
            }
            policeLastProgressPositions[index] = position;
            policeLastProgressTimes[index] = Time.time;
            policeNextPathAt[index] = Time.time + 0.5f;
        }

        if (Time.time >= policeNextPathAt[index] && !agent.pathPending)
        {
            Vector3 destination = detouring ? policeDetours[index] : goal;
            if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete ||
                Vector3.Distance(agent.destination, destination) > 0.8f)
                agent.SetDestination(destination);
            policeNextPathAt[index] = Time.time + 0.5f;
        }
        return false;
    }

    private bool TryFindPoliceDetour(int index, Vector3 goal, out Vector3 detour)
    {
        NavMeshAgent other = policeAgents[1 - index];
        return MarketNavMeshDetour.TryFind(policeAgents[index], goal, index == 0 ? -1 : 1,
            other != null ? other.transform : null, out detour);
    }

    private bool TryFindGatePosition(GameObject gate, int index, out Vector3 spawn)
    {
        spawn = Vector3.zero;
        BoxCollider[] pillars = gate.GetComponents<BoxCollider>();
        if (pillars.Length < 2) return false;
        BoxCollider pillar = index == 0
            ? (pillars[0].bounds.center.x < pillars[1].bounds.center.x ? pillars[0] : pillars[1])
            : (pillars[0].bounds.center.x > pillars[1].bounds.center.x ? pillars[0] : pillars[1]);
        int areaMask = gangsterAgent != null ? gangsterAgent.areaMask : NavMesh.AllAreas;
        for (int depth = 0; depth < 4; depth++)
        for (int shift = 0; shift < 3; shift++)
        {
            Vector3 candidate = pillar.bounds.center +
                gate.transform.forward * (pillar.bounds.extents.z + 0.9f + depth * 0.6f) +
                gate.transform.right * ((shift - 1) * 0.5f);
            candidate.y = gate.transform.position.y + 1f;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, areaMask))
                continue;
            if (Vector3.Dot(hit.position - pillar.bounds.center, gate.transform.forward) <
                pillar.bounds.extents.z + 0.25f)
                continue;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, patrol.transform.position, areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            if (index == 1 && police[0] != null &&
                Vector3.Distance(hit.position, police[0].transform.position) < 1.5f)
                continue;
            spawn = hit.position;
            return true;
        }
        return false;
    }

    private void SendPoliceHome(float delay)
    {
        policeReturning = true;
        policeReturnAt = Time.time + delay;
        for (int i = 0; i < police.Length; i++)
        {
            if (policeAgents[i] != null && policeAgents[i].isOnNavMesh)
                policeAgents[i].ResetPath();
            ResetPoliceNavigation(i);
            SetPoliceWalking(i, false);
            SetPoliceInteractionEnabled(i, false);
        }
    }

    private void TickPoliceReturn()
    {
        if (Time.time < policeReturnAt || UIState.IsMenuOpen || Time.timeScale <= 0f) return;
        bool allHome = true;
        for (int i = 0; i < police.Length; i++)
        {
            NavMeshAgent agent = policeAgents[i];
            if (agent == null || !agent.isOnNavMesh) continue;
            bool home = MovePoliceTowards(i, policeGatePositions[i], 0.8f);
            allHome &= home;
            if (policeAnimators[i] != null)
                policeAnimators[i].SetBool("Returning", !home);
            SetPoliceWalking(i, !home && agent.velocity.sqrMagnitude > 0.04f);
        }
        if (allHome)
        {
            policeReturning = false;
            for (int i = 0; i < police.Length; i++)
                SetPoliceInteractionEnabled(i, true);
        }
    }

    private void SetPoliceInteractionEnabled(int index, bool enabled)
    {
        if (police[index] == null) return;
        MarketPoliceInteractable interaction = police[index].GetComponent<MarketPoliceInteractable>();
        if (interaction != null) interaction.enabled = enabled;
    }

    private void OnGangsterDefeated()
    {
        ResolveIncident("Người bán", "Cảm ơn cháu đã đuổi hắn đi!", true);
    }

    private void ResolveIncident(string speaker, string line, bool lostFight = false)
    {
        if (CurrentPhase == Phase.RewardPending || CurrentPhase == Phase.Complete) return;
        if (gangsterHealthComponent != null)
            gangsterHealthComponent.Died -= OnGangsterDefeated;
        gangsterHealthBar?.Hide();
        attackPending = false;
        var gangsterInteraction = patrol != null ? patrol.GetComponent<MarketGangsterInteractable>() : null;
        if (gangsterInteraction != null) gangsterInteraction.enabled = false;
        for (int i = 0; i < policeAgents.Length; i++)
        {
            if (policeAgents[i] != null && policeAgents[i].isOnNavMesh)
                policeAgents[i].ResetPath();
            SetPoliceWalking(i, false);
        }
        if (CurrentPhase == Phase.PoliceCalled)
            SendPoliceHome(3f);
        BeginFlee(lostFight);
        SetPhase(Phase.RewardPending);
        if (lostFight)
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Giang hồ", "Coi chừng đấy! Nhớ mặt tao đó!", 3f));
        GuideHUD.Instance.ShowSubtitle(new GuideLine(speaker, line));
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Hãy gặp tôi để nhận chút quà cảm ơn."));
        QuestManager.Instance.Report(ObjectiveType.Custom, "giai_cuu_gian_hang");
        ShowMarker();
    }

    private void BeginFlee(bool lostFight)
    {
        if (patrol == null) return;
        if (gangsterAgent != null && gangsterAgent.isOnNavMesh)
            gangsterAgent.ResetPath();
        SetMoving(false);
        if (lostFight && player != null)
        {
            Vector3 towardPlayer = player.transform.position - patrol.transform.position;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude > 0.01f)
                patrol.transform.rotation = Quaternion.LookRotation(towardPlayer);
            patrol.GetComponent<MarketGangsterArmPose>()?.Threaten(2.5f);
        }
        retreatAt = Time.time + (lostFight ? 2.5f : 0.4f);
        nextRetreatPathAt = retreatAt;
        fleeing = true;
    }

    private void TickRetreat()
    {
        if (Time.time < retreatAt || gangsterAgent == null || !gangsterAgent.isOnNavMesh)
            return;

        if (!gangsterAgent.hasPath ||
            (!gangsterAgent.pathPending &&
             gangsterAgent.remainingDistance <= gangsterAgent.stoppingDistance + 0.5f))
        {
            float distanceFromShop = victim == null ? 0f :
                Vector3.Distance(patrol.transform.position, victim.transform.position);
            float distanceFromPlayer = Vector3.Distance(patrol.transform.position, player.transform.position);
            if (distanceFromShop >= 15f && distanceFromPlayer >= 12f)
            {
                gangsterAgent.ResetPath();
                SetMoving(false);
                fleeing = false;
                gangsterHealthComponent?.RestoreFullHealth();
                patrol.enabled = true;
                return;
            }

            if (Time.time < nextRetreatPathAt) return;
            nextRetreatPathAt = Time.time + 2f;
            if (TryFindRetreatPoint(out Vector3 destination))
            {
                gangsterAgent.speed = 3.5f;
                gangsterAgent.stoppingDistance = 0.5f;
                gangsterAgent.SetDestination(destination);
                SetMoving(true);
            }
        }
    }

    private bool TryFindRetreatPoint(out Vector3 destination)
    {
        destination = Vector3.zero;
        float bestScore = 0f;
        Vector3 origin = patrol.transform.position;
        for (int radius = 10; radius <= 30; radius += 5)
        for (int angle = 0; angle < 360; angle += 30)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector3 sample = origin +
                new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians)) * radius;
            if (!NavMesh.SamplePosition(sample, out NavMeshHit hit, 2f, gangsterAgent.areaMask))
                continue;
            float fromShop = victim == null ? 0f : Vector3.Distance(hit.position, victim.transform.position);
            float fromPlayer = Vector3.Distance(hit.position, player.transform.position);
            if (fromShop < 12f || fromPlayer < 10f) continue;
            var path = new NavMeshPath();
            if (!gangsterAgent.CalculatePath(hit.position, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            float pathLength = 0f;
            for (int i = 1; i < path.corners.Length; i++)
                pathLength += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (pathLength < 8f) continue;
            float score = fromShop + fromPlayer * 0.5f + Mathf.Min(pathLength, 35f) * 0.2f;
            if (score <= bestScore) continue;
            bestScore = score;
            destination = hit.position;
        }
        return bestScore > 0f;
    }

    private void OfferReward()
    {
        ItemData rice = Resources.Load<ItemData>("Items/Item_GaoNep");
        ItemData beans = Resources.Load<ItemData>("Items/Item_DauXanh");
        if (rice == null || beans == null) return;
        DialogueUI.Play(
            new[] { new GuideLine("Người bán", "Cảm ơn cháu đã giúp! Cháu chọn một món quà nhé.") },
            new List<DialogueChoice>
            {
                new DialogueChoice("Nhận 2 phần gạo nếp"),
                new DialogueChoice("Nhận 2 phần đậu xanh"),
                new DialogueChoice("Giảm 10% lần mua kế tiếp"),
                new DialogueChoice("Để sau")
            },
            choice =>
            {
                if (choice == 0) GiveItem(rice);
                else if (choice == 1) GiveItem(beans);
                else if (choice == 2)
                {
                    var next = DataAfterTrade(null, false);
                    next.rewardClaimed = true;
                    next.discountAvailable = true;
                    next.phase = (int)Phase.Complete;
                    if (!SaveSystem.Save(SaveKey, next)) return;
                    data = next;
                    FinishReward("Lần mua kế tiếp tại quầy này được giảm 10%.");
                }
            });
    }

    private void GiveItem(ItemData item)
    {
        if (item == null) return;
        if (!InventoryManager.Instance.CanAdd(item, 2))
        {
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Túi cháu đang đầy. Dọn chỗ rồi quay lại nhận quà nhé."));
            return;
        }
        int added = InventoryManager.Instance.AddAndPersist(item.id, 2, item.DisplayName,
            (inventoryData, amount) =>
            {
                if (amount != 2) return false;
                var next = DataAfterTrade(null, false);
                next.rewardClaimed = true;
                next.phase = (int)Phase.Complete;
                bool saved = SaveSystem.SaveBatch(
                    SaveFileWrite.Create(InventoryManager.SaveKey, inventoryData),
                    SaveFileWrite.Create(SaveKey, next));
                if (saved) data = next;
                return saved;
            });
        if (added != 2) return;
        Data.rewardClaimed = true;
        Data.phase = (int)Phase.Complete;
        FinishReward("Đã nhận 2 phần " + item.DisplayName + ".");
    }

    private void FinishReward(string message)
    {
        if (marker != null) Destroy(marker.gameObject);
        marker = null;
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", message));
    }
}

/// <summary>The gangster's own collider remains interactable even when he stands in front of the vendor.</summary>
public sealed class MarketGangsterInteractable : Interactable
{
    public override string GetPrompt() => "Đối mặt với giang hồ";

    public override void Interact(GameObject player)
    {
        MarketProtectionEvent.Instance?.InteractAtGangster();
    }
}
