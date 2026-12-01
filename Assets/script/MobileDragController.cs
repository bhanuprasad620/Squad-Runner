using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Handles horizontal touch and mouse drag steering across both Android touchscreens and Unity Editor.
/// Normalizes pointer delta across resolutions and resets cleanly on idle drag pause, release, or focus loss.
/// </summary>
public class MobileDragController : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
{
    public SquadController squadController;

    [Tooltip("Pixel drag divisor at referenceScreenWidth; scaled automatically with Screen.width.")]
    public float dragSensitivity = 10f;

    [Tooltip("Reference screen width in pixels used for cross-resolution drag normalization.")]
    public float referenceScreenWidth = 1080f;

    public RectTransform movementHandle;
    public float HandleTravel = 200f;

    [Tooltip("Seconds without pointer movement before held-down horizontal input settles back to zero.")]
    public float idleResetDelay = 0.06f;

    private int? activePointerId;
    private bool isPointerHeld;
    private float lastDragUnscaledTime = -10f;
    private float currentInput;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null) return;
        if (activePointerId.HasValue && activePointerId.Value != eventData.pointerId) return;

        activePointerId = eventData.pointerId;
        isPointerHeld = true;
        lastDragUnscaledTime = Time.unscaledTime;
        SetInput(0f);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData == null) return;
        if (activePointerId.HasValue && activePointerId.Value != eventData.pointerId) return;

        activePointerId = eventData.pointerId;
        isPointerHeld = true;
        lastDragUnscaledTime = Time.unscaledTime;

        float refWidth = Mathf.Max(1f, referenceScreenWidth);
        float widthScale = Screen.width > 0 ? Mathf.Max(0.25f, Screen.width / refWidth) : 1f;
        float divisor = Mathf.Max(1f, dragSensitivity * widthScale);
        float dragInput = Mathf.Clamp(eventData.delta.x / divisor, -1f, 1f);

        SetInput(dragInput);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData != null && activePointerId.HasValue && activePointerId.Value != eventData.pointerId)
            return;

        ResetPointerState();
    }

    public void OnCancel(BaseEventData eventData)
    {
        if (eventData is PointerEventData ped && activePointerId.HasValue && activePointerId.Value != ped.pointerId)
            return;

        ResetPointerState();
    }

    private void Update()
    {
        if (isPointerHeld && currentInput != 0f && Time.unscaledTime - lastDragUnscaledTime > idleResetDelay)
        {
            SetInput(0f);
        }
    }

    private void OnDisable()
    {
        ResetPointerState();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            ResetPointerState();
        }
    }

    private void ResetPointerState()
    {
        activePointerId = null;
        isPointerHeld = false;
        SetInput(0f);
    }

    private void SetInput(float value)
    {
        bool canMove = GameManager.Instance != null
            && GameManager.Instance.currentState == GameState.Playing
            && (squadController == null || !squadController.IsCombatActive);

        float clampedValue = canMove ? Mathf.Clamp(value, -1f, 1f) : 0f;
        currentInput = clampedValue;

        if (squadController != null)
            squadController.SetHorizontalInput(clampedValue);

        if (movementHandle != null)
            movementHandle.anchoredPosition = new Vector2(clampedValue * HandleTravel, 0f);
    }
}
