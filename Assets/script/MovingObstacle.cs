using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable horizontally oscillating hazard barrier.
/// Stays strictly within playable track bounds and aligned to roadSurfaceY, stops when gameplay is inactive,
/// detects both trigger leader collisions and collider-less followers via bounds checks, and prevents per-frame damage spam.
/// </summary>
public class MovingObstacle : MonoBehaviour
{
    private const float DefaultObstacleHalfWidth = 1.2825f;
    private const float MemberBodyRadius = 0.25f;

    [Header("Movement Settings")]
    [Min(0f)] public float moveSpeed = 2f;
    [Min(0f)] public float moveRangeX = 2.5f;
    [Min(0f)] public float endpointPauseDuration = 0.2f;
    public bool startMovingRight = true;

    [Header("Track Alignment & Bounds")]
    public float roadSurfaceY = 1.2f;
    [Min(0.5f)] public float trackHorizontalLimit = 4f;

    [Header("Damage Settings")]
    [Min(0f)] public float damageOnHit = 25f;
    [Tooltip("If enabled, hitting an eligible squad member deals lethal damage instead of damageOnHit.")]
    public bool killMemberOnHit = false;
    [Tooltip("If enabled, deactivates after hitting at least one squad member for one-shot pooling.")]
    public bool deactivateOnHit = false;

    [Header("References (Auto-Resolved if Empty)")]
    public SquadManager squadManager;

    public event Action<MovingObstacle, Health> OnMemberHit;

    private BoxCollider obstacleCollider;
    private float minCenterX;
    private float maxCenterX;
    private float originX;
    private bool originInitialized;
    private int moveDirection = 1;
    private float pauseTimer;
    private float cachedHalfWidth = DefaultObstacleHalfWidth;
    private bool leaderHazardTriggered;

    private readonly HashSet<Health> overlappingMembers = new HashSet<Health>();
    private readonly HashSet<Health> currentInsideBuffer = new HashSet<Health>();
    private readonly List<Health> exitCleanupBuffer = new List<Health>();
    private readonly List<GameObject> squadMemberBuffer = new List<GameObject>(32);
    private readonly Dictionary<Health, Vector3> previousMemberWorldPositions = new Dictionary<Health, Vector3>();

    private void Awake()
    {
        EnsureColliderConfigured();
        CacheHalfWidth();
        ResolveSquadManager();
        if (!originInitialized)
        {
            originX = transform.position.x;
            originInitialized = true;
        }
        RecalculateBounds(originX);
    }

    private void OnEnable()
    {
        ResetObstacle();
    }

    public void Configure(MovingObstaclePlacementData data, TrackConfiguration trackConfig)
    {
        if (data == null)
        {
            Debug.LogWarning($"MovingObstacle ({name}): Null MovingObstaclePlacementData provided.", this);
            return;
        }

        if (trackConfig != null)
        {
            roadSurfaceY = trackConfig.roadSurfaceY;
            trackHorizontalLimit = trackConfig.horizontalPlayableLimit;
        }

        moveRangeX = Mathf.Max(0f, data.moveRangeX);
        moveSpeed = Mathf.Max(0f, data.moveSpeed);
        damageOnHit = Mathf.Max(0f, data.damageOnHit);

        CacheHalfWidth();
        originX = data.startPosition.x;
        originInitialized = true;
        RecalculateBounds(originX);

        float clampedStartX = Mathf.Clamp(originX, minCenterX, maxCenterX);
        transform.SetPositionAndRotation(
            new Vector3(clampedStartX, roadSurfaceY, data.startPosition.z),
            Quaternion.identity
        );

        ResetObstacle();
    }

    public void ResetObstacle()
    {
        EnsureColliderConfigured();
        CacheHalfWidth();
        if (!originInitialized)
        {
            originX = transform.position.x;
            originInitialized = true;
        }
        RecalculateBounds(originX);
        moveDirection = startMovingRight ? 1 : -1;
        pauseTimer = 0f;
        leaderHazardTriggered = false;
        overlappingMembers.Clear();
        previousMemberWorldPositions.Clear();

        Vector3 p = transform.position;
        transform.SetPositionAndRotation(
            new Vector3(Mathf.Clamp(originX, minCenterX, maxCenterX), roadSurfaceY, p.z),
            Quaternion.identity
        );

        if (obstacleCollider != null)
        {
            obstacleCollider.enabled = true;
        }
    }

    public void Deactivate()
    {
        leaderHazardTriggered = false;
        overlappingMembers.Clear();
        previousMemberWorldPositions.Clear();
        if (obstacleCollider != null)
        {
            obstacleCollider.enabled = false;
        }
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        UpdateHorizontalPatrol();
        CheckSquadOverlap();
    }

    private void UpdateHorizontalPatrol()
    {
        if (moveSpeed <= 0f || maxCenterX - minCenterX <= 0.0001f)
            return;

        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            return;
        }

        Vector3 pos = transform.position;
        pos.x += moveDirection * moveSpeed * Time.deltaTime;
        pos.y = roadSurfaceY;

        if (pos.x >= maxCenterX)
        {
            pos.x = maxCenterX;
            moveDirection = -1;
            pauseTimer = endpointPauseDuration;
        }
        else if (pos.x <= minCenterX)
        {
            pos.x = minCenterX;
            moveDirection = 1;
            pauseTimer = endpointPauseDuration;
        }

        transform.position = pos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || !other.CompareTag("Player"))
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        HandleDirectLeaderCollision(other.gameObject);
    }

    public void CheckSquadOverlap()
    {
        ResolveSquadManager();

        if (obstacleCollider == null || squadManager == null)
            return;

        Vector3 colCenter = obstacleCollider.center;
        Vector3 colHalfSize = obstacleCollider.size * 0.5f;
        currentInsideBuffer.Clear();

        squadManager.GetAllSquadMembersNoAlloc(squadMemberBuffer);
        for (int i = 0; i < squadMemberBuffer.Count; i++)
        {
            InspectMemberOverlap(squadMemberBuffer[i], colCenter, colHalfSize, currentInsideBuffer);
        }
        squadMemberBuffer.Clear();

        // Only clear tracking once a member fully exits the obstacle's bounds, preventing per-frame damage.
        exitCleanupBuffer.Clear();
        foreach (Health tracked in overlappingMembers)
        {
            if (tracked == null || !tracked.gameObject.activeInHierarchy || !currentInsideBuffer.Contains(tracked))
            {
                exitCleanupBuffer.Add(tracked);
            }
        }

        for (int i = 0; i < exitCleanupBuffer.Count; i++)
        {
            overlappingMembers.Remove(exitCleanupBuffer[i]);
        }

        exitCleanupBuffer.Clear();
        currentInsideBuffer.Clear();
    }

    private void InspectMemberOverlap(
        GameObject member,
        Vector3 colCenter,
        Vector3 colHalfSize,
        HashSet<Health> currentInside)
    {
        if (member == null || !member.activeInHierarchy) return;

        Health h = member.GetComponent<Health>();
        if (h == null || h.IsDead || h.currentHealth <= 0f) return;

        Vector3 localCurr = transform.InverseTransformPoint(member.transform.position) - colCenter;
        Vector3 localPrev = previousMemberWorldPositions.TryGetValue(h, out Vector3 prevWorld)
            ? transform.InverseTransformPoint(prevWorld) - colCenter
            : localCurr;
        previousMemberWorldPositions[h] = member.transform.position;

        float expandX = colHalfSize.x + MemberBodyRadius;
        float expandZ = colHalfSize.z + MemberBodyRadius;
        float expandY = colHalfSize.y + 0.5f;

        bool intersects = SegmentIntersectsLocalAabb(localPrev, localCurr, expandX, expandY, expandZ);

        if (intersects)
        {
            currentInside.Add(h);
            if (squadManager != null && squadManager.leader != null && member == squadManager.leader.gameObject)
            {
                HandleDirectLeaderCollision(member);
            }
            else
            {
                TryApplyHit(member);
            }
        }
    }

    private void HandleDirectLeaderCollision(GameObject leaderGo)
    {
        if (leaderHazardTriggered)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        leaderHazardTriggered = true;
        Health leaderHealth = leaderGo != null ? leaderGo.GetComponent<Health>() : null;
        if (leaderHealth != null)
        {
            overlappingMembers.Add(leaderHealth);
            OnMemberHit?.Invoke(this, leaderHealth);
        }

        ResolveSquadManager();
        if (squadManager != null)
        {
            squadManager.TriggerDirectHazardGameOver(transform.position);
        }
        else if (leaderHealth != null && !leaderHealth.IsDead)
        {
            leaderHealth.DamageRedirectHandler = null;
            leaderHealth.TakeDamage(leaderHealth.currentHealth);
            if (GameManager.Instance != null)
                GameManager.Instance.GameOver();
        }

        if (deactivateOnHit)
        {
            Deactivate();
        }
    }

    private static bool SegmentIntersectsLocalAabb(Vector3 a, Vector3 b, float halfX, float halfY, float halfZ)
    {
        float tMin = 0f;
        float tMax = 1f;
        if (!SlabTest(a.x, b.x - a.x, -halfX, halfX, ref tMin, ref tMax)) return false;
        if (!SlabTest(a.y, b.y - a.y, -halfY, halfY, ref tMin, ref tMax)) return false;
        if (!SlabTest(a.z, b.z - a.z, -halfZ, halfZ, ref tMin, ref tMax)) return false;
        return tMin <= tMax;
    }

    private static bool SlabTest(float origin, float dir, float minB, float maxB, ref float tMin, ref float tMax)
    {
        if (Mathf.Abs(dir) < 1e-6f)
            return origin >= minB && origin <= maxB;

        float invD = 1f / dir;
        float t1 = (minB - origin) * invD;
        float t2 = (maxB - origin) * invD;
        if (t1 > t2)
        {
            float tmp = t1;
            t1 = t2;
            t2 = tmp;
        }
        tMin = Mathf.Max(tMin, t1);
        tMax = Mathf.Min(tMax, t2);
        return tMin <= tMax;
    }

    private void TryApplyHit(GameObject target)
    {
        if (target == null) return;

        Health h = target.GetComponent<Health>();
        if (h == null || h.IsDead || h.currentHealth <= 0f)
            return;

        if (!overlappingMembers.Add(h))
            return;

        float appliedDamage = killMemberOnHit ? h.currentHealth : Mathf.Max(0f, damageOnHit);
        if (appliedDamage > 0f)
        {
            h.TakeDamage(appliedDamage);
            OnMemberHit?.Invoke(this, h);
        }

        if (deactivateOnHit)
        {
            Deactivate();
        }
    }

    private void EnsureColliderConfigured()
    {
        if (obstacleCollider == null)
        {
            obstacleCollider = GetComponent<BoxCollider>();
            if (obstacleCollider == null)
            {
                obstacleCollider = gameObject.AddComponent<BoxCollider>();
                obstacleCollider.center = new Vector3(0f, 0.69f, 0f);
                obstacleCollider.size = new Vector3(2.565f, 1.38f, 0.56586f);
            }
        }

        obstacleCollider.isTrigger = true;
    }

    private void CacheHalfWidth()
    {
        if (obstacleCollider != null)
        {
            cachedHalfWidth = Mathf.Max(0.1f, obstacleCollider.size.x * 0.5f * Mathf.Abs(transform.lossyScale.x));
        }
        else
        {
            cachedHalfWidth = DefaultObstacleHalfWidth;
        }
    }

    private void RecalculateBounds(float baseOriginX)
    {
        originX = baseOriginX;
        float maxSafeCenter = Mathf.Max(0f, trackHorizontalLimit - cachedHalfWidth);
        minCenterX = Mathf.Max(originX - moveRangeX, -maxSafeCenter);
        maxCenterX = Mathf.Min(originX + moveRangeX, maxSafeCenter);

        if (minCenterX > maxCenterX)
        {
            minCenterX = maxCenterX = Mathf.Clamp(originX, -maxSafeCenter, maxSafeCenter);
        }
    }

    private void ResolveSquadManager()
    {
        if (squadManager == null)
        {
            squadManager = FindFirstObjectByType<SquadManager>();
        }
    }
}
