using System;
using UnityEngine;

/// <summary>
/// Insets its RectTransform inside Screen.safeArea using normalized anchors while skipping
/// redundant updates and preventing duplicate offsets if nested beneath another SafeAreaFitter.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    [Header("Edges")]
    [SerializeField] private bool applyLeft = true;
    [SerializeField] private bool applyRight = true;
    [SerializeField] private bool applyTop = true;
    [SerializeField] private bool applyBottom = true;

    private RectTransform cachedRectTransform;
    private Rect lastAppliedSafeArea;
    private Vector2Int lastScreenSize;
    private ScreenOrientation lastOrientation;
    private bool hasAppliedOnce;
    private bool isApplying;
    private bool warnedNested;

    [NonSerialized] private Rect? simulatedSafeArea;
    [NonSerialized] private Vector2Int? simulatedScreenSize;
    [NonSerialized] private ScreenOrientation? simulatedOrientation;

    public Rect LastAppliedSafeArea => lastAppliedSafeArea;
    public int ApplyCount { get; private set; }

    private void Awake()
    {
        cachedRectTransform = GetComponent<RectTransform>();
    }

    private void OnEnable()
    {
        ApplySafeAreaIfNeeded(force: false);
    }

    private void Update()
    {
        ApplySafeAreaIfNeeded(force: false);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (!isActiveAndEnabled || isApplying)
            return;

        ApplySafeAreaIfNeeded(force: false);
    }

    public void ForceRefresh()
    {
        ApplySafeAreaIfNeeded(force: true);
    }

    /// <summary>
    /// Overrides Screen.safeArea and Screen dimensions for multi-device Editor testing.
    /// Pass clear via ClearSimulatedSafeArea() to resume reading native Screen values.
    /// </summary>
    public void SetSimulatedSafeArea(Rect safeArea, int screenWidth, int screenHeight, ScreenOrientation orientation = ScreenOrientation.Portrait)
    {
        simulatedSafeArea = safeArea;
        simulatedScreenSize = new Vector2Int(screenWidth, screenHeight);
        simulatedOrientation = orientation;
        ApplySafeAreaIfNeeded(force: true);
    }

    public void ClearSimulatedSafeArea()
    {
        simulatedSafeArea = null;
        simulatedScreenSize = null;
        simulatedOrientation = null;
        ApplySafeAreaIfNeeded(force: true);
    }

    private void ApplySafeAreaIfNeeded(bool force)
    {
        if (cachedRectTransform == null)
            cachedRectTransform = GetComponent<RectTransform>();

        if (cachedRectTransform == null || isApplying)
            return;

        if (HasAncestorSafeArea())
        {
            if (!warnedNested)
            {
                warnedNested = true;
                Debug.LogWarning($"SafeAreaFitter on '{name}' skipped applying duplicate safe-area offsets because an ancestor already has SafeAreaFitter.", this);
            }
            return;
        }

        int screenWidth = simulatedScreenSize.HasValue ? simulatedScreenSize.Value.x : Screen.width;
        int screenHeight = simulatedScreenSize.HasValue ? simulatedScreenSize.Value.y : Screen.height;
        if (screenWidth <= 0 || screenHeight <= 0)
            return;

        Rect rawSafeArea = simulatedSafeArea.HasValue ? simulatedSafeArea.Value : Screen.safeArea;
        if (rawSafeArea.width <= 0f || rawSafeArea.height <= 0f)
            return;

        ScreenOrientation currentOrientation = simulatedOrientation.HasValue ? simulatedOrientation.Value : Screen.orientation;
        Vector2Int currentSize = new Vector2Int(screenWidth, screenHeight);

        if (!force
            && hasAppliedOnce
            && rawSafeArea == lastAppliedSafeArea
            && currentSize == lastScreenSize
            && currentOrientation == lastOrientation)
        {
            return;
        }

        Vector2 minAnchor = new Vector2(
            applyLeft ? Mathf.Clamp01(rawSafeArea.xMin / screenWidth) : 0f,
            applyBottom ? Mathf.Clamp01(rawSafeArea.yMin / screenHeight) : 0f);
        Vector2 maxAnchor = new Vector2(
            applyRight ? Mathf.Clamp01(rawSafeArea.xMax / screenWidth) : 1f,
            applyTop ? Mathf.Clamp01(rawSafeArea.yMax / screenHeight) : 1f);

        if (minAnchor.x > maxAnchor.x || minAnchor.y > maxAnchor.y)
            return;

        isApplying = true;
        try
        {
            cachedRectTransform.anchorMin = minAnchor;
            cachedRectTransform.anchorMax = maxAnchor;
            cachedRectTransform.offsetMin = Vector2.zero;
            cachedRectTransform.offsetMax = Vector2.zero;
        }
        finally
        {
            isApplying = false;
        }

        lastAppliedSafeArea = rawSafeArea;
        lastScreenSize = currentSize;
        lastOrientation = currentOrientation;
        hasAppliedOnce = true;
        ApplyCount++;
    }

    private bool HasAncestorSafeArea()
    {
        Transform parent = transform.parent;
        while (parent != null)
        {
            SafeAreaFitter ancestor = parent.GetComponent<SafeAreaFitter>();
            if (ancestor != null && ancestor.enabled)
                return true;

            parent = parent.parent;
        }

        return false;
    }
}
