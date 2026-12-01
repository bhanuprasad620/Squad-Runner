using UnityEngine;
using Unity.Cinemachine;

// Runner-style camera: high and behind the squad, looking FORWARD so the squad sits in the
// lower part of the screen and the path ahead fills the rest. The camera pulls back just
// enough for the last row of followers to stay on screen, and eases as the squad grows or shrinks.
public class SquadCameraFramer : MonoBehaviour
{
    public SquadManager squadManager;
    public CinemachineCamera cinemachineCamera;
    public CinemachineFollow follow;
    public CinemachineRotationComposer composer;

    [Header("Where things appear on screen (0 = top, 1 = bottom)")]
    [Tooltip("Where the leader appears for a small squad.")]
    [Range(0.4f, 0.9f)] public float leaderScreenY = 0.72f;
    [Tooltip("The last row of followers is kept above this line.")]
    [Range(0.8f, 0.98f)] public float lastRowScreenY = 0.94f;
    [Tooltip("Each row beyond 3 lifts the leader this much, so big squads still fit.")]
    public float leaderRaisePerExtraRow = 0.03f;

    [Header("Camera shape")]
    [Tooltip("Camera height divided by distance behind the leader (0.92 is about 43 degrees).")]
    public float heightToDistance = 0.92f;
    public float minDistance = 10f;
    public float maxDistance = 30f;
    public float smoothing = 3f;

    private Vector3 currentOffset;
    private float currentAimAhead;
    private bool initialised;

    void Start()
    {
        if (cinemachineCamera == null) cinemachineCamera = GetComponent<CinemachineCamera>();
        if (follow == null) follow = GetComponent<CinemachineFollow>();
        if (composer == null) composer = GetComponent<CinemachineRotationComposer>();
        Apply(true);
    }

    void Update()
    {
        Apply(false);
    }

    int CurrentRows()
    {
        int followers = squadManager != null ? Mathf.Max(0, squadManager.currentSquadCount - 1) : 0;
        return Mathf.CeilToInt(followers / 3f);
    }

    // Camera offset from the leader, and how far AHEAD of the leader the camera aims.
    public void ComputeFraming(int rows, float verticalFov, float rowSpacing, out Vector3 offset, out float aimAhead)
    {
        float half = verticalFov * 0.5f;
        float k = Mathf.Max(0.3f, heightToDistance);

        // how far back the last follower stands (plus a little for the body)
        float rear = rows * rowSpacing + 0.8f;

        int extraRows = Mathf.Max(0, rows - 3);
        float leaderY = Mathf.Max(0.5f, leaderScreenY - extraRows * leaderRaisePerExtraRow);

        // pitch that puts the leader at leaderY on screen
        float leaderAngle = Mathf.Atan(k) * Mathf.Rad2Deg;
        float pitch = Mathf.Max(8f, leaderAngle - (leaderY * verticalFov - half));

        // lowest viewing angle that is still on screen for the last row
        float maxAngle = Mathf.Min(85f, lastRowScreenY * verticalFov + pitch - half);
        float tanMax = Mathf.Tan(maxAngle * Mathf.Deg2Rad);

        float distance = minDistance;
        if (tanMax > k)
            distance = Mathf.Max(minDistance, rear * tanMax / (tanMax - k));
        distance = Mathf.Min(distance, maxDistance);

        float height = k * distance;
        aimAhead = height / Mathf.Tan(pitch * Mathf.Deg2Rad) - distance;
        offset = new Vector3(0f, height, -distance);
    }

    void Apply(bool snap)
    {
        if (follow == null || composer == null || squadManager == null) return;

        float fov = cinemachineCamera != null ? cinemachineCamera.Lens.FieldOfView : 60f;
        ComputeFraming(CurrentRows(), fov, squadManager.rowSpacing, out Vector3 targetOffset, out float targetAim);

        if (snap || !initialised)
        {
            currentOffset = targetOffset;
            currentAimAhead = targetAim;
            initialised = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            currentOffset = Vector3.Lerp(currentOffset, targetOffset, t);
            currentAimAhead = Mathf.Lerp(currentAimAhead, targetAim, t);
        }

        follow.FollowOffset = currentOffset;
        composer.TargetOffset = new Vector3(0f, 0f, currentAimAhead);
    }
}
