
using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float currentHealth;

    public event Action<Health> OnDeath;
    public event Action<float, float> OnHealthChanged;

    /// <summary>
    /// Optional interceptor invoked before applying damage. Return true if damage was redirected elsewhere.
    /// </summary>
    public Func<float, bool> DamageRedirectHandler;

    public bool IsDead { get; private set; }

    private bool initialized;

    void Awake()
    {
        InitializeIfNeeded();
    }

    void Start()
    {
        InitializeIfNeeded();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void InitializeIfNeeded()
    {
        if (initialized) return;

        initialized = true;
        currentHealth = maxHealth;
    }

    public void SetMaxHealth(float newMaxHealth, bool resetCurrentHealth = true)
    {
        maxHealth = Mathf.Max(1f, newMaxHealth);
        initialized = true;

        if (resetCurrentHealth)
        {
            currentHealth = maxHealth;
            IsDead = false;
        }
        else
        {
            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void TakeDamage(float damage)
    {
        if (IsDead || damage <= 0f) return;

        if (DamageRedirectHandler != null && DamageRedirectHandler(damage))
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);

        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        Debug.Log(name + " Health: " + currentHealth);

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    void Die()
    {
        if (IsDead) return;

        IsDead = true;

        Debug.Log(name + " has been defeated!");

        OnDeath?.Invoke(this);
    }
}
