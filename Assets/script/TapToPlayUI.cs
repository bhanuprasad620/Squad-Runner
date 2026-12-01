using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Clean, non-blocking Tap to Play overlay shown strictly during GameState.Waiting.
/// Uses subtle scale pulsing and leaves all raycastTarget flags false so screen taps pass through.
/// </summary>
public class TapToPlayUI : MonoBehaviour
{
    [Header("Theme & References")]
    public UIThemeConfig theme;
    public Image cardBackgroundImage;
    public TMP_Text titleText;
    public TMP_Text subtitleText;
    public RectTransform pulseTarget;

    [Header("Pulse Animation")]
    [Min(0.5f)] public float pulseSpeed = 3.2f;
    [Range(0f, 0.2f)] public float pulseAmplitude = 0.045f;

    private void Awake()
    {
        if (pulseTarget == null)
            pulseTarget = transform as RectTransform;

        DisableRaycasts();
        ApplyThemeStyling();
    }

    private void OnEnable()
    {
        DisableRaycasts();
        ApplyThemeStyling();
        ResetScale();
    }

    private void OnDisable()
    {
        ResetScale();
    }

    private void Update()
    {
        if (pulseTarget == null || pulseAmplitude <= 0f)
            return;

        float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
        float scale = Mathf.Lerp(1f - pulseAmplitude * 0.5f, 1f + pulseAmplitude, wave);
        pulseTarget.localScale = new Vector3(scale, scale, 1f);
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
        {
            gameObject.SetActive(visible);
        }
        if (!visible)
        {
            ResetScale();
        }
    }

    public void ApplyThemeStyling()
    {
        if (theme == null) return;

        Color panelColor = new Color(theme.secondaryBackground.r, theme.secondaryBackground.g, theme.secondaryBackground.b, 0.94f);
        theme.ApplyPanelStyle(cardBackgroundImage, panelColor);

        if (titleText != null)
        {
            titleText.color = theme.textOnDark;
            if (theme.fontAsset != null) titleText.font = theme.fontAsset;
        }

        if (subtitleText != null)
        {
            subtitleText.color = theme.starAndRewardGold;
            if (theme.fontAsset != null) subtitleText.font = theme.fontAsset;
        }
    }

    private void DisableRaycasts()
    {
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }
    }

    private void ResetScale()
    {
        if (pulseTarget != null)
        {
            pulseTarget.localScale = Vector3.one;
        }
    }
}
