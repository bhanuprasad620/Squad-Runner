using UnityEngine;
using System.Collections.Generic;

public class SquadManager : MonoBehaviour
{
    [Header("Squad Settings")]
    public int currentSquadCount = 1;
    public float followerHealth = 100f;

    [Header("Formation")]
    [Tooltip("Sideways distance between squad columns.")]
    public float columnSpacing = 0.85f;
    [Tooltip("Distance between squad rows (front to back).")]
    public float rowSpacing = 1f;
    [Tooltip("Followers never go further than this from the track centre (floor half-width 4.63 minus half a character).")]
    public float followerHorizontalLimit = 4.2f;

    [Header("References")]
    public GameObject squadMemberPrefab;
    public Transform leader;

    [Header("Object Pooling")]
    public bool enableFollowerPooling = true;
    [Min(0)] public int maxFollowerPoolSize = 48;

    private List<GameObject> spawnedMembers = new List<GameObject>();
    private readonly Queue<GameObject> followerPool = new Queue<GameObject>();
    private readonly HashSet<Health> subscribedHealths = new HashSet<Health>();
    private bool leaderAlive = true;

    private Health subscribedLeaderHealth;

    public int PooledFollowerCount => followerPool.Count;
    public int PoolReuseCount { get; private set; }
    public int TotalInstantiatedFollowers { get; private set; }

    private void Start()
    {
        if (leader != null)
        {
            subscribedLeaderHealth = leader.GetComponent<Health>();
            SubscribeHealth(subscribedLeaderHealth);
            if (subscribedLeaderHealth != null)
            {
                subscribedLeaderHealth.DamageRedirectHandler = RedirectLeaderDamageToFollower;
            }
        }
    }

    private void OnDestroy()
    {
        if (subscribedLeaderHealth != null && subscribedLeaderHealth.DamageRedirectHandler == RedirectLeaderDamageToFollower)
        {
            subscribedLeaderHealth.DamageRedirectHandler = null;
        }
        subscribedLeaderHealth = null;

        foreach (Health h in subscribedHealths)
        {
            if (h != null)
                h.OnDeath -= HandleTrackedMemberDeath;
        }
        subscribedHealths.Clear();

        while (followerPool.Count > 0)
        {
            GameObject pooled = followerPool.Dequeue();
            if (pooled != null)
                Destroy(pooled);
        }
    }

    /// <summary>
    /// Protects the leader while any living followers exist by forwarding incoming leader damage
    /// to a living follower instead, ensuring no duplicate damage occurs.
    /// </summary>
    private bool RedirectLeaderDamageToFollower(float damage)
    {
        if (damage <= 0f) return false;

        for (int i = 0; i < spawnedMembers.Count; i++)
        {
            GameObject follower = spawnedMembers[i];
            if (follower == null || !follower.activeInHierarchy) continue;

            Health fh = follower.GetComponent<Health>();
            if (fh != null && !fh.IsDead && fh.currentHealth > 0f)
            {
                fh.TakeDamage(damage);
                return true;
            }
        }

        return false;
    }

    public void SetStartingSquadCount(int count)
    {
        currentSquadCount = Mathf.Max(1, count);
        UpdateSquadMembers();
    }

    public void MultiplySquad(int multiplier)
    {
        currentSquadCount *= Mathf.Max(0, multiplier);
        currentSquadCount = Mathf.Max(0, currentSquadCount);
        UpdateSquadMembers();

        Debug.Log("Squad Count: " + currentSquadCount);
    }

    public void AddSquad(int amount)
    {
        currentSquadCount += Mathf.Max(0, amount);
        currentSquadCount = Mathf.Max(0, currentSquadCount);
        UpdateSquadMembers();

        Debug.Log("Squad Count: " + currentSquadCount);
    }

    public void SubtractSquad(int amount)
    {
        currentSquadCount -= Mathf.Max(0, amount);
        currentSquadCount = Mathf.Max(0, currentSquadCount);

        UpdateSquadMembers();

        Debug.Log("Squad Count: " + currentSquadCount);

        if (currentSquadCount <= 0 && leaderAlive)
        {
            EliminateWholeSquad();
        }
    }

    void UpdateSquadMembers()
    {
        int leaderSlot = leaderAlive ? 1 : 0;
        int requiredFollowers = Mathf.Max(0, currentSquadCount - leaderSlot);

        // Spawn additional members
        while (spawnedMembers.Count < requiredFollowers)
        {
            SpawnSquadMember();
        }

        // Remove members
        while (spawnedMembers.Count > requiredFollowers)
        {
            int lastIndex = spawnedMembers.Count - 1;
            GameObject removed = spawnedMembers[lastIndex];
            spawnedMembers.RemoveAt(lastIndex);
            ReleaseFollowerImmediate(removed);
        }
    }

    void SpawnSquadMember()
    {
        int index = spawnedMembers.Count;

        Vector3 offset = new Vector3((index % 8 - 2) * columnSpacing, 0f, -(index / 8 + 1) * rowSpacing);

        Vector3 spawnPosition = leader != null ? leader.position + leader.rotation * offset : transform.position + offset;
        Quaternion spawnRotation = leader != null ? leader.rotation : Quaternion.identity;

        GameObject member = AcquirePooledFollower(spawnPosition, spawnRotation);

        SquadMemberFollower follower = member.GetComponent<SquadMemberFollower>();

        if (follower == null)
        {
            follower = member.AddComponent<SquadMemberFollower>();
        }

        follower.SetPoolReturnHandler(enableFollowerPooling ? HandlePooledFollowerDeathComplete : null);
        follower.Initialize(leader, offset, followerHorizontalLimit, columnSpacing);

        // Every squad member needs its own Health so it can fight, be targeted and die
        Health health = member.GetComponent<Health>();

        if (health == null)
        {
            health = member.AddComponent<Health>();
            health.maxHealth = followerHealth;
        }
        else
        {
            health.DamageRedirectHandler = null;
            health.SetMaxHealth(followerHealth, resetCurrentHealth: true);
        }

        SubscribeHealth(health);
        spawnedMembers.Add(member);
    }

    private GameObject AcquirePooledFollower(Vector3 spawnPosition, Quaternion spawnRotation)
    {
        if (enableFollowerPooling)
        {
            while (followerPool.Count > 0)
            {
                GameObject pooled = followerPool.Dequeue();
                if (pooled != null)
                {
                    pooled.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                    pooled.SetActive(true);
                    PoolReuseCount++;
                    return pooled;
                }
            }
        }

        TotalInstantiatedFollowers++;
        return Instantiate(squadMemberPrefab, spawnPosition, spawnRotation);
    }

    private void ReleaseFollowerImmediate(GameObject member)
    {
        if (member == null) return;

        UnsubscribeHealth(member.GetComponent<Health>());

        SquadMemberFollower follower = member.GetComponent<SquadMemberFollower>();
        if (enableFollowerPooling && followerPool.Count < maxFollowerPoolSize && follower != null)
        {
            follower.PrepareForPoolStorage();
            followerPool.Enqueue(member);
        }
        else
        {
            Destroy(member);
        }
    }

    private void HandlePooledFollowerDeathComplete(SquadMemberFollower follower)
    {
        if (follower == null) return;

        GameObject member = follower.gameObject;
        UnsubscribeHealth(member.GetComponent<Health>());

        if (enableFollowerPooling && followerPool.Count < maxFollowerPoolSize)
        {
            follower.PrepareForPoolStorage();
            followerPool.Enqueue(member);
        }
        else
        {
            Destroy(member);
        }
    }

    private void SubscribeHealth(Health health)
    {
        if (health != null && subscribedHealths.Add(health))
        {
            health.OnDeath += HandleTrackedMemberDeath;
        }
    }

    private void UnsubscribeHealth(Health health)
    {
        if (health != null && subscribedHealths.Remove(health))
        {
            health.OnDeath -= HandleTrackedMemberDeath;
        }
    }

    private void HandleTrackedMemberDeath(Health deadMember)
    {
        if (deadMember == null) return;

        if (GameManager.Instance != null &&
            (GameManager.Instance.currentState == GameState.Victory ||
             GameManager.Instance.currentState == GameState.GameOver))
        {
            return;
        }

        if (leader != null && deadMember.gameObject == leader.gameObject)
        {
            HandleLeaderDeath();
            SquadController sc = leader.GetComponent<SquadController>();
            if (sc != null)
                sc.PlayDeath();

            if (GameManager.Instance != null && GameManager.Instance.currentState == GameState.Playing)
            {
                KillAllFollowers();
                TriggerSquadEliminatedGameOver(leader.position + Vector3.up);
                return;
            }
        }
        else
        {
            RemoveDeadMember(deadMember.gameObject);
        }

        if (!HasLivingSquadMembers())
        {
            Vector3 vfxPos = deadMember != null ? deadMember.transform.position + Vector3.up : transform.position;
            TriggerSquadEliminatedGameOver(vfxPos);
        }
    }

    public bool HasLivingSquadMembers()
    {
        if (leaderAlive && leader != null)
        {
            Health lh = leader.GetComponent<Health>();
            if (lh == null || !lh.IsDead)
                return true;
        }

        for (int i = 0; i < spawnedMembers.Count; i++)
        {
            GameObject member = spawnedMembers[i];
            if (member == null || !member.activeInHierarchy) continue;

            Health mh = member.GetComponent<Health>();
            if (mh == null || !mh.IsDead)
                return true;
        }

        return false;
    }

    public int GetLivingSquadCount()
    {
        int count = 0;
        if (leaderAlive && leader != null)
        {
            Health lh = leader.GetComponent<Health>();
            if (lh == null || !lh.IsDead)
                count++;
        }

        for (int i = 0; i < spawnedMembers.Count; i++)
        {
            GameObject member = spawnedMembers[i];
            if (member == null || !member.activeInHierarchy) continue;

            Health mh = member.GetComponent<Health>();
            if (mh == null || !mh.IsDead)
                count++;
        }

        return count;
    }

    private void EliminateWholeSquad()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        Vector3 vfxPos = leader != null ? leader.position + Vector3.up : transform.position;

        if (leader != null)
        {
            HandleLeaderDeath();
            SquadController sc = leader.GetComponent<SquadController>();
            if (sc != null)
                sc.PlayDeath();
        }

        KillAllFollowers();
        TriggerSquadEliminatedGameOver(vfxPos);
    }

    private void TriggerSquadEliminatedGameOver(Vector3 vfxPosition)
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsGameplayActive)
            return;

        if (VFXManager.Instance != null)
            VFXManager.Instance.PlayGameOver(vfxPosition);

        GameManager.Instance.GameOver();
    }

    /// <summary>
    /// Triggers immediate Game Over on a direct player/leader collision with a lethal hazard
    /// (TNT or Moving Obstacle), intentionally bypassing combat damage redirection while preserving
    /// combat leader protection for enemy/boss fights.
    /// </summary>
    public void TriggerDirectHazardGameOver(Vector3 hazardOrigin)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        if (leader != null)
        {
            HandleLeaderDeath();
            SquadController sc = leader.GetComponent<SquadController>();
            if (sc != null)
                sc.PlayDeath();

            Health leaderHealth = leader.GetComponent<Health>();
            if (leaderHealth != null && !leaderHealth.IsDead)
            {
                if (leaderHealth.DamageRedirectHandler == RedirectLeaderDamageToFollower)
                    leaderHealth.DamageRedirectHandler = null;
                leaderHealth.TakeDamage(leaderHealth.currentHealth);
            }
        }

        KillAllFollowers();

        Vector3 vfxPos = leader != null ? leader.position + Vector3.up : hazardOrigin;
        if (VFXManager.Instance != null)
            VFXManager.Instance.PlayGameOver(vfxPos);

        if (GameManager.Instance != null)
            GameManager.Instance.GameOver();
    }

    /// <summary>
    /// Populates caller-provided list with the leader and all active followers without heap allocations.
    /// </summary>
    public void GetAllSquadMembersNoAlloc(List<GameObject> results)
    {
        if (results == null) return;

        results.Clear();

        if (leader != null)
        {
            results.Add(leader.gameObject);
        }

        for (int i = 0; i < spawnedMembers.Count; i++)
        {
            GameObject member = spawnedMembers[i];
            if (member != null && member.activeInHierarchy)
            {
                results.Add(member);
            }
        }
    }

    public List<GameObject> GetAllSquadMembers()
    {
        List<GameObject> members = new List<GameObject>(spawnedMembers.Count + 1);
        GetAllSquadMembersNoAlloc(members);
        return members;
    }

    // Called when the boss is defeated: every follower stops punching and goes to idle.
    public void PlayVictoryAll()
    {
        foreach (GameObject member in spawnedMembers)
        {
            if (member == null) continue;

            SquadMemberFollower follower = member.GetComponent<SquadMemberFollower>();

            if (follower != null)
            {
                follower.PlayVictory();
            }
        }
    }

    public void EndCombatAll()
    {
        foreach (GameObject member in spawnedMembers)
        {
            if (member == null) continue;

            SquadMemberFollower follower = member.GetComponent<SquadMemberFollower>();
            if (follower != null)
            {
                follower.EndCombatAnimation();
            }
        }
    }

    public void HandleLeaderDeath()
    {
        if (!leaderAlive) return;

        leaderAlive = false;
        currentSquadCount = Mathf.Max(0, currentSquadCount - 1);
        Debug.Log("Squad Count: " + currentSquadCount);
    }

    public void RemoveDeadMember(GameObject member)
    {
        if (member == null) return;

        if (spawnedMembers.Remove(member))
        {
            UnsubscribeHealth(member.GetComponent<Health>());
            currentSquadCount = Mathf.Max(0, currentSquadCount - 1);

            Debug.Log("Squad Count: " + currentSquadCount);

            KillMember(member);
        }
    }

    // Called when the leader dies: the rest of the squad stops fighting,
    // plays its death animation and is destroyed when the animation ends.
    public void KillAllFollowers()
    {
        foreach (GameObject member in spawnedMembers)
        {
            if (member != null)
            {
                UnsubscribeHealth(member.GetComponent<Health>());
                KillMember(member);
            }
        }

        spawnedMembers.Clear();
        currentSquadCount = 0;

        Debug.Log("Squad Count: " + currentSquadCount);
    }

    void KillMember(GameObject member)
    {
        SquadMemberFollower follower = member.GetComponent<SquadMemberFollower>();

        if (follower != null)
        {
            follower.PlayDeath(); // plays death, then destroys itself
        }
        else
        {
            Destroy(member, 3f);
        }
    }
}
