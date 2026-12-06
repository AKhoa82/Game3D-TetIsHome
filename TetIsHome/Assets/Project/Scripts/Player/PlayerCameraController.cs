using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class PlayerCameraController : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera Input")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float minPitch = -65f;
    [SerializeField] private float maxPitch = 65f;

    [Header("Camera Views")]
    [SerializeField]
    private FirstPersonCamera firstPerson =
        new FirstPersonCamera();

    [SerializeField]
    private ThirdPersonCamera thirdPerson =
        new ThirdPersonCamera();

    public bool IsFirstPerson { get; private set; }

    private Camera playerCamera;
    private PlayerSeating seating;
    private bool wasSitting;
    private bool viewBeforeSitting;

    private float yaw;
    private float pitch = 15f;

    private void Awake()
    {
        playerCamera = GetComponent<Camera>();
    }

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError("Chua gan PlayerRoot cho camera!");
            enabled = false;
            return;
        }

        if (firstPerson == null)
            firstPerson = new FirstPersonCamera();

        if (thirdPerson == null)
            thirdPerson = new ThirdPersonCamera();

        firstPerson.Initialize(target, playerCamera);
        thirdPerson.Initialize(target, playerCamera);
        seating = target.GetComponentInParent<PlayerSeating>();

        yaw = target.eulerAngles.y;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Mac dinh bat dau bang goc nhin thu ba
        thirdPerson.UpdateView(yaw, pitch, true);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        bool isSitting = seating != null && seating.IsSitting;
        bool justStoodUp = wasSitting && !isSitting;
        if (isSitting && !wasSitting)
        {
            viewBeforeSitting = IsFirstPerson;
            IsFirstPerson = true;
        }
        else if (justStoodUp)
        {
            IsFirstPerson = viewBeforeSitting;
            if (!IsFirstPerson)
                firstPerson.RestoreHead();
        }
        wasSitting = isSitting;

        // Chuyen doi goc nhin bang phim V
        if (keyboard != null &&
            !UIState.IsMenuOpen &&
            !isSitting && !justStoodUp &&
            keyboard.vKey.wasPressedThisFrame)
        {
            IsFirstPerson = !IsFirstPerson;

            if (!IsFirstPerson)
            {
                firstPerson.RestoreHead();
            }
        }

        // Mo khoa con tro chuot (bo qua khi dang mo tui do/menu de click khong khoa lai chuot)
        if (UIState.BlocksGameplayInput)
        {
            // Menu tu quan ly con tro
        }
        else if (keyboard != null &&
            (keyboard.escapeKey.wasPressedThisFrame || keyboard.leftAltKey.wasPressedThisFrame))
        {
            // Left Alt: tha chuot de bam nut tren man hinh (Esc gio mo menu Tam dung)
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse != null &&
                 mouse.leftButton.wasPressedThisFrame &&
                 !IsPointerOverUI())
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Xoay huong nhin
        if (mouse != null &&
            Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse.delta.ReadValue();

            // Do nhay va dao truc Y lay tu bang Cai dat
            float sensitivity = mouseSensitivity * GameSettings.MouseSensitivity;
            float invert = GameSettings.InvertY ? -1f : 1f;

            yaw += delta.x * sensitivity;
            pitch -= delta.y * sensitivity * invert;

            pitch = Mathf.Clamp(
                pitch,
                minPitch,
                maxPitch
            );
        }

        // Chi goi goc nhin tuong ung
        if (IsFirstPerson)
        {
            firstPerson.UpdateView(yaw, pitch, isSitting);
        }
        else
        {
            thirdPerson.UpdateView(yaw, pitch);
        }
    }

    // Bam vao nut tren man hinh (vd icon nhiem vu) thi khong khoa chuot lai
    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void OnDisable()
    {
        firstPerson?.RestoreHead();
        thirdPerson?.RestoreCameraSettings();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
