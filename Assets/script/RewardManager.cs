using System;
using UnityEngine;

[Serializable]
public struct LevelRewardSummary
{
    public int levelNumber;
    public int starsEarned;
    public int baseCoins;
    public int survivorBonusCoins;
    public int starBonusCoins;
    public int totalCoinsAwarded;
}

/// <summary>
/// Calculates level completion rewards and star ratings, and reports progression updates to SaveManager.
/// Avoids duplicating coin collection trigger logic.
/// </summary>
public class RewardManager : MonoBehaviour
{
    public static RewardManager Instance { get; private set; }

    [Header("Persistence")]
    [SerializeField] private bool persistAcrossScenes = true;

    public int RunCollectedCoins { get; private set; }

    public event Action<int> OnRunCoinsChanged;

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
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ResetRunCoins()
    {
        RunCollectedCoins = 0;
        OnRunCoinsChanged?.Invoke(RunCollectedCoins);
    }

    public void RecordPickupCoin(int coinValue = 1)
    {
        if (coinValue <= 0) return;

        RunCollectedCoins += coinValue;
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.AddCoins(coinValue);
        }

        OnRunCoinsChanged?.Invoke(RunCollectedCoins);
    }

    public int CalculateStars(LevelData levelData, int survivingSquadMembers)
    {
        if (levelData == null || levelData.rewardConfig == null)
            return 1;

        LevelRewardConfig cfg = levelData.rewardConfig;
        if (survivingSquadMembers >= cfg.threeStarMinSurvivors)
            return 3;

        if (survivingSquadMembers >= cfg.twoStarMinSurvivors)
            return 2;

        return 1;
    }

    public LevelRewardSummary CalculateReward(LevelData levelData, int survivingSquadMembers)
    {
        if (levelData == null)
        {
            return default;
        }

        LevelRewardConfig cfg = levelData.rewardConfig ?? new LevelRewardConfig();
        int safeSurvivors = Mathf.Max(0, survivingSquadMembers);
        int stars = CalculateStars(levelData, safeSurvivors);

        int baseCoins = Mathf.Max(0, cfg.baseCompletionCoins);
        int survivorCoins = safeSurvivors * Mathf.Max(0, cfg.coinsPerSurvivingMember);
        int starCoins = stars * Mathf.Max(0, cfg.bonusCoinsPerStar);

        return new LevelRewardSummary
        {
            levelNumber = levelData.levelNumber,
            starsEarned = stars,
            baseCoins = baseCoins,
            survivorBonusCoins = survivorCoins,
            starBonusCoins = starCoins,
            totalCoinsAwarded = baseCoins + survivorCoins + starCoins
        };
    }

    public LevelRewardSummary AwardLevelCompletion(LevelData levelData, int survivingSquadMembers)
    {
        LevelRewardSummary summary = CalculateReward(levelData, survivingSquadMembers);
        if (levelData == null) return summary;

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.AddCoins(summary.totalCoinsAwarded);
            SaveManager.Instance.RecordLevelCompletion(levelData.levelNumber, summary.starsEarned);
        }

        Debug.Log($"RewardManager: Level {levelData.levelNumber} cleared with {summary.starsEarned} star(s), +{summary.totalCoinsAwarded} coins.");
        return summary;
    }
}
