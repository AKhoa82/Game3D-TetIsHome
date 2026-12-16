using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public enum NpcState
{
    Idle,
    Patrol,
    Sitting,
    Talking
}

/// <summary>Dieu kien de chon bo thoai theo trang thai mot nhiem vu.</summary>
public enum NpcQuestCondition
{
    Any,
    NotStarted,
    Active,
    Completed
}

/// <summary>
/// Mot bo thoai cua NPC. NPC chon bo dau tien khop dieu kien (questId + condition),
/// khong khop bo nao thi dung defaultLines.
/// giveItems: tang khi noi xong (chi tang phan con thieu, nen noi lai khong nhan them).
/// </summary>
[Serializable]
public class NpcDialogue
{
    [Tooltip("De trong = khong phu thuoc nhiem vu")]
    public string questId;
    public NpcQuestCondition condition = NpcQuestCondition.Any;
    public List<GuideLine> lines = new List<GuideLine>();
    public List<DialogueChoice> choices = new List<DialogueChoice>();
    public List<ItemReward> giveItems = new List<ItemReward>();

    public bool Matches()
    {
        if (string.IsNullOrEmpty(questId) || condition == NpcQuestCondition.Any)
            return true;

        var state = QuestManager.Instance.GetState(questId);
        switch (condition)
        {
            case NpcQuestCondition.NotStarted: return state == QuestState.NotStarted;
            case NpcQuestCondition.Active: return state == QuestState.Active;
            case NpcQuestCondition.Completed: return state == QuestState.Completed;
            default: return true;
        }
    }
}

/// <summary>
/// NPC co ban: trang thai (Dung / Di tuan / Ngoi / Dang noi chuyen), vi tri, tuong tac [E] va su kien.
/// - Noi chuyen: quay mat ve Player, mo DialogueUI voi bo thoai hop trang thai nhiem vu,
///   bao QuestManager muc tieu Talk (targetId = npcId), tang vat pham khi noi xong.
/// - Animator (khong bat buoc): dung tham so "Speed" (0 dung, 0.5 di bo) va state
///   "Base Layer.SitCrossLegged" giong PlayerAnimator; khong co Animator thi NPC dung tinh.
/// - Su kien: NPCController.AnyTalkStarted / AnyTalkFinished va UnityEvent tren tung NPC.
/// </summary>
[DisallowMultipleComponent]
[SelectionBase] // bam vao hinh NPC trong Scene view se chon object goc, tranh keo nham object con (hinh lech khoi tam xoay)
public partial class NPCController : MonoBehaviour
{
    private static readonly List<NPCController> All = new List<NPCController>();
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int SitState = Animator.StringToHash("Base Layer.SitCrossLegged");
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");

    /// <summary>Phat ra khi bat dau noi chuyen voi bat ky NPC nao.</summary>
    public static event Action<NPCController> AnyTalkStarted;

    /// <summary>Phat ra khi noi chuyen xong (kem chi so lua chon, -1 neu khong co).</summary>
    public static event Action<NPCController, int> AnyTalkFinished;

    [Header("Dinh danh")]
    [Tooltip("Trung voi targetId cua muc tieu Talk trong QuestData, vd: nguoi_ban_hoa, ong_do, ba")]
    [SerializeField] private string npcId = "npc";
    [SerializeField] private string displayName = "Người dân";
    [SerializeField] private string actionVerb = "Nói chuyện với";
    [SerializeField, Min(0.5f)] private float interactDistance = 2.8f;
    [Tooltip("Tat = khong hien [E], khong noi chuyen duoc (vd nguoi di cho chi di dao cho dong vui)")]
    [SerializeField] private bool talkable = true;

    [Header("Trang thai")]
    [SerializeField] private NpcState defaultState = NpcState.Idle;
    [Tooltip("Diem di tuan (theo thu tu, lap vong). It nhat 2 diem moi di tuan.")]
    [SerializeField] private List<Transform> patrolPoints = new List<Transform>();
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.3f;
    [SerializeField, Min(0f)] private float waitAtPoint = 2.5f;
    [Tooltip("Chi dung lai o cac diem nay (vd truoc gian hang); diem khac chi la cho re tren duong. De trong = dung o moi diem.")]
    [SerializeField] private List<Transform> patrolStops = new List<Transform>();
    [SerializeField, Min(30f)] private float turnSpeed = 360f;

    [Header("Dong tac (Animator rieng, khong bat buoc)")]
    [Tooltip("Ten state trong Animator, vd Waving, PickUp. Dang dung Idle se thinh thoang lam ngau nhien mot dong tac.")]
    [SerializeField] private List<string> idleGestures = new List<string>();
    [SerializeField] private Vector2 gestureInterval = new Vector2(6f, 12f);
    [Tooltip("State phat khi noi chuyen voi Player, vd Talking. De trong = dung Idle.")]
    [SerializeField] private string talkAnimation = "";
    [Tooltip("Thoi diem bat dau Idle (tinh theo so vong clip, vd 1.5 = giua vong thu hai). < 0 = tu dau. " +
             "Dat khac nhau cho cac NPC dung chung animation de chung khong cu dong dong loat.")]
    [SerializeField] private float idleStartTime = -1f;
    [Tooltip("Toc do Animator (Animator.speed khong duoc luu trong scene nen dat o day).")]
    [SerializeField, Min(0.1f)] private float animationSpeed = 1f;

    [Header("Lam viec tai gian hang (khong bat buoc)")]
    [Tooltip("Cho dung khi lam viec (vd sat ban trai cay); truc Z (mui ten xanh) = huong nhin vao gian. " +
             "De trong = moi dong tac lam tai cho.")]
    [SerializeField] private Transform workSpot;
    [Tooltip("Dong tac phai ra workSpot moi lam (vd PickUp = sap lai trai cay). Dong tac khac van lam tai cho.")]
    [SerializeField] private List<string> workGestures = new List<string>();
    [Tooltip("So lan lam dong tac moi lan ra gian (ngau nhien trong khoang)")]
    [SerializeField] private Vector2Int workRepeats = new Vector2Int(1, 2);
    [SerializeField, Min(0.1f)] private float workWalkSpeed = 0.9f;


    [Header("Hoi thoai")]
    [SerializeField] private List<NpcDialogue> dialogues = new List<NpcDialogue>();
    [SerializeField] private List<GuideLine> defaultLines = new List<GuideLine>();

    [Tooltip("He so phong to tool Editor da nhan vao scale goc (de chay lai khong phong to them)")]
    [SerializeField, HideInInspector] private float sizeScale = 1f;

    [Header("Hinh dang tam (khong bat buoc)")]
    [Tooltip("Nhan mau len vat lieu de phan biet NPC dung chung model. Trang = giu nguyen.")]
    [SerializeField] private Color tint = Color.white;

    [Header("Su kien")]
    [SerializeField] private UnityEvent onTalkStarted = new UnityEvent();
    [SerializeField] private UnityEvent<int> onTalkFinished = new UnityEvent<int>();

    private Animator animator;
    private Transform player;
    private NpcState state;
    private NpcState stateBeforeTalk;
    private int patrolIndex;
    private float waitUntil;
    private Quaternion homeRotation;
    private NpcDialogue activeDialogue;
    private float nextGestureAt;
    private AnimatorUpdateMode normalUpdateMode;

    private enum WorkPhase { None, GoingOut, Working, GoingBack }
    private WorkPhase workPhase;
    private Vector3 homePosition;
    private string workGesture;
    private int workLeft;
    private float workCheckAfter;

    public string NpcId => npcId;
    public string DisplayName => displayName;
    public NpcState State => state;
    public NpcState DefaultState => defaultState;
    public float SizeScale { get => sizeScale; set => sizeScale = value; }

    // ------------------------------------------------------------------ cau hinh (dung tu Editor / code)

    public void Configure(string id, string npcName, NpcState startState, Color tintColor)
    {
        npcId = id;
        displayName = npcName;
        defaultState = startState;
        tint = tintColor;
    }

    public void SetInteraction(float distance, string verb = "Nói chuyện với")
    {
        interactDistance = Mathf.Max(0.5f, distance);
        actionVerb = verb;
    }

    /// <summary>Dat diem di tuan (it nhat 2 diem moi di tuan), toc do va thoi gian dung o moi diem.</summary>
    public void SetPatrol(List<Transform> points, float speed, float wait, IEnumerable<Transform> stops = null)
    {
        patrolStops = stops != null ? new List<Transform>(stops) : new List<Transform>();
        patrolPoints = new List<Transform>(points);
        walkSpeed = Mathf.Max(0.1f, speed);
        waitAtPoint = Mathf.Max(0f, wait);
    }

    public bool Talkable => talkable;

    public void SetTalkable(bool value) => talkable = value;

    public void SetDefaultLines(params GuideLine[] lines) => defaultLines = new List<GuideLine>(lines);

    /// <summary>Dong tac luc dung (ten state trong Animator) va state khi noi chuyen.</summary>
    public void SetAnimations(IEnumerable<string> gestures, string talkState, float minInterval = 6f, float maxInterval = 12f)
    {
        idleGestures = gestures != null ? new List<string>(gestures) : new List<string>();
        talkAnimation = talkState ?? "";
        gestureInterval = new Vector2(Mathf.Max(1f, minInterval), Mathf.Max(minInterval, maxInterval));
    }

    public void SetIdleStartTime(float loops) => idleStartTime = loops;

    public void SetAnimationSpeed(float speed) => animationSpeed = Mathf.Max(0.1f, speed);

    /// <summary>Dong tac lam tai gian: NPC quay vao, buoc toi spot, lam xong quay ve cho cu va huong cu.</summary>
    public void SetWork(Transform spot, IEnumerable<string> gestures, float walk, int minRepeats = 1, int maxRepeats = 2)
    {
        workSpot = spot;
        workGestures = gestures != null ? new List<string>(gestures) : new List<string>();
        workWalkSpeed = Mathf.Max(0.1f, walk);
        workRepeats = new Vector2Int(Mathf.Max(1, minRepeats), Mathf.Max(minRepeats, maxRepeats));
    }

    public void AddDialogue(NpcDialogue dialogue) => dialogues.Add(dialogue);

    public void ClearDialogues() => dialogues.Clear();

    // ------------------------------------------------------------------ vong doi

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController == null)
        {
            // Animator mat file (vd file .controller bi xoa / tao lai): bao 1 lan, NPC dung yen thay vi bao loi moi khung hinh
            Debug.LogWarning("[NPC] " + name + ": Animator chua gan Controller -> chay lai Tools > TetIsHome > NPC de gan lai", this);
            animator = null;
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.speed = animationSpeed;
            normalUpdateMode = animator.updateMode;
            // Chan bam dat doc / go ghe (chi Humanoid; ong do rig tu lam la Generic thi bo qua)
            if (animator.isHuman && animator.GetComponent<GroundFootIK>() == null)
                animator.gameObject.AddComponent<GroundFootIK>();
        }

        homeRotation = transform.rotation;
        homePosition = transform.position;
        ScheduleGesture();
        ApplyTint();
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
        ClearPrompt();
    }

    private void Start()
    {
        SetState(defaultState);
        if (idleStartTime >= 0f && animator != null && animator.HasState(0, IdleState))
            animator.Play(IdleState, 0, idleStartTime);
    }

    private void Update()
    {
        if (UpdateNightSchedule())
            return; // ban dem: dang o nha (NPCController.Night.cs)

        switch (state)
        {
            case NpcState.Idle:
                if (workPhase != WorkPhase.None)
                    UpdateWork();
                else
                    UpdateGestures();
                break;
            case NpcState.Patrol:
                if (followLeader != null)
                    UpdateFollow(); // di theo nguoi lon (NPCController.Follow.cs)
                else if (walkMap != null)
                    UpdateWander(); // di dao ngau nhien tren duong (NPCController.Wander.cs)
                else
                    UpdatePatrol();
                break;
            case NpcState.Talking:
                FacePlayer();
                break;
        }

        UpdateInteraction();
    }

    // ------------------------------------------------------------------ trang thai / vi tri

    public void SetState(NpcState next)
    {
        if (next == NpcState.Patrol && patrolPoints.Count < 2 && walkMap == null && followLeader == null)
            next = NpcState.Idle;

        state = next;
        if (animator == null)
            return;

        switch (next)
        {
            case NpcState.Sitting:
                if (animator.HasState(0, SitState))
                    animator.CrossFadeInFixedTime(SitState, 0.4f);
                animator.SetFloat(SpeedParam, 0f);
                break;
            default:
                if (animator.HasState(0, IdleState) && !IsInState(IdleState))
                    animator.CrossFadeInFixedTime(IdleState, 0.3f);
                animator.SetFloat(SpeedParam, 0f);
                break;
        }
    }

    /// <summary>Dua NPC toi vi tri moi (vd doi cho theo ngay / su kien) va dung yen o do.</summary>
    public void MoveTo(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
        homeRotation = rotation;
        homePosition = position;
        workPhase = WorkPhase.None;
    }

    private void UpdatePatrol()
    {
        if (patrolPoints.Count < 2)
            return;

        Transform target = patrolPoints[patrolIndex];
        if (target == null)
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
            return;
        }

        if (Time.time < waitUntil)
        {
            SetSpeedParam(0f);
            // Dung xem hang: quay theo huong cua diem vua toi (vd mat vao gian hang)
            var stop = patrolPoints[(patrolIndex - 1 + patrolPoints.Count) % patrolPoints.Count];
            if (stop != null)
            {
                Vector3 look = stop.forward;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look),
                        turnSpeed * 0.5f * Time.deltaTime);
            }
            return;
        }

        Vector3 delta = target.position - transform.position;
        delta.y = 0f;

        if (delta.magnitude < 0.2f)
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
            if (patrolStops.Count == 0 || patrolStops.Contains(target))
            {
                // Dung lau ngan khac nhau moi lan cho tu nhien
                waitUntil = Time.time + waitAtPoint * UnityEngine.Random.Range(0.7f, 1.3f);
                SetSpeedParam(0f);
            }
            return; // diem re: di tiep sang diem sau ngay
        }

        Vector3 dir = delta.normalized;
        float step = Mathf.Min(walkSpeed * Time.deltaTime, delta.magnitude);
        Vector3 next = transform.position + dir * step;
        // Bam theo do cao cac diem (diem dat sat mat dat), tranh troi / lun khi dat doc
        next.y = Mathf.MoveTowards(transform.position.y, target.position.y,
            Mathf.Abs(target.position.y - transform.position.y) * step / Mathf.Max(0.01f, delta.magnitude));
        // Dat go ghe giua hai diem: bam theo mat dat that duoi chan
        next.y = SnapToGround(next, next.y);
        transform.position = next;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir),
            turnSpeed * Time.deltaTime);
        SetSpeedParam(0.5f);
    }

    private void FacePlayer()
    {
        if (player == null || stateBeforeTalk == NpcState.Sitting)
            return;

        Vector3 look = player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f)
            return;

        // Hoi thoai lam dung thoi gian (timeScale = 0) nen xoay theo thoi gian thuc
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look),
            turnSpeed * Time.unscaledDeltaTime);
    }

    private static readonly RaycastHit[] GroundHits = new RaycastHit[12];

    /// <summary>
    /// Do cao mat dat that duoi vi tri (bo qua NPC / Player va collider trigger). Chi tim trong khoang
    /// +-0.6 m quanh do cao du kien de khong nhay len mai che / ban hang. Khong thay thi giu nguyen.
    /// </summary>
    private float SnapToGround(Vector3 position, float expectedY)
    {
        const float range = 0.6f;
        Vector3 origin = new Vector3(position.x, expectedY + range, position.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, range * 2f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = expectedY;
        for (int i = 0; i < count; i++)
        {
            var hit = GroundHits[i];
            if (hit.distance >= best || hit.collider.transform.IsChildOf(transform) ||
                hit.collider.GetComponentInParent<NPCController>() != null ||
                hit.collider.GetComponentInParent<CharacterController>() != null)
                continue;
            best = hit.distance;
            y = hit.point.y;
        }
        return y;
    }

    private void SetSpeedParam(float value)
    {
        if (animator != null && HasParameter(SpeedParam))
            animator.SetFloat(SpeedParam, value, 0.15f, Time.deltaTime);
    }

    private bool HasParameter(int hash)
    {
        foreach (var p in animator.parameters)
            if (p.nameHash == hash)
                return true;
        return false;
    }

    // ------------------------------------------------------------------ dong tac

    private void ScheduleGesture()
    {
        nextGestureAt = Time.time + UnityEngine.Random.Range(gestureInterval.x, gestureInterval.y);
    }

    /// <summary>Dang dung Idle: den hen thi lam ngau nhien mot dong tac; Animator tu quay ve Idle khi xong.</summary>
    private void UpdateGestures()
    {
        if (animator == null || idleGestures.Count == 0 || Time.time < nextGestureAt)
            return;

        ScheduleGesture();
        if (!IsInState(IdleState) || animator.IsInTransition(0))
            return;

        string gesture = idleGestures[UnityEngine.Random.Range(0, idleGestures.Count)];
        if (workSpot != null && workGestures.Contains(gesture))
        {
            // Lam viec voi gian hang: quay vao va buoc toi gian truoc, khong lam dong tac khi dang quay lung lai
            workGesture = gesture;
            workPhase = WorkPhase.GoingOut;
            return;
        }

        PlayState(gesture, 0.25f);
    }

    // ------------------------------------------------------------------ lam viec tai gian hang

    private void UpdateWork()
    {
        switch (workPhase)
        {
            case WorkPhase.GoingOut:
                if (workSpot == null)
                    workPhase = WorkPhase.GoingBack;
                else if (WalkTo(workSpot.position, workSpot.forward))
                {
                    workLeft = UnityEngine.Random.Range(workRepeats.x, workRepeats.y + 1);
                    PlayWorkGesture();
                }
                break;

            case WorkPhase.Working:
                StopWalkAnimation(); // giu Speed = 0, khong thi xong dong tac Animator lai chuyen sang Walk (di tai cho)
                // Cho dong tac chay xong (Animator tu ve Idle) roi moi lam tiep / quay ve
                if (Time.time < workCheckAfter || !IsInState(IdleState) || animator.IsInTransition(0))
                    break;
                if (--workLeft > 0)
                    PlayWorkGesture();
                else
                    workPhase = WorkPhase.GoingBack;
                break;

            case WorkPhase.GoingBack:
                if (WalkTo(homePosition, homeRotation * Vector3.forward))
                {
                    workPhase = WorkPhase.None;
                    ScheduleGesture();
                }
                break;
        }
    }

    private void PlayWorkGesture()
    {
        if (PlayState(workGesture, 0.25f))
        {
            workPhase = WorkPhase.Working;
            workCheckAfter = Time.time + 0.6f;
        }
        else
        {
            workPhase = WorkPhase.GoingBack;
        }
    }

    /// <summary>
    /// Quay mat roi buoc toi target, toi noi thi quay theo faceDir. True khi da dung dung cho va dung huong.
    /// Xoay va di deu bat Walk (buoc chan) de khong bi truot / xoay tron tren mot cho.
    /// </summary>
    private bool WalkTo(Vector3 target, Vector3 faceDir)
    {
        float turn = turnSpeed * 0.5f * Time.deltaTime;
        Vector3 delta = target - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;

        if (distance > 0.05f)
        {
            Quaternion want = Quaternion.LookRotation(delta);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turn);
            // Chi buoc toi khi da gan quay xong, tranh di ngang / di lui
            if (Quaternion.Angle(transform.rotation, want) < 30f)
            {
                float step = Mathf.Min(workWalkSpeed * Time.deltaTime, distance);
                Vector3 next = transform.position + delta / distance * step;
                next.y = Mathf.Lerp(transform.position.y, target.y, step / distance);
                next.y = SnapToGround(next, next.y);
                transform.position = next;
            }
            SetSpeedParam(0.5f);
            return false;
        }

        transform.position = target;
        faceDir.y = 0f;
        if (faceDir.sqrMagnitude > 0.001f)
        {
            Quaternion face = Quaternion.LookRotation(faceDir);
            float angle = Quaternion.Angle(transform.rotation, face);
            if (angle > 2f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turn);
                SetSpeedParam(angle > 25f ? 0.5f : 0f);
                return false;
            }
            transform.rotation = face;
        }

        // Dat Speed = 0 ngay (khong giam tu tu): con > 0.1 thi Animator van o / quay lai Walk
        StopWalkAnimation();
        return true;
    }

    private void StopWalkAnimation()
    {
        if (animator != null && HasParameter(SpeedParam))
            animator.SetFloat(SpeedParam, 0f);
    }

    private bool PlayState(string stateName, float fade)
    {
        if (animator == null || string.IsNullOrEmpty(stateName))
            return false;

        int hash = Animator.StringToHash("Base Layer." + stateName);
        if (!animator.HasState(0, hash))
            return false;

        animator.CrossFadeInFixedTime(hash, fade);
        return true;
    }

    private void BeginTalkAnimation()
    {
        if (animator == null)
            return;

        // Hoi thoai dung thoi gian (timeScale = 0): cho Animator chay theo thoi gian thuc
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        bool played = PlayState(talkAnimation, 0.25f);
        // Dang ngoi ma khong co dong tac noi: giu nguyen tu the ngoi, khong dung day ve Idle
        if (!played && stateBeforeTalk != NpcState.Sitting)
            PlayState("Idle", 0.25f);
    }

    private void EndTalkAnimation()
    {
        if (animator == null)
            return;

        animator.updateMode = normalUpdateMode;
        if (!string.IsNullOrEmpty(talkAnimation))
        {
            // NPC ngoi co state SitCrossLegged thi ngoi lai; NPC ngoi lien ban ghe (ong do) dung Idle = ngoi viet
            if (stateBeforeTalk == NpcState.Sitting && animator.HasState(0, SitState))
                animator.CrossFadeInFixedTime(SitState, 0.3f);
            else
                PlayState("Idle", 0.3f);
        }
        ScheduleGesture();
    }

    private bool IsInState(int hash)
    {
        return animator != null && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == hash;
    }

    // ------------------------------------------------------------------ tuong tac

    private void UpdateInteraction()
    {
        if (player == null)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement == null)
                return;
            player = movement.transform;
        }

        if (!talkable || state == NpcState.Talking || UIState.BlocksGameplayInput || Nearest(player.position) != this)
        {
            ClearPrompt();
            return;
        }

        GuideHUD.Instance.SetPrompt(this,
            "<color=" + GuideHUD.KeyColor + ">[E]</color>  " + actionVerb + " " + displayName);

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
            (gamepad != null && gamepad.buttonWest.wasPressedThisFrame))
        {
            Talk();
        }
    }

    /// <summary>Bat dau noi chuyen (goi tu phim E hoac tu code / su kien).</summary>
    public void Talk()
    {
        if (state == NpcState.Talking)
            return;

        // Chon bo thoai theo trang thai nhiem vu TRUOC khi bao Talk (bao Talk co the doi trang thai)
        activeDialogue = PickDialogue();
        var lines = activeDialogue != null && activeDialogue.lines.Count > 0 ? activeDialogue.lines : defaultLines;
        var choices = activeDialogue?.choices;
        // Khong co lua chon nao khac: moi nguoi choi giup NPC (+2 Niem Tin, moi NPC 1 lan),
        // cau giup hop voi viec NPC dang noi (NpcHelpOffers.TaskOffers) hoac cau chung khi noi chuyen phiem
        if (choices == null || choices.Count == 0)
            choices = NpcHelpOffers.ChoicesFor(npcId, displayName, activeDialogue);
        // Preserve the flower vendor's existing help offer alongside the new purchase choices.
        else if (npcId == "nguoi_ban_hoa" && activeDialogue.questId == QuestManager.FlowerQuestId &&
                 activeDialogue.condition == NpcQuestCondition.Active)
        {
            var help = NpcHelpOffers.ChoicesFor(npcId, displayName, activeDialogue); // cau giup theo viec: tuoi dao
            if (help != null)
            {
                choices = new List<DialogueChoice>(choices);
                choices.AddRange(help);
            }
        }

        var luckyMoney = GetComponent<LuckyMoneyRecipient>();
        if (luckyMoney != null)
            choices = luckyMoney.AppendChoices(choices);

        // Ong do: them "Con xin tu tay viet" (model cham chu, Calligraphy/CalligraphyJudge)
        choices = CalligraphyJudge.AppendChoice(npcId, choices);

        // Bao Talk truoc de lua chon trong hoi thoai (su kien Custom) tinh dung thu tu muc tieu
        QuestManager.Instance.Report(ObjectiveType.Talk, npcId);

        stateBeforeTalk = state;
        // Dang lam viec o gian ma bi goi: noi xong thi di ve cho cu
        if (workPhase != WorkPhase.None)
            workPhase = WorkPhase.GoingBack;
        if (!DialogueUI.Play(lines, choices, OnDialogueFinished))
        {
            // Khong mo duoc hop thoai (vd chua co cau thoai): van tinh la da noi chuyen
            FinishTalk(-1);
            return;
        }

        state = NpcState.Talking;
        SetSpeedParam(0f);
        BeginTalkAnimation();
        ClearPrompt();
        onTalkStarted.Invoke();
        AnyTalkStarted?.Invoke(this);
    }

    private void OnDialogueFinished(int choice)
    {
        state = stateBeforeTalk;
        EndTalkAnimation();
        if (state != NpcState.Sitting && state != NpcState.Patrol)
            transform.rotation = Quaternion.Slerp(transform.rotation, homeRotation, 0.35f);

        FinishTalk(choice);
    }

    private void FinishTalk(int choice)
    {
        GiveItems(activeDialogue);
        activeDialogue = null;
        onTalkFinished.Invoke(choice);
        AnyTalkFinished?.Invoke(this, choice);
    }

    private NpcDialogue PickDialogue()
    {
        // Nhiem vu phu dang can dua / nhan do voi NPC nay: noi truoc (SideQuests, viet trong code)
        var sideNow = SideQuests.Pick(npcId, true);
        if (sideNow != null)
            return sideNow;

        // Doan cot truyen chua xem (gap ba, chuyen cay da, nguoi ban cu, tre em...)
        var story = StoryDialogues.Pick(npcId);
        if (story != null)
            return story;

        // Nhieu viec cung dang lam: noi viec cua HOM NAY truoc (quest mo muon nhat),
        // vd sang 29 Tet ma viec 28 chua xong thi ba van dan goi banh, khong chi noi mai chuyen chuot.
        NpcDialogue match = null;
        NpcDialogue firstAny = null;
        int matchDay = -1;
        var olderTasks = new List<QuestData>();
        foreach (var dialogue in dialogues)
        {
            if (dialogue == null || !dialogue.Matches())
                continue;
            firstAny ??= dialogue;
            if (!IsActiveTask(dialogue))
                continue;

            var quest = QuestDatabase.Get(dialogue.questId);
            int day = quest != null ? quest.availableFromDay : 0;
            if (match == null || day > matchDay)
            {
                if (match != null) olderTasks.Add(QuestDatabase.Get(match.questId));
                match = dialogue;
                matchDay = day;
            }
            else if (quest != null && !olderTasks.Contains(quest))
            {
                olderTasks.Add(quest);
            }
        }
        match ??= firstAny;
        // Chi nhac viec mo tu ngay truoc (viec cung ngay thi de lan noi sau)
        olderTasks.RemoveAll(q => q == null || q.availableFromDay >= matchDay);

        // Viec chinh co loi dan theo tung buoc (vd: ba dan mua / so che nguyen lieu goi banh)
        var stepLine = SideQuests.Override(npcId, match);
        if (stepLine != null || (match != null && IsActiveTask(match)))
            return WithLeftoverReminder(stepLine ?? match, olderTasks);

        // Khong co viec chinh nao dang nho: nhac nhiem vu phu (neu co)
        bool mainQuestLine = match != null && !string.IsNullOrEmpty(match.questId) &&
                             match.condition == NpcQuestCondition.Active;
        if (!mainQuestLine)
        {
            var sideReminder = SideQuests.Pick(npcId, false);
            if (sideReminder != null)
                return sideReminder;
        }

        return match;
    }

    private static bool IsActiveTask(NpcDialogue dialogue) =>
        dialogue != null && !string.IsNullOrEmpty(dialogue.questId) && dialogue.condition == NpcQuestCondition.Active;

    /// <summary>
    /// Viec hom truoc chua xong ma chinh NPC nay giao (giverName = ten NPC): nhac them mot cau cuoi.
    /// Tra ve ban sao, khong sua bo thoai goc trong Scene.
    /// </summary>
    private NpcDialogue WithLeftoverReminder(NpcDialogue dialogue, List<QuestData> olderTasks)
    {
        var mine = olderTasks.FindAll(q => q != null && q.giverName == displayName);
        if (mine.Count == 0)
            return dialogue;

        var names = new List<string>();
        foreach (var quest in mine)
            names.Add("\"" + quest.Title + "\"");
        var copy = new NpcDialogue
        {
            questId = dialogue.questId,
            condition = dialogue.condition,
            lines = new List<GuideLine>(dialogue.lines),
            choices = dialogue.choices,
            giveItems = dialogue.giveItems
        };
        copy.lines.Add(new GuideLine(displayName,
            "À, còn việc " + string.Join(" với ", names) + " hôm trước nữa, con nhớ làm nốt nhé.", 4f));
        return copy;
    }

    /// <summary>Tang phan con thieu (noi lai khong nhan them).</summary>
    private static void GiveItems(NpcDialogue dialogue)
    {
        if (dialogue == null)
            return;

        var inventory = InventoryManager.Instance;
        foreach (var reward in dialogue.giveItems)
        {
            if (reward == null || string.IsNullOrEmpty(reward.itemId))
                continue;

            int missing = reward.amount - inventory.Count(reward.itemId);
            if (missing > 0)
                inventory.Add(reward.itemId, missing); // tui do tu luu khi thay doi
        }
    }

    private void ClearPrompt()
    {
        var hud = FindFirstObjectByType<GuideHUD>();
        if (hud != null)
            hud.ClearPrompt(this);
    }

    private static NPCController Nearest(Vector3 position)
    {
        NPCController best = null;
        float bestDistance = float.MaxValue;

        foreach (var npc in All)
        {
            if (!npc.talkable || npc.goneHome)
                continue; // nguoi di ngang / nguoi da ve nha khong chan [E] cua nguoi ban hang dung gan
            Vector3 delta = npc.transform.position - position;
            delta.y = 0f;
            float distance = delta.magnitude;

            if (distance <= npc.interactDistance && distance < bestDistance)
            {
                best = npc;
                bestDistance = distance;
            }
        }

        return best;
    }

    // ------------------------------------------------------------------ hinh dang tam

    /// <summary>Nhan mau len moi Renderer (MaterialPropertyBlock, khong tao vat lieu moi).</summary>
    private void ApplyTint()
    {
        if (tint == Color.white)
            return;

        var block = new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<Renderer>())
        {
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                var material = renderer.sharedMaterials[i];
                if (material == null)
                    continue;

                renderer.GetPropertyBlock(block, i);
                if (material.HasProperty("_BaseColor"))
                    block.SetColor("_BaseColor", material.GetColor("_BaseColor") * tint);
                if (material.HasProperty("_Color"))
                    block.SetColor("_Color", material.GetColor("_Color") * tint);
                renderer.SetPropertyBlock(block, i);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 1f);
        Gizmos.DrawWireSphere(transform.position, interactDistance);

        if (workSpot != null)
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 1f);
            Gizmos.DrawLine(transform.position, workSpot.position);
            Gizmos.DrawWireSphere(workSpot.position, 0.15f);
            Gizmos.DrawRay(workSpot.position + Vector3.up * 0.05f, workSpot.forward * 0.6f);
        }

        Gizmos.color = new Color(1f, 0.8f, 0.3f, 1f);
        for (int i = 0; i < patrolPoints.Count; i++)
        {
            var a = patrolPoints[i];
            var b = patrolPoints[(i + 1) % patrolPoints.Count];
            if (a != null && b != null)
                Gizmos.DrawLine(a.position, b.position);
        }
    }
}
