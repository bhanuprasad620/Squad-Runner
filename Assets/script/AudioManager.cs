using UnityEngine;

/// <summary>
/// Centralized manager for game sound effects (Running, Punching, Victory, Game Over).
/// Uses dedicated AudioSources with safe null checks, overlap prevention, and Inspector-tunable volumes.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    public AudioSource runningSource;
    public AudioSource punchingSource;
    public AudioSource victorySource;
    public AudioSource gameOverSource;
    public AudioSource coinSource;

    [Header("Audio Clips")]
    public AudioClip runningClip;
    public AudioClip punchingClip;
    public AudioClip victoryClip;
    public AudioClip gameOverClip;
    public AudioClip coinPickupClip;

    [Header("Volumes")]
    [Range(0f, 1f)] public float runningVolume = 0.7f;
    [Range(0f, 1f)] public float punchingVolume = 0.85f;
    [Range(0f, 1f)] public float victoryVolume = 0.9f;
    [Range(0f, 1f)] public float gameOverVolume = 0.9f;
    [Range(0f, 1f)] public float coinPickupVolume = 0.8f;

    [Header("Punch Overlap Control")]
    [Tooltip("Minimum seconds between squad punch sounds so simultaneous squad hits do not stack.")]
    public float squadPunchCooldown = 0.25f;
    [Tooltip("Minimum seconds between boss punch sounds.")]
    public float bossPunchCooldown = 0.15f;

    [Header("Coin Overlap Control")]
    [Tooltip("Minimum seconds between coin pickup chimes during rapid collection.")]
    [Min(0f)] public float coinPickupCooldown = 0.06f;

    private float lastSquadPunchTime = -10f;
    private float lastBossPunchTime = -10f;
    private float lastCoinPickupTime = -10f;
    private bool endSoundPlayed;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ConfigureAudioSources();
        ResetAudioState();
    }

    void OnValidate()
    {
        ConfigureAudioSources();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Ensures all AudioSources have consistent 2D settings, Loop flags, PlayOnAwake=false, and volumes.
    /// </summary>
    public void ConfigureAudioSources()
    {
        ConfigureSource(runningSource, runningClip, runningVolume, loop: true);
        ConfigureSource(punchingSource, punchingClip, punchingVolume, loop: false);
        ConfigureSource(victorySource, victoryClip, victoryVolume, loop: false);
        ConfigureSource(gameOverSource, gameOverClip, gameOverVolume, loop: false);
        ConfigureSource(coinSource, coinPickupClip, coinPickupVolume, loop: false);
    }

    private void ConfigureSource(AudioSource source, AudioClip clip, float volume, bool loop)
    {
        if (source == null) return;

        if (clip != null)
            source.clip = clip;

        source.volume = volume;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    /// <summary>
    /// Stops all audio and resets one-shot / cooldown guards (e.g., on scene start/restart).
    /// </summary>
    public void ResetAudioState()
    {
        StopCombatSounds();

        if (victorySource != null && victorySource.isPlaying)
            victorySource.Stop();

        if (gameOverSource != null && gameOverSource.isPlaying)
            gameOverSource.Stop();

        lastSquadPunchTime = -10f;
        lastBossPunchTime = -10f;
        lastCoinPickupTime = -10f;
        endSoundPlayed = false;
    }

    public void PlayCoinPickup()
    {
        if (coinPickupClip == null || endSoundPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastCoinPickupTime < coinPickupCooldown) return;

        AudioSource targetSource = coinSource != null ? coinSource : punchingSource;
        if (targetSource == null) return;

        lastCoinPickupTime = now;
        targetSource.PlayOneShot(coinPickupClip, coinPickupVolume);
    }

    public void PlayRunning()
    {
        if (runningSource == null || runningClip == null) return;
        if (endSoundPlayed) return;

        runningSource.clip = runningClip;
        runningSource.volume = runningVolume;
        runningSource.loop = true;

        if (!runningSource.isPlaying)
        {
            runningSource.Play();
        }
    }

    public void StopRunning()
    {
        if (runningSource != null && runningSource.isPlaying)
        {
            runningSource.Stop();
        }
    }

    public void PlayPunching()
    {
        PlaySquadPunching();
    }

    public void PlaySquadPunching()
    {
        if (punchingSource == null || punchingClip == null || endSoundPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastSquadPunchTime < squadPunchCooldown) return;

        lastSquadPunchTime = now;
        punchingSource.PlayOneShot(punchingClip, punchingVolume);
    }

    public void PlayBossPunching()
    {
        if (punchingSource == null || punchingClip == null || endSoundPlayed) return;

        float now = Time.unscaledTime;
        if (now - lastBossPunchTime < bossPunchCooldown) return;

        lastBossPunchTime = now;
        punchingSource.PlayOneShot(punchingClip, punchingVolume);
    }

    public void StopCombatSounds()
    {
        StopRunning();

        if (punchingSource != null && punchingSource.isPlaying)
        {
            punchingSource.Stop();
        }
    }

    public void PlayVictory()
    {
        StopCombatSounds();

        if (endSoundPlayed) return;
        endSoundPlayed = true;

        if (victorySource == null || victoryClip == null) return;

        victorySource.clip = victoryClip;
        victorySource.volume = victoryVolume;
        victorySource.loop = false;
        victorySource.Play();
    }

    public void PlayGameOver()
    {
        StopCombatSounds();

        if (endSoundPlayed) return;
        endSoundPlayed = true;

        if (gameOverSource == null || gameOverClip == null) return;

        gameOverSource.clip = gameOverClip;
        gameOverSource.volume = gameOverVolume;
        gameOverSource.loop = false;
        gameOverSource.Play();
    }
}
