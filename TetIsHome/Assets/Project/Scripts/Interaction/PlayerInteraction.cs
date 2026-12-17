using System;
using UnityEngine;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PlayerInteraction : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private float raycastDistance = 20f;
    [SerializeField] private LayerMask raycastMask = ~0;

    [Header("Interaction UI")]
    [SerializeField] private TMP_Text interactionText;

    private Interactable currentInteractable;
    private Interactable secondaryInteractable;
    private PlayerMovement movement;
    private PlayerSeating seating;

    private void Start()
    {
        movement = GetComponent<PlayerMovement>();
        seating = GetComponent<PlayerSeating>();
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        HidePrompt();
    }

    private void Update()
    {
        if (GameSession.Instance.Health <= 0 ||
            (movement != null && !movement.isActiveAndEnabled) ||
            UIState.BlocksGameplayInput ||
            (GetComponent<PlayerWaterBucket>()?.IsPouring ?? false) ||
            (Cursor.lockState != CursorLockMode.Locked && (seating == null || !seating.IsSitting)))
        {
            currentInteractable = null;
            secondaryInteractable = null;
            HidePrompt();
            return;
        }

        DetectInteractable();

        if (currentInteractable != null && IsInteractPressed(currentInteractable.InteractionKey))
        {
            currentInteractable.Interact(gameObject);
            // Refresh immediately after a pickup or door toggle.
            DetectInteractable();
        }
        else if (secondaryInteractable != null &&
                 IsInteractPressed(secondaryInteractable.InteractionKey))
        {
            secondaryInteractable.Interact(gameObject);
            DetectInteractable();
        }
    }

    private void DetectInteractable()
    {
        currentInteractable = null;
        secondaryInteractable = null;
        HidePrompt();

        if (playerCamera == null || !playerCamera.isActiveAndEnabled)
        {
            playerCamera = Camera.main;

            if (playerCamera == null || !playerCamera.isActiveAndEnabled)
                return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        Debug.DrawRay(
            ray.origin,
            ray.direction * raycastDistance,
            Color.red
        );

        RaycastHit[] hits = Physics.RaycastAll(
            ray, raycastDistance, raycastMask, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

        foreach (RaycastHit hit in hits)
        {
            // In third person the camera ray crosses the player's body.
            if (hit.collider.transform.IsChildOf(transform))
                continue;
            // Explicit look targets use triggers without becoming physical obstacles.
            if (hit.collider.isTrigger && hit.collider.GetComponent<MatRollHandle>() == null &&
                hit.collider.GetComponent<HouseCleaningSpot>() == null &&
                hit.collider.GetComponentInParent<FirePointInteraction>() == null)
                continue;

            Vector3 playerPosition =
                transform.position + Vector3.up;

            Vector3 targetPoint = hit.point;
            Interactable interactable = ResolveInteractable(hit.collider);
            var cleaningSurface = hit.collider.GetComponent<HouseCleaningSurface>();
            if (cleaningSurface != null && cleaningSurface.TryResolve(ray, out var cleaningSpot, out var stainPoint))
            {
                interactable = cleaningSpot;
                targetPoint = stainPoint;
            }

            float distance = Vector3.Distance(
                playerPosition,
                targetPoint
            );

            if (distance > interactionDistance)
                return;

            if (interactable != null && interactable.isActiveAndEnabled &&
                !HasObstacleBetweenPlayerAndTarget(playerPosition, targetPoint, interactable))
            {
                currentInteractable = interactable;
                if (interactable is MatRollHandle rollHandle)
                {
                    secondaryInteractable = rollHandle.GetComponentInParent<WovenMatSeat>();
                }
                else if (interactable is WovenMatSeat matSeat)
                {
                    var matRollHandle = matSeat.GetComponentInChildren<MatRollHandle>(true);
                    var rollCollider = matRollHandle != null
                        ? matRollHandle.GetComponent<Collider>() : null;
                    if (matRollHandle != null && matRollHandle.isActiveAndEnabled &&
                        rollCollider != null && rollCollider.enabled)
                    {
                        currentInteractable = matRollHandle;
                        secondaryInteractable = matSeat;
                    }
                }

                ShowPrompt(currentInteractable, secondaryInteractable);
            }

            // A solid object in front must occlude everything behind it.
            return;
        }
    }

    private bool HasObstacleBetweenPlayerAndTarget(
        Vector3 origin, Vector3 targetPoint, Interactable target)
    {
        Vector3 direction = targetPoint - origin;
        float distance = direction.magnitude;
        if (distance <= 0.001f)
            return false;

        foreach (RaycastHit hit in Physics.RaycastAll(
                     origin, direction / distance, distance,
                     raycastMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) ||
                ResolveInteractable(hit.collider) == target ||
                (target is HouseCleaningSpot cleaning && hit.collider.GetComponent<HouseCleaningSurface>()?.Supports(cleaning) == true))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static Interactable ResolveInteractable(Collider collider)
    {
        IngredientSetPickup ingredientSet =
            collider.GetComponentInParent<IngredientSetPickup>();
        return IngredientSetPickup.IsKitchenSet(ingredientSet)
            ? ingredientSet : collider.GetComponentInParent<Interactable>();
    }

    private bool IsInteractPressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null)
            return false;

        return key == KeyCode.G
            ? Keyboard.current.gKey.wasPressedThisFrame
            : key == KeyCode.E
                ? Keyboard.current.eKey.wasPressedThisFrame
                : Keyboard.current.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }

    private void ShowPrompt(Interactable interactable, Interactable secondary = null)
    {
        if (interactionText != null)
        {
            interactionText.text = "[" + interactable.InteractionKey + "] " + interactable.GetPrompt();
            if (secondary != null)
                interactionText.text += "\n[" + secondary.InteractionKey + "] " + secondary.GetPrompt();
            interactionText.enabled = true;
        }
    }

    private void HidePrompt()
    {
        if (interactionText != null)
        {
            interactionText.enabled = false;
        }
    }

    private void OnDisable()
    {
        currentInteractable = null;
        secondaryInteractable = null;
        HidePrompt();
    }
}
