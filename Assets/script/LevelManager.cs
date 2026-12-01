using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads LevelData configurations, applies starting parameters and upgrades to gameplay systems,
/// tracks active level metadata, and coordinates level completion rewards without duplicating GameManager state.
/// </summary>
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    [Header("Persistence")]
    [SerializeField] private bool persistAcrossScenes = true;

    [Header("Level Configuration")]
    public LevelData activeLevelData;
    public List<LevelData> availableLevels = new List<LevelData>();

    [Header("Scene Routing")]
    public string mainMenuSceneName = "MainMenu";
    public string levelOneSceneName = "level one";
    public string proceduralGameplaySceneName = "ProceduralGameplay";

    [Header("Scene References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;
    public SquadController playerController;
    public BossCombat bossCombat;
    public LevelGenerator levelGenerator;

    public int CurrentLevelNumber => activeLevelData != null ? activeLevelData.levelNumber : 1;
    public string CurrentLevelName => activeLevelData != null ? activeLevelData.levelName : "Level 1";
    public bool IsLevelCompletionHandled { get; private set; }
    public LevelRewardSummary LastRewardSummary { get; private set; }

    private bool initializedForCurrentLoad;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (persistAcrossScenes && transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }

        initializedForCurrentLoad = false;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        if (!initializedForCurrentLoad)
        {
            InitializeLevel();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        initializedForCurrentLoad = false;
        InitializeLevel();
    }

    public LevelData FindLevelData(int levelNumber)
    {
        for (int i = 0; i < availableLevels.Count; i++)
        {
            LevelData candidate = availableLevels[i];
            if (candidate != null && candidate.levelNumber == levelNumber)
            {
                return candidate;
            }
        }
        return null;
    }

    public bool IsLevelUnlocked(int levelNumber)
    {
        if (levelNumber < 1) return false;

        if (SaveManager.Instance != null)
        {
            return SaveManager.Instance.IsLevelUnlocked(levelNumber);
        }

        // Without SaveManager, never assume Levels 2-8 are unlocked merely because their assets exist.
        return levelNumber == 1;
    }

    public bool SelectLevelByNumber(int levelNumber)
    {
        LevelData targetData = FindLevelData(levelNumber);
        if (targetData == null)
        {
            Debug.LogWarning($"LevelManager: Invalid level number {levelNumber}; no matching LevelData in availableLevels.");
            return false;
        }

        if (!IsLevelUnlocked(levelNumber))
        {
            Debug.LogWarning($"LevelManager: Level {levelNumber} is locked and cannot be launched.");
            return false;
        }

        string targetScene = (levelNumber == 1) ? levelOneSceneName : proceduralGameplaySceneName;
        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogWarning($"LevelManager: Target scene '{targetScene}' is not in Build Settings and cannot be loaded.");
            return false;
        }

        activeLevelData = targetData;
        initializedForCurrentLoad = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(targetScene);
        return true;
    }

    public void LoadLevel(LevelData levelData)
    {
        if (levelData == null)
        {
            Debug.LogWarning("LevelManager: Cannot load null LevelData.");
            return;
        }

        activeLevelData = levelData;
        initializedForCurrentLoad = false;
        InitializeLevel();
    }

    public TrackConfiguration GetTrackConfiguration()
    {
        return activeLevelData != null ? activeLevelData.trackConfig : null;
    }

    public void InitializeLevel()
    {
        if (initializedForCurrentLoad) return;

        initializedForCurrentLoad = true;
        IsLevelCompletionHandled = false;
        LastRewardSummary = default;
        Time.timeScale = 1f;

        if (SceneManager.GetActiveScene().name == mainMenuSceneName)
        {
            return;
        }

        ResolveSceneReferences();

        if (RewardManager.Instance != null)
        {
            RewardManager.Instance.ResetRunCoins();
        }

        if (activeLevelData == null)
        {
            Debug.LogWarning("LevelManager: No activeLevelData assigned; keeping existing scene defaults.");
            return;
        }

        int squadBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetStartingSquadBonus() : 0;
        float healthBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetMemberHealthBonus() : 0f;
        float damageBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetSquadDamageBonus() : 0f;
        float atkSpeedMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetAttackSpeedMultiplier() : 1f;

        if (squadManager != null)
        {
            squadManager.followerHealth = activeLevelData.baseFollowerHealth + healthBonus;

            if (squadManager.leader != null)
            {
                Health leaderHealth = squadManager.leader.GetComponent<Health>();
                if (leaderHealth != null)
                {
                    leaderHealth.SetMaxHealth(activeLevelData.baseFollowerHealth + healthBonus, resetCurrentHealth: true);
                }
            }

            int targetStartCount = Mathf.Max(1, activeLevelData.startingSquadCount + squadBonus);
            squadManager.SetStartingSquadCount(targetStartCount);
        }

        if (playerController != null && activeLevelData.trackConfig != null)
        {
            playerController.horizontalLimit = activeLevelData.trackConfig.horizontalPlayableLimit;
        }

        if (levelGenerator != null && activeLevelData.useProceduralGeneration)
        {
            levelGenerator.GenerateLevel(activeLevelData, forceRegenerate: false);
            if (levelGenerator.bossSpawner != null && levelGenerator.bossSpawner.SpawnedFinalBoss != null)
            {
                bossCombat = levelGenerator.bossSpawner.SpawnedFinalBoss;
            }
        }

        if (bossCombat != null)
        {
            if (bossCombat.bossHealthUI == null)
                bossCombat.bossHealthUI = FindFirstObjectByType<BossHealthUI>(FindObjectsInactive.Include);
            if (bossCombat.playerHealthUI == null)
                bossCombat.playerHealthUI = FindFirstObjectByType<PlayerHealthUI>(FindObjectsInactive.Include);

            bossCombat.damagePerMember = activeLevelData.baseSquadDamagePerMember + damageBonus;
            bossCombat.bossDamage = activeLevelData.finalBossDamage;
            bossCombat.combatRange = activeLevelData.finalBossCombatRange;
            bossCombat.attackInterval = Mathf.Max(0.1f, activeLevelData.finalBossAttackInterval / Mathf.Max(0.1f, atkSpeedMultiplier));

            Health bossHealth = bossCombat.bossHealth != null ? bossCombat.bossHealth : bossCombat.GetComponent<Health>();
            if (bossHealth != null)
            {
                bossHealth.SetMaxHealth(activeLevelData.finalBossHealth, resetCurrentHealth: true);
            }
        }

        Debug.Log($"LevelManager: Initialized Level {activeLevelData.levelNumber} ('{activeLevelData.levelName}').");
    }

    public void HandleLevelCompleted()
    {
        if (IsLevelCompletionHandled) return;
        IsLevelCompletionHandled = true;

        if (activeLevelData == null) return;

        int survivors = CountLivingSquadMembers();
        if (RewardManager.Instance != null)
        {
            LastRewardSummary = RewardManager.Instance.AwardLevelCompletion(activeLevelData, survivors);
        }
    }

    private int CountLivingSquadMembers()
    {
        if (squadManager == null) return 0;

        List<GameObject> members = squadManager.GetAllSquadMembers();
        int count = 0;
        for (int i = 0; i < members.Count; i++)
        {
            GameObject go = members[i];
            if (go == null) continue;

            Health h = go.GetComponent<Health>();
            if (h == null || !h.IsDead)
            {
                count++;
            }
        }
        return count;
    }

    private void ResolveSceneReferences()
    {
        if (squadManager == null)
            squadManager = FindFirstObjectByType<SquadManager>();

        if (playerController == null)
            playerController = FindFirstObjectByType<SquadController>();

        if (bossCombat == null)
            bossCombat = FindFirstObjectByType<BossCombat>();

        if (levelGenerator == null)
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
    }
}
