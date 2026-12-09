
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PlayerCombat))]
public class BambooStickEquipment : MonoBehaviour
{
    [Header("Weapon Data")]
    [SerializeField] private WeaponData bambooWeapon;
    [SerializeField] private WeaponData unarmedWeapon;

    [Header("Visual")]
    [SerializeField] private GameObject bambooVisual;

    [Header("Xua đuổi chó [R]")]
    [SerializeField, Min(0.1f)] private float scareRange = 3f;
    [SerializeField, Range(1f, 180f)] private float scareAngle = 120f;
    [SerializeField, Min(0)] private int scareStaminaCost = 10;
    [SerializeField, Min(0f)] private float scareCooldown = 5f;
    [SerializeField, Min(1f)] private float scareDistance = 10f;
    [SerializeField, Min(0.1f)] private float scareDuration = 15f;

    private PlayerCombat combat;
    private bool isEquipped;
    private PlayerMovement movement;
    private CharacterController controller;
    private float nextScareTime;

    public bool IsEquipped => isEquipped;

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();

        if (bambooVisual != null)
            bambooVisual.SetActive(false);
    }

    private void Update()
    {
        bool inSuburban =
            SceneManager.GetActiveScene().name
            == "05_Suburban";

        if (!inSuburban)
        {
            if (isEquipped)
                UnequipBamboo();

            return;
        }

        if (InventoryManager.Instance == null ||
            GameSession.Instance == null)
        {
            if (isEquipped)
                UnequipBamboo();

            return;
        }

        if (isEquipped &&
            (!InventoryManager.Instance.Has("bamboo_stick") ||
             GameSession.Instance.Health <= 0))
        {
            UnequipBamboo();
        }

        if (Cursor.lockState != CursorLockMode.Locked ||
            UIState.BlocksGameplayInput ||
            GameSession.Instance.Health <= 0 ||
            !combat.isActiveAndEnabled)
        {
            return;
        }

        if (Keyboard.current != null &&
            Keyboard.current.bKey.wasPressedThisFrame)
        {
            if (isEquipped)
                UnequipBamboo();
            else
                EquipBamboo();
        }

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            TryScareDog();
    }

    public bool TryScareDog()
    {
        if (Cursor.lockState != CursorLockMode.Locked || !CanUseScare()) return false;

        if (GameSession.Instance.Stamina < scareStaminaCost)
        {
            ShowScareMessage("Không đủ Stamina để xua đuổi chó (cần " + scareStaminaCost + ").");
            return false;
        }

        WildDogAI target = FindScareTarget();
        if (target == null)
        {
            ShowScareMessage("Không có chó hoang có thể xua đuổi ở phía trước trong phạm vi.");
            return false;
        }

        if (!target.TryScare(gameObject, scareDistance, scareDuration))
        {
            ShowScareMessage("Chó chưa có đường chạy trốn an toàn. Hãy đổi vị trí.");
            return false;
        }

        GameSession.Instance.UseStamina(scareStaminaCost);
        nextScareTime = Time.time + scareCooldown;
        ShowScareMessage("Đã xua đuổi chó hoang! (-" + scareStaminaCost + " Stamina)");
        return true;
    }

    private bool CanUseScare()
    {
        return isActiveAndEnabled && IsEquipped &&
            SceneManager.GetActiveScene().name == "05_Suburban" &&
            InventoryManager.Instance.Has("bamboo_stick") &&
            GameSession.Instance.Health > 0 && !UIState.BlocksGameplayInput &&
            Time.timeScale > 0f &&
            combat != null && combat.isActiveAndEnabled &&
            !combat.IsDodging && !combat.IsBlocking && !combat.IsAttacking &&
            movement != null && movement.isActiveAndEnabled && !movement.IsMovementLocked &&
            controller != null && controller.enabled && Time.time >= nextScareTime;
    }

    private WildDogAI FindScareTarget()
    {
        WildDogAI closest = null;
        float closestDistance = scareRange * scareRange;
        Vector3 origin = transform.position + Vector3.up * 0.9f;
        foreach (Collider candidate in Physics.OverlapSphere(transform.position, scareRange,
                     ~0, QueryTriggerInteraction.Ignore))
        {
            WildDogAI dog = candidate.GetComponentInParent<WildDogAI>();
            if (dog == null || !dog.CanBeScared || dog.gameObject.scene != gameObject.scene)
                continue;
            Vector3 direction = dog.transform.position - transform.position;
            float distance = direction.sqrMagnitude;
            if (distance > closestDistance)
                continue;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f &&
                Vector3.Angle(transform.forward, direction) > scareAngle * 0.5f)
                continue;

            bool blocked = false;
            Vector3 sight = candidate.bounds.center - origin;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, sight.normalized,
                         sight.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<WildDogAI>() == dog)
                    continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            closest = dog;
            closestDistance = distance;
        }
        return closest;
    }

    private void ShowScareMessage(string message)
    {
        InventoryUI.Instance?.ShowToast(null, message);
        Debug.Log("[BambooStick] " + message, this);
    }

    private void EquipBamboo()
    {
        if (!InventoryManager.Instance.Has("bamboo_stick"))
        {
            Debug.Log("[BambooStick] Ban chua co gay tre!");
            return;
        }

        if (bambooWeapon == null ||
            unarmedWeapon == null ||
            bambooVisual == null)
        {
            Debug.LogWarning(
                "[BambooStick] Chua gan du reference!",
                this
            );

            return;
        }

        combat.EquipWeapon(bambooWeapon);

        isEquipped = true;
        bambooVisual.SetActive(true);

        Debug.Log("[BambooStick] Da trang bi gay tre!");
    }

    private void UnequipBamboo()
    {
        combat.EquipWeapon(unarmedWeapon);

        isEquipped = false;

        if (bambooVisual != null)
            bambooVisual.SetActive(false);

        Debug.Log("[BambooStick] Da cat gay tre!");
    }

    private void OnDisable()
    {
        if (isEquipped && combat != null)
            UnequipBamboo();
    }
}
