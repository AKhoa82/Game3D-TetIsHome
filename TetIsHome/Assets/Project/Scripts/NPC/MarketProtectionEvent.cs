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

    private static MarketProtectionSaveData data;
    private MarketGangsterPatrol patrol;
    private NavMeshAgent gangsterAgent;
    private Animator gangsterAnimator;
    private EnemyHealth gangsterHealthComponent;
    private PlayerMovement player;
    private ShopNPC victim;
    private NavMeshAgent policeAgent;
    private GameObject police;
    private TextMesh marker;
    private float nextAttackAt;
    private float nextPathAt;
    private float nextShopSearchAt;
    private float policeArriveAt;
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
        CurrentPhase >= Phase.Approaching && CurrentPhase <= Phase.RewardPending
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
        fleeing = false;
        attackPending = false;
        if (gangsterHealthComponent != null)
            gangsterHealthComponent.Died -= OnGangsterDefeated;
        if (police != null)
            Destroy(police);
        if (marker != null)
            Destroy(marker.gameObject);
        police = null;
        marker = null;
        patrol = FindFirstObjectByType<MarketGangsterPatrol>();
        player = GameProgress.FindPlayer(scene);
        gangsterAgent = patrol != null ? patrol.GetComponent<NavMeshAgent>() : null;
        gangsterAnimator = patrol != null ? patrol.GetComponentInChildren<Animator>() : null;
        gangsterHealthComponent = patrol != null ? patrol.GetComponent<EnemyHealth>() : null;
        gangsterHealthBar = patrol != null ? patrol.GetComponent<MarketGangsterHealthBar>() : null;
        victim = FindVictim(Data.victimShopId);

        if (patrol == null)
            return;

        if (CurrentPhase == Phase.Complete || CurrentPhase == Phase.RewardPending)
        {
            patrol.gameObject.SetActive(false);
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
        ShowMarker();
        if (Vector3.Distance(player.transform.position, victim.transform.position) <= 12f)
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người bán", "Giang hồ đang tới quầy! Cháu giúp cô với!", 4f));
        else
            GuideHUD.Instance.ShowSubtitle(new GuideLine("Người dân", "Có giang hồ đang tới quấy rối một gian hàng trong chợ! Hãy tới giúp người bán!", 5f));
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
        SaveSystem.Save(SaveKey, Data);
        if (phase == Phase.WaitForShopClose)
            QuestManager.Instance.StartQuest("bao_ke_cho");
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
                new DialogueChoice("Gọi công an"),
                new DialogueChoice("Để sau")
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
        if (delta.magnitude > 12f)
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

    private void CallPolice()
    {
        if (CurrentPhase != Phase.Confronting) return;
        SetPhase(Phase.PoliceCalled);
        policeArriveAt = Time.time + 3f;
        GuideHUD.Instance.ShowSubtitle(new GuideLine("Người chơi", "Tôi đã gọi công an! Mọi người tránh xa ra!"));
    }

    private void TickPolice()
    {
        if (Time.time < policeArriveAt || victim == null) return;
        if (police == null)
        {
            // Temporary in-scene officer until a character asset is available.
            police = new GameObject("CongAn_Cho_Tam");
            police.name = "CongAn_Cho_Tam";
            police.transform.position = FindPoliceSpawn();
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "DongPhucCongAn_Tam";
            body.transform.SetParent(police.transform, false);
            body.transform.localPosition = Vector3.up;
            body.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
            var renderer = body.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null)
            {
                renderer.material = new Material(shader);
                renderer.material.color = new Color(0.08f, 0.18f, 0.48f);
            }
            var label = new GameObject("NhanDienCongAn").AddComponent<TextMesh>();
            label.transform.SetParent(police.transform, false);
            label.transform.localPosition = Vector3.up * 2.3f;
            label.text = "CÔNG AN";
            label.fontSize = 48;
            label.characterSize = 0.035f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = Color.white;
            policeAgent = police.AddComponent<NavMeshAgent>();
            policeAgent.speed = 3.5f;
            policeAgent.stoppingDistance = 2f;
        }
        if (policeAgent != null && policeAgent.isOnNavMesh)
        {
            policeAgent.SetDestination(patrol.transform.position);
            if (Vector3.Distance(police.transform.position, patrol.transform.position) <= 3f)
                ResolveIncident("Công an", "Dừng lại! Anh không được quấy rối người bán hàng.");
        }
        else if (Time.time >= policeArriveAt + 12f)
            ResolveIncident("Công an", "Chúng tôi đã tới. Gian hàng này đã an toàn.");
    }

    private Vector3 FindPoliceSpawn()
    {
        Vector3 center = patrol.transform.position;
        Vector3 best = center;
        float bestDistance = 0f;
        for (int radius = 8; radius <= 14; radius += 3)
        for (int angle = 0; angle < 360; angle += 45)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector3 candidate = center + new Vector3(Mathf.Cos(radians), 0, Mathf.Sin(radians)) * radius;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, gangsterAgent.areaMask))
                continue;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, center, gangsterAgent.areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            float distance = Vector3.Distance(hit.position, center);
            if (distance <= bestDistance) continue;
            best = hit.position;
            bestDistance = distance;
        }
        return best;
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
        if (police != null) Destroy(police);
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
                return; // Remain in the distant part of the market; never pop out in front of the player.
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
