using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public GameState currentState;

    [Tooltip("Legacy text reference; hidden when tapToPlayUI is assigned.")]
    public TextMeshProUGUI TapToStartText;

    [Tooltip("Legacy text reference; hidden when dedicated result UIs are assigned.")]
    public TextMeshProUGUI resultText;

    [Header("HUD & Result Overlays")]
    public TapToPlayUI tapToPlayUI;
    public GameplayResultUI victoryUI;
    public GameplayResultUI gameOverUI;

    public Animator playerAnimator;

    [Header("Navigation")]
    public string mainMenuSceneName = "MainMenu";
    public Button mainMenuButton;
    public UIThemeConfig uiTheme;

    private float resultShownTime;
    private GameState stateBeforePause = GameState.Waiting;
    private bool sceneTransitionInProgress;
    private static readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    public bool IsGameplayActive =>
        currentState == GameState.Playing || currentState == GameState.Combat;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        if (victoryUI != null)
        {
            victoryUI.BindActions(LoadNextLevel, RestartGame, ReturnToMainMenu);
        }

        if (gameOverUI != null)
        {
            gameOverUI.BindActions(null, RestartGame, ReturnToMainMenu);
        }
    }

    void OnDestroy()
    {
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    void Start()
    {
        Time.timeScale = 1f;
        sceneTransitionInProgress = false;
        currentState = GameState.Waiting;

        if (uiTheme != null && mainMenuButton != null)
        {
            uiTheme.ApplyButtonStyle(mainMenuButton, uiTheme.secondaryButton, mainMenuButton.GetComponentInChildren<TMP_Text>(), uiTheme.textOnDark);
        }

        SetWaitingPromptVisible(true);

        if (resultText != null)
            resultText.gameObject.SetActive(false);

        if (victoryUI != null)
            victoryUI.Hide();

        if (gameOverUI != null)
            gameOverUI.Hide();

        if (playerAnimator != null)
            playerAnimator.speed = 0f; // Pause the animation at the start
    }

    void Update()
    {
        if (currentState == GameState.Waiting)
        {
            if (TapPressed())
            {
                StartGame();
            }
        }
    }

    bool TapPressed()
    {
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            Vector2 touchPos = Touchscreen.current.primaryTouch.position.ReadValue();
            if (!IsPointerOverUIButton(touchPos))
                return true;
        }

#if UNITY_EDITOR
        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            if (!IsPointerOverUIButton(mousePos))
                return true;
        }
#endif
        return false;
    }

    private static bool IsPointerOverUIButton(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, uiRaycastResults);

        for (int i = 0; i < uiRaycastResults.Count; i++)
        {
            GameObject hitGo = uiRaycastResults[i].gameObject;
            if (hitGo != null && hitGo.GetComponentInParent<Button>() != null)
                return true;
        }

        return false;
    }

    void StartGame()
    {
        Time.timeScale = 1f;
        currentState = GameState.Playing;
        Debug.Log("Game Started!");
        SetWaitingPromptVisible(false);
        if (playerAnimator != null)
            playerAnimator.speed = 1f; // Resume the animation when the game starts

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayRunning();
    }

    public void EnterCombat()
    {
        if (currentState != GameState.Playing) return;

        currentState = GameState.Combat;
        SetWaitingPromptVisible(false);
    }

    public void ExitCombat()
    {
        if (currentState != GameState.Combat) return;

        currentState = GameState.Playing;
        HideCombatHealthBars();
    }

    public void PauseGame()
    {
        if (currentState == GameState.Paused || currentState == GameState.Victory || currentState == GameState.GameOver)
            return;

        stateBeforePause = currentState;
        currentState = GameState.Paused;
        SetWaitingPromptVisible(false);
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        if (currentState != GameState.Paused) return;

        Time.timeScale = 1f;
        currentState = stateBeforePause;
        SetWaitingPromptVisible(currentState == GameState.Waiting);
    }

    public void Victory()
    {
        if (!IsGameplayActive) return;

        Time.timeScale = 1f;
        currentState = GameState.Victory;
        SetWaitingPromptVisible(false);
        HideCombatHealthBars();

        if (LevelManager.Instance != null)
            LevelManager.Instance.HandleLevelCompleted();
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayVictory();

        ShowVictoryScreen();
    }

    public void GameOver()
    {
        if (!IsGameplayActive) return;

        Time.timeScale = 1f;
        currentState = GameState.GameOver;
        SetWaitingPromptVisible(false);
        HideCombatHealthBars();

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayGameOver();

        ShowGameOverScreen();
    }

    private void SetWaitingPromptVisible(bool visible)
    {
        if (tapToPlayUI != null)
        {
            tapToPlayUI.SetVisible(visible);
            if (TapToStartText != null)
                TapToStartText.gameObject.SetActive(false);
        }
        else if (TapToStartText != null)
        {
            TapToStartText.gameObject.SetActive(visible);
        }
    }

    private static void HideCombatHealthBars()
    {
        BossHealthUI bossBar = FindFirstObjectByType<BossHealthUI>();
        if (bossBar != null) bossBar.Hide();

        PlayerHealthUI playerBar = FindFirstObjectByType<PlayerHealthUI>();
        if (playerBar != null) playerBar.Hide();
    }

    private void ShowVictoryScreen()
    {
        resultShownTime = Time.unscaledTime;

        if (resultText != null)
            resultText.gameObject.SetActive(false);

        if (gameOverUI != null)
            gameOverUI.Hide();

        if (victoryUI != null)
        {
            int levelNum = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelNumber : 1;
            string levelName = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelName : $"Level {levelNum}";
            LevelRewardSummary summary = LevelManager.Instance != null ? LevelManager.Instance.LastRewardSummary : default;
            int runCoins = RewardManager.Instance != null ? RewardManager.Instance.RunCollectedCoins : 0;
            int totalCoins = SaveManager.Instance != null ? SaveManager.Instance.TotalCoins : 0;
            bool hasNext = levelNum < SaveManager.MaxSupportedLevels
                && LevelManager.Instance != null
                && LevelManager.Instance.FindLevelData(levelNum + 1) != null;

            victoryUI.ShowVictory(levelNum, levelName, summary, runCoins, totalCoins, hasNext);
            return;
        }

        if (resultText != null)
        {
            resultText.text = "VICTORY!";
            resultText.gameObject.SetActive(true);
        }
    }

    private void ShowGameOverScreen()
    {
        resultShownTime = Time.unscaledTime;

        if (resultText != null)
            resultText.gameObject.SetActive(false);

        if (victoryUI != null)
            victoryUI.Hide();

        if (gameOverUI != null)
        {
            int levelNum = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelNumber : 1;
            string levelName = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelName : $"Level {levelNum}";
            int runCoins = RewardManager.Instance != null ? RewardManager.Instance.RunCollectedCoins : 0;
            int totalCoins = SaveManager.Instance != null ? SaveManager.Instance.TotalCoins : 0;
            SquadManager sm = LevelManager.Instance != null && LevelManager.Instance.squadManager != null
                ? LevelManager.Instance.squadManager
                : FindFirstObjectByType<SquadManager>();
            int remainingSquad = sm != null ? sm.GetLivingSquadCount() : 0;

            gameOverUI.ShowGameOver(levelNum, levelName, runCoins, totalCoins, remainingSquad);
            return;
        }

        if (resultText != null)
        {
            resultText.text = "GAME OVER";
            resultText.gameObject.SetActive(true);
        }
    }

    public void LoadNextLevel()
    {
        if (sceneTransitionInProgress) return;
        if (LevelManager.Instance == null) return;

        int nextLevel = LevelManager.Instance.CurrentLevelNumber + 1;
        if (nextLevel > SaveManager.MaxSupportedLevels) return;

        sceneTransitionInProgress = true;
        Time.timeScale = 1f;
        if (!LevelManager.Instance.SelectLevelByNumber(nextLevel))
        {
            sceneTransitionInProgress = false;
        }
    }

    public void ReturnToMainMenu()
    {
        if (sceneTransitionInProgress) return;

        if (string.IsNullOrEmpty(mainMenuSceneName) || !Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            Debug.LogWarning($"GameManager: Main Menu scene '{mainMenuSceneName}' is not in Build Settings.");
            return;
        }

        sceneTransitionInProgress = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void RestartGame()
    {
        if (sceneTransitionInProgress) return;

        sceneTransitionInProgress = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}

public enum GameState
{
    Waiting,
    Playing,
    Combat,
    Paused,
    GameOver,
    Victory
}
