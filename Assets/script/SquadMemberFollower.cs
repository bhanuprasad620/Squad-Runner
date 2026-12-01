using System;
using UnityEngine;

public class SquadMemberFollower : MonoBehaviour
{
    private Transform leader;
    private Vector3 formationOffset;
    private float horizontalLimit = 4.2f;
    private float formationHalfWidth = 1f;

    public float followSpeed = 8f;
    private Animator memberAnimator;
    private bool isCombatActive = false;
    private bool isDead = false;

    private Action<SquadMemberFollower> poolReturnHandler;
    private float deathReturnTimer = -1f;

    public void SetPoolReturnHandler(Action<SquadMemberFollower> handler)
    {
        poolReturnHandler = handler;
    }

    public void Initialize(Transform targetLeader, Vector3 offset, float trackHorizontalLimit, float halfWidthOfFormation)
    {
        leader = targetLeader;
        formationOffset = offset;
        horizontalLimit = trackHorizontalLimit;
        formationHalfWidth = halfWidthOfFormation;
        isCombatActive = false;
        isDead = false;
        deathReturnTimer = -1f;

        if (memberAnimator == null)
            memberAnimator = GetComponent<Animator>();

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsCombat", false);
            memberAnimator.SetBool("IsVictory", false);
            memberAnimator.SetBool("IsDeath", false);
            memberAnimator.Play("Running", 0, 0f);
            memberAnimator.Update(0f);
        }

        // start exactly in formation (and on the track)
        transform.position = GetTargetPosition();
        transform.rotation = leader != null ? leader.rotation : Quaternion.identity;
    }

    public void PrepareForPoolStorage()
    {
        isDead = false;
        isCombatActive = false;
        deathReturnTimer = -1f;
        leader = null;

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsCombat", false);
            memberAnimator.SetBool("IsVictory", false);
            memberAnimator.SetBool("IsDeath", false);
        }

        gameObject.SetActive(false);
    }

    // Where this member wants to stand. When the leader is near the edge of the
    // track the WHOLE formation slides inward, so nobody hangs over the edge and
    // the columns keep their spacing.
    Vector3 GetTargetPosition()
    {
        if (leader == null) return transform.position;

        Vector3 target = leader.position + leader.rotation * formationOffset;

        float centerLimit = Mathf.Max(0f, horizontalLimit - formationHalfWidth);
        float shiftedLeaderX = Mathf.Clamp(leader.position.x, -centerLimit, centerLimit);
        target.x += shiftedLeaderX - leader.position.x;

        // safety clamp
        target.x = Mathf.Clamp(target.x, -horizontalLimit, horizontalLimit);

        return target;
    }

    public void StartCombatAnimation()
    {
        if (isDead) return;

        isCombatActive = true;

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsCombat", true);
        }
    }

    public void EndCombatAnimation()
    {
        if (isDead) return;

        isCombatActive = false;

        if (memberAnimator == null)
            memberAnimator = GetComponent<Animator>();

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsCombat", false);
        }
    }

    // Length of the "death" clip used by this animator, so characters are
    // destroyed only after the death animation has finished.
    public static float GetDeathAnimationLength(Animator animator, float fallback = 3f)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name == "death")
                    return clip.length;
            }
        }

        return fallback;
    }

    public void PlayVictory()
    {
        if (isDead) return;

        isCombatActive = false;

        if (memberAnimator == null)
            memberAnimator = GetComponent<Animator>();

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsVictory", true); // punch -> idle
        }
    }

    public void PlayDeath()
    {
        if (isDead) return;

        isDead = true; // stop following the leader
        isCombatActive = false;

        if (memberAnimator == null)
            memberAnimator = GetComponent<Animator>();

        if (memberAnimator != null)
        {
            memberAnimator.SetBool("IsCombat", false);
            memberAnimator.SetBool("IsDeath", true);
        }

        float delay = GetDeathAnimationLength(memberAnimator) + 0.15f;
        if (poolReturnHandler != null)
        {
            deathReturnTimer = delay;
        }
        else
        {
            // 0.15s covers the blend into the death state
            Destroy(gameObject, delay);
        }
    }

    void Update()
    {
        if (deathReturnTimer > 0f)
        {
            deathReturnTimer -= Time.deltaTime;
            if (deathReturnTimer <= 0f)
            {
                deathReturnTimer = -1f;
                poolReturnHandler?.Invoke(this);
            }
        }
    }

    // Called by Animation Event on the punch clip at the impact frame.
    public void OnPunchImpact()
    {
        if (!isCombatActive || isDead) return;
        if (GameManager.Instance == null || !GameManager.Instance.IsGameplayActive) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySquadPunching();

        if (VFXManager.Instance != null)
            VFXManager.Instance.PlaySquadPunchImpactAtBoss();
    }

    void LateUpdate()
    {
        if (isDead || leader == null || !gameObject.activeInHierarchy)
            return;

        if (GameManager.Instance == null || !GameManager.Instance.IsGameplayActive)
            return;

        Vector3 targetPosition = GetTargetPosition();

        Vector3 newPosition = Vector3.Lerp(transform.position, targetPosition, followSpeed * Time.deltaTime);
        newPosition.x = Mathf.Clamp(newPosition.x, -horizontalLimit, horizontalLimit);
        transform.position = newPosition;

        transform.rotation = Quaternion.Lerp(transform.rotation, leader.rotation, followSpeed * Time.deltaTime);
    }
}
