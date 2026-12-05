using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Places the player at a mat seat and plays the cross-legged Humanoid pose.</summary>
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(CharacterController))]
public class PlayerSeating : MonoBehaviour
{
    private static readonly int SitState = Animator.StringToHash("Base Layer.SitCrossLegged");
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");

    private PlayerMovement movement;
    private PlayerCombat combat;
    private CharacterController controller;
    private Animator animator;
    private WovenMatSeat currentSeat;
    private bool combatWasEnabled;
    private int lastSeatChangeFrame = -1;
    private Coroutine sitTransition;
    private Coroutine standTransition;
    private float seatSurfaceY;
    private float footIKWeight;

    public bool IsSitting => currentSeat != null;
    public float FootIKWeight => footIKWeight;
    public float SeatSurfaceY => seatSurfaceY;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            var footIK = animator.GetComponent<SeatedFootIK>();
            if (footIK == null)
                footIK = animator.gameObject.AddComponent<SeatedFootIK>();
            footIK.Initialize(this);
        }
    }

    private void Update()
    {
        // G works even if the seated player is not looking at the mat.
        if (IsSitting && lastSeatChangeFrame != Time.frameCount &&
            Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            Stand();
    }

    public bool TrySit(WovenMatSeat seat, Transform anchor)
    {
        if (IsSitting || standTransition != null || lastSeatChangeFrame == Time.frameCount ||
            seat == null || anchor == null ||
            animator == null || !animator.HasState(0, SitState) ||
            (combat != null && (combat.IsDodging || combat.IsBlocking)))
            return false;

        movement.SetMovementLocked(true);
        if (combat != null)
        {
            combatWasEnabled = combat.enabled;
            combat.enabled = false;
        }

        currentSeat = seat;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        seatSurfaceY = seat.SurfaceY;
        footIKWeight = 0f;
        lastSeatChangeFrame = Time.frameCount;
        controller.enabled = false;
        animator.CrossFadeInFixedTime(SitState, .45f);
        sitTransition = StartCoroutine(MoveOntoMat(anchor));
        return true;
    }

    private IEnumerator MoveOntoMat(Transform anchor)
    {
        Vector3 fromPosition = transform.position;
        Quaternion fromRotation = transform.rotation;
        const float duration = .45f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            footIKWeight = t;
            transform.SetPositionAndRotation(
                Vector3.Lerp(fromPosition, anchor.position, t),
                Quaternion.Slerp(fromRotation, anchor.rotation, t));
            yield return null;
        }

        transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        footIKWeight = 1f;
        sitTransition = null;
    }

    public void Stand()
    {
        if (!IsSitting)
            return;

        WovenMatSeat oldSeat = currentSeat;
        currentSeat = null;
        if (!UIState.IsMenuOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        lastSeatChangeFrame = Time.frameCount;
        if (sitTransition != null)
        {
            StopCoroutine(sitTransition);
            sitTransition = null;
        }
        oldSeat.NotifyStoodUp(this);

        if (animator != null && animator.HasState(0, IdleState))
            animator.CrossFadeInFixedTime(IdleState, .35f);
        standTransition = StartCoroutine(RiseFromMat());
    }

    private IEnumerator RiseFromMat()
    {
        Vector3 fromPosition = transform.position;
        float fromIKWeight = footIKWeight;
        const float duration = .35f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            Vector3 position = fromPosition;
            position.y = Mathf.Lerp(fromPosition.y, seatSurfaceY, t);
            transform.position = position;
            footIKWeight = Mathf.Lerp(fromIKWeight, 0f, t);
            yield return null;
        }

        footIKWeight = 0f;
        controller.enabled = true;
        movement.SetMovementLocked(false);
        if (combat != null)
            combat.enabled = combatWasEnabled;
        standTransition = null;
    }

    private void OnDisable()
    {
        if (currentSeat == null && sitTransition == null && standTransition == null)
            return;
        if (sitTransition != null)
            StopCoroutine(sitTransition);
        if (standTransition != null)
            StopCoroutine(standTransition);
        if (currentSeat != null)
            currentSeat.NotifyStoodUp(this);
        currentSeat = null;
        sitTransition = null;
        standTransition = null;
        footIKWeight = 0f;
        Vector3 position = transform.position;
        position.y = Mathf.Max(position.y, seatSurfaceY);
        transform.position = position;
        if (controller != null)
            controller.enabled = true;
        if (movement != null)
            movement.SetMovementLocked(false);
        if (combat != null)
            combat.enabled = combatWasEnabled;
    }
}
