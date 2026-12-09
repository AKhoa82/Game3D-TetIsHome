using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thanh nien pha phach o cho Tet (su kien "Dep loan cho Tet", MarketThugEvent dieu khien):
/// - Vao cho, di toi sap hang duoc giao (Approach) roi dam pha sap (Vandalize): sap rung, do vang ra, nguoi ban keu len.
/// - Thay Player lai gan / bi Player danh: ca nhom xong vao (Chase), dam (Punch), xa thi nem do (Throw).
/// - Het mau (EnemyHealth.Died): nga guc (KnockedDown), nam mot luc roi bo chay ra cong cho (Flee) va bien mat.
///   QuestTarget cung GameObject (targetId "thanh_nien") tu bao Defeat cho quest khi nga guc.
/// Di chuyen bang tay tren loi di cua cho (MarketWalkMap, A*), khong dung NavMesh (MapCho khong co NavMesh).
/// Dung chung EnemyBase / EnemyHealth / EnemyDamage (Enemy Framework), khong sua cac file do.
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class ThanhNienAI : EnemyBase
{
    public enum ThugState { Waiting, Approach, Vandalize, Chase, Punch, Throw, Stunned, KnockedDown, GettingUp, Flee, Gone }

    /// <summary>Toc do phat state Throw trong Animator (clip goc 4.9 s, cham qua). Editor dat cung gia tri.</summary>
    public const float ThrowAnimSpeed = 1.5f;
    private const float ThrowClipRelease = 2.4f;   // giay trong clip goc luc tay buong (do bang Blender)
    private const float ThrowClipLength = 4.85f;

    [Header("Cho")]
    [SerializeField] private string displayName = "Thanh niên";
    [SerializeField] private MarketWalkMap walkMap;
    [Tooltip("Diem dung truoc gian se pha (vd 'Stop - Flower Market Stall - West Zone')")]
    [SerializeField] private Transform stallStop;
    [Tooltip("Gian hang (rung lac khi bi dam). Bo trong = chi rot do.")]
    [SerializeField] private Transform stall;
    [Tooltip("Nguoi ban cua gian (keu len khi sap bi pha)")]
    [SerializeField] private NPCController vendor;
    [Tooltip("Cho chay ra khi bi ha guc (ngoai cong cho)")]
    [SerializeField] private Transform exitPoint;

    [Header("Di chuyen")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.3f;
    [SerializeField, Min(0.1f)] private float runSpeed = 3.4f;
    [SerializeField, Min(30f)] private float turnSpeed = 540f;

    [Header("Phat hien")]
    [Tooltip("Dang pha sap ma Player lai gan hon khoang nay (va nhin thay) thi quay sang danh")]
    [SerializeField, Min(0.5f)] private float noticeRange = 5f;
    [SerializeField, Min(1f)] private float detectRange = 12f;
    [SerializeField, Range(10f, 360f)] private float fieldOfView = 220f;
    [SerializeField, Min(0.1f)] private float eyeHeight = 1.6f;
    [Tooltip("Player xa hon khoang nay thi thoi duoi, quay lai pha sap")]
    [SerializeField, Min(2f)] private float loseRange = 22f;
    [SerializeField] private LayerMask sightMask = ~0;

    [Header("Dam")]
    [SerializeField, Min(0.5f)] private float punchRange = 1.5f;
    [SerializeField, Min(1)] private int punchDamage = 8;
    [Tooltip("Thoi diem (giay) nam dam trung trong clip Punch Combo")]
    [SerializeField] private float[] punchHitTimes = { 0.6f, 1.3f };
    [SerializeField, Min(0.3f)] private float punchDuration = 2.1f;
    [SerializeField, Min(0f)] private float punchCooldown = 0.7f;

    [Header("Nem do")]
    [SerializeField, Min(0.5f)] private float throwMinRange = 4f;
    [SerializeField, Min(1f)] private float throwMaxRange = 14f;
    [SerializeField, Min(1)] private int throwDamage = 6;
    [SerializeField, Min(0.5f)] private float throwCooldown = 6f;
    [SerializeField, Min(1f)] private float projectileSpeed = 11f;

    [Header("Pha sap")]
    [SerializeField] private Vector2 vandalizeInterval = new Vector2(2.5f, 4f);
    [Tooltip("Ti le nem do vao Player (khi thay Player trong tam nem) thay vi dam sap")]
    [SerializeField, Range(0f, 1f)] private float harassChance = 0.4f;

    [Header("Bi danh / ha guc")]
    [SerializeField, Min(0f)] private float hitStun = 0.55f;
    [SerializeField, Min(0.5f)] private float knockedDownTime = 3f;
    [Tooltip("Thoi gian clip GetUp (neu Animator co state GetUp)")]
    [SerializeField, Min(0.1f)] private float getUpTime = 2f;
    [SerializeField, Min(1f)] private float fleeTimeout = 25f;

    [Header("Hinh")]
    [SerializeField] private Animator animator;

    public static readonly List<ThanhNienAI> All = new List<ThanhNienAI>();
    /// <summary>Mot thanh nien da chay khoi cho (bien mat).</summary>
    public event Action<ThanhNienAI> Fled;

    public ThugState State { get; private set; } = ThugState.Waiting;
    public string DisplayName => displayName;
    public bool IsOut => State == ThugState.KnockedDown || State == ThugState.GettingUp ||
                         State == ThugState.Flee || State == ThugState.Gone;

    private readonly List<Vector3> path = new List<Vector3>();
    private int pathIndex;
    private Vector3 pathGoal;
    private float nextRepath;

    private bool aggro;
    private float stateStart;
    private float nextAction;
    private float nextPunch;
    private float nextThrow;
    private float lastSeenTime;
    private float blockedTime;
    private int punchHitIndex;
    private bool punchAtPlayer;
    private bool thrown;
    private GameObject heldProjectile;
    private string currentAnim;
    private Collider[] colliders;
    private Terrain terrain;
    private Vector3 stallHome;
    private Quaternion stallHomeRot;
    private float shakeUntil;

    private static float nextShout;   // chung ca nhom: khong de phu de chong chat

    // ------------------------------------------------------------------ vong doi

    protected override void Awake()
    {
        base.Awake();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        if (animator != null)
            animator.applyRootMotion = false;
        colliders = GetComponentsInChildren<Collider>(true);
        terrain = Terrain.activeTerrain;
        if (stall != null)
        {
            stallHome = stall.localPosition;
            stallHomeRot = stall.localRotation;
        }
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable()
    {
        All.Remove(this);
        RestoreStall();
    }

    /// <summary>Gan muc tieu (Editor / MarketThugEvent goi).</summary>
    public void Setup(MarketWalkMap map, Transform stop, Transform stallRoot, NPCController stallVendor, Transform exit)
    {
        walkMap = map;
        stallStop = stop;
        stall = stallRoot;
        vendor = stallVendor;
        exitPoint = exit;
    }

    public void SetSpeeds(float walk, float run)
    {
        walkSpeed = walk;
        runSpeed = run;
    }

    /// <summary>Bat dau pha cho: di toi sap duoc giao.</summary>
    public void Begin()
    {
        if (health.IsDead)
            return;
        AcquirePlayer();
        aggro = false;
        nextAction = Time.time + UnityEngine.Random.Range(0.5f, 1.5f);
        ChangeState(stallStop != null ? ThugState.Approach : ThugState.Vandalize);
    }

    /// <summary>Ca nhom xong vao Player (mot dua bi danh / thay Player).</summary>
    public void Alert()
    {
        if (IsOut || State == ThugState.Waiting || aggro)
            return;
        aggro = true;
        lastSeenTime = Time.time;
        if (State == ThugState.Approach || State == ThugState.Vandalize)
            ChangeState(ThugState.Chase);
    }

    private void Update()
    {
        UpdateStallShake();
        switch (State)
        {
            case ThugState.Waiting:
            case ThugState.Gone:
                return;
            case ThugState.Approach: TickApproach(); break;
            case ThugState.Vandalize: TickVandalize(); break;
            case ThugState.Chase: TickChase(); break;
            case ThugState.Punch: TickPunch(); break;
            case ThugState.Throw: TickThrow(); break;
            case ThugState.Stunned:
                if (Time.time - stateStart >= hitStun)
                    ChangeState(ThugState.Chase);
                break;
            case ThugState.KnockedDown:
                if (Time.time - stateStart >= knockedDownTime)
                    ChangeState(HasAnim("GetUp") ? ThugState.GettingUp : ThugState.Flee);
                break;
            case ThugState.GettingUp:
                if (Time.time - stateStart >= getUpTime)
                    ChangeState(ThugState.Flee);
                break;
            case ThugState.Flee: TickFlee(); break;
        }
    }

    // ------------------------------------------------------------------ trang thai

    private void ChangeState(ThugState next)
    {
        State = next;
        stateStart = Time.time;
        path.Clear();
        blockedTime = 0f;

        switch (next)
        {
            case ThugState.Approach:
                SetPath(stallStop.position);
                break;
            case ThugState.Vandalize:
                Play("Idle");
                break;
            case ThugState.Chase:
                Shout(ChaseLines);
                break;
            case ThugState.Punch:
                punchHitIndex = 0;
                nextPunch = Time.time + punchDuration + punchCooldown;
                Play("Punch", true);
                break;
            case ThugState.Throw:
                thrown = false;
                nextThrow = Time.time + throwCooldown;
                Play("Throw", true);
                heldProjectile = ThugThrownObject.CreateHeld(HandBone());
                break;
            case ThugState.Stunned:
                Play("Hit", true);
                break;
            case ThugState.KnockedDown:
                Play("Death", true);
                SetColliders(false);
                Shout(KnockedLines, force: true);
                break;
            case ThugState.GettingUp:
                Play("GetUp", true);
                break;
            case ThugState.Flee:
                if (exitPoint != null)
                    SetPath(exitPoint.position);
                Shout(FleeLines, force: true);
                break;
            case ThugState.Gone:
                Fled?.Invoke(this);
                gameObject.SetActive(false);
                break;
        }
    }

    private void TickApproach()
    {
        if (WantsToFight())
        {
            ChangeState(ThugState.Chase);
            return;
        }
        if (FollowPath(walkSpeed, "Walk", 0.35f))
        {
            ChangeState(ThugState.Vandalize);
            Shout(VandalLines);
        }
    }

    private void TickVandalize()
    {
        if (WantsToFight())
        {
            ChangeState(ThugState.Chase);
            return;
        }

        // Dung truoc sap, mat nhin vao sap
        if (stallStop != null)
        {
            Vector3 toStop = Flat(stallStop.position - transform.position);
            if (toStop.magnitude > 0.8f)
            {
                MoveDirect(stallStop.position, walkSpeed, 0.3f, "Walk");
                return;
            }
            TurnTowards(StallFacing(), 1f);
        }
        Play("Idle");

        if (Time.time < nextAction)
            return;
        nextAction = Time.time + UnityEngine.Random.Range(vandalizeInterval.x, vandalizeInterval.y);

        AcquirePlayer();
        float d = PlayerIsAlive() ? FlatDistance(player.transform.position) : float.MaxValue;
        if (d >= throwMinRange && d <= throwMaxRange && Time.time >= nextThrow &&
            UnityEngine.Random.value < harassChance && CanSee(detectRange))
        {
            ChangeState(ThugState.Throw);
            return;
        }

        punchAtPlayer = false;
        ChangeState(ThugState.Punch);
    }

    private void TickChase()
    {
        AcquirePlayer();
        if (!PlayerIsAlive())
        {
            CalmDown();
            return;
        }

        Vector3 target = player.transform.position;
        float d = FlatDistance(target);
        bool sees = CanSee(loseRange);
        if (sees)
            lastSeenTime = Time.time;
        if (d > loseRange || Time.time - lastSeenTime > 6f)
        {
            CalmDown();
            return;
        }

        if (d <= punchRange)
        {
            TurnTowards(Flat(target - transform.position), 1.5f);
            Play("Idle");
            if (Time.time >= nextPunch)
            {
                punchAtPlayer = true;
                ChangeState(ThugState.Punch);
            }
            return;
        }

        // Khong toi gan duoc (Player dung tren co / sau quay) hoac dung xa: nem do
        if (d >= throwMinRange && d <= throwMaxRange && Time.time >= nextThrow && sees &&
            (blockedTime > 1.2f || UnityEngine.Random.value < 0.6f * Time.deltaTime))
        {
            ChangeState(ThugState.Throw);
            return;
        }

        if (d < 6f && MoveDirect(target, runSpeed, punchRange * 0.8f, "Run"))
        {
            path.Clear();
            return;
        }

        if (path.Count == 0 || Time.time >= nextRepath || (pathGoal - target).sqrMagnitude > 4f)
        {
            SetPath(target);
            nextRepath = Time.time + 0.6f;
        }
        if (FollowPath(runSpeed, "Run", punchRange * 0.8f))
            blockedTime += Time.deltaTime; // het duong A* ma chua toi: Player ngoai loi di
    }

    private void TickPunch()
    {
        float t = Time.time - stateStart;
        if (punchAtPlayer && PlayerIsAlive())
            TurnTowards(Flat(player.transform.position - transform.position), 1f);
        else if (stallStop != null)
            TurnTowards(StallFacing(), 1f);

        if (punchHitTimes != null && punchHitIndex < punchHitTimes.Length && t >= punchHitTimes[punchHitIndex])
        {
            punchHitIndex++;
            if (punchAtPlayer)
                TryHitPlayer();
            else
                HitStall();
        }

        if (t >= punchDuration)
            ChangeState(aggro ? ThugState.Chase : ThugState.Vandalize);
    }

    private void TickThrow()
    {
        float t = Time.time - stateStart;
        bool hasTarget = PlayerIsAlive();
        if (hasTarget)
            TurnTowards(Flat(player.transform.position - transform.position), 1.5f);

        if (!thrown && t >= ThrowClipRelease / ThrowAnimSpeed)
        {
            thrown = true;
            if (heldProjectile != null && hasTarget)
            {
                var projectile = heldProjectile.GetComponent<ThugThrownObject>();
                Vector3 aim = player.transform.position + Vector3.up * 1.1f;
                projectile.Launch(aim, projectileSpeed, throwDamage, player, transform.position);
            }
            else if (heldProjectile != null)
            {
                Destroy(heldProjectile);
            }
            heldProjectile = null;
        }

        if (t >= ThrowClipLength / ThrowAnimSpeed - 0.3f)
            ChangeState(aggro ? ThugState.Chase : ThugState.Vandalize);
    }

    private void TickFlee()
    {
        bool arrived = exitPoint == null || FollowPath(runSpeed, "Run", 0.6f);
        if (arrived || Time.time - stateStart > fleeTimeout)
            ChangeState(ThugState.Gone);
    }

    private void CalmDown()
    {
        aggro = false;
        ChangeState(stallStop != null ? ThugState.Approach : ThugState.Vandalize);
    }

    private bool WantsToFight()
    {
        if (aggro)
            return true;
        AcquirePlayer();
        if (!PlayerIsAlive())
            return false;
        float d = FlatDistance(player.transform.position);
        if (d > noticeRange || !CanSee(noticeRange))
            return false;
        aggro = true;
        lastSeenTime = Time.time;
        AlertGroup();
        return true;
    }

    private void AlertGroup()
    {
        foreach (var other in All)
            if (other != this)
                other.Alert();
    }

    // ------------------------------------------------------------------ bi danh

    protected override void OnDamaged(int amount)
    {
        if (health.IsDead || IsOut)
            return;
        DropHeld();
        aggro = true;
        lastSeenTime = Time.time;
        AlertGroup();
        ChangeState(ThugState.Stunned);
    }

    protected override void OnDied()
    {
        DropHeld();
        ChangeState(ThugState.KnockedDown);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        DropHeld();
    }

    private void DropHeld()
    {
        if (heldProjectile != null)
            Destroy(heldProjectile);
        heldProjectile = null;
    }

    private void TryHitPlayer()
    {
        if (!PlayerIsAlive())
            return;
        Vector3 to = Flat(player.transform.position - transform.position);
        if (to.magnitude <= punchRange + 0.4f && Vector3.Angle(transform.forward, to) < 70f)
            DealDamageToPlayer(punchDamage);
    }

    private bool CanSee(float range) => CanSeePlayer(range, fieldOfView, eyeHeight, sightMask);

    // ------------------------------------------------------------------ pha sap

    private void HitStall()
    {
        Vector3 at = stallStop != null
            ? stallStop.position + StallFacing() * 0.9f + Vector3.up * 1f
            : transform.position + transform.forward * 0.9f + Vector3.up * 1f;
        StallDebris.Burst(at, transform.forward, UnityEngine.Random.Range(3, 6));

        if (stall != null && !stall.gameObject.isStatic)
            shakeUntil = Time.time + 0.35f;

        if (vendor != null)
            Shout(VendorLines, speaker: vendor.DisplayName);
    }

    private void UpdateStallShake()
    {
        if (stall == null || shakeUntil <= 0f)
            return;
        if (Time.time >= shakeUntil)
        {
            RestoreStall();
            return;
        }
        float k = (shakeUntil - Time.time) / 0.35f;
        stall.localPosition = stallHome + new Vector3(Mathf.Sin(Time.time * 70f), 0f, Mathf.Cos(Time.time * 55f)) * (0.03f * k);
        stall.localRotation = stallHomeRot * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.5f * k);
    }

    private void RestoreStall()
    {
        if (stall == null || shakeUntil <= 0f)
            return;
        shakeUntil = 0f;
        stall.localPosition = stallHome;
        stall.localRotation = stallHomeRot;
    }

    private Vector3 StallFacing()
    {
        // Stop - ... : truc Z nhin vao gian
        return stallStop != null ? Flat(stallStop.forward).normalized : transform.forward;
    }

    // ------------------------------------------------------------------ di chuyen

    private void SetPath(Vector3 goal)
    {
        path.Clear();
        pathIndex = 0;
        pathGoal = goal;
        var found = walkMap != null ? walkMap.FindPath(transform.position, goal) : null;
        if (found != null)
            path.AddRange(found);
        // Diem cuoi co the nam ngoai loi di (cong cho, Player tren co): di thang doan cuoi
        if (path.Count == 0 || FlatDistance(path[path.Count - 1], goal) > 0.4f)
            path.Add(goal);
    }

    /// <summary>Di theo path. True khi da toi diem cuoi (cach stopDistance).</summary>
    private bool FollowPath(float speed, string anim, float stopDistance)
    {
        while (pathIndex < path.Count)
        {
            bool last = pathIndex == path.Count - 1;
            Vector3 target = path[pathIndex];
            float d = FlatDistance(target);
            if (d <= (last ? stopDistance : 0.35f))
            {
                pathIndex++;
                continue;
            }
            if (!Step(Flat(target - transform.position) / d, speed, d - (last ? stopDistance : 0f)))
            {
                blockedTime += Time.deltaTime;
                // Ket lau: tim duong lai (thuong la bi nguoi khac chan)
                if (blockedTime > 1.5f)
                {
                    blockedTime = 0f;
                    SetPath(pathGoal);
                }
            }
            Play(anim);
            return false;
        }
        Play("Idle");
        return true;
    }

    /// <summary>Di thang toi target. False neu bi vat can chan (nen chuyen sang tim duong).</summary>
    private bool MoveDirect(Vector3 target, float speed, float stopDistance, string anim)
    {
        Vector3 to = Flat(target - transform.position);
        float d = to.magnitude;
        if (d <= stopDistance)
        {
            Play("Idle");
            return true;
        }
        if (!Step(to / d, speed, d - stopDistance))
        {
            blockedTime += Time.deltaTime;
            return false;
        }
        blockedTime = Mathf.Max(0f, blockedTime - Time.deltaTime);
        Play(anim);
        return true;
    }

    private static readonly RaycastHit[] Hits = new RaycastHit[16];

    /// <summary>Quay va buoc mot buoc theo huong dir. False neu phia truoc bi chan.</summary>
    private bool Step(Vector3 dir, float speed, float maxDistance)
    {
        dir = (dir + Separation()).normalized;
        TurnTowards(dir, 1f);
        if (Vector3.Angle(transform.forward, dir) > 75f)
            return true; // dang quay, chua buoc

        float step = Mathf.Min(speed * Time.deltaTime, Mathf.Max(0f, maxDistance));
        if (step <= 0f)
            return true;
        if (Blocked(dir, step))
            return false;

        Vector3 next = transform.position + dir * step;
        next.y = GroundY(next, transform.position.y);
        transform.position = next;
        return true;
    }

    private bool Blocked(Vector3 dir, float step)
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        int n = Physics.SphereCastNonAlloc(origin, 0.28f, dir, Hits, step + 0.25f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = Hits[i].collider;
            if (c.transform.IsChildOf(transform) || c is TerrainCollider || Hits[i].distance <= 0f)
                continue;
            if (c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<ThanhNienAI>() != null ||
                c.GetComponentInParent<NPCController>() != null || c.attachedRigidbody != null)
                continue; // nguoi / do vang: tach nhau bang Separation, khong coi la tuong
            return true;
        }
        return false;
    }

    /// <summary>Day nhe khoi thanh nien khac va NPC dung qua sat.</summary>
    private Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        foreach (var other in All)
        {
            if (other == this || other.IsOut)
                continue;
            Vector3 rel = Flat(transform.position - other.transform.position);
            float d = rel.magnitude;
            if (d > 0.001f && d < 1f)
                push += rel / d * (1f - d);
        }
        return push * 1.5f;
    }

    private float GroundY(Vector3 p, float expectedY)
    {
        const float range = 0.7f;
        Vector3 origin = new Vector3(p.x, expectedY + range, p.z);
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, range * 2f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = float.NaN;
        for (int i = 0; i < n; i++)
        {
            var h = Hits[i];
            if (h.distance >= best || h.collider.transform.IsChildOf(transform) || h.collider.attachedRigidbody != null ||
                h.collider.GetComponentInParent<CharacterController>() != null ||
                h.collider.GetComponentInParent<NPCController>() != null ||
                h.collider.GetComponentInParent<ThanhNienAI>() != null)
                continue;
            best = h.distance;
            y = h.point.y;
        }
        if (!float.IsNaN(y))
            return y;
        if (terrain != null)
            return terrain.SampleHeight(p) + terrain.transform.position.y;
        return expectedY;
    }

    private void TurnTowards(Vector3 dir, float factor)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir),
            turnSpeed * factor * Time.deltaTime);
    }

    private float FlatDistance(Vector3 p) => Flat(p - transform.position).magnitude;
    private static float FlatDistance(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void SetColliders(bool on)
    {
        foreach (var c in colliders)
            if (c != null)
                c.enabled = on;
    }

    // ------------------------------------------------------------------ animation

    private Transform HandBone()
    {
        if (animator != null && animator.isHuman)
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand != null)
                return hand;
        }
        return transform;
    }

    private bool HasAnim(string state) =>
        animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state));

    private void Play(string state, bool restart = false)
    {
        if (animator == null || (!restart && currentAnim == state) || !HasAnim(state))
            return;
        currentAnim = state;
        if (restart)
            animator.CrossFadeInFixedTime(state, 0.12f, 0, 0f);
        else
            animator.CrossFadeInFixedTime(state, 0.18f);
    }

    // ------------------------------------------------------------------ loi thoai (phu de GuideHUD)

    private static readonly string[] VandalLines =
    {
        "Ê anh em, phá cho vui nào!",
        "Tết nhất gì, đập hết!",
        "Sạp này trông ngứa mắt quá!",
    };

    private static readonly string[] VendorLines =
    {
        "Ối làng nước ơi! Đừng phá sạp của tôi!",
        "Trời ơi, hàng Tết của tôi!",
        "Có ai không, bắt mấy đứa phá chợ này!",
        "Thôi các cậu ơi, tha cho sạp hàng của tôi!",
    };

    private static readonly string[] ChaseLines =
    {
        "Mày thích xen vào hả?",
        "Anh em ơi, có đứa muốn làm anh hùng!",
        "Tránh ra không thì ăn đòn!",
    };

    private static readonly string[] KnockedLines =
    {
        "Á... đau quá!",
        "Thôi thôi, em xin!",
        "Ui da... ngã rồi!",
    };

    private static readonly string[] FleeLines =
    {
        "Chạy thôi anh em!",
        "Tha cho em, em không dám nữa!",
        "Rút! Rút mau!",
    };

    private void Shout(string[] lines, bool force = false, string speaker = null)
    {
        if (!force && Time.time < nextShout)
            return;
        var hud = GuideHUD.Instance;
        if (hud == null)
            return;
        nextShout = Time.time + 4f;
        hud.ShowSubtitle(new GuideLine(speaker ?? displayName, lines[UnityEngine.Random.Range(0, lines.Length)], 2.5f));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, noticeRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, punchRange);
        if (stallStop != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position + Vector3.up, stallStop.position + Vector3.up);
        }
    }
}
