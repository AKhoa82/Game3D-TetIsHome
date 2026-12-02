using UnityEngine;

// Keep enemy attacks on the same path as the player's block and dodge rules.
public static class EnemyDamage
{
    public static bool TryApply(PlayerMovement target, int amount, Vector3 attackerPosition)
    {
        if (target == null || !target.isActiveAndEnabled || amount <= 0 ||
            GameSession.Instance.Health <= 0)
            return false;

        PlayerCombat combat = target.GetComponent<PlayerCombat>();
        if (combat != null)
            combat.ReceiveDamage(amount, attackerPosition);
        else
            GameSession.Instance.TakeDamage(amount);

        return true;
    }
}
