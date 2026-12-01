using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arranges and pools reusable CoinPickup instances in Line, ZigZag, or Arc patterns
/// aligned to roadSurfaceY and clamped strictly inside playable track horizontal limits.
/// </summary>
public class CoinCluster : MonoBehaviour
{
    private const float CoinHalfWidth = 0.35f;

    [Header("Prefab & Pool")]
    public GameObject coinPrefab;
    [SerializeField] private bool generateOnStart = false;

    [Header("Cluster Settings")]
    public CoinClusterPattern pattern = CoinClusterPattern.Line;
    [Min(1)] public int coinCount = 5;
    [Min(0.2f)] public float spacing = 1.2f;
    [Min(1)] public int coinValue = 1;

    [Header("Track & Height Alignment")]
    public float roadSurfaceY = 1.2f;
    public float heightAboveRoad = 0.65f;
    [Min(0.5f)] public float trackHorizontalLimit = 4f;

    [Header("Pattern Shape")]
    public float zigZagWidth = 1.6f;
    public float arcWidth = 2.4f;
    public float arcHeight = 0.35f;

    private readonly List<CoinPickup> pooledCoins = new List<CoinPickup>();
    private readonly List<CoinPickup> activeCoins = new List<CoinPickup>();

    public IReadOnlyList<CoinPickup> ActiveCoins => activeCoins;
    public int PoolSize => pooledCoins.Count;

    private void Start()
    {
        if (generateOnStart)
        {
            BuildCluster();
        }
    }

    public void Configure(CoinClusterPlacementData data, TrackConfiguration trackConfig)
    {
        if (data == null)
        {
            Debug.LogWarning($"CoinCluster ({name}): Null CoinClusterPlacementData provided.", this);
            return;
        }

        if (trackConfig != null)
        {
            roadSurfaceY = trackConfig.roadSurfaceY;
            trackHorizontalLimit = trackConfig.horizontalPlayableLimit;
        }

        transform.position = new Vector3(
            ClampXToTrack(data.startPosition.x),
            roadSurfaceY + heightAboveRoad + data.startPosition.y,
            data.startPosition.z
        );

        pattern = data.pattern;
        coinCount = Mathf.Max(1, data.coinCount);
        spacing = Mathf.Max(0.2f, data.spacing);
        coinValue = Mathf.Max(1, data.coinValue);

        BuildCluster();
    }

    public void WarmPool(int targetCount)
    {
        if (coinPrefab == null)
        {
            Debug.LogWarning($"CoinCluster ({name}): coinPrefab reference is missing; cannot warm pool.", this);
            return;
        }

        int safeCount = Mathf.Max(0, targetCount);
        while (pooledCoins.Count < safeCount)
        {
            GameObject instance = Instantiate(coinPrefab, transform);
            instance.name = $"{coinPrefab.name}_{pooledCoins.Count}";
            CoinPickup pickup = instance.GetComponent<CoinPickup>();
            if (pickup == null)
            {
                pickup = instance.AddComponent<CoinPickup>();
            }
            instance.SetActive(false);
            pooledCoins.Add(pickup);
        }
    }

    public void ReturnAllToPool()
    {
        for (int i = 0; i < pooledCoins.Count; i++)
        {
            if (pooledCoins[i] != null && pooledCoins[i].gameObject.activeSelf)
            {
                pooledCoins[i].gameObject.SetActive(false);
            }
        }
        activeCoins.Clear();
    }

    public void BuildCluster()
    {
        ReturnAllToPool();

        if (coinPrefab == null)
        {
            Debug.LogWarning($"CoinCluster ({name}): coinPrefab reference is missing; cluster skipped.", this);
            return;
        }

        int count = Mathf.Max(1, coinCount);
        int safeValue = Mathf.Max(1, coinValue);
        WarmPool(count);

        float safeClusterX = ClampXToTrack(transform.position.x);
        float baseY = transform.position.y;
        float baseZ = transform.position.z;

        for (int i = 0; i < count; i++)
        {
            Vector3 localOffset = ComputePatternOffset(i, count);
            float worldX = ClampXToTrack(safeClusterX + localOffset.x);
            Vector3 worldPos = new Vector3(worldX, baseY + localOffset.y, baseZ + localOffset.z);

            CoinPickup coin = pooledCoins[i];
            coin.transform.SetPositionAndRotation(worldPos, Quaternion.identity);
            coin.gameObject.SetActive(true);
            coin.Configure(safeValue);
            activeCoins.Add(coin);
        }
    }

    private Vector3 ComputePatternOffset(int index, int count)
    {
        float z = index * spacing;

        switch (pattern)
        {
            case CoinClusterPattern.ZigZag:
                float halfZig = zigZagWidth * 0.5f;
                float zigX = (index % 2 == 0) ? -halfZig : halfZig;
                return new Vector3(zigX, 0f, z);

            case CoinClusterPattern.Arc:
                float t = count > 1 ? (float)index / (count - 1) : 0.5f;
                float sine = Mathf.Sin(t * Mathf.PI);
                float xSweep = (sine - 0.5f) * arcWidth;
                float yLift = sine * arcHeight;
                return new Vector3(xSweep, yLift, z);

            case CoinClusterPattern.Line:
            default:
                return new Vector3(0f, 0f, z);
        }
    }

    private float ClampXToTrack(float worldX)
    {
        float maxCenterX = Mathf.Max(0f, trackHorizontalLimit - CoinHalfWidth);
        return Mathf.Clamp(worldX, -maxCenterX, maxCenterX);
    }
}
