using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls a single level card in the Level Selection screen.
/// Reflects Unlocked, Completed, Locked, and Star states using UIThemeConfig.
/// </summary>
public class LevelSelectItemUI : MonoBehaviour
{
    [Header("Card Elements")]
    public Button levelButton;
    public Image cardBackgroundImage;
    public Image accentBadgeImage;
    public TMP_Text levelNumberText;
    public TMP_Text levelTitleText;
    public TMP_Text statusText;

    [Header("Lock & Stars")]
    public GameObject lockIndicator;
    public Image lockIconImage;
    public Image[] starImages = new Image[3];

    public int LevelNumber { get; private set; }
    public bool IsUnlocked { get; private set; }
    public bool IsCompleted { get; private set; }
    public int StarsEarned { get; private set; }

    private Action<int> clickCallback;

    private void Awake()
    {
        if (levelButton != null)
        {
            levelButton.onClick.RemoveListener(HandleClicked);
            levelButton.onClick.AddListener(HandleClicked);
        }
    }

    private void OnDestroy()
    {
        if (levelButton != null)
        {
            levelButton.onClick.RemoveListener(HandleClicked);
        }
    }

    public void Configure(
        LevelData data,
        bool unlocked,
        bool completed,
        int starsEarned,
        UIThemeConfig theme,
        Action<int> onClicked)
    {
        if (data == null) return;

        LevelNumber = data.levelNumber;
        IsUnlocked = unlocked;
        IsCompleted = completed;
        StarsEarned = Mathf.Clamp(starsEarned, 0, 3);
        clickCallback = onClicked;

        if (levelNumberText != null)
        {
            levelNumberText.text = data.levelNumber.ToString();
        }

        if (levelTitleText != null)
        {
            levelTitleText.text = string.IsNullOrEmpty(data.levelName) ? $"Level {data.levelNumber}" : data.levelName;
        }

        ApplyStateVisuals(unlocked, completed, StarsEarned, theme);

        if (levelButton != null)
        {
            levelButton.interactable = unlocked;
        }
    }

    private void ApplyStateVisuals(bool unlocked, bool completed, int stars, UIThemeConfig theme)
    {
        if (theme == null) return;

        if (lockIndicator != null)
        {
            lockIndicator.SetActive(!unlocked);
        }

        if (lockIconImage != null)
        {
            if (theme.lockSprite != null) lockIconImage.sprite = theme.lockSprite;
            lockIconImage.color = theme.textOnDark;
        }

        if (!unlocked)
        {
            // Locked state: muted gray card, lock indicator, white readable text
            theme.ApplyPanelStyle(cardBackgroundImage, theme.lockedLevel);
            theme.ApplyPanelStyle(accentBadgeImage, new Color(theme.secondaryBackground.r, theme.secondaryBackground.g, theme.secondaryBackground.b, 0.55f));
            if (levelButton != null)
            {
                levelButton.transition = Selectable.Transition.ColorTint;
                levelButton.colors = theme.BuildButtonColorBlock(theme.lockedLevel);
                if (cardBackgroundImage != null) cardBackgroundImage.color = theme.lockedLevel;
            }
            if (levelNumberText != null) levelNumberText.color = theme.textOnDark;
            if (levelTitleText != null) levelTitleText.color = theme.textOnDark;
            if (statusText != null)
            {
                statusText.text = "LOCKED";
                statusText.color = theme.textOnDark;
            }
        }
        else if (completed)
        {
            // Completed state: Light Gray card + Green completed accent, Dark Navy text on light card
            theme.ApplyPanelStyle(cardBackgroundImage, theme.cardBackground);
            theme.ApplyPanelStyle(accentBadgeImage, theme.completedLevel);
            if (levelButton != null)
            {
                theme.ApplyButtonStyle(levelButton, theme.cardBackground);
            }
            if (levelNumberText != null) levelNumberText.color = theme.textOnDark;
            if (levelTitleText != null) levelTitleText.color = theme.textOnLight;
            if (statusText != null)
            {
                statusText.text = "COMPLETED";
                statusText.color = theme.completedLevel;
            }
        }
        else
        {
            // Unlocked & ready to play: Light Gray card + Vibrant Orange primary accent
            theme.ApplyPanelStyle(cardBackgroundImage, theme.cardBackground);
            theme.ApplyPanelStyle(accentBadgeImage, theme.primaryButton);
            if (levelButton != null)
            {
                theme.ApplyButtonStyle(levelButton, theme.cardBackground);
            }
            if (levelNumberText != null) levelNumberText.color = theme.textOnDark;
            if (levelTitleText != null) levelTitleText.color = theme.textOnLight;
            if (statusText != null)
            {
                statusText.text = "PLAY";
                statusText.color = theme.primaryButton;
            }
        }

        for (int i = 0; i < starImages.Length; i++)
        {
            Image starImg = starImages[i];
            if (starImg == null) continue;

            if (theme.starSprite != null) starImg.sprite = theme.starSprite;
            starImg.color = (i < stars) ? theme.starAndRewardGold : theme.lockedLevel;
        }
    }

    private void HandleClicked()
    {
        clickCallback?.Invoke(LevelNumber);
    }
}
