using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerDebugStatus : MonoBehaviour
{
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        GameSession session = GameSession.Instance;

        // H: Mat 20 mau
        if (keyboard.hKey.wasPressedThisFrame)
            session.TakeDamage(20);

        // J: Mat 25 nang luong
        if (keyboard.jKey.wasPressedThisFrame)
            session.UseStamina(25);

        // K: Nhan 50 tien
        if (keyboard.kKey.wasPressedThisFrame)
            session.AddCoins(50);

        // L: Hien thong tin trong Console
        if (keyboard.lKey.wasPressedThisFrame)
        {
            Debug.Log("HP: " + session.Health
                + " | Stamina: " + session.Stamina
                + " | Coins: " + session.Coins);
        }
    }

    // O "GAME SESSION - TEST" (OnGUI) da duoc thay bang PlayerStatusHUD o goc tren trai.
}