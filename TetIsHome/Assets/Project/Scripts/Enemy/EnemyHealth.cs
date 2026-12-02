using System;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 50;

    public int CurrentHealth { get; private set; }
    public int MaxHealth => maxHealth;
    public bool IsDead => CurrentHealth <= 0;

    public event Action<int> Damaged;
    public event Action Died;

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0)
            return;

        int appliedDamage = Mathf.Min(CurrentHealth, amount);
        CurrentHealth -= appliedDamage;
        Damaged?.Invoke(appliedDamage);

        if (IsDead)
            Died?.Invoke();
    }

    public void RestoreFullHealth()
    {
        CurrentHealth = maxHealth;
    }

    // Manual Play Mode check; combat uses TakeDamage directly.
    [ContextMenu("Debug/Take 25 Damage")]
    private void DebugTakeDamage()
    {
        if (Application.isPlaying)
            TakeDamage(25);
    }
}
