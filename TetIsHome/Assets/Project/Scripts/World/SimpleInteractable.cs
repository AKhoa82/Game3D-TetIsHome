using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Vat / NPC don gian bam E de tuong tac: noi vai cau thoai, nhat vat pham, thuong tien.
/// NPC (khong bien mat khi tuong tac) mo hop hoi thoai DialogueUI, co the kem lua chon;
/// vat pham nhat duoc chi hien phu de GuideHUD.
/// Khi nhieu vat cung trong tam, chi vat gan nhat nhan phim E.
/// </summary>
public class SimpleInteractable : MonoBehaviour
{
    public static event Action<SimpleInteractable> AnyInteracted;

    private static readonly List<SimpleInteractable> All = new List<SimpleInteractable>();

    [Header("Hien thi")]
    [SerializeField] private string displayName = "Bác Tư";
    [Tooltip("Dong tu tren goi y, vd: 'Nói chuyện với', 'Nhặt'")]
    [SerializeField] private string actionVerb = "Nói chuyện với";
    [SerializeField] private float interactDistance = 2.6f;

    [Header("Noi dung")]
    [SerializeField] private List<GuideLine> lines = new List<GuideLine>();
    [Tooltip("Thoai khi tuong tac lan sau (de trong = lap lai 'lines')")]
    [SerializeField] private List<GuideLine> repeatLines = new List<GuideLine>();
    [Tooltip("Muc tieu moi sau lan tuong tac dau tien (de trong = giu nguyen)")]
    [SerializeField] private string objectiveAfter = "";
    [Tooltip("NPC: hien thoai trong hop hoi thoai (tat = phu de GuideHUD). Vat pham bien mat luon dung phu de.")]
    [SerializeField] private bool useDialogueBox = true;
    [Tooltip("Lua chon sau cau thoai cuoi cua lan noi chuyen dau tien (toi da 4)")]
    [SerializeField] private List<DialogueChoice> choices = new List<DialogueChoice>();

    [Header("Vat pham")]
    [SerializeField] private bool destroyOnInteract;
    [SerializeField] private int coinReward;

    [Header("Hieu ung")]
    [SerializeField] private bool facePlayer = true;
    [Tooltip("Xoay vong (do/giay) de vat pham noi bat; 0 = dung yen")]
    [SerializeField] private float spinSpeed;
    [SerializeField] private float bobHeight;

    [Header("Su kien")]
    [SerializeField] private UnityEvent onInteracted = new UnityEvent();

    private Transform player;
    private bool used;
    private Vector3 basePosition;

    public string DisplayName => displayName;

    public void Configure(string name, string verb, string objective, params GuideLine[] dialogue)
    {
        displayName = name;
        actionVerb = verb;
        objectiveAfter = objective;
        lines = new List<GuideLine>(dialogue);
    }

    public void ConfigureItem(int coins, float spin, float bob)
    {
        destroyOnInteract = true;
        facePlayer = false;
        coinReward = coins;
        spinSpeed = spin;
        bobHeight = bob;
    }

    public void SetRepeatLines(params GuideLine[] dialogue)
    {
        repeatLines = new List<GuideLine>(dialogue);
    }

    public void SetChoices(params DialogueChoice[] options)
    {
        choices = new List<DialogueChoice>(options);
    }

    /// <summary>Thoai hien bang hop hoi thoai (NPC) thay vi phu de.</summary>
    private bool UsesDialogueBox => useDialogueBox && !destroyOnInteract;

    private void OnEnable()
    {
        All.Add(this);
        basePosition = transform.position;
    }

    private void OnDisable()
    {
        All.Remove(this);

        if (GuideHUDExists())
            GuideHUD.Instance.ClearPrompt(this);
    }

    private void Update()
    {
        if (spinSpeed != 0f)
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (bobHeight > 0f)
            transform.position = basePosition + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * bobHeight);

        if (player == null)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement == null)
                return;
            player = movement.transform;
        }

        // Dang mo hoi thoai / tui do / tam dung: khong nhan phim E
        if (UIState.BlocksGameplayInput || Nearest(player.position) != this)
        {
            GuideHUD.Instance.ClearPrompt(this);
            return;
        }

        GuideHUD.Instance.SetPrompt(this,
            "<color=" + GuideHUD.KeyColor + ">[E]</color>  " + actionVerb + " " + displayName);

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;

        if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
            (gamepad != null && gamepad.buttonWest.wasPressedThisFrame))
        {
            Interact();
        }
    }

    public void Interact()
    {
        var hud = GuideHUD.Instance;
        var dialogue = used && repeatLines.Count > 0 ? repeatLines : lines;

        var options = !used && UsesDialogueBox ? choices : null;
        bool shownInBox = (dialogue.Count > 0 || (options != null && options.Count > 0)) &&
                          UsesDialogueBox && DialogueUI.Play(dialogue, options);

        if (!shownInBox && dialogue.Count > 0)
        {
            hud.ClearSubtitles();
            hud.PlayLines(dialogue);
        }

        if (!used)
        {
            if (coinReward != 0)
                GameSession.Instance.AddCoins(coinReward);

            if (!string.IsNullOrEmpty(objectiveAfter))
                hud.SetObjective(objectiveAfter);
        }

        used = true;

        if (facePlayer && player != null)
        {
            Vector3 look = player.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look);
        }

        AnyInteracted?.Invoke(this);
        onInteracted.Invoke();

        if (destroyOnInteract)
        {
            hud.ClearPrompt(this);
            Destroy(gameObject);
        }
    }

    private static SimpleInteractable Nearest(Vector3 position)
    {
        SimpleInteractable best = null;
        float bestDistance = float.MaxValue;

        foreach (var item in All)
        {
            Vector3 delta = item.transform.position - position;
            delta.y = 0f;
            float distance = delta.magnitude;

            if (distance <= item.interactDistance && distance < bestDistance)
            {
                best = item;
                bestDistance = distance;
            }
        }

        return best;
    }

    // Tranh tao GuideHUD moi khi scene dang huy
    private static bool GuideHUDExists()
    {
        return FindFirstObjectByType<GuideHUD>() != null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.4f, 1f);
        Gizmos.DrawWireSphere(transform.position, interactDistance);
    }
}
