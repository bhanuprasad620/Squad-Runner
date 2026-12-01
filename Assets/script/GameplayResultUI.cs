using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls Victory and Game Over result overlays inside GameUI.
/// Consumes existing LevelManager, RewardManager, SaveManager, and GameManager APIs
/// without duplicating reward calculation or save state.
/// </summary>
public class GameplayResultUI : MonoBehaviour
{
    public enum ResultMode
    {
        Victory,
        GameOver
    }

    [Header("Mode & Theme")]
    public ResultMode mode = ResultMode.Victory;
    public UIThemeConfig theme;

    [Header("Containers")]
    public Image backdropImage;
    public Image cardBackgroundImage;
    public Image headerBannerImage;
    public Image summaryBoxImage;

    [Header("Text Elements")]
    public TMP_Text titleText;
    public TMP_Text levelInfoText;
    public TMP_Text finalCompletionText;
    public TMP_Text runCoinsText;
    public TMP_Text rewardSummaryText;
    public TMP_Text totalCoinsText;
    public TMP_Text remainingSquadText;

    [Header("Victory Stars")]
    public GameObject starsRow;
    public Image[] starImages = new Image[3];

    [Header("Buttons")]
    public Button nextLevelButton;
    public Button restartButton;
    public Button mainMenuButton;

    private Action onNextLevelClicked;
    private Action onRestartClicked;
    private Action onMainMenuClicked;

    private void Awake()
    {
        WireButtons();
        ApplyThemeStyling();
    }

    private void OnDestroy()
    {
        UnwireButtons();
    }

    public void BindActions(Action nextLevelAction, Action restartAction, Action mainMenuAction)
    {
        onNextLevelClicked = nextLevelAction;
        onRestartClicked = restartAction;
        onMainMenuClicked = mainMenuAction;
        WireButtons();
    }

    public void ShowVictory(
        int levelNumber,
        string levelName,
        LevelRewardSummary summary,
        int runCollectedCoins,
        int totalSavedCoins,
        bool hasNextLevel)
    {
        mode = ResultMode.Victory;
        gameObject.SetActive(true);
        ApplyThemeStyling();

        if (titleText != null)
            titleText.text = "VICTORY!";

        if (levelInfoText != null)
        {
            string safeName = string.IsNullOrEmpty(levelName) ? $"Level {levelNumber}" : levelName;
            levelInfoText.text = $"LEVEL {levelNumber} — {safeName}";
        }

        if (finalCompletionText != null)
        {
            bool isFinalCompletion = !hasNextLevel;
            finalCompletionText.gameObject.SetActive(isFinalCompletion);
            if (isFinalCompletion)
            {
                finalCompletionText.text = "ALL LEVELS COMPLETED!";
            }
        }

        if (starsRow != null)
            starsRow.SetActive(true);

        int stars = Mathf.Clamp(summary.starsEarned, 0, 3);
        for (int i = 0; i < starImages.Length; i++)
        {
            Image starImg = starImages[i];
            if (starImg == null) continue;
            if (theme != null && theme.starSprite != null) starImg.sprite = theme.starSprite;
            if (theme != null)
                starImg.color = (i < stars) ? theme.starAndRewardGold : theme.lockedLevel;
        }

        if (runCoinsText != null)
            runCoinsText.text = $"Run Coins Collected: {FormatInt(runCollectedCoins)}";

        if (rewardSummaryText != null)
        {
            rewardSummaryText.gameObject.SetActive(true);
            rewardSummaryText.text =
                $"Clear Reward: +{FormatInt(summary.baseCoins)}\n" +
                $"Survivor Bonus: +{FormatInt(summary.survivorBonusCoins)}\n" +
                $"Star Bonus: +{FormatInt(summary.starBonusCoins)}\n" +
                $"Total Bonus: +{FormatInt(summary.totalCoinsAwarded)}";
        }

        if (totalCoinsText != null)
            totalCoinsText.text = $"Total Saved Coins: {FormatInt(totalSavedCoins)}";

        if (remainingSquadText != null)
            remainingSquadText.gameObject.SetActive(false);

        if (nextLevelButton != null)
        {
            nextLevelButton.gameObject.SetActive(hasNextLevel);
            nextLevelButton.interactable = hasNextLevel;
        }

        if (restartButton != null) restartButton.interactable = true;
        if (mainMenuButton != null) mainMenuButton.interactable = true;
    }

    public void ShowGameOver(
        int levelNumber,
        string levelName,
        int runCollectedCoins,
        int totalSavedCoins,
        int remainingSquad)
    {
        mode = ResultMode.GameOver;
        gameObject.SetActive(true);
        ApplyThemeStyling();

        if (titleText != null)
            titleText.text = "GAME OVER";

        if (levelInfoText != null)
        {
            string safeName = string.IsNullOrEmpty(levelName) ? $"Level {levelNumber}" : levelName;
            levelInfoText.text = $"LEVEL {levelNumber} — {safeName}";
        }

        if (finalCompletionText != null)
            finalCompletionText.gameObject.SetActive(false);

        if (starsRow != null)
            starsRow.SetActive(false);

        if (runCoinsText != null)
            runCoinsText.text = $"Run Coins Collected: {FormatInt(runCollectedCoins)}";

        if (rewardSummaryText != null)
            rewardSummaryText.gameObject.SetActive(false);

        if (totalCoinsText != null)
            totalCoinsText.text = $"Total Saved Coins: {FormatInt(totalSavedCoins)}";

        if (remainingSquadText != null)
        {
            remainingSquadText.gameObject.SetActive(true);
            remainingSquadText.text = $"Remaining Squad: {Mathf.Max(0, remainingSquad)}";
        }

        if (nextLevelButton != null)
            nextLevelButton.gameObject.SetActive(false);

        if (restartButton != null) restartButton.interactable = true;
        if (mainMenuButton != null) mainMenuButton.interactable = true;
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void ApplyThemeStyling()
    {
        if (theme == null) return;

        if (backdropImage != null)
        {
            backdropImage.color = new Color(theme.mainBackground.r, theme.mainBackground.g, theme.mainBackground.b, 0.80f);
            backdropImage.raycastTarget = true;
        }

        theme.ApplyPanelStyle(cardBackgroundImage, theme.secondaryBackground);
        theme.ApplyPanelStyle(headerBannerImage, mode == ResultMode.Victory ? theme.completedLevel : theme.warningErrorRed);
        theme.ApplyPanelStyle(summaryBoxImage, theme.cardBackground);

        if (titleText != null)
        {
            titleText.color = theme.textOnDark;
            if (theme.fontAsset != null) titleText.font = theme.fontAsset;
        }

        if (levelInfoText != null)
        {
            levelInfoText.color = theme.textOnDark;
            if (theme.fontAsset != null) levelInfoText.font = theme.fontAsset;
        }

        if (finalCompletionText != null)
        {
            finalCompletionText.color = theme.starAndRewardGold;
            if (theme.fontAsset != null) finalCompletionText.font = theme.fontAsset;
        }

        ApplySummaryLabelStyle(runCoinsText);
        ApplySummaryLabelStyle(rewardSummaryText);
        ApplySummaryLabelStyle(totalCoinsText);
        ApplySummaryLabelStyle(remainingSquadText);

        if (nextLevelButton != null)
            theme.ApplyButtonStyle(nextLevelButton, theme.primaryButton, nextLevelButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (restartButton != null)
        {
            Color restartColor = (mode == ResultMode.GameOver) ? theme.primaryButton : theme.secondaryButton;
            theme.ApplyButtonStyle(restartButton, restartColor, restartButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);
        }

        if (mainMenuButton != null)
            theme.ApplyButtonStyle(mainMenuButton, theme.secondaryButton, mainMenuButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);
    }

    private void ApplySummaryLabelStyle(TMP_Text label)
    {
        if (label == null || theme == null) return;
        label.color = theme.textOnLight;
        if (theme.fontAsset != null) label.font = theme.fontAsset;
    }

    private void WireButtons()
    {
        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.RemoveListener(HandleNextLevel);
            nextLevelButton.onClick.AddListener(HandleNextLevel);
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(HandleRestart);
            restartButton.onClick.AddListener(HandleRestart);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(HandleMainMenu);
            mainMenuButton.onClick.AddListener(HandleMainMenu);
        }
    }

    private void UnwireButtons()
    {
        if (nextLevelButton != null)
            nextLevelButton.onClick.RemoveListener(HandleNextLevel);

        if (restartButton != null)
            restartButton.onClick.RemoveListener(HandleRestart);

        if (mainMenuButton != null)
            mainMenuButton.onClick.RemoveListener(HandleMainMenu);
    }

    private void HandleNextLevel()
    {
        onNextLevelClicked?.Invoke();
    }

    private void HandleRestart()
    {
        onRestartClicked?.Invoke();
    }

    private void HandleMainMenu()
    {
        onMainMenuClicked?.Invoke();
    }

    private static string FormatInt(int value)
    {
        return Mathf.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);
    }
}
