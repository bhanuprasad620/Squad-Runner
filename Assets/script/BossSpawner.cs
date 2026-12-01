using UnityEngine;

/// <summary>
/// Spawns optional mid-track Mini-Bosses (isFinalBoss = false) and the level's Final Boss (isFinalBoss = true),
/// configures stats from LevelData + UpgradeManager, wires HUD references when available, and prevents duplicate spawns.
/// </summary>
public class BossSpawner : MonoBehaviour
{
    private const float DefaultBossHeightOffset = 0.13f;

    [Header("Prefabs")]
    public GameObject miniBossPrefab;
    public GameObject finalBossPrefab;

    [Header("References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;
    public SquadController playerController;
    public BossHealthUI bossHealthUI;
    public PlayerHealthUI playerHealthUI;

    public BossCombat SpawnedMiniBoss { get; private set; }
    public BossCombat SpawnedFinalBoss { get; private set; }

    private LevelData spawnedLevelData;
    private bool hasSpawned;

    public void SpawnBosses(LevelData levelData)
    {
        if (levelData == null)
        {
            Debug.LogWarning($"BossSpawner ({name}): Null LevelData provided.", this);
            return;
        }

        if (hasSpawned && spawnedLevelData == levelData && SpawnedFinalBoss != null)
        {
            return;
        }

        ClearBosses();
        ResolveReferences();

        spawnedLevelData = levelData;
        hasSpawned = true;

        TrackConfiguration trackCfg = levelData.trackConfig ?? new TrackConfiguration();
        float roadY = trackCfg.roadSurfaceY;
        float damageBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetSquadDamageBonus() : 0f;
        float atkSpeedMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetAttackSpeedMultiplier() : 1f;
        float effectiveSquadDamage = levelData.baseSquadDamagePerMember + damageBonus;

        if (levelData.miniBoss != null && levelData.miniBoss.enabled)
        {
            SpawnMiniBoss(levelData.miniBoss, roadY, effectiveSquadDamage, atkSpeedMultiplier);
        }

        SpawnFinalBoss(levelData, roadY, effectiveSquadDamage, atkSpeedMultiplier);
    }

    public void ClearBosses()
    {
        if (SpawnedMiniBoss != null)
        {
            DestroyBossObject(SpawnedMiniBoss.gameObject);
            SpawnedMiniBoss = null;
        }

        if (SpawnedFinalBoss != null)
        {
            DestroyBossObject(SpawnedFinalBoss.gameObject);
            SpawnedFinalBoss = null;
        }

        hasSpawned = false;
        spawnedLevelData = null;
    }

    private void SpawnMiniBoss(
        MiniBossConfig cfg,
        float roadY,
        float squadDamage,
        float atkSpeedMultiplier)
    {
        GameObject prefab = miniBossPrefab != null ? miniBossPrefab : finalBossPrefab;
        if (prefab == null)
        {
            Debug.LogWarning($"BossSpawner ({name}): Missing miniBossPrefab; mini-boss skipped.", this);
            return;
        }

        float spawnY = cfg.position.y >= roadY ? cfg.position.y : roadY + DefaultBossHeightOffset + cfg.position.y;
        Vector3 pos = new Vector3(cfg.position.x, spawnY, cfg.position.z);

        GameObject go = Instantiate(prefab, pos, Quaternion.Euler(0f, 180f, 0f), transform);
        go.name = "MiniBoss";

        BossCombat bc = EnsureBossCombat(go);
        Health health = EnsureHealth(go, cfg.health);

        bc.squadManager = squadManager;
        bc.playerController = playerController;
        bc.bossHealth = health;
        bc.isFinalBoss = false;
        bc.resumeRunOnDeath = true;
        bc.allowSquadAutoAttack = true;
        bc.combatRange = Mathf.Max(0.5f, cfg.combatRange);
        bc.attackInterval = Mathf.Max(0.1f, cfg.attackInterval / Mathf.Max(0.1f, atkSpeedMultiplier));
        bc.damagePerMember = Mathf.Max(0f, squadDamage);
        bc.bossDamage = Mathf.Max(0f, cfg.damage);
        bc.bossHealthUI = bossHealthUI;
        bc.playerHealthUI = playerHealthUI;
        bc.ResetEncounterState();

        SpawnedMiniBoss = bc;
    }

    private void SpawnFinalBoss(
        LevelData data,
        float roadY,
        float squadDamage,
        float atkSpeedMultiplier)
    {
        GameObject prefab = finalBossPrefab != null ? finalBossPrefab : miniBossPrefab;
        if (prefab == null)
        {
            Debug.LogWarning($"BossSpawner ({name}): Missing finalBossPrefab; final boss skipped.", this);
            return;
        }

        float spawnY = data.finalBossPosition.y >= roadY
            ? data.finalBossPosition.y
            : roadY + DefaultBossHeightOffset + data.finalBossPosition.y;
        Vector3 pos = new Vector3(data.finalBossPosition.x, spawnY, data.finalBossPosition.z);

        GameObject go = Instantiate(prefab, pos, Quaternion.Euler(0f, 180f, 0f), transform);
        go.name = "FinalBoss";

        BossCombat bc = EnsureBossCombat(go);
        Health health = EnsureHealth(go, data.finalBossHealth);

        bc.squadManager = squadManager;
        bc.playerController = playerController;
        bc.bossHealth = health;
        bc.isFinalBoss = true;
        bc.resumeRunOnDeath = false;
        bc.allowSquadAutoAttack = true;
        bc.combatRange = Mathf.Max(0.5f, data.finalBossCombatRange);
        bc.attackInterval = Mathf.Max(0.1f, data.finalBossAttackInterval / Mathf.Max(0.1f, atkSpeedMultiplier));
        bc.damagePerMember = Mathf.Max(0f, squadDamage);
        bc.bossDamage = Mathf.Max(0f, data.finalBossDamage);
        bc.bossHealthUI = bossHealthUI;
        bc.playerHealthUI = playerHealthUI;
        bc.ResetEncounterState();

        if (bossHealthUI != null)
        {
            bossHealthUI.bossHealth = health;
        }

        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.bossCombat = bc;
        }

        SpawnedFinalBoss = bc;
    }

    private BossCombat EnsureBossCombat(GameObject go)
    {
        BossCombat bc = go.GetComponent<BossCombat>();
        if (bc == null)
        {
            bc = go.AddComponent<BossCombat>();
        }
        return bc;
    }

    private Health EnsureHealth(GameObject go, float maxHp)
    {
        Health h = go.GetComponent<Health>();
        if (h == null)
        {
            h = go.AddComponent<Health>();
        }
        h.SetMaxHealth(Mathf.Max(1f, maxHp), resetCurrentHealth: true);
        return h;
    }

    private void ResolveReferences()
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

    private void DestroyBossObject(GameObject go)
    {
        if (go == null) return;

        go.SetActive(false);

        if (Application.isPlaying)
        {
            Destroy(go);
        }
        else
        {
            DestroyImmediate(go);
        }
    }
}
