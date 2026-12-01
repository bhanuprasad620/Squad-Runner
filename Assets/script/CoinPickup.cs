using System;
using UnityEngine;

/// <summary>
/// Collectible trigger component for Coin_Collectible.
/// Rotates/floats cleanly while gameplay is active, awards coins once per activation through RewardManager,
/// plays AudioManager + pooled VFXManager feedback, and restores transform state on disable for pooling reuse.
/// </summary>
public class CoinPickup : MonoBehaviour
{
    [Header("Coin Settings")]
    [Min(1)] public int coinValue = 1;
    [Tooltip("Y-axis idle rotation speed in degrees/sec.")]
    public float spinSpeed = 180f;

    [Header("Floating Animation")]
    public bool enableFloatAnimation = true;
    [Min(0f)] public float floatAmplitude = 0.12f;
    [Min(0f)] public float floatFrequency = 2.5f;

    [Header("Optional Fallback Feedback")]
    public AudioClip pickupAudioClip;
    [Range(0f, 1f)] public float pickupAudioVolume = 0.8f;
    public ParticleSystem pickupVfx;

    public event Action<CoinPickup> OnCollected;

    public bool IsCollected => collected;

    private bool collected;
    private Collider pickupCollider;
    private Vector3 baseLocalPosition;
    private bool basePositionCached;
    private float floatTimer;

    private void Awake()
    {
        EnsureColliderConfigured();
        CacheBasePosition();
    }

    private void OnEnable()
    {
        CacheBasePosition();
        ResetPickup();
    }

    private void OnDisable()
    {
        if (basePositionCached)
        {
            transform.localPosition = baseLocalPosition;
        }
    }

    private void Update()
    {
        if (collected)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameplayActive)
            return;

        if (spinSpeed != 0f)
        {
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }

        if (enableFloatAnimation && floatAmplitude > 0f && floatFrequency > 0f)
        {
            floatTimer += Time.deltaTime;
            float offsetY = Mathf.Sin(floatTimer * floatFrequency) * floatAmplitude;
            Vector3 pos = baseLocalPosition;
            pos.y += offsetY;
            transform.localPosition = pos;
        }
    }

    public void Configure(int value)
    {
        coinValue = Mathf.Max(1, value);
        CacheBasePosition();
        ResetPickup();
    }

    public void ResetPickup()
    {
        collected = false;
        floatTimer = 0f;
        if (basePositionCached)
        {
            transform.localPosition = baseLocalPosition;
        }
        EnsureColliderConfigured();
        if (pickupCollider != null)
        {
            pickupCollider.enabled = true;
        }
    }

    private void CacheBasePosition()
    {
        baseLocalPosition = transform.localPosition;
        basePositionCached = true;
    }

    private void EnsureColliderConfigured()
    {
        if (pickupCollider == null)
        {
            pickupCollider = GetComponent<Collider>();
            if (pickupCollider == null)
            {
                BoxCollider bc = gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.72f, 0.72f, 0.161f);
                pickupCollider = bc;
            }
        }

        pickupCollider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || other == null)
            return;

        if (!other.CompareTag("Player"))
            return;

        Collect();
    }

    public void Collect()
    {
        // 1. Check collected state
        if (collected)
            return;

        // 2. Mark collected immediately
        collected = true;

        // 3. Disable trigger immediately
        if (pickupCollider != null)
        {
            pickupCollider.enabled = false;
        }

        int safeValue = Mathf.Max(1, coinValue);

        // 4. Record coin reward exactly once
        if (RewardManager.Instance == null)
        {
            Debug.LogWarning($"CoinPickup ({name}): RewardManager.Instance is missing; coin value ({safeValue}) was not awarded.", this);
        }
        else
        {
            RewardManager.Instance.RecordPickupCoin(safeValue);

            if (SaveManager.Instance == null)
            {
                Debug.LogWarning($"CoinPickup ({name}): SaveManager.Instance is missing; coin value ({safeValue}) recorded for run only.", this);
            }
        }

        // 5. Play pickup sound
        PlayPickupSound();

        // 6. Spawn independent pooled pickup VFX
        PlayPickupVfx();

        // 7. Trigger collection feedback listeners
        OnCollected?.Invoke(this);

        // 8. Restore cached position and deactivate pooled coin
        if (basePositionCached)
        {
            transform.localPosition = baseLocalPosition;
        }
        gameObject.SetActive(false);
    }

    private void PlayPickupSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayCoinPickup();
            return;
        }

        if (pickupAudioClip != null)
        {
            AudioSource.PlayClipAtPoint(pickupAudioClip, transform.position, pickupAudioVolume);
        }
    }

    private void PlayPickupVfx()
    {
        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayCoinPickup(transform.position);
            return;
        }

        if (pickupVfx != null)
        {
            pickupVfx.transform.position = transform.position;
            pickupVfx.Play();
        }
    }
}
