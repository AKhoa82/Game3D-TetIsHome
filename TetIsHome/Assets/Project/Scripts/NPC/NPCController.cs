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
public class NPCController : MonoBehaviour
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


    [Header("Hoi thoai")]
    [SerializeField] private List<NpcDialogue> dialogues = new List<NpcDialogue>();
    [SerializeField] private List<GuideLine> defaultLines = new List<GuideLine>();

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

    public string NpcId => npcId;
    public string DisplayName => displayName;
    public NpcState State => state;
    public NpcState DefaultState => defaultState;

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
        }

        homeRotation = transform.rotation;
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
        switch (state)
        {
            case NpcState.Idle:
                UpdateGestures();
                break;
            case NpcState.Patrol:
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
        if (next == NpcState.Patrol && patrolPoints.Count < 2)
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
        PlayState(gesture, 0.25f);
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

        if (state == NpcState.Talking || UIState.BlocksGameplayInput || Nearest(player.position) != this)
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

        // Bao Talk truoc de lua chon trong hoi thoai (su kien Custom) tinh dung thu tu muc tieu
        QuestManager.Instance.Report(ObjectiveType.Talk, npcId);

        stateBeforeTalk = state;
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
        foreach (var dialogue in dialogues)
        {
            if (dialogue != null && dialogue.Matches())
                return dialogue;
        }

        return null;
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
