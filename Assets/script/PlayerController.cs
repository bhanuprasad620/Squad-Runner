
using UnityEngine;
using UnityEngine.InputSystem;

public class SquadController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float forwardSpeed = 5f;
    public float sideSpeed = 5f;
    public float horizontalLimit = 4f;

    private float horizontalInput;
    private bool isCombatActive = false;
    private bool isDead = false;
    private bool hasFinished = false;

    public bool IsCombatActive => isCombatActive;

    private Animator playerAnimator;

    void Start()
    {
        playerAnimator = GetComponent<Animator>();
    }
    void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameState.Playing)
            return;

        if (isCombatActive || isDead || hasFinished)
            return;

        MoveForward();
        MoveSideways();
    }

    public void StartCombat()
    {
        if (isDead || hasFinished || isCombatActive) return;

        isCombatActive = true;
        horizontalInput = 0f;

        if (AudioManager.Instance != null)
            AudioManager.Instance.StopRunning();

        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsCombat", true);
        }

        Debug.Log("Player entered combat mode!");
    }

    public void EndCombat()
    {
        if (isDead || hasFinished || !isCombatActive) return;

        isCombatActive = false;

        if (playerAnimator == null)
            playerAnimator = GetComponent<Animator>();

        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsCombat", false);
        }
    }

    public void PlayVictory()
    {
        if (isDead) return;

        hasFinished = true;
        isCombatActive = false;
        horizontalInput = 0f;

        if (playerAnimator == null)
            playerAnimator = GetComponent<Animator>();

        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsVictory", true); // punch -> idle
        }
    }

    public void PlayDeath()
    {
        if (isDead) return;

        hasFinished = true;
        isDead = true;
        isCombatActive = false;
        horizontalInput = 0f;

        if (AudioManager.Instance != null)
            AudioManager.Instance.StopRunning();

        if (playerAnimator == null)
            playerAnimator = GetComponent<Animator>();

        if (playerAnimator != null)
        {
            playerAnimator.SetBool("IsCombat", false);
            playerAnimator.SetBool("IsDeath", true);
        }

        // Destroy the leader once the death animation has finished (0.15s covers the blend)
        Destroy(gameObject, SquadMemberFollower.GetDeathAnimationLength(playerAnimator) + 0.15f);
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

    void MoveForward()
    {
        transform.Translate(Vector3.forward * forwardSpeed * Time.deltaTime,Space.World);
    }



    public void SetHorizontalInput(float value)
    {
        horizontalInput = value;
    }

    void MoveSideways()
    {
        Vector3 movement = new Vector3(horizontalInput * sideSpeed * Time.deltaTime,0f,0f);

        transform.position += movement;

        Vector3 position = transform.position;

        position.x = Mathf.Clamp(position.x,-horizontalLimit,horizontalLimit);

        transform.position = position;
    }
}
