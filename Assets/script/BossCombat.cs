using System;
using System.Collections.Generic;
using UnityEngine;

public class BossCombat : MonoBehaviour
{
    [Header("References")]
    public SquadManager squadManager;
    public SquadController playerController;
    public Health bossHealth;

    [Header("Optional HUD")]
    public BossHealthUI bossHealthUI;
    public PlayerHealthUI playerHealthUI;

    [Header("Encounter Type")]
    [Tooltip("True for the level-ending Final Boss (triggers Victory). False for mid-track waves or mini-bosses.")]
    public bool isFinalBoss = true;
    [Tooltip("When false, a wave manager (EnemySpawner) resumes running once all wave enemies are defeated.")]
    public bool resumeRunOnDeath = true;
    [Tooltip("Disable on secondary wave enemies so only the current front target takes squad auto-attacks.")]
    public bool allowSquadAutoAttack = true;

    public event Action<BossCombat> OnEncounterStarted;
    public event Action<BossCombat> OnEncounterDefeated;

    public bool IsCombatStarted => combatStarted;
    public bool IsDefeated => bossDefeated;

    [Header("Combat Settings")]
    [Tooltip("Combat starts when the leader is this close to the boss ALONG THE TRACK (z axis), whatever lane the leader is in.")]
    public float combatRange = 1f;
    public float attackInterval = 1f;
    public float damagePerMember = 10f;
    public float bossDamage = 20f;

    private bool combatStarted = false;
    private bool bossDefeated = false;
    private bool healthSubscribed = false;

    private float playerAttackTimer;
    private float bossAttackTimer;
    private Animator bossAnimator;
    private Health currentTarget;
    private HashSet<Health> registeredMembers = new HashSet<Health>();
    private readonly List<GameObject> squadMemberBuffer = new List<GameObject>(32);

    void Awake()
    {
        InitializeBossReferences();
    }

    void Start()
    {
        InitializeBossReferences();
    }

    private void InitializeBossReferences()
    {
        if (bossHealth == null)
            bossHealth = GetComponent<Health>();

        if (bossHealth != null && !healthSubscribed && !bossDefeated)
        {
            bossHealth.OnDeath += BossDied;
            healthSubscribed = true;
        }

        if (bossAnimator == null)
            bossAnimator = GetComponent<Animator>();
    }

    public void ForceStartCombat()
    {
        if (bossDefeated || combatStarted) return;
        if (squadManager == null || playerController == null || bossHealth == null) return;

        StartBossCombat();
    }

    public void ResetEncounterState()
    {
        StopAllCoroutines();
        combatStarted = false;
        bossDefeated = false;
        playerAttackTimer = 0f;
        bossAttackTimer = 0f;
        currentTarget = null;
        UnsubscribeRegisteredMembers();

        if (bossHealth != null && healthSubscribed)
        {
            bossHealth.OnDeath -= BossDied;
            healthSubscribed = false;
        }

        InitializeBossReferences();

        if (bossAnimator != null)
        {
            bossAnimator.SetBool("IsAttacking", false);
            bossAnimator.SetBool("IsDeath", false);
        }
    }

    void Update()
    {
        if (bossDefeated) return;

        if (squadManager == null || bossHealth == null)
            return;

        if (!combatStarted)
        {
            if (playerController == null || squadManager.leader == null)
                return;

            if (GameManager.Instance == null ||
                GameManager.Instance.currentState != GameState.Playing)
                return;

            // Trigger once the leader reaches (or crosses) the engagement line in front of the boss,
            // so a large frame delta can never skip past the boss.
            float stopZ = transform.position.z - combatRange;
            if (squadManager.leader.position.z >= stopZ)
            {
                Vector3 leaderPos = squadManager.leader.position;
                leaderPos.z = stopZ;
                squadManager.leader.position = leaderPos;
                StartBossCombat();
            }

            return;
        }

        if (GameManager.Instance == null ||
            !GameManager.Instance.IsGameplayActive)
            return;

        RegisterSquadMembers();

        playerAttackTimer += Time.deltaTime;
        bossAttackTimer += Time.deltaTime;

        if (playerAttackTimer >= attackInterval)
        {
            if (allowSquadAutoAttack)
            {
                PlayerSquadAttack();
            }
            playerAttackTimer = 0f;

            if (bossDefeated || bossHealth.IsDead)
                return;
        }

        if (bossAttackTimer >= attackInterval)
        {
            BossAttack();
            bossAttackTimer = 0f;
        }
    }

    void StartBossCombat()
    {
        combatStarted = true;

        if (GameManager.Instance != null)
            GameManager.Instance.EnterCombat();

        if (playerController != null)
            playerController.StartCombat();

        if (bossHealthUI == null)
            bossHealthUI = FindFirstObjectByType<BossHealthUI>(FindObjectsInactive.Include);

        if (playerHealthUI == null)
            playerHealthUI = FindFirstObjectByType<PlayerHealthUI>(FindObjectsInactive.Include);

        squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);
        for (int i = 0; i < squadMemberBuffer.Count; i++)
        {
            GameObject member = squadMemberBuffer[i];
            if (member == null) continue;

            SquadMemberFollower follower =
                member.GetComponent<SquadMemberFollower>();

            if (follower != null)
            {
                follower.StartCombatAnimation();
            }
        }
        squadMemberBuffer.Clear();

        RegisterSquadMembers();
        currentTarget = FindNearestLivingMember();

        if (bossHealthUI != null && (allowSquadAutoAttack || bossHealthUI.bossHealth == null || bossHealthUI.bossHealth.IsDead))
        {
            if (bossHealthUI.labelText != null)
                bossHealthUI.labelText.text = isFinalBoss ? "BOSS" : "ENEMY";
            bossHealthUI.Show(bossHealth);
        }

        if (playerHealthUI != null)
            playerHealthUI.SetTarget(currentTarget);

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.SetActiveBoss(transform);
        }

        OnEncounterStarted?.Invoke(this);
        Debug.Log("BOSS FIGHT STARTED!");
    }

    public void RefreshCombatHealthUI()
    {
        if (bossDefeated || (bossHealth != null && bossHealth.IsDead))
            return;

        if (bossHealthUI == null)
            bossHealthUI = FindFirstObjectByType<BossHealthUI>(FindObjectsInactive.Include);

        if (playerHealthUI == null)
            playerHealthUI = FindFirstObjectByType<PlayerHealthUI>(FindObjectsInactive.Include);

        if (bossHealthUI != null && bossHealth != null)
        {
            if (bossHealthUI.labelText != null)
                bossHealthUI.labelText.text = isFinalBoss ? "BOSS" : "ENEMY";
            bossHealthUI.Show(bossHealth);
        }

        currentTarget = FindNearestLivingMember();
        if (playerHealthUI != null && currentTarget != null)
            playerHealthUI.SetTarget(currentTarget);
    }

    void RegisterSquadMembers()
    {
        squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);

        for (int i = 0; i < squadMemberBuffer.Count; i++)
        {
            GameObject member = squadMemberBuffer[i];
            if (member == null) continue;

            Health health = member.GetComponent<Health>();

            if (health == null || health.IsDead) continue;

            if (registeredMembers.Add(health))
            {
                health.OnDeath += SquadMemberDied;
            }
        }

        squadMemberBuffer.Clear();
    }

    void PlayerSquadAttack()
    {
        if (bossHealth.IsDead) return;

        squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);

        for (int i = 0; i < squadMemberBuffer.Count; i++)
        {
            GameObject member = squadMemberBuffer[i];
            if (member == null) continue;

            Health memberHealth = member.GetComponent<Health>();

            if (memberHealth == null || memberHealth.IsDead)
                continue;

            bossHealth.TakeDamage(damagePerMember);

            if (bossDefeated)
            {
                squadMemberBuffer.Clear();
                return;
            }
        }

        squadMemberBuffer.Clear();
    }

    Health FindNearestLivingMember()
    {
        squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);

        GameObject leaderGo = squadManager.leader != null ? squadManager.leader.gameObject : null;
        Health nearestFollower = null;
        float closestFollowerDist = Mathf.Infinity;
        Health fallbackLeader = null;

        // Protect the leader: prefer any living follower before targeting the leader.
        for (int i = 0; i < squadMemberBuffer.Count; i++)
        {
            GameObject member = squadMemberBuffer[i];
            if (member == null) continue;

            Health health = member.GetComponent<Health>();
            if (health == null || health.IsDead)
                continue;

            if (member == leaderGo)
            {
                fallbackLeader = health;
                continue;
            }

            float distance = Vector3.Distance(
                transform.position,
                member.transform.position
            );

            if (distance < closestFollowerDist)
            {
                closestFollowerDist = distance;
                nearestFollower = health;
            }
        }

        squadMemberBuffer.Clear();
        return nearestFollower != null ? nearestFollower : fallbackLeader;
    }

    void BossAttack()
    {
        if (bossDefeated || (bossHealth != null && bossHealth.IsDead)) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive) return;

        Health targetHealth = FindNearestLivingMember();

        // No living squad members
        if (targetHealth == null)
        {
            Debug.Log("Player squad eliminated!");
            if (bossHealthUI != null)
                bossHealthUI.Hide();
            if (playerHealthUI != null)
                playerHealthUI.Hide();
            if (VFXManager.Instance != null)
                VFXManager.Instance.PlayGameOver(transform.position + new Vector3(0f, 1.0f, -1.5f));
            if (GameManager.Instance != null)
                GameManager.Instance.GameOver();
            return;
        }

        currentTarget = targetHealth;
        if (playerHealthUI != null)
            playerHealthUI.SetTarget(currentTarget);

        Debug.Log("Boss attacks: " + targetHealth.gameObject.name);

        // Play boss attack animation
        if (bossAnimator != null)
        {
            bossAnimator.SetBool("IsAttacking", true);
            StartCoroutine(ResetBossAttackAnimation());
        }

        // Deal damage
        targetHealth.TakeDamage(bossDamage);
    }

    // Called by Animation Event on the punch clip at the impact frame.
    public void OnPunchImpact()
    {
        if (!combatStarted || bossDefeated || (bossHealth != null && bossHealth.IsDead)) return;
        if (GameManager.Instance == null || !GameManager.Instance.IsGameplayActive) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBossPunching();

        if (VFXManager.Instance != null)
        {
            Vector3 impactPos = (currentTarget != null && !currentTarget.IsDead)
                ? currentTarget.transform.position + new Vector3(0f, 1.0f, 0.25f)
                : transform.position + new Vector3(0f, 1.2f, -0.8f);
            VFXManager.Instance.PlayBossPunchImpact(impactPos, Quaternion.identity);
        }
    }

    System.Collections.IEnumerator ResetBossAttackAnimation()
    {
        yield return new WaitForSeconds(0.5f);

        if (bossAnimator != null)
        {
            bossAnimator.SetBool("IsAttacking", false);
        }
    }

    void SquadMemberDied(Health deadMember)
    {
        if (bossDefeated || (bossHealth != null && bossHealth.IsDead))
            return;
        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        if (squadManager.leader != null && deadMember.gameObject == squadManager.leader.gameObject)
        {
            Debug.Log("PLAYER LEADER DEFEATED!");
            squadManager.HandleLeaderDeath();
            if (playerController != null)
                playerController.PlayDeath();
        }
        else
        {
            squadManager.RemoveDeadMember(deadMember.gameObject);
        }

        Health nextTarget = FindNearestLivingMember();
        if (nextTarget != null)
        {
            currentTarget = nextTarget;
            if (playerHealthUI != null)
                playerHealthUI.SetTarget(currentTarget);
        }
        else
        {
            currentTarget = null;
            if (bossHealthUI != null)
                bossHealthUI.Hide();
            if (playerHealthUI != null)
                playerHealthUI.Hide();
            if (VFXManager.Instance != null)
                VFXManager.Instance.PlayGameOver(deadMember.transform.position + Vector3.up * 1.0f);
            if (GameManager.Instance != null)
                GameManager.Instance.GameOver();
        }
    }

    void BossDied(Health deadBoss)
    {
        if (bossDefeated) return;
        bossDefeated = true;
        combatStarted = false;

        if (bossHealth != null)
            bossHealth.OnDeath -= BossDied;

        StopAllCoroutines();

        if (bossAnimator != null)
        {
            bossAnimator.SetBool("IsAttacking", false);
            bossAnimator.SetBool("IsDeath", true);
        }

        if (isFinalBoss)
        {
            if (bossHealthUI != null)
                bossHealthUI.Hide();
            if (playerHealthUI != null)
                playerHealthUI.Hide();

            if (VFXManager.Instance != null)
                VFXManager.Instance.PlayVictory(transform.position + Vector3.up * 1.5f);

            // Squad stops punching and goes to idle
            if (playerController != null)
                playerController.PlayVictory();
            if (squadManager != null)
                squadManager.PlayVictoryAll();

            Debug.Log("BOSS DEFEATED! PLAYER WINS!");

            if (GameManager.Instance != null)
                GameManager.Instance.Victory();
        }
        else
        {
            if (resumeRunOnDeath)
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
                        AudioManager.Instance.PlayRunning();
                }

                Debug.Log("ENCOUNTER CLEARED! RESUMING RUN.");
            }
        }

        UnsubscribeRegisteredMembers();
        OnEncounterDefeated?.Invoke(this);
    }

    private void UnsubscribeRegisteredMembers()
    {
        foreach (Health member in registeredMembers)
        {
            if (member != null)
                member.OnDeath -= SquadMemberDied;
        }
        registeredMembers.Clear();
    }

    void OnDestroy()
    {
        if (bossHealth != null)
            bossHealth.OnDeath -= BossDied;

        UnsubscribeRegisteredMembers();
    }
}
