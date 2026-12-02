
using UnityEngine;
public class DoorInteraction : Interactable
{
    [Header("Door Settings")]
    [SerializeField] private Transform doorPivot;
    [SerializeField] private float openAngle = 90f;
    [SerializeField, Min(0f)] private float rotationSpeed = 180f;

    private bool isOpen;
    private Quaternion closedRotation;
    private Quaternion openRotation;

    private void Awake()
    {
        if (doorPivot == null)
        {
            doorPivot = transform;
        }

        closedRotation = doorPivot.localRotation;

        openRotation = closedRotation *
            Quaternion.Euler(0f, openAngle, 0f);
    }

    private void Update()
    {
        Quaternion targetRotation = isOpen
            ? openRotation
            : closedRotation;

        doorPivot.localRotation =
            Quaternion.RotateTowards(
                doorPivot.localRotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
    }

    public override string GetPrompt()
    {
        return isOpen ? "Đóng cửa" : "Mở cửa";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null)
            return;

        isOpen = !isOpen;
    }
}
