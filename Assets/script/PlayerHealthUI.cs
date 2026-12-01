using UnityEngine;

/// <summary>
/// Manages the overhead Player / Targeted Squad Member Health Bar during boss combat,
/// positioning it above the currently targeted character's head.
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerHealthUI : HealthBarUI
{
    [Header("Overhead Positioning")]
    [Tooltip("World-space offset from the targeted character's pivot to above its head.")]
    public Vector3 headOffset = new Vector3(0f, 2.2f, 0f);

    private Transform targetTransform;
    private RectTransform rectTransform;
    private RectTransform parentRect;
    private Canvas parentCanvas;
    private Camera mainCamera;
    private SquadManager cachedSquadManager;

    void Awake()
    {
        CacheReferences();
    }

    protected override void Start()
    {
        CacheReferences();

        if (healthSlider == null)
        {
            Debug.LogError("PlayerHealthUI: healthSlider reference is missing!", this);
        }

        if (labelText != null && string.IsNullOrEmpty(labelText.text))
        {
            labelText.text = "SQUAD (1)";
        }

        base.Start();
    }

    public void RefreshSquadLabel()
    {
        if (labelText == null) return;

        if (cachedSquadManager == null)
            cachedSquadManager = FindFirstObjectByType<SquadManager>();

        if (cachedSquadManager != null)
        {
            int living = cachedSquadManager.GetLivingSquadCount();
            labelText.text = $"SQUAD ({living})";
        }
    }

    protected override void UpdateHealthBar(float current, float maximum)
    {
        base.UpdateHealthBar(current, maximum);
        RefreshSquadLabel();
    }

    /// <summary>
    /// Displays and subscribes to the currently targeted squad member's Health,
    /// tracking above that character's head. Passing null hides the bar.
    /// </summary>
    public void SetTarget(Health target)
    {
        targetTransform = target != null ? target.transform : null;
        Show(target);
        RefreshSquadLabel();
        UpdateOverheadPosition();
    }

    public override void Hide()
    {
        targetTransform = null;
        base.Hide();
    }

    void LateUpdate()
    {
        UpdateOverheadPosition();
    }

    private void CacheReferences()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        if (parentRect == null && transform.parent != null)
            parentRect = transform.parent as RectTransform;

        if (parentCanvas == null)
            parentCanvas = GetComponentInParent<Canvas>();

        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void UpdateOverheadPosition()
    {
        if (targetTransform == null)
            return;

        CacheReferences();

        if (mainCamera == null || rectTransform == null || parentRect == null)
            return;

        Vector3 worldPos = targetTransform.position + headOffset;
        Vector3 screenPos = mainCamera.WorldToScreenPoint(worldPos);

        if (screenPos.z <= 0f)
            return;

        Camera uiCamera = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? parentCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCamera, out Vector2 localPoint))
        {
            rectTransform.anchoredPosition = localPoint;
        }
    }
}
