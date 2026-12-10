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
            (Cursor.lockState != CursorLockMode.Locked && (seating == null || !seating.IsSitting)))
        {
            currentInteractable = null;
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
    }

    private void DetectInteractable()
    {
        currentInteractable = null;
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
            ray, raycastDistance, raycastMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

        foreach (RaycastHit hit in hits)
        {
            // In third person the camera ray crosses the player's body.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            Vector3 playerPosition =
                transform.position + Vector3.up;

            float distance = Vector3.Distance(
                playerPosition,
                hit.point
            );

            if (distance > interactionDistance)
                return;

            Interactable interactable = ResolveInteractable(hit.collider);

            if (interactable != null && interactable.isActiveAndEnabled &&
                !HasObstacleBetweenPlayerAndTarget(playerPosition, hit.point, interactable))
            {
                currentInteractable = interactable;

                ShowPrompt(interactable);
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
                ResolveInteractable(hit.collider) == target)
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

    private void ShowPrompt(Interactable interactable)
    {
        if (interactionText != null)
        {
            interactionText.text = "[" + interactable.InteractionKey + "] " + interactable.GetPrompt();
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
        HidePrompt();
    }
}
