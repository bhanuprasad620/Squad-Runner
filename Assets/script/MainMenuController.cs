using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages Main Menu and Level Selection UI screens, themed by UIThemeConfig
/// and driven by SaveManager and LevelManager progression data.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Theme")]
    public UIThemeConfig theme;

    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject levelSelectionPanel;
    public GameObject upgradeShopPanel;

    [Header("Main Menu References")]
    public TMP_Text titleText;
    public TMP_Text coinsText;
    public TMP_Text progressSummaryText;
    public TMP_Text feedbackText;
    public Button playButton;
    public Button levelSelectionButton;
    public Button upgradesButton;

    [Header("Level Selection References")]
    public Transform levelGridContainer;
    public LevelSelectItemUI levelCardPrefab;
    public Button backButton;
    public TMP_Text levelSelectCoinsText;

    [Header("Upgrade Shop References")]
    public UpgradeShopController upgradeShopController;

    private readonly List<LevelSelectItemUI> spawnedCards = new List<LevelSelectItemUI>();

    private void Awake()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
            playButton.onClick.AddListener(OnPlayClicked);
        }

        if (levelSelectionButton != null)
        {
            levelSelectionButton.onClick.RemoveListener(OpenLevelSelection);
            levelSelectionButton.onClick.AddListener(OpenLevelSelection);
        }

        if (upgradesButton != null)
        {
            upgradesButton.onClick.RemoveListener(OpenUpgradeShop);
            upgradesButton.onClick.AddListener(OpenUpgradeShop);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OpenMainMenu);
            backButton.onClick.AddListener(OpenMainMenu);
        }

        if (upgradeShopController != null)
        {
            upgradeShopController.Initialize(theme, OpenMainMenu, RefreshSummary);
        }
    }

    private void OnDestroy()
    {
        if (playButton != null)
            playButton.onClick.RemoveListener(OnPlayClicked);

        if (levelSelectionButton != null)
            levelSelectionButton.onClick.RemoveListener(OpenLevelSelection);

        if (upgradesButton != null)
            upgradesButton.onClick.RemoveListener(OpenUpgradeShop);

        if (backButton != null)
            backButton.onClick.RemoveListener(OpenMainMenu);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        ApplyThemeStyling();
        OpenMainMenu();
    }

    public void OpenMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(false);
        if (upgradeShopPanel != null) upgradeShopPanel.SetActive(false);
        ClearFeedback();
        RefreshSummary();
    }

    public void OpenLevelSelection()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(true);
        if (upgradeShopPanel != null) upgradeShopPanel.SetActive(false);
        ClearFeedback();
        RefreshSummary();
        PopulateLevelCards();
    }

    public void OpenUpgradeShop()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(false);
        if (upgradeShopPanel != null) upgradeShopPanel.SetActive(true);
        ClearFeedback();
        RefreshSummary();

        if (upgradeShopController != null)
        {
            upgradeShopController.Initialize(theme, OpenMainMenu, RefreshSummary);
            upgradeShopController.OpenShop();
        }
    }

    public void RefreshUI()
    {
        RefreshSummary();
        if (levelSelectionPanel != null && levelSelectionPanel.activeSelf)
        {
            PopulateLevelCards();
        }
        if (upgradeShopPanel != null && upgradeShopPanel.activeSelf && upgradeShopController != null)
        {
            upgradeShopController.RefreshShop();
        }
    }

    public void OnPlayClicked()
    {
        int targetLevel = SaveManager.Instance != null ? SaveManager.Instance.UnlockedLevel : 1;
        TryLaunchLevel(targetLevel);
    }

    public void TryLaunchLevel(int levelNumber)
    {
        if (LevelManager.Instance == null)
        {
            ShowWarning("LevelManager missing in scene.");
            return;
        }

        if (!LevelManager.Instance.IsLevelUnlocked(levelNumber))
        {
            ShowWarning($"Level {levelNumber} is locked!");
            return;
        }

        bool started = LevelManager.Instance.SelectLevelByNumber(levelNumber);
        if (!started)
        {
            ShowWarning($"Unable to launch Level {levelNumber}.");
        }
    }

    public void PopulateLevelCards()
    {
        if (levelGridContainer == null || levelCardPrefab == null)
        {
            Debug.LogWarning("MainMenuController: Missing levelGridContainer or levelCardPrefab reference.", this);
            return;
        }

        if (LevelManager.Instance == null || LevelManager.Instance.availableLevels == null)
        {
            ShowWarning("No levels configured on LevelManager.");
            return;
        }

        List<LevelData> levels = LevelManager.Instance.availableLevels;
        EnsureCardPoolSize(levels.Count);

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            LevelSelectItemUI card = spawnedCards[i];
            if (i >= levels.Count || levels[i] == null)
            {
                card.gameObject.SetActive(false);
                continue;
            }

            LevelData data = levels[i];
            int levelNum = data.levelNumber;
            bool unlocked = LevelManager.Instance.IsLevelUnlocked(levelNum);
            bool completed = SaveManager.Instance != null && SaveManager.Instance.IsLevelCompleted(levelNum);
            int stars = SaveManager.Instance != null ? SaveManager.Instance.GetLevelStars(levelNum) : 0;

            card.gameObject.SetActive(true);
            card.Configure(data, unlocked, completed, stars, theme, TryLaunchLevel);
        }
    }

    private void EnsureCardPoolSize(int required)
    {
        while (spawnedCards.Count < required)
        {
            LevelSelectItemUI card = Instantiate(levelCardPrefab, levelGridContainer);
            card.name = $"LevelCard_{spawnedCards.Count + 1:00}";
            spawnedCards.Add(card);
        }
    }

    private void RefreshSummary()
    {
        int coins = SaveManager.Instance != null ? SaveManager.Instance.TotalCoins : 0;
        int unlocked = SaveManager.Instance != null ? SaveManager.Instance.UnlockedLevel : 1;
        int totalLevels = (LevelManager.Instance != null && LevelManager.Instance.availableLevels != null && LevelManager.Instance.availableLevels.Count > 0)
            ? LevelManager.Instance.availableLevels.Count
            : SaveManager.MaxSupportedLevels;

        if (coinsText != null)
            coinsText.text = coins.ToString("N0", CultureInfo.InvariantCulture);

        if (levelSelectCoinsText != null)
            levelSelectCoinsText.text = coins.ToString("N0", CultureInfo.InvariantCulture);

        if (progressSummaryText != null)
            progressSummaryText.text = $"LEVEL {unlocked} / {totalLevels} UNLOCKED";

        if (playButton != null)
        {
            TMP_Text playLabel = playButton.GetComponentInChildren<TMP_Text>();
            if (playLabel != null)
            {
                playLabel.text = $"PLAY LEVEL {unlocked}";
            }
        }
    }

    private void ApplyThemeStyling()
    {
        if (theme == null) return;

        if (playButton != null)
            theme.ApplyButtonStyle(playButton, theme.primaryButton, playButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (levelSelectionButton != null)
            theme.ApplyButtonStyle(levelSelectionButton, theme.secondaryButton, levelSelectionButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (upgradesButton != null)
            theme.ApplyButtonStyle(upgradesButton, theme.secondaryButton, upgradesButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (backButton != null)
            theme.ApplyButtonStyle(backButton, theme.secondaryButton, backButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (titleText != null)
            titleText.color = theme.textOnDark;

        if (feedbackText != null)
            feedbackText.color = theme.warningErrorRed;
    }

    private void ShowWarning(string msg)
    {
        if (feedbackText != null)
        {
            feedbackText.text = msg;
            feedbackText.gameObject.SetActive(true);
            if (theme != null) feedbackText.color = theme.warningErrorRed;
        }
        Debug.LogWarning($"MainMenuController: {msg}", this);
    }

    private void ClearFeedback()
    {
        if (feedbackText != null)
        {
            feedbackText.text = string.Empty;
            feedbackText.gameObject.SetActive(false);
        }
    }
}
