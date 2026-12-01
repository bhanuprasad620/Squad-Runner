using System;
using System.Collections.Generic;
using UnityEngine;

public enum LevelDifficulty
{
    Easy,
    Normal,
    Hard,
    VeryHard,
    Expert,
    EasyMedium,
    MediumHard,
    FinalChallenge
}

public enum CoinClusterPattern
{
    Line,
    ZigZag,
    Arc
}

[Serializable]
public class TrackConfiguration
{
    [Min(1)] public int segmentCount = 8;
    [Min(1f)] public float segmentLength = 20f;
    [Min(1f)] public float trackWidth = 10f;
    [Min(0.5f)] public float horizontalPlayableLimit = 4f;
    public float trackTopY = 2f;
    [Tooltip("Walkable flat road deck height (1.198 in Level 1), distinct from curb height.")]
    public float roadSurfaceY = 1.2f;
    public bool includeEndTower = true;
    public Vector3 endTowerPosition = new Vector3(-0.10f, 1.20f, 154.85f);
}

[Serializable]
public class GatePlacementData
{
    public string label = "Gate";
    public Gate.GateType gateType = Gate.GateType.Add;
    [Min(0)] public int gateValue = 5;
    public Vector3 position;
    public float rotationY = 0f;
    public bool isTriggerOnly = false;
    public int pairId = -1;
}

[Serializable]
public class GatePairPlacementData
{
    public string pairLabel = "Gate Pair";
    public float zPosition = 20f;
    [Min(0.5f)] public float laneOffsetX = 2.5f;
    public GatePlacementData leftGate = new GatePlacementData();
    public GatePlacementData rightGate = new GatePlacementData();
}

[Serializable]
public class CoinClusterPlacementData
{
    public Vector3 startPosition;
    [Min(1)] public int coinCount = 5;
    [Min(0.2f)] public float spacing = 1.2f;
    public CoinClusterPattern pattern = CoinClusterPattern.Line;
    [Min(1)] public int coinValue = 1;
}

[Serializable]
public class TntPlacementData
{
    public Vector3 position;
    [Min(0f)] public float damage = 50f;
    [Min(0.5f)] public float explosionRadius = 2.5f;
}

[Serializable]
public class EnemyWaveData
{
    public Vector3 position;
    [Min(1)] public int enemyCount = 3;
    [Min(1f)] public float healthPerEnemy = 50f;
    [Min(0f)] public float damagePerEnemy = 10f;
    [Min(0.1f)] public float attackInterval = 1f;
}

[Serializable]
public class EliteEnemyData
{
    public Vector3 position;
    [Min(1f)] public float health = 200f;
    [Min(0f)] public float damage = 25f;
    [Min(0.1f)] public float attackInterval = 1.2f;
}

[Serializable]
public class MovingObstaclePlacementData
{
    public Vector3 startPosition;
    [Min(0f)] public float moveRangeX = 2.5f;
    [Min(0f)] public float moveSpeed = 2f;
    [Min(0f)] public float damageOnHit = 25f;
}

[Serializable]
public class MiniBossConfig
{
    public bool enabled = false;
    public Vector3 position = new Vector3(0f, 1.33f, 80f);
    [Min(1f)] public float health = 250f;
    [Min(0f)] public float damage = 15f;
    [Min(0.1f)] public float attackInterval = 1f;
    [Min(0.5f)] public float combatRange = 1f;
}

[Serializable]
public class LevelRewardConfig
{
    [Min(0)] public int baseCompletionCoins = 100;
    [Min(0)] public int coinsPerSurvivingMember = 5;
    [Min(0)] public int bonusCoinsPerStar = 25;
    [Min(1)] public int twoStarMinSurvivors = 3;
    [Min(1)] public int threeStarMinSurvivors = 8;
}

/// <summary>
/// Data-driven configuration asset describing a single game level's layout, combat balance, and rewards.
/// </summary>
[CreateAssetMenu(fileName = "Level_01_Data", menuName = "Squad Runner/Level Data")]
public class LevelData : ScriptableObject
{
    [Header("Level Identity")]
    [Min(1)] public int levelNumber = 1;
    public string levelName = "Level 1";
    public LevelDifficulty difficulty = LevelDifficulty.Easy;

    [Header("Squad & Player Baseline")]
    [Min(1)] public int startingSquadCount = 1;
    [Min(1f)] public float baseFollowerHealth = 100f;
    [Min(0f)] public float baseSquadDamagePerMember = 10f;

    [Header("Procedural Generation")]
    public bool useProceduralGeneration = false;

    [Header("Track Configuration")]
    public int trackSegmentCount = 8;
    public TrackConfiguration trackConfig = new TrackConfiguration();

    [Header("Gate Placements")]
    public List<GatePlacementData> gates = new List<GatePlacementData>();
    public List<GatePairPlacementData> gatePairs = new List<GatePairPlacementData>();

    [Header("Collectibles & Hazards")]
    public List<CoinClusterPlacementData> coinClusters = new List<CoinClusterPlacementData>();
    public List<TntPlacementData> tntPlacements = new List<TntPlacementData>();
    public List<MovingObstaclePlacementData> movingObstacles = new List<MovingObstaclePlacementData>();

    [Header("Enemies & Mini-Boss")]
    public List<EnemyWaveData> normalEnemyWaves = new List<EnemyWaveData>();
    public List<EliteEnemyData> eliteEncounters = new List<EliteEnemyData>();
    public MiniBossConfig miniBoss = new MiniBossConfig();

    [Header("Final Boss")]
    public Vector3 finalBossPosition = new Vector3(-0.15f, 1.33f, 145.90f);
    [Min(1f)] public float finalBossHealth = 500f;
    [Min(0f)] public float finalBossDamage = 20f;
    [Min(0.1f)] public float finalBossAttackInterval = 1f;
    [Min(0.5f)] public float finalBossCombatRange = 1f;

    [Header("Rewards")]
    public LevelRewardConfig rewardConfig = new LevelRewardConfig();

    private void OnValidate()
    {
        levelNumber = Mathf.Max(1, levelNumber);
        startingSquadCount = Mathf.Max(1, startingSquadCount);
        trackSegmentCount = Mathf.Max(1, trackSegmentCount);

        if (trackConfig != null)
        {
            trackConfig.segmentCount = trackSegmentCount;
        }
    }
}
