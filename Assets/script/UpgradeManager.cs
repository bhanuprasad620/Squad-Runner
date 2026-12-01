using System;
using System.Collections.Generic;
using UnityEngine;

public enum UpgradeType
{
    StartingSquadCount,
    MemberHealth,
    SquadDamage,
    AttackSpeed
}

[Serializable]
public class UpgradeStatConfig
{
    public UpgradeType upgradeType;
    public string displayName;
    [Min(1)] public int maxLevel = 10;
    [Min(1)] public int baseCost = 50;
    [Min(1f)] public float costGrowthMultiplier = 1.5f;
    [Min(0f)] public float bonusPerLevel = 1f;
}

/// <summary>
/// Manages persistent stat upgrade definitions, cost scaling, purchases, and runtime gameplay bonuses.
/// At upgrade level 0, all bonuses return 0 (and AttackSpeed multiplier returns 1f) to preserve Level 1 baselines.
/// </summary>
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Header("Persistence")]
    [SerializeField] private bool persistAcrossScenes = true;

    [Header("Upgrade Definitions")]
    [SerializeField]
    private List<UpgradeStatConfig> upgradeConfigs = new List<UpgradeStatConfig>
    {
        new UpgradeStatConfig
        {
            upgradeType = UpgradeType.StartingSquadCount,
            displayName = "Starting Squad",
            maxLevel = 10,
            baseCost = 100,
            costGrowthMultiplier = 1.6f,
            bonusPerLevel = 1f
        },
        new UpgradeStatConfig
        {
            upgradeType = UpgradeType.MemberHealth,
            displayName = "Squad Health",
            maxLevel = 10,
            baseCost = 75,
            costGrowthMultiplier = 1.5f,
            bonusPerLevel = 20f
        },
        new UpgradeStatConfig
        {
            upgradeType = UpgradeType.SquadDamage,
            displayName = "Attack Damage",
            maxLevel = 10,
            baseCost = 80,
            costGrowthMultiplier = 1.5f,
            bonusPerLevel = 2f
        },
        new UpgradeStatConfig
        {
            upgradeType = UpgradeType.AttackSpeed,
            displayName = "Attack Speed",
            maxLevel = 10,
            baseCost = 90,
            costGrowthMultiplier = 1.5f,
            bonusPerLevel = 0.10f
        }
    };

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

    public UpgradeStatConfig GetConfig(UpgradeType type)
    {
        for (int i = 0; i < upgradeConfigs.Count; i++)
        {
            if (upgradeConfigs[i].upgradeType == type)
            {
                return upgradeConfigs[i];
            }
        }
        return null;
    }

    public int GetUpgradeLevel(UpgradeType type)
    {
        if (SaveManager.Instance == null) return 0;
        return SaveManager.Instance.GetUpgradeLevel(type);
    }

    public int GetMaxLevel(UpgradeType type)
    {
        UpgradeStatConfig cfg = GetConfig(type);
        return cfg != null ? cfg.maxLevel : 0;
    }

    public bool IsMaxLevel(UpgradeType type)
    {
        UpgradeStatConfig cfg = GetConfig(type);
        if (cfg == null) return true;
        return GetUpgradeLevel(type) >= cfg.maxLevel;
    }

    public int GetUpgradeCost(UpgradeType type)
    {
        UpgradeStatConfig cfg = GetConfig(type);
        if (cfg == null) return -1;

        int level = GetUpgradeLevel(type);
        if (level >= cfg.maxLevel) return -1;

        return Mathf.Max(1, Mathf.RoundToInt(cfg.baseCost * Mathf.Pow(cfg.costGrowthMultiplier, level)));
    }

    public bool CanAffordUpgrade(UpgradeType type)
    {
        if (SaveManager.Instance == null || IsMaxLevel(type)) return false;

        int cost = GetUpgradeCost(type);
        return cost >= 0 && SaveManager.Instance.TotalCoins >= cost;
    }

    public bool TryPurchaseUpgrade(UpgradeType type)
    {
        if (SaveManager.Instance == null || IsMaxLevel(type)) return false;

        int cost = GetUpgradeCost(type);
        if (cost < 0 || !SaveManager.Instance.TrySpendCoins(cost))
        {
            return false;
        }

        int currentLevel = SaveManager.Instance.GetUpgradeLevel(type);
        SaveManager.Instance.SetUpgradeLevel(type, currentLevel + 1);
        return true;
    }

    public float GetTotalBonus(UpgradeType type)
    {
        UpgradeStatConfig cfg = GetConfig(type);
        if (cfg == null) return 0f;

        int level = GetUpgradeLevel(type);
        return level * cfg.bonusPerLevel;
    }

    public int GetStartingSquadBonus()
    {
        return Mathf.RoundToInt(GetTotalBonus(UpgradeType.StartingSquadCount));
    }

    public float GetMemberHealthBonus()
    {
        return GetTotalBonus(UpgradeType.MemberHealth);
    }

    public float GetSquadDamageBonus()
    {
        return GetTotalBonus(UpgradeType.SquadDamage);
    }

    public float GetAttackSpeedMultiplier()
    {
        return 1f + Mathf.Max(0f, GetTotalBonus(UpgradeType.AttackSpeed));
    }
}
