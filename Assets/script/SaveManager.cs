using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LevelStarEntry
{
    public int levelNumber;
    [Range(0, 3)] public int stars;
}

[Serializable]
public class PlayerProgressData
{
    public int unlockedLevel = 1;
    public List<int> completedLevels = new List<int>();
    public List<LevelStarEntry> levelStars = new List<LevelStarEntry>();
    public int totalCoins = 0;

    public int startingSquadUpgradeLevel = 0;
    public int memberHealthUpgradeLevel = 0;
    public int squadDamageUpgradeLevel = 0;
    public int attackSpeedUpgradeLevel = 0;
}

/// <summary>
/// Persistent progression save system backed by JSON + PlayerPrefs.
/// Survives scene reloads and avoids duplicate singleton instances.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    public const int MaxSupportedLevels = 8;
    private const string SaveKey = "SquadRunner_PlayerProgress_v1";

    [Header("Persistence")]
    [SerializeField] private bool persistAcrossScenes = true;

    [SerializeField] private PlayerProgressData progressData = new PlayerProgressData();
    private bool isLoaded;

    public int UnlockedLevel
    {
        get
        {
            EnsureLoaded();
            return progressData.unlockedLevel;
        }
    }

    public int TotalCoins
    {
        get
        {
            EnsureLoaded();
            return progressData.totalCoins;
        }
    }

    public PlayerProgressData ProgressData
    {
        get
        {
            EnsureLoaded();
            return progressData;
        }
    }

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

        LoadProgress();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void EnsureLoaded()
    {
        if (!isLoaded)
        {
            LoadProgress();
        }
    }

    public void LoadProgress()
    {
        isLoaded = true;

        if (!PlayerPrefs.HasKey(SaveKey))
        {
            progressData = CreateDefaultProgress();
            return;
        }

        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            progressData = CreateDefaultProgress();
            return;
        }

        try
        {
            PlayerProgressData loaded = JsonUtility.FromJson<PlayerProgressData>(json);
            progressData = loaded ?? CreateDefaultProgress();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"SaveManager: Failed to deserialize save data, resetting to defaults. {ex.Message}");
            progressData = CreateDefaultProgress();
        }

        SanitizeProgress();
    }

    public void SaveProgress()
    {
        EnsureLoaded();
        SanitizeProgress();

        string json = JsonUtility.ToJson(progressData);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
    }

    public void ResetSaveData()
    {
        progressData = CreateDefaultProgress();
        isLoaded = true;
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    public bool IsLevelUnlocked(int levelNumber)
    {
        EnsureLoaded();
        return levelNumber >= 1 && levelNumber <= progressData.unlockedLevel;
    }

    public bool IsLevelCompleted(int levelNumber)
    {
        EnsureLoaded();
        return progressData.completedLevels.Contains(levelNumber);
    }

    public int GetLevelStars(int levelNumber)
    {
        EnsureLoaded();
        for (int i = 0; i < progressData.levelStars.Count; i++)
        {
            if (progressData.levelStars[i].levelNumber == levelNumber)
            {
                return progressData.levelStars[i].stars;
            }
        }
        return 0;
    }

    public void RecordLevelCompletion(int levelNumber, int starsAwarded, int maxLevels = MaxSupportedLevels)
    {
        EnsureLoaded();
        if (levelNumber < 1) return;

        int clampedStars = Mathf.Clamp(starsAwarded, 1, 3);

        if (!progressData.completedLevels.Contains(levelNumber))
        {
            progressData.completedLevels.Add(levelNumber);
        }

        bool foundStarEntry = false;
        for (int i = 0; i < progressData.levelStars.Count; i++)
        {
            if (progressData.levelStars[i].levelNumber == levelNumber)
            {
                progressData.levelStars[i].stars = Mathf.Max(progressData.levelStars[i].stars, clampedStars);
                foundStarEntry = true;
                break;
            }
        }

        if (!foundStarEntry)
        {
            progressData.levelStars.Add(new LevelStarEntry
            {
                levelNumber = levelNumber,
                stars = clampedStars
            });
        }

        if (levelNumber >= progressData.unlockedLevel)
        {
            progressData.unlockedLevel = Mathf.Min(Mathf.Max(1, maxLevels), levelNumber + 1);
        }

        SaveProgress();
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;

        EnsureLoaded();
        progressData.totalCoins += amount;
        SaveProgress();
    }

    public bool TrySpendCoins(int amount)
    {
        EnsureLoaded();
        if (amount < 0) return false;
        if (progressData.totalCoins < amount) return false;

        progressData.totalCoins -= amount;
        SaveProgress();
        return true;
    }

    public int GetUpgradeLevel(UpgradeType upgradeType)
    {
        EnsureLoaded();
        switch (upgradeType)
        {
            case UpgradeType.StartingSquadCount:
                return progressData.startingSquadUpgradeLevel;
            case UpgradeType.MemberHealth:
                return progressData.memberHealthUpgradeLevel;
            case UpgradeType.SquadDamage:
                return progressData.squadDamageUpgradeLevel;
            case UpgradeType.AttackSpeed:
                return progressData.attackSpeedUpgradeLevel;
            default:
                return 0;
        }
    }

    public void SetUpgradeLevel(UpgradeType upgradeType, int level)
    {
        EnsureLoaded();
        int safeLevel = Mathf.Max(0, level);

        switch (upgradeType)
        {
            case UpgradeType.StartingSquadCount:
                progressData.startingSquadUpgradeLevel = safeLevel;
                break;
            case UpgradeType.MemberHealth:
                progressData.memberHealthUpgradeLevel = safeLevel;
                break;
            case UpgradeType.SquadDamage:
                progressData.squadDamageUpgradeLevel = safeLevel;
                break;
            case UpgradeType.AttackSpeed:
                progressData.attackSpeedUpgradeLevel = safeLevel;
                break;
        }

        SaveProgress();
    }

    private PlayerProgressData CreateDefaultProgress()
    {
        return new PlayerProgressData
        {
            unlockedLevel = 1,
            completedLevels = new List<int>(),
            levelStars = new List<LevelStarEntry>(),
            totalCoins = 0
        };
    }

    private void SanitizeProgress()
    {
        if (progressData == null)
        {
            progressData = CreateDefaultProgress();
            return;
        }

        progressData.unlockedLevel = Mathf.Clamp(progressData.unlockedLevel, 1, MaxSupportedLevels);
        progressData.totalCoins = Mathf.Max(0, progressData.totalCoins);
        if (progressData.completedLevels == null) progressData.completedLevels = new List<int>();
        if (progressData.levelStars == null) progressData.levelStars = new List<LevelStarEntry>();

        progressData.startingSquadUpgradeLevel = Mathf.Max(0, progressData.startingSquadUpgradeLevel);
        progressData.memberHealthUpgradeLevel = Mathf.Max(0, progressData.memberHealthUpgradeLevel);
        progressData.squadDamageUpgradeLevel = Mathf.Max(0, progressData.squadDamageUpgradeLevel);
        progressData.attackSpeedUpgradeLevel = Mathf.Max(0, progressData.attackSpeedUpgradeLevel);
    }
}
