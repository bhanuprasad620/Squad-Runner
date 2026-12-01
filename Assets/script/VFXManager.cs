using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Centralized VFX manager handling pooled punch impact effects, single-shot Victory VFX,
/// and single-shot Game Over VFX while enforcing overlap cooldowns and clean scene resets.
/// </summary>
public class VFXManager : MonoBehaviour
{
    public static VFXManager Instance { get; private set; }

    [Header("VFX Prefabs")]
    public GameObject punchImpactVfxPrefab;
    public GameObject victoryVfxPrefab;
    public GameObject gameOverVfxPrefab;
    public GameObject coinPickupVfxPrefab;

    [Header("Fallback Assets")]
    [Tooltip("Used only at runtime if a ParticleSystemRenderer on victoryVfxPrefab is missing its material.")]
    public Material fallbackParticleMaterial;

    [Header("Pooling & Overlap Control")]
    public int initialPunchPoolSize = 4;
    public int maxPunchPoolSize = 10;
    [Tooltip("Minimum seconds between squad punch impact VFX so simultaneous squad hits do not stack.")]
    public float squadPunchVfxCooldown = 0.22f;
    [Tooltip("Minimum seconds between boss punch impact VFX.")]
    public float bossPunchVfxCooldown = 0.15f;

    [Header("Coin VFX Pooling")]
    public int initialCoinPoolSize = 6;
    public int maxCoinPoolSize = 16;
    [Min(0f)] public float coinPickupVfxCooldown = 0.04f;
    [Min(0.1f)] public float coinVfxReturnDelay = 0.7f;

    [Header("Default Offsets")]
    public Vector3 bossImpactOffset = new Vector3(0f, 1.5f, -0.7f);

    private readonly Queue<GameObject> punchPool = new Queue<GameObject>();
    private readonly List<GameObject> activePunchInstances = new List<GameObject>();
    private readonly List<Coroutine> punchCoroutines = new List<Coroutine>();
    private readonly Queue<GameObject> coinPool = new Queue<GameObject>();
    private readonly List<GameObject> activeCoinInstances = new List<GameObject>();
    private readonly List<Coroutine> coinCoroutines = new List<Coroutine>();
    private readonly List<GameObject> activeOneShotInstances = new List<GameObject>();
    private readonly Dictionary<GameObject, ParticleSystem[]> particleSystemCache = new Dictionary<GameObject, ParticleSystem[]>();
    private readonly WaitForSeconds punchReturnWait = new WaitForSeconds(0.45f);
    private WaitForSeconds cachedCoinReturnWait;
    private float cachedCoinDelayValue = -1f;

    private Transform activeBossTransform;
    private float lastSquadPunchTime = -10f;
    private float lastBossPunchTime = -10f;
    private float lastCoinVfxTime = -10f;
    private bool endVfxPlayed;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        WarmPunchPool();
        WarmCoinPool();
        ResetVFXState();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SetActiveBoss(Transform bossTransform)
    {
        activeBossTransform = bossTransform;
    }

    public void ResetVFXState()
    {
        StopCombatVFX();

        for (int i = activeOneShotInstances.Count - 1; i >= 0; i--)
        {
            if (activeOneShotInstances[i] != null)
            {
                Destroy(activeOneShotInstances[i]);
            }
        }
        activeOneShotInstances.Clear();

        activeBossTransform = null;
        lastSquadPunchTime = -10f;
        lastBossPunchTime = -10f;
        lastCoinVfxTime = -10f;
        endVfxPlayed = false;
    }

    public void PlayCoinPickup(Vector3 position)
    {
        if (coinPickupVfxPrefab == null || endVfxPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastCoinVfxTime < coinPickupVfxCooldown) return;

        lastCoinVfxTime = now;
        SpawnPooledCoinVfx(position);
    }

    public void PlayPunchImpact(Vector3 position, Quaternion rotation)
    {
        if (punchImpactVfxPrefab == null || endVfxPlayed) return;

        SpawnPooledPunch(position, rotation);
    }

    public void PlaySquadPunchImpactAtBoss()
    {
        if (activeBossTransform == null || punchImpactVfxPrefab == null || endVfxPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastSquadPunchTime < squadPunchVfxCooldown) return;

        lastSquadPunchTime = now;
        Vector3 jitter = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.15f, 0.2f), 0f);
        SpawnPooledPunch(activeBossTransform.position + bossImpactOffset + jitter, Quaternion.identity);
    }

    public void PlayBossPunchImpact(Vector3 position, Quaternion rotation)
    {
        if (punchImpactVfxPrefab == null || endVfxPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastBossPunchTime < bossPunchVfxCooldown) return;

        lastBossPunchTime = now;
        SpawnPooledPunch(position, rotation);
    }

    public void PlayVictory(Vector3 position)
    {
        if (endVfxPlayed) return;
        endVfxPlayed = true;

        StopCombatVFX();

        if (victoryVfxPrefab == null) return;

        GameObject instance = Instantiate(victoryVfxPrefab, position, Quaternion.identity);
        EnsureValidParticleRenderers(instance);
        PlayAllParticleSystems(instance);
        activeOneShotInstances.Add(instance);
        StartCoroutine(CleanupOneShotWhenDone(instance, 4f));
    }

    public void PlayGameOver(Vector3 position)
    {
        if (endVfxPlayed) return;
        endVfxPlayed = true;

        StopCombatVFX();

        if (gameOverVfxPrefab == null) return;

        GameObject instance = Instantiate(gameOverVfxPrefab, position, Quaternion.identity);
        EnsureValidParticleRenderers(instance);
        PlayAllParticleSystems(instance);
        activeOneShotInstances.Add(instance);
        StartCoroutine(CleanupOneShotWhenDone(instance, 2.5f));
    }

    public void StopCombatVFX()
    {
        for (int i = 0; i < punchCoroutines.Count; i++)
        {
            if (punchCoroutines[i] != null)
            {
                StopCoroutine(punchCoroutines[i]);
            }
        }
        punchCoroutines.Clear();
        activeBossTransform = null;

        for (int i = activePunchInstances.Count - 1; i >= 0; i--)
        {
            ReturnPunchToPool(activePunchInstances[i]);
        }
        activePunchInstances.Clear();

        for (int i = 0; i < coinCoroutines.Count; i++)
        {
            if (coinCoroutines[i] != null)
            {
                StopCoroutine(coinCoroutines[i]);
            }
        }
        coinCoroutines.Clear();

        for (int i = activeCoinInstances.Count - 1; i >= 0; i--)
        {
            ReturnCoinToPool(activeCoinInstances[i]);
        }
        activeCoinInstances.Clear();
    }

    private void WarmCoinPool()
    {
        if (coinPickupVfxPrefab == null) return;

        while (coinPool.Count < initialCoinPoolSize)
        {
            GameObject instance = Instantiate(coinPickupVfxPrefab, transform);
            EnsureValidParticleRenderers(instance);
            instance.SetActive(false);
            coinPool.Enqueue(instance);
        }
    }

    private void SpawnPooledCoinVfx(Vector3 position)
    {
        GameObject instance = null;

        while (coinPool.Count > 0 && instance == null)
        {
            instance = coinPool.Dequeue();
        }

        if (instance == null)
        {
            if (activeCoinInstances.Count >= maxCoinPoolSize)
            {
                instance = activeCoinInstances[0];
                activeCoinInstances.RemoveAt(0);
            }
            else
            {
                instance = Instantiate(coinPickupVfxPrefab, transform);
                EnsureValidParticleRenderers(instance);
            }
        }

        instance.transform.SetPositionAndRotation(position, Quaternion.identity);
        instance.SetActive(true);
        PlayAllParticleSystems(instance);
        activeCoinInstances.Add(instance);
        Coroutine c = StartCoroutine(ReturnCoinAfterPlayback(instance));
        coinCoroutines.Add(c);
    }

    private IEnumerator ReturnCoinAfterPlayback(GameObject instance)
    {
        if (cachedCoinReturnWait == null || !Mathf.Approximately(cachedCoinDelayValue, coinVfxReturnDelay))
        {
            cachedCoinDelayValue = coinVfxReturnDelay;
            cachedCoinReturnWait = new WaitForSeconds(coinVfxReturnDelay);
        }

        yield return cachedCoinReturnWait;

        if (instance != null && activeCoinInstances.Remove(instance))
        {
            ReturnCoinToPool(instance);
        }
    }

    private void ReturnCoinToPool(GameObject instance)
    {
        if (instance == null) return;

        ParticleSystem[] systems = GetCachedParticleSystems(instance);
        for (int i = 0; i < systems.Length; i++)
        {
            systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        instance.SetActive(false);
        if (coinPool.Count < maxCoinPoolSize)
        {
            coinPool.Enqueue(instance);
        }
        else
        {
            particleSystemCache.Remove(instance);
            Destroy(instance);
        }
    }

    private void WarmPunchPool()
    {
        if (punchImpactVfxPrefab == null) return;

        while (punchPool.Count < initialPunchPoolSize)
        {
            GameObject instance = Instantiate(punchImpactVfxPrefab, transform);
            instance.SetActive(false);
            punchPool.Enqueue(instance);
        }
    }

    private void SpawnPooledPunch(Vector3 position, Quaternion rotation)
    {
        GameObject instance = null;

        while (punchPool.Count > 0 && instance == null)
        {
            instance = punchPool.Dequeue();
        }

        if (instance == null)
        {
            if (activePunchInstances.Count >= maxPunchPoolSize)
            {
                instance = activePunchInstances[0];
                activePunchInstances.RemoveAt(0);
            }
            else
            {
                instance = Instantiate(punchImpactVfxPrefab, transform);
            }
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        instance.SetActive(true);
        PlayAllParticleSystems(instance);
        activePunchInstances.Add(instance);
        Coroutine c = StartCoroutine(ReturnPunchAfterPlayback(instance));
        punchCoroutines.Add(c);
    }

    private IEnumerator ReturnPunchAfterPlayback(GameObject instance)
    {
        yield return punchReturnWait;

        if (instance != null && activePunchInstances.Remove(instance))
        {
            ReturnPunchToPool(instance);
        }
    }

    private void ReturnPunchToPool(GameObject instance)
    {
        if (instance == null) return;

        ParticleSystem[] systems = GetCachedParticleSystems(instance);
        for (int i = 0; i < systems.Length; i++)
        {
            systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        instance.SetActive(false);
        if (punchPool.Count < maxPunchPoolSize)
        {
            punchPool.Enqueue(instance);
        }
        else
        {
            particleSystemCache.Remove(instance);
            Destroy(instance);
        }
    }

    private IEnumerator CleanupOneShotWhenDone(GameObject instance, float maxLifetime)
    {
        yield return new WaitForSeconds(maxLifetime);

        if (instance != null)
        {
            activeOneShotInstances.Remove(instance);
            particleSystemCache.Remove(instance);
            Destroy(instance);
        }
    }

    private void PlayAllParticleSystems(GameObject root)
    {
        ParticleSystem[] systems = GetCachedParticleSystems(root);
        for (int i = 0; i < systems.Length; i++)
        {
            systems[i].Clear(true);
            systems[i].Play(true);
        }
    }

    private ParticleSystem[] GetCachedParticleSystems(GameObject root)
    {
        if (root == null) return System.Array.Empty<ParticleSystem>();

        if (!particleSystemCache.TryGetValue(root, out ParticleSystem[] systems) || systems == null)
        {
            systems = root.GetComponentsInChildren<ParticleSystem>(true);
            particleSystemCache[root] = systems;
        }

        return systems;
    }

    private void EnsureValidParticleRenderers(GameObject root)
    {
        foreach (ParticleSystemRenderer renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (renderer.sharedMaterial == null && fallbackParticleMaterial != null)
            {
                renderer.sharedMaterial = fallbackParticleMaterial;
            }

            if (renderer.renderMode == ParticleSystemRenderMode.Mesh && renderer.mesh == null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }
    }
}
