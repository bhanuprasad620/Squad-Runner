using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable TNT explosive hazard.
/// Detonates once when triggered by the player, checks all living squad members
/// (and leader separately if missing from GetAllSquadMembers) against world-space explosionRadius,
/// damages each eligible target at most once via Health.TakeDamage, and deactivates for pooling.
/// </summary>
public class TNTExplosive : MonoBehaviour
{
    [Header("Explosion Settings")]
    [Min(0f)] public float damage = 50f;
    [Min(0.5f)] public float explosionRadius = 2.5f;

    [Header("References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;

    [Header("Optional Feedback")]
    public ParticleSystem explosionVfxPrefab;
    public AudioClip explosionAudioClip;
    [Range(0f, 1f)] public float explosionVolume = 0.9f;

    public event Action<TNTExplosive> OnExploded;

    public bool HasExploded => exploded;

    private bool exploded;
    private Collider triggerCollider;
    private readonly List<GameObject> squadMemberBuffer = new List<GameObject>(32);
    private readonly HashSet<Health> damagedTargetsBuffer = new HashSet<Health>();

    private void Awake()
    {
        EnsureTriggerCollider();
        ResolveSquadManager(logWarningIfMissing: false);
    }

    private void OnEnable()
    {
        ResetExplosive();
    }

    private void Update()
    {
        if (exploded)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        CheckSquadTriggerOverlap();
    }

    private void CheckSquadTriggerOverlap()
    {
        ResolveSquadManager(logWarningIfMissing: false);
        BoxCollider box = triggerCollider as BoxCollider;
        Vector3 colCenter = box != null ? box.center : new Vector3(0.002f, 0.7f, 0f);
        Vector3 colHalfSize = box != null ? box.size * 0.5f : new Vector3(0.55f, 0.7f, 0.65f);
        const float memberRadius = 0.35f;

        if (squadManager != null)
        {
            if (squadManager.leader != null && IsCandidateInsideTrigger(squadManager.leader.gameObject, colCenter, colHalfSize, memberRadius))
            {
                Explode(directLeaderCollision: true);
                return;
            }

            squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);
            bool followerHit = false;
            for (int i = 0; i < squadMemberBuffer.Count; i++)
            {
                if (IsCandidateInsideTrigger(squadMemberBuffer[i], colCenter, colHalfSize, memberRadius))
                {
                    followerHit = true;
                    break;
                }
            }
            squadMemberBuffer.Clear();

            if (followerHit)
            {
                Explode(directLeaderCollision: false);
                return;
            }
        }
        else
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (IsCandidateInsideTrigger(playerGo, colCenter, colHalfSize, memberRadius))
            {
                Explode(directLeaderCollision: true);
            }
        }
    }

    private bool IsCandidateInsideTrigger(GameObject candidate, Vector3 colCenter, Vector3 colHalfSize, float memberRadius)
    {
        if (candidate == null || !candidate.activeInHierarchy) return false;

        Health h = candidate.GetComponent<Health>();
        if (h != null && (h.IsDead || h.currentHealth <= 0f))
            return false;

        Vector3 localPos = transform.InverseTransformPoint(candidate.transform.position) - colCenter;
        bool insideX = Mathf.Abs(localPos.x) <= colHalfSize.x + memberRadius;
        bool insideZ = Mathf.Abs(localPos.z) <= colHalfSize.z + memberRadius;
        bool insideY = Mathf.Abs(localPos.y) <= colHalfSize.y + 0.5f;
        return insideX && insideZ && insideY;
    }

    public void Configure(TntPlacementData data, float roadSurfaceY)
    {
        if (data == null)
        {
            Debug.LogWarning($"TNTExplosive ({name}): Null TntPlacementData provided.", this);
            return;
        }

        transform.position = new Vector3(
            data.position.x,
            roadSurfaceY + data.position.y,
            data.position.z
        );
        damage = Mathf.Max(0f, data.damage);
        explosionRadius = Mathf.Max(0.5f, data.explosionRadius);
        ResetExplosive();
    }

    public void ResetExplosive()
    {
        exploded = false;
        EnsureTriggerCollider();
        if (triggerCollider != null)
        {
            triggerCollider.enabled = true;
        }
    }

    private void EnsureTriggerCollider()
    {
        if (triggerCollider == null)
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider == null)
            {
                BoxCollider bc = gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0.002f, 0.7f, 0f);
                bc.size = new Vector3(1.1f, 1.4f, 1.3f);
                triggerCollider = bc;
            }
        }

        triggerCollider.isTrigger = true;
    }

    private void ResolveSquadManager(bool logWarningIfMissing)
    {
        if (squadManager == null)
        {
            squadManager = FindFirstObjectByType<SquadManager>();
        }

        if (squadManager == null && logWarningIfMissing)
        {
            Debug.LogWarning($"TNTExplosive ({name}): SquadManager reference is missing; falling back to Player object if found.", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (exploded || other == null)
            return;

        if (!other.CompareTag("Player"))
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        Explode(directLeaderCollision: true);
    }

    public void Explode()
    {
        Explode(directLeaderCollision: false);
    }

    public void Explode(bool directLeaderCollision)
    {
        if (exploded)
            return;

        exploded = true;
        if (triggerCollider != null)
        {
            triggerCollider.enabled = false;
        }

        ResolveSquadManager(logWarningIfMissing: true);

        Vector3 origin = transform.position;
        float safeDamage = Mathf.Max(0f, damage);
        float safeRadius = Mathf.Max(0.5f, explosionRadius);
        damagedTargetsBuffer.Clear();
        GameObject leaderGo = squadManager != null && squadManager.leader != null
            ? squadManager.leader.gameObject
            : GameObject.FindGameObjectWithTag("Player");

        bool hitLeaderDirectly = directLeaderCollision;

        if (!hitLeaderDirectly && leaderGo != null)
        {
            BoxCollider box = triggerCollider as BoxCollider;
            Vector3 colCenter = box != null ? box.center : new Vector3(0.002f, 0.7f, 0f);
            Vector3 colHalfSize = box != null ? box.size * 0.5f : new Vector3(0.55f, 0.7f, 0.65f);
            if (IsCandidateInsideTrigger(leaderGo, colCenter, colHalfSize, 0.35f))
            {
                hitLeaderDirectly = true;
            }
        }

        if (squadManager != null)
        {
            squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);
            for (int i = 0; i < squadMemberBuffer.Count; i++)
            {
                GameObject candidate = squadMemberBuffer[i];
                if (hitLeaderDirectly && candidate == leaderGo)
                    continue;

                TryDamageMember(candidate, origin, safeRadius, safeDamage, damagedTargetsBuffer);
            }
            squadMemberBuffer.Clear();

            if (!hitLeaderDirectly && leaderGo != null)
            {
                TryDamageMember(leaderGo, origin, safeRadius, safeDamage, damagedTargetsBuffer);
            }
        }
        else if (!hitLeaderDirectly && leaderGo != null)
        {
            TryDamageMember(leaderGo, origin, safeRadius, safeDamage, damagedTargetsBuffer);
        }

        damagedTargetsBuffer.Clear();

        PlayExplosionFeedback(origin);
        OnExploded?.Invoke(this);

        if (hitLeaderDirectly)
        {
            if (squadManager != null)
            {
                squadManager.TriggerDirectHazardGameOver(origin);
            }
            else if (leaderGo != null)
            {
                Health lh = leaderGo.GetComponent<Health>();
                if (lh != null && !lh.IsDead)
                {
                    lh.DamageRedirectHandler = null;
                    lh.TakeDamage(lh.currentHealth);
                }
                if (GameManager.Instance != null)
                    GameManager.Instance.GameOver();
            }
        }

        gameObject.SetActive(false);
    }

    private void TryDamageMember(
        GameObject candidate,
        Vector3 origin,
        float radius,
        float dmg,
        HashSet<Health> damagedTargets)
    {
        if (candidate == null || dmg <= 0f)
            return;

        Health memberHealth = candidate.GetComponent<Health>();
        if (memberHealth == null || memberHealth.IsDead || memberHealth.currentHealth <= 0f)
            return;

        if (damagedTargets.Contains(memberHealth))
            return;

        if (Vector3.Distance(origin, candidate.transform.position) <= radius)
        {
            damagedTargets.Add(memberHealth);
            memberHealth.TakeDamage(dmg);
        }
    }

    private void PlayExplosionFeedback(Vector3 origin)
    {
        if (explosionAudioClip != null)
        {
            AudioSource.PlayClipAtPoint(explosionAudioClip, origin, explosionVolume);
        }

        if (explosionVfxPrefab != null)
        {
            ParticleSystem vfx = Instantiate(explosionVfxPrefab, origin + Vector3.up * 0.6f, Quaternion.identity);
            vfx.Play();
            Destroy(vfx.gameObject, 3f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.65f);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
