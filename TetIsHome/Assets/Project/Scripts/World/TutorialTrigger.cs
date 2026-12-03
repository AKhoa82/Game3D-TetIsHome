using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Khi Player di vao vung: hien goi y dieu khien. Goi y tu an khi Player
/// lam dung thao tac (hoac di qua xa ma khong lam). Moi trigger chi chay mot lan.
/// </summary>
public class TutorialTrigger : GuideZone
{
    public enum TutorialAction
    {
        None,       // Chi hien thong bao trong vai giay
        Move,
        Look,
        Sprint,
        Jump,
        Interact,
        ToggleView
    }

    private enum State { Waiting, Active, Done }

    [Header("Tutorial")]
    [SerializeField] private TutorialAction action = TutorialAction.Move;
    [Tooltip("Ho tro rich text, vd: <color=#FFD86B>[Shift]</color> Giu de chay")]
    [SerializeField, TextArea(1, 3)] private string hintText = "";
    [Tooltip("Move / Sprint: so giay phai giu thao tac")]
    [SerializeField] private float requiredSeconds = 1.2f;
    [Tooltip("Look: tong do dich chuyen chuot can dat (pixel)")]
    [SerializeField] private float requiredLookAmount = 350f;
    [Tooltip("None: so giay hien thong bao")]
    [SerializeField] private float noneDisplaySeconds = 4f;
    [Tooltip("Di xa trigger hon khoang nay ma chua lam thi tu bo qua")]
    [SerializeField] private float abandonDistance = 45f;

    [Header("Chuoi tutorial")]
    [Tooltip("Chi kich hoat sau khi trigger nay hoan thanh (de trong = khong can)")]
    [SerializeField] private TutorialTrigger requires;
    [Tooltip("Muc tieu moi sau khi hoan thanh (de trong = giu nguyen)")]
    [SerializeField] private string objectiveOnComplete = "";

    // Tutorial dang chiem o goi y tren HUD (tranh hai tutorial ghi de nhau)
    private static TutorialTrigger hintOwner;

    private State state = State.Waiting;
    private float progress;
    private bool interacted;

    public bool IsDone => state == State.Done;

    public void Configure(TutorialAction tutorialAction, string hint, TutorialTrigger required = null)
    {
        action = tutorialAction;
        hintText = hint;
        requires = required;
    }

    private void OnEnable()
    {
        SimpleInteractable.AnyInteracted += HandleInteracted;
    }

    private void OnDisable()
    {
        SimpleInteractable.AnyInteracted -= HandleInteracted;
    }

    private void HandleInteracted(SimpleInteractable _)
    {
        if (state == State.Active)
            interacted = true;
    }

    private void Update()
    {
        switch (state)
        {
            case State.Waiting:
                if ((requires == null || requires.IsDone) && PlayerInside())
                    Activate();
                break;

            case State.Active:
                if (CheckProgress())
                    Complete(true);
                else if (HorizontalDistanceToPlayer() > abandonDistance)
                    Complete(false);
                break;
        }
    }

    private void Activate()
    {
        state = State.Active;
        progress = 0f;
        interacted = false;

        if (!string.IsNullOrEmpty(hintText))
        {
            hintOwner = this;
            GuideHUD.Instance.ShowHint(hintText);
        }
    }

    private void Complete(bool success)
    {
        state = State.Done;

        if (hintOwner == this)
        {
            hintOwner = null;

            if (success)
                GuideHUD.Instance.CompleteHint();
            else
                GuideHUD.Instance.HideHint();
        }

        if (!string.IsNullOrEmpty(objectiveOnComplete))
            GuideHUD.Instance.SetObjective(objectiveOnComplete);
    }

    private bool CheckProgress()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad gamepad = Gamepad.current;

        switch (action)
        {
            case TutorialAction.None:
                progress += Time.deltaTime;
                return progress >= noneDisplaySeconds;

            case TutorialAction.Move:
                if (IsMoving(keyboard, gamepad))
                    progress += Time.deltaTime;
                return progress >= requiredSeconds;

            case TutorialAction.Look:
                if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
                    progress += mouse.delta.ReadValue().magnitude;
                if (gamepad != null)
                    progress += gamepad.rightStick.ReadValue().magnitude * 600f * Time.deltaTime;
                return progress >= requiredLookAmount;

            case TutorialAction.Sprint:
                bool sprint = (keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
                              || (gamepad != null && gamepad.leftStickButton.isPressed);
                if (sprint && IsMoving(keyboard, gamepad))
                    progress += Time.deltaTime;
                return progress >= requiredSeconds;

            case TutorialAction.Jump:
                return (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                       || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

            case TutorialAction.Interact:
                return interacted;

            case TutorialAction.ToggleView:
                return keyboard != null && keyboard.vKey.wasPressedThisFrame;
        }

        return true;
    }

    private static bool IsMoving(Keyboard keyboard, Gamepad gamepad)
    {
        if (keyboard != null &&
            (keyboard.wKey.isPressed || keyboard.aKey.isPressed || keyboard.sKey.isPressed || keyboard.dKey.isPressed ||
             keyboard.upArrowKey.isPressed || keyboard.downArrowKey.isPressed ||
             keyboard.leftArrowKey.isPressed || keyboard.rightArrowKey.isPressed))
            return true;

        return gamepad != null && gamepad.leftStick.ReadValue().sqrMagnitude > 0.04f;
    }

    protected override Color GizmoColor => new Color(0.3f, 0.75f, 1f, 0.2f);
}
