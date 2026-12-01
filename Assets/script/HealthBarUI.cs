using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reusable event-driven health bar UI base class managing Slider, text formatting,
/// visibility lifecycle, and safe Health event subscriptions.
/// </summary>
public abstract class HealthBarUI : MonoBehaviour
{
    [Header("UI References")]
    public Slider healthSlider;
    public TMP_Text labelText;
    public TMP_Text healthText;

    private Health subscribedHealth;

    protected virtual void Start()
    {
        // Stay hidden on start if combat has not explicitly shown this bar yet.
        if (subscribedHealth == null)
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Shows the health bar and binds it to the provided Health component.
    /// </summary>
    public void Show(Health target)
    {
        if (target == null)
        {
            Hide();
            return;
        }

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        BindHealth(target);
    }

    /// <summary>
    /// Unsubscribes from any active Health component and hides the bar without destroying it.
    /// </summary>
    public virtual void Hide()
    {
        UnbindHealth();

        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    protected void BindHealth(Health target)
    {
        if (target == null)
        {
            UnbindHealth();
            return;
        }

        if (subscribedHealth != target)
        {
            UnbindHealth();
            subscribedHealth = target;
            subscribedHealth.OnHealthChanged += UpdateHealthBar;
        }

        UpdateHealthBar(subscribedHealth.currentHealth, subscribedHealth.maxHealth);
    }

    protected void UnbindHealth()
    {
        if (subscribedHealth != null)
        {
            subscribedHealth.OnHealthChanged -= UpdateHealthBar;
            subscribedHealth = null;
        }
    }

    protected virtual void UpdateHealthBar(float current, float maximum)
    {
        if (healthSlider == null)
        {
            return;
        }

        float safeMax = Mathf.Max(0f, maximum);
        float safeCurrent = Mathf.Clamp(current, 0f, safeMax);

        healthSlider.minValue = 0f;
        healthSlider.maxValue = safeMax;
        healthSlider.value = safeCurrent;

        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(safeCurrent)} / {Mathf.CeilToInt(safeMax)}";
        }
    }

    protected virtual void OnDestroy()
    {
        UnbindHealth();
    }
}
