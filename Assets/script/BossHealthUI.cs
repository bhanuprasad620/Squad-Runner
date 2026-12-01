using UnityEngine;

/// <summary>
/// Manages the Boss Health Bar HUD during boss combat.
/// </summary>
public class BossHealthUI : HealthBarUI
{
    [Header("Boss Reference")]
    public Health bossHealth;

    protected override void Start()
    {
        if (healthSlider == null)
        {
            Debug.LogError("BossHealthUI: healthSlider reference is missing!", this);
        }

        if (labelText != null && string.IsNullOrEmpty(labelText.text))
        {
            labelText.text = "BOSS";
        }

        base.Start();
    }

    /// <summary>
    /// Shows the boss health bar and binds to the given boss Health (or the serialized bossHealth).
    /// </summary>
    public new void Show(Health target = null)
    {
        if (target != null)
        {
            bossHealth = target;
        }

        if (bossHealth == null)
        {
            Debug.LogError("BossHealthUI: bossHealth reference is missing!", this);
            return;
        }

        base.Show(bossHealth);
    }
}
