using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PlayerCombat))]
public class BroomEquipment : MonoBehaviour
{
    [Header("Weapon Data")]
    [SerializeField] private WeaponData broomWeapon;
    [SerializeField] private WeaponData unarmedWeapon;

    [Header("Visual")]
    [SerializeField] private GameObject broomVisual;

    private PlayerCombat combat;
    private bool isEquipped;
    public bool IsEquipped => isEquipped;

    public void StowForCleaning()
    {
        if (isEquipped) UnequipBroom();
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();

        if (broomVisual != null)
            broomVisual.SetActive(false);
    }

    private void Update()
    {
        bool inHouse =
            SceneManager.GetActiveScene().name == "02_House";

        if (!inHouse)
        {
            if (isEquipped)
                UnequipBroom();

            return;
        }

        if (isEquipped &&
            !InventoryManager.Instance.Has("broom"))
        {
            UnequipBroom();
        }

        if (PlayerCleaningTools.HoldsTool(gameObject) ||
            Cursor.lockState != CursorLockMode.Locked ||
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
                UnequipBroom();
            else
                EquipBroom();
        }
    }

    private void EquipBroom()
    {
        if (!InventoryManager.Instance.Has("broom"))
        {
            Debug.Log("Ban chua co choi trong tui do!");
            return;
        }

        if (broomWeapon == null || unarmedWeapon == null)
        {
            Debug.LogWarning("Chua gan du Weapon Data!");
            return;
        }

        combat.EquipWeapon(broomWeapon);
        isEquipped = true;

        if (broomVisual != null)
            broomVisual.SetActive(true);

        Debug.Log("Da trang bi choi!");
    }

    private void UnequipBroom()
    {
        combat.EquipWeapon(unarmedWeapon);
        isEquipped = false;

        if (broomVisual != null)
            broomVisual.SetActive(false);

        Debug.Log("Da cat choi!");
    }

    private void OnDisable()
    {
        if (isEquipped && combat != null)
            UnequipBroom();
    }
}
