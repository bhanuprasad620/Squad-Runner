using UnityEngine;

/// <summary>
/// Initializes mobile frame-rate settings once on Android builds without altering
/// Unity Editor or standalone PC frame-rate/vSync behavior.
/// Note: 60 FPS is a target ceiling rather than a guarantee across all thermal/hardware conditions.
/// </summary>
[DisallowMultipleComponent]
public class FrameRateInitializer : MonoBehaviour
{
    [SerializeField, Min(30)] private int androidTargetFrameRate = 60;
    [SerializeField] private bool disableVSyncOnMobile = true;

    private static bool hasInitialized;

    public static bool HasInitialized => hasInitialized;
    public int AndroidTargetFrameRate => androidTargetFrameRate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        hasInitialized = false;
    }

    private void Awake()
    {
        InitializeIfNeeded();
    }

    /// <summary>
    /// Applies Android target frame-rate once when running on an Android device runtime.
    /// Returns true if configuration was applied on this call, false if skipped or already initialized.
    /// </summary>
    public bool InitializeIfNeeded()
    {
        bool isAndroidRuntime = !Application.isEditor && Application.platform == RuntimePlatform.Android;
        return TryApply(isAndroidRuntime, androidTargetFrameRate, disableVSyncOnMobile);
    }

    /// <summary>
    /// Applies mobile frame-rate policy once when running under an Android device runtime.
    /// </summary>
    public static bool TryApply(bool isAndroidRuntime, int targetFrameRate = 60, bool disableVSync = true)
    {
        if (hasInitialized || !isAndroidRuntime)
            return false;

        if (disableVSync)
            QualitySettings.vSyncCount = 0;

        Application.targetFrameRate = Mathf.Max(30, targetFrameRate);
        hasInitialized = true;
        return true;
    }

    internal static void ResetForTests()
    {
        hasInitialized = false;
    }
}
