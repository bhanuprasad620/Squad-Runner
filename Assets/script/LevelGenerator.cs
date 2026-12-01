using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Central opt-in procedural level generator driven by LevelData.
/// Coordinates track segment pooling and independent GatePair, CoinCluster, TNTExplosive,
/// MovingObstacle, EnemySpawner, and BossSpawner subsystems without duplicating their logic.
/// </summary>
public class LevelGenerator : MonoBehaviour
{
    public const float DefaultStartingSegmentZ = 10.01f;
    public const float DefaultSegmentLength = 20f;
    public const float DefaultTrackWidth = 10f;
    public const float DefaultRoadSurfaceY = 1.2f;
    public const float DefaultHorizontalLimit = 4f;
    private const float MinGateEncounterClearanceZ = 3.5f;

    [Header("Generation Control")]
    [SerializeField] private bool generateOnStart = false;
    public LevelData overrideLevelData;

    [Header("Track & Environment Prefabs")]
    public GameObject trackSegmentPrefab;
    public GameObject endTowerPrefab;
    [Tooltip("Y-axis rotation applied to spawned EndTower so its arched entrance faces the approaching player (-Z).")]
    public float endTowerRotationY = 180f;

    [Header("Gameplay Prefabs")]
    public GameObject addGatePrefab;
    public GameObject subtract5GatePrefab;
    public GameObject subtract3GatePrefab;
    public GameObject multiply2GatePrefab;
    public GameObject multiply5GatePrefab;
    public TMP_FontAsset gateFontAsset;

    public GameObject coinPrefab;
    public GameObject tntPrefab;
    public GameObject movingObstaclePrefab;
    public GameObject normalEnemyPrefab;
    public GameObject eliteEnemyPrefab;
    public GameObject miniBossPrefab;
    public GameObject finalBossPrefab;

    [Header("Subsystem Spawners (Auto-Created if Empty)")]
    public EnemySpawner enemySpawner;
    public BossSpawner bossSpawner;

    [Header("Scene References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;
    public SquadController playerController;

    public bool HasGenerated { get; private set; }
    public LevelData ActiveGeneratedLevelData { get; private set; }
    public IReadOnlyList<GameObject> ActiveTrackSegments => activeTrackSegments;
    public IReadOnlyList<GatePair> ActiveGatePairs => activeGatePairs;
    public IReadOnlyList<CoinCluster> ActiveCoinClusters => activeCoinClusters;
    public IReadOnlyList<TNTExplosive> ActiveTnts => activeTnts;
    public IReadOnlyList<MovingObstacle> ActiveMovingObstacles => activeObstacles;
    public GameObject SpawnedEndTower => spawnedEndTower;

    private Transform trackContainer;
    private Transform gatesContainer;
    private Transform coinsContainer;
    private Transform hazardsContainer;

    private readonly List<GameObject> trackPool = new List<GameObject>();
    private readonly List<GameObject> activeTrackSegments = new List<GameObject>();
    private readonly List<GatePair> gatePairPool = new List<GatePair>();
    private readonly List<GatePair> activeGatePairs = new List<GatePair>();
    private readonly List<CoinCluster> coinClusterPool = new List<CoinCluster>();
    private readonly List<CoinCluster> activeCoinClusters = new List<CoinCluster>();
    private readonly List<TNTExplosive> tntPool = new List<TNTExplosive>();
    private readonly List<TNTExplosive> activeTnts = new List<TNTExplosive>();
    private readonly List<MovingObstacle> obstaclePool = new List<MovingObstacle>();
    private readonly List<MovingObstacle> activeObstacles = new List<MovingObstacle>();

    private GameObject spawnedEndTower;

    private void Start()
    {
        if (generateOnStart && !HasGenerated)
        {
            LevelData target = ResolveTargetLevelData();
            if (target != null)
            {
                GenerateLevel(target);
            }
        }
    }

    public LevelData ResolveTargetLevelData()
    {
        if (overrideLevelData != null)
            return overrideLevelData;

        if (LevelManager.Instance != null)
            return LevelManager.Instance.activeLevelData;

        return null;
    }

    public bool GenerateFromLevelManager(bool forceRegenerate = false)
    {
        LevelData data = ResolveTargetLevelData();
        return GenerateLevel(data, forceRegenerate);
    }

    public bool GenerateLevel(LevelData levelData, bool forceRegenerate = false)
    {
        // 1. Validate LevelData (opt-in check keeps Level 1 hand-placed scene untouched)
        if (!ValidateLevelData(levelData))
            return false;

        if (!levelData.useProceduralGeneration)
        {
            Debug.Log($"LevelGenerator ({name}): Level {levelData.levelNumber} has useProceduralGeneration=false; keeping existing scene layout.");
            return false;
        }

        if (HasGenerated && ActiveGeneratedLevelData == levelData && !forceRegenerate)
        {
            return true;
        }

        ClearLevel();
        EnsureContainers();
        ResolveSceneReferences();
        EnsureSpawnersConfigured();

        ActiveGeneratedLevelData = levelData;
        HasGenerated = true;

        TrackConfiguration trackCfg = BuildNormalizedTrackConfig(levelData);

        // 2. Track segments & boundaries
        GenerateTrack(levelData, trackCfg);

        // 3. Gate pairs
        GenerateGatePairs(levelData, trackCfg);

        // 4. Coin clusters
        GenerateCoinClusters(levelData, trackCfg);

        // 5. TNT hazards
        GenerateTnts(levelData, trackCfg);

        // 6. Moving obstacles
        GenerateMovingObstacles(levelData, trackCfg);

        // 7 & 8. Normal enemy waves & Elite encounters
        if (enemySpawner != null)
        {
            enemySpawner.SpawnEncounters(levelData);
        }

        // 9 & 10. Mini-boss & Final boss
        if (bossSpawner != null)
        {
            bossSpawner.SpawnBosses(levelData);
        }

        // 11. Validate placements & spacing
        ValidatePositionsAndSpacing(levelData, trackCfg);

        Debug.Log($"LevelGenerator: Generated Level {levelData.levelNumber} ('{levelData.levelName}') with {activeTrackSegments.Count} track segments.");
        return true;
    }

    public void ClearLevel()
    {
        ReturnGameObjectPool(trackPool, activeTrackSegments);

        if (spawnedEndTower != null)
        {
            spawnedEndTower.SetActive(false);
        }

        for (int i = 0; i < gatePairPool.Count; i++)
        {
            if (gatePairPool[i] != null)
            {
                gatePairPool[i].ClearPair();
                gatePairPool[i].gameObject.SetActive(false);
            }
        }
        activeGatePairs.Clear();

        for (int i = 0; i < coinClusterPool.Count; i++)
        {
            if (coinClusterPool[i] != null)
            {
                coinClusterPool[i].ReturnAllToPool();
                coinClusterPool[i].gameObject.SetActive(false);
            }
        }
        activeCoinClusters.Clear();

        for (int i = 0; i < tntPool.Count; i++)
        {
            if (tntPool[i] != null)
            {
                tntPool[i].gameObject.SetActive(false);
            }
        }
        activeTnts.Clear();

        for (int i = 0; i < obstaclePool.Count; i++)
        {
            if (obstaclePool[i] != null)
            {
                obstaclePool[i].Deactivate();
            }
        }
        activeObstacles.Clear();

        if (enemySpawner != null)
        {
            enemySpawner.ClearEncounters();
        }

        if (bossSpawner != null)
        {
            bossSpawner.ClearBosses();
        }

        HasGenerated = false;
        ActiveGeneratedLevelData = null;
    }

    private bool ValidateLevelData(LevelData data)
    {
        if (data == null)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Missing LevelData; cannot generate level.", this);
            return false;
        }

        if (!data.useProceduralGeneration)
            return true; // Caller handles opt-out cleanly without warning spam

        if (data.trackSegmentCount < 1)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Invalid trackSegmentCount ({data.trackSegmentCount}); must be >= 1.", this);
            return false;
        }

        if (data.trackConfig != null)
        {
            if (data.trackConfig.segmentLength <= 0f || data.trackConfig.trackWidth <= 0f)
            {
                Debug.LogWarning($"LevelGenerator ({name}): Invalid TrackConfiguration dimensions (length={data.trackConfig.segmentLength}, width={data.trackConfig.trackWidth}).", this);
                return false;
            }
        }

        return true;
    }

    private TrackConfiguration BuildNormalizedTrackConfig(LevelData data)
    {
        TrackConfiguration src = data.trackConfig ?? new TrackConfiguration();
        return new TrackConfiguration
        {
            segmentCount = Mathf.Max(1, data.trackSegmentCount),
            segmentLength = src.segmentLength > 0.1f ? src.segmentLength : DefaultSegmentLength,
            trackWidth = src.trackWidth > 0.5f ? src.trackWidth : DefaultTrackWidth,
            horizontalPlayableLimit = src.horizontalPlayableLimit > 0.2f ? src.horizontalPlayableLimit : DefaultHorizontalLimit,
            trackTopY = src.trackTopY,
            roadSurfaceY = src.roadSurfaceY > 0.01f ? src.roadSurfaceY : DefaultRoadSurfaceY,
            includeEndTower = src.includeEndTower,
            endTowerPosition = src.endTowerPosition
        };
    }

    private void GenerateTrack(LevelData data, TrackConfiguration cfg)
    {
        if (trackSegmentPrefab == null)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Missing trackSegmentPrefab; track segments were not spawned.", this);
            return;
        }

        for (int i = 0; i < cfg.segmentCount; i++)
        {
            GameObject seg = AcquireFromGameObjectPool(trackPool, trackSegmentPrefab, trackContainer, $"TrackSegment_{i}");
            float z = DefaultStartingSegmentZ + i * cfg.segmentLength;
            seg.transform.SetPositionAndRotation(new Vector3(0f, 0f, z), Quaternion.identity);
            activeTrackSegments.Add(seg);
        }

        if (playerController != null)
        {
            playerController.horizontalLimit = cfg.horizontalPlayableLimit;
        }

        if (squadManager != null)
        {
            squadManager.followerHorizontalLimit = Mathf.Max(cfg.horizontalPlayableLimit, cfg.horizontalPlayableLimit + 0.2f);
        }

        if (cfg.includeEndTower)
        {
            if (endTowerPrefab == null)
            {
                Debug.LogWarning($"LevelGenerator ({name}): includeEndTower is enabled but endTowerPrefab is missing.", this);
            }
            else
            {
                if (spawnedEndTower == null)
                {
                    spawnedEndTower = Instantiate(endTowerPrefab, trackContainer);
                    spawnedEndTower.name = "EndTower";
                }
                float lastSegFrontZ = DefaultStartingSegmentZ + (cfg.segmentCount - 1) * cfg.segmentLength;
                float towerZ = cfg.segmentCount == 8 && cfg.endTowerPosition.z > lastSegFrontZ
                    ? cfg.endTowerPosition.z
                    : lastSegFrontZ + 4.84f;
                Vector3 towerPos = new Vector3(cfg.endTowerPosition.x, cfg.roadSurfaceY, towerZ);
                spawnedEndTower.transform.SetPositionAndRotation(towerPos, Quaternion.Euler(0f, endTowerRotationY, 0f));
                spawnedEndTower.SetActive(true);
            }
        }
    }

    private void GenerateGatePairs(LevelData data, TrackConfiguration cfg)
    {
        if (data.gatePairs == null || data.gatePairs.Count == 0)
            return;

        for (int i = 0; i < data.gatePairs.Count; i++)
        {
            GatePairPlacementData pairData = data.gatePairs[i];
            if (pairData == null) continue;

            GatePair gp = AcquireComponentPool(gatePairPool, gatesContainer, $"GatePair_{i}");
            gp.addGatePrefab = addGatePrefab;
            gp.subtract5GatePrefab = subtract5GatePrefab;
            gp.subtract3GatePrefab = subtract3GatePrefab;
            gp.multiply2GatePrefab = multiply2GatePrefab;
            gp.multiply5GatePrefab = multiply5GatePrefab;
            gp.fallbackFontAsset = gateFontAsset;
            gp.Configure(pairData, cfg, squadManager);
            activeGatePairs.Add(gp);
        }
    }

    private void GenerateCoinClusters(LevelData data, TrackConfiguration cfg)
    {
        if (data.coinClusters == null || data.coinClusters.Count == 0)
            return;

        if (coinPrefab == null)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Missing coinPrefab; skipping {data.coinClusters.Count} coin cluster(s).", this);
            return;
        }

        for (int i = 0; i < data.coinClusters.Count; i++)
        {
            CoinClusterPlacementData clusterData = data.coinClusters[i];
            if (clusterData == null) continue;

            CoinCluster cc = AcquireComponentPool(coinClusterPool, coinsContainer, $"CoinCluster_{i}");
            cc.coinPrefab = coinPrefab;
            cc.Configure(clusterData, cfg);
            activeCoinClusters.Add(cc);
        }
    }

    private void GenerateTnts(LevelData data, TrackConfiguration cfg)
    {
        if (data.tntPlacements == null || data.tntPlacements.Count == 0)
            return;

        if (tntPrefab == null)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Missing tntPrefab; skipping {data.tntPlacements.Count} TNT placement(s).", this);
            return;
        }

        for (int i = 0; i < data.tntPlacements.Count; i++)
        {
            TntPlacementData tntData = data.tntPlacements[i];
            if (tntData == null) continue;

            TNTExplosive tnt = AcquirePrefabComponentPool(tntPool, tntPrefab, hazardsContainer, $"TNT_{i}");
            tnt.squadManager = squadManager;
            tnt.Configure(tntData, cfg.roadSurfaceY);
            activeTnts.Add(tnt);
        }
    }

    private void GenerateMovingObstacles(LevelData data, TrackConfiguration cfg)
    {
        if (data.movingObstacles == null || data.movingObstacles.Count == 0)
            return;

        if (movingObstaclePrefab == null)
        {
            Debug.LogWarning($"LevelGenerator ({name}): Missing movingObstaclePrefab; skipping {data.movingObstacles.Count} moving obstacle(s).", this);
            return;
        }

        for (int i = 0; i < data.movingObstacles.Count; i++)
        {
            MovingObstaclePlacementData obsData = data.movingObstacles[i];
            if (obsData == null) continue;

            MovingObstacle obs = AcquirePrefabComponentPool(obstaclePool, movingObstaclePrefab, hazardsContainer, $"MovingObstacle_{i}");
            obs.squadManager = squadManager;
            obs.Configure(obsData, cfg);
            activeObstacles.Add(obs);
        }
    }

    private void ValidatePositionsAndSpacing(LevelData data, TrackConfiguration cfg)
    {
        float minTrackZ = DefaultStartingSegmentZ - cfg.segmentLength;
        float maxTrackZ = DefaultStartingSegmentZ + (cfg.segmentCount - 1) * cfg.segmentLength;

        List<float> gateZs = new List<float>();
        if (data.gatePairs != null)
        {
            for (int i = 0; i < data.gatePairs.Count; i++)
            {
                if (data.gatePairs[i] == null) continue;
                float z = data.gatePairs[i].zPosition;
                gateZs.Add(z);

                if (z < minTrackZ || z > maxTrackZ)
                {
                    Debug.LogWarning($"LevelGenerator: GatePair '{data.gatePairs[i].pairLabel}' at Z={z:F2} is outside track bounds [{minTrackZ:F2}, {maxTrackZ:F2}].", this);
                }
            }
        }

        CheckEncounterSpacing("FinalBoss", data.finalBossPosition.z, minTrackZ, maxTrackZ, gateZs);

        if (data.miniBoss != null && data.miniBoss.enabled)
        {
            CheckEncounterSpacing("MiniBoss", data.miniBoss.position.z, minTrackZ, maxTrackZ, gateZs);
        }

        if (data.normalEnemyWaves != null)
        {
            for (int i = 0; i < data.normalEnemyWaves.Count; i++)
            {
                if (data.normalEnemyWaves[i] != null)
                    CheckEncounterSpacing($"NormalWave_{i}", data.normalEnemyWaves[i].position.z, minTrackZ, maxTrackZ, gateZs);
            }
        }

        if (data.eliteEncounters != null)
        {
            for (int i = 0; i < data.eliteEncounters.Count; i++)
            {
                if (data.eliteEncounters[i] != null)
                    CheckEncounterSpacing($"Elite_{i}", data.eliteEncounters[i].position.z, minTrackZ, maxTrackZ, gateZs);
            }
        }
    }

    private void CheckEncounterSpacing(string label, float z, float minTrackZ, float maxTrackZ, List<float> gateZs)
    {
        if (z < minTrackZ || z > maxTrackZ)
        {
            Debug.LogWarning($"LevelGenerator: {label} at Z={z:F2} lies outside track bounds [{minTrackZ:F2}, {maxTrackZ:F2}].", this);
        }

        for (int i = 0; i < gateZs.Count; i++)
        {
            if (Mathf.Abs(z - gateZs[i]) < MinGateEncounterClearanceZ)
            {
                Debug.LogWarning($"LevelGenerator: {label} at Z={z:F2} overlaps or sits too close (<{MinGateEncounterClearanceZ}m) to GatePair at Z={gateZs[i]:F2}.", this);
            }
        }
    }

    private void EnsureContainers()
    {
        if (trackContainer == null) trackContainer = CreateContainer("TrackContainer");
        if (gatesContainer == null) gatesContainer = CreateContainer("GatesContainer");
        if (coinsContainer == null) coinsContainer = CreateContainer("CoinsContainer");
        if (hazardsContainer == null) hazardsContainer = CreateContainer("HazardsContainer");
    }

    private Transform CreateContainer(string containerName)
    {
        Transform existing = transform.Find(containerName);
        if (existing != null) return existing;

        GameObject go = new GameObject(containerName);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private void ResolveSceneReferences()
    {
        if (squadManager == null)
            squadManager = FindFirstObjectByType<SquadManager>();

        if (playerController == null)
            playerController = FindFirstObjectByType<SquadController>();
    }

    private void EnsureSpawnersConfigured()
    {
        if (enemySpawner == null)
        {
            enemySpawner = GetComponentInChildren<EnemySpawner>(true);
            if (enemySpawner == null)
            {
                GameObject go = new GameObject("EnemySpawner");
                go.transform.SetParent(transform, false);
                enemySpawner = go.AddComponent<EnemySpawner>();
            }
        }

        enemySpawner.normalEnemyPrefab = normalEnemyPrefab;
        enemySpawner.eliteEnemyPrefab = eliteEnemyPrefab;
        enemySpawner.squadManager = squadManager;
        enemySpawner.playerController = playerController;

        if (bossSpawner == null)
        {
            bossSpawner = GetComponentInChildren<BossSpawner>(true);
            if (bossSpawner == null)
            {
                GameObject go = new GameObject("BossSpawner");
                go.transform.SetParent(transform, false);
                bossSpawner = go.AddComponent<BossSpawner>();
            }
        }

        bossSpawner.miniBossPrefab = miniBossPrefab;
        bossSpawner.finalBossPrefab = finalBossPrefab;
        bossSpawner.squadManager = squadManager;
        bossSpawner.playerController = playerController;
    }

    private GameObject AcquireFromGameObjectPool(List<GameObject> pool, GameObject prefab, Transform parent, string instanceName)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].activeSelf)
            {
                pool[i].name = instanceName;
                pool[i].SetActive(true);
                return pool[i];
            }
        }

        GameObject created = Instantiate(prefab, parent);
        created.name = instanceName;
        pool.Add(created);
        return created;
    }

    private T AcquireComponentPool<T>(List<T> pool, Transform parent, string instanceName) where T : Component
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].gameObject.activeSelf)
            {
                pool[i].gameObject.name = instanceName;
                pool[i].gameObject.SetActive(true);
                return pool[i];
            }
        }

        GameObject go = new GameObject(instanceName);
        go.transform.SetParent(parent, false);
        T comp = go.AddComponent<T>();
        pool.Add(comp);
        return comp;
    }

    private T AcquirePrefabComponentPool<T>(List<T> pool, GameObject prefab, Transform parent, string instanceName) where T : Component
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].gameObject.activeSelf)
            {
                pool[i].gameObject.name = instanceName;
                pool[i].gameObject.SetActive(true);
                return pool[i];
            }
        }

        GameObject go = Instantiate(prefab, parent);
        go.name = instanceName;
        T comp = go.GetComponent<T>();
        if (comp == null)
        {
            comp = go.AddComponent<T>();
        }
        pool.Add(comp);
        return comp;
    }

    private void ReturnGameObjectPool(List<GameObject> pool, List<GameObject> activeList)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].activeSelf)
            {
                pool[i].SetActive(false);
            }
        }
        activeList.Clear();
    }
}
