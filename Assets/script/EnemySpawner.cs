using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns and pools mid-track normal enemy waves and elite enemy encounters from LevelData.
/// Coordinates multi-enemy waves so combat remains active until every enemy in that wave is defeated,
/// then safely resumes running without overriding Victory, GameOver, or Paused states.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    private const float EnemyHeightOffset = 0.13f;

    [Header("Prefabs")]
    public GameObject normalEnemyPrefab;
    public GameObject eliteEnemyPrefab;

    [Header("Wave Settings")]
    public float enemyColumnSpacing = 1.25f;
    public float defaultCombatRange = 1f;
    public float defaultWaveAttackInterval = 1f;
    public float eliteScaleMultiplier = 1.35f;

    [Header("References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;
    public SquadController playerController;
    public BossHealthUI bossHealthUI;
    public PlayerHealthUI playerHealthUI;

    private class ActiveWaveGroup
    {
        public string label;
        public List<BossCombat> members = new List<BossCombat>();
        public int aliveCount;
        public bool completed;
    }

    private readonly List<ActiveWaveGroup> activeWaves = new List<ActiveWaveGroup>();
    private readonly List<BossCombat> normalPool = new List<BossCombat>();
    private readonly List<BossCombat> elitePool = new List<BossCombat>();
    private readonly Dictionary<BossCombat, ActiveWaveGroup> memberToWave = new Dictionary<BossCombat, ActiveWaveGroup>();

    private LevelData spawnedLevelData;
    private bool hasSpawned;

    public int ActiveWaveCount => activeWaves.Count;

    private void OnDestroy()
    {
        UnsubscribeAllEncounters();
    }

    public void SpawnEncounters(LevelData levelData)
    {
        if (levelData == null)
        {
            Debug.LogWarning($"EnemySpawner ({name}): Null LevelData provided.", this);
            return;
        }

        if (hasSpawned && spawnedLevelData == levelData && activeWaves.Count > 0)
        {
            return;
        }

        ClearEncounters();
        ResolveSceneReferences();

        spawnedLevelData = levelData;
        hasSpawned = true;

        TrackConfiguration trackCfg = levelData.trackConfig ?? new TrackConfiguration();
        float roadY = trackCfg.roadSurfaceY;
        float horizLimit = trackCfg.horizontalPlayableLimit;

        float damageBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetSquadDamageBonus() : 0f;
        float atkSpeedMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetAttackSpeedMultiplier() : 1f;
        float effectiveSquadDamage = levelData.baseSquadDamagePerMember + damageBonus;

        if (levelData.normalEnemyWaves != null)
        {
            for (int w = 0; w < levelData.normalEnemyWaves.Count; w++)
            {
                EnemyWaveData wave = levelData.normalEnemyWaves[w];
                float baseInterval = (wave != null && wave.attackInterval > 0.05f) ? wave.attackInterval : defaultWaveAttackInterval;
                float waveInterval = Mathf.Max(0.1f, baseInterval / Mathf.Max(0.1f, atkSpeedMultiplier));
                SpawnNormalWave(w, wave, roadY, horizLimit, effectiveSquadDamage, waveInterval);
            }
        }

        if (levelData.eliteEncounters != null)
        {
            for (int e = 0; e < levelData.eliteEncounters.Count; e++)
            {
                SpawnEliteEncounter(e, levelData.eliteEncounters[e], roadY, horizLimit, effectiveSquadDamage, atkSpeedMultiplier);
            }
        }
    }

    public void ClearEncounters()
    {
        UnsubscribeAllEncounters();

        ReturnPoolList(normalPool);
        ReturnPoolList(elitePool);
        activeWaves.Clear();
        memberToWave.Clear();
        hasSpawned = false;
        spawnedLevelData = null;
    }

    private void SpawnNormalWave(
        int waveIndex,
        EnemyWaveData wave,
        float roadY,
        float horizLimit,
        float squadDamage,
        float attackInterval)
    {
        if (wave == null) return;

        int count = Mathf.Max(1, wave.enemyCount);
        ActiveWaveGroup group = new ActiveWaveGroup
        {
            label = $"NormalWave_{waveIndex}",
            aliveCount = count,
            completed = false
        };

        float safeMaxX = Mathf.Max(0f, horizLimit - 0.5f);
        float totalWidth = (count - 1) * enemyColumnSpacing;

        for (int i = 0; i < count; i++)
        {
            float offsetX = (count > 1) ? (-totalWidth * 0.5f + i * enemyColumnSpacing) : 0f;
            float clampedX = Mathf.Clamp(wave.position.x + offsetX, -safeMaxX, safeMaxX);
            float spawnY = wave.position.y >= roadY ? wave.position.y : roadY + EnemyHeightOffset + wave.position.y;
            Vector3 pos = new Vector3(clampedX, spawnY, wave.position.z);

            BossCombat enemy = AcquireEnemy(useElitePool: false);
            if (enemy == null) continue;

            enemy.gameObject.name = $"WaveEnemy_{waveIndex}_{i}";
            enemy.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));
            enemy.transform.localScale = Vector3.one;

            ConfigureEnemyInstance(
                enemy,
                healthValue: wave.healthPerEnemy,
                enemyDamage: wave.damagePerEnemy,
                squadDamage: squadDamage,
                attackInterval: attackInterval,
                allowAutoAttack: i == 0
            );

            RegisterWaveMember(enemy, group);
        }

        if (group.members.Count > 0)
        {
            group.aliveCount = group.members.Count;
            activeWaves.Add(group);
        }
    }

    private void SpawnEliteEncounter(
        int eliteIndex,
        EliteEnemyData elite,
        float roadY,
        float horizLimit,
        float squadDamage,
        float atkSpeedMultiplier)
    {
        if (elite == null) return;

        ActiveWaveGroup group = new ActiveWaveGroup
        {
            label = $"EliteEncounter_{eliteIndex}",
            aliveCount = 1,
            completed = false
        };

        float safeMaxX = Mathf.Max(0f, horizLimit - 0.6f);
        float clampedX = Mathf.Clamp(elite.position.x, -safeMaxX, safeMaxX);
        float spawnY = elite.position.y >= roadY ? elite.position.y : roadY + EnemyHeightOffset + elite.position.y;
        Vector3 pos = new Vector3(clampedX, spawnY, elite.position.z);

        BossCombat enemy = AcquireEnemy(useElitePool: true);
        if (enemy == null) return;

        enemy.gameObject.name = $"EliteEnemy_{eliteIndex}";
        enemy.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));
        if (eliteEnemyPrefab == null)
        {
            enemy.transform.localScale = Vector3.one * eliteScaleMultiplier;
        }
        else
        {
            enemy.transform.localScale = eliteEnemyPrefab.transform.localScale;
        }

        float effectiveInterval = Mathf.Max(0.1f, elite.attackInterval / Mathf.Max(0.1f, atkSpeedMultiplier));
        ConfigureEnemyInstance(
            enemy,
            healthValue: elite.health,
            enemyDamage: elite.damage,
            squadDamage: squadDamage,
            attackInterval: effectiveInterval,
            allowAutoAttack: true
        );

        RegisterWaveMember(enemy, group);
        activeWaves.Add(group);
    }

    private BossCombat AcquireEnemy(bool useElitePool)
    {
        List<BossCombat> pool = useElitePool ? elitePool : normalPool;
        GameObject prefab = useElitePool ? (eliteEnemyPrefab != null ? eliteEnemyPrefab : normalEnemyPrefab) : normalEnemyPrefab;

        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].gameObject.activeSelf)
            {
                pool[i].gameObject.SetActive(true);
                return pool[i];
            }
        }

        if (prefab == null)
        {
            Debug.LogWarning($"EnemySpawner ({name}): Missing enemy prefab reference; cannot spawn encounter.", this);
            return null;
        }

        GameObject instance = Instantiate(prefab, transform);
        BossCombat bc = instance.GetComponent<BossCombat>();
        if (bc == null)
        {
            bc = instance.AddComponent<BossCombat>();
        }

        pool.Add(bc);
        return bc;
    }

    private void ConfigureEnemyInstance(
        BossCombat enemy,
        float healthValue,
        float enemyDamage,
        float squadDamage,
        float attackInterval,
        bool allowAutoAttack)
    {
        enemy.squadManager = squadManager;
        enemy.playerController = playerController;
        enemy.bossHealthUI = bossHealthUI;
        enemy.playerHealthUI = playerHealthUI;
        enemy.isFinalBoss = false;
        enemy.resumeRunOnDeath = false;
        enemy.allowSquadAutoAttack = allowAutoAttack;
        enemy.combatRange = defaultCombatRange;
        enemy.attackInterval = Mathf.Max(0.1f, attackInterval);
        enemy.damagePerMember = Mathf.Max(0f, squadDamage);
        enemy.bossDamage = Mathf.Max(0f, enemyDamage);

        Health h = enemy.bossHealth != null ? enemy.bossHealth : enemy.GetComponent<Health>();
        if (h == null)
        {
            h = enemy.gameObject.AddComponent<Health>();
        }
        enemy.bossHealth = h;
        h.SetMaxHealth(Mathf.Max(1f, healthValue), resetCurrentHealth: true);

        enemy.ResetEncounterState();
    }

    private void RegisterWaveMember(BossCombat enemy, ActiveWaveGroup group)
    {
        group.members.Add(enemy);
        memberToWave[enemy] = group;
        enemy.OnEncounterStarted += HandleWaveMemberStarted;
        enemy.OnEncounterDefeated += HandleWaveMemberDefeated;
    }

    private void HandleWaveMemberStarted(BossCombat starter)
    {
        if (starter == null || !memberToWave.TryGetValue(starter, out ActiveWaveGroup group))
            return;

        // Start all living siblings in this wave simultaneously when the player reaches the wave.
        for (int i = 0; i < group.members.Count; i++)
        {
            BossCombat sibling = group.members[i];
            if (sibling != null && sibling != starter && !sibling.IsDefeated && !sibling.IsCombatStarted)
            {
                sibling.ForceStartCombat();
            }
        }
    }

    private void HandleWaveMemberDefeated(BossCombat defeatedEnemy)
    {
        if (defeatedEnemy == null || !memberToWave.TryGetValue(defeatedEnemy, out ActiveWaveGroup group))
            return;

        if (group.completed)
            return;

        group.aliveCount = Mathf.Max(0, group.aliveCount - 1);

        if (group.aliveCount > 0)
        {
            // Activate squad auto-attack on the next surviving enemy in the wave.
            for (int i = 0; i < group.members.Count; i++)
            {
                BossCombat candidate = group.members[i];
                if (candidate != null && !candidate.IsDefeated && candidate.bossHealth != null && !candidate.bossHealth.IsDead)
                {
                    candidate.allowSquadAutoAttack = true;
                    candidate.RefreshCombatHealthUI();
                    break;
                }
            }
            return;
        }

        group.completed = true;
        ResumeRunningAfterWave();
    }

    private void ResumeRunningAfterWave()
    {
        if (bossHealthUI != null)
            bossHealthUI.Hide();

        if (playerHealthUI != null)
            playerHealthUI.Hide();

        if (VFXManager.Instance != null)
            VFXManager.Instance.StopCombatVFX();

        if (playerController != null)
            playerController.EndCombat();

        if (squadManager != null)
            squadManager.EndCombatAll();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ExitCombat();

            if (GameManager.Instance.currentState == GameState.Playing && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayRunning();
            }
        }
    }

    private void ReturnPoolList(List<BossCombat> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null)
            {
                pool[i].ResetEncounterState();
                pool[i].gameObject.SetActive(false);
            }
        }
    }

    private void UnsubscribeAllEncounters()
    {
        foreach (var kvp in memberToWave)
        {
            if (kvp.Key != null)
            {
                kvp.Key.OnEncounterStarted -= HandleWaveMemberStarted;
                kvp.Key.OnEncounterDefeated -= HandleWaveMemberDefeated;
            }
        }
    }

    private void ResolveSceneReferences()
    {
        if (squadManager == null)
            squadManager = FindFirstObjectByType<SquadManager>();

        if (playerController == null)
            playerController = FindFirstObjectByType<SquadController>();

        if (bossHealthUI == null)
            bossHealthUI = FindFirstObjectByType<BossHealthUI>(FindObjectsInactive.Include);

        if (playerHealthUI == null)
            playerHealthUI = FindFirstObjectByType<PlayerHealthUI>(FindObjectsInactive.Include);
    }
}
