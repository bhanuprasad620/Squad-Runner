using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Manages a pair of left/right gates positioned on the track at roadSurfaceY.
/// Links both Gate components so triggering either immediately deactivates the sibling
/// and prevents followers or subsequent triggers from activating both sides.
/// </summary>
public class GatePair : MonoBehaviour
{
    private const float GateHalfWidth = 1.5431f;
    private const float StarterGatePanelFrontZ = -0.26f;

    [Header("Gate Prefabs")]
    public GameObject addGatePrefab;
    public GameObject subtract5GatePrefab;
    public GameObject subtract3GatePrefab;
    public GameObject multiply2GatePrefab;
    public GameObject multiply5GatePrefab;
    public TMP_FontAsset fallbackFontAsset;

    [Header("Pair Configuration")]
    public GatePlacementData leftGateConfig = new GatePlacementData
    {
        label = "Left Gate",
        gateType = Gate.GateType.Add,
        gateValue = 5
    };

    public GatePlacementData rightGateConfig = new GatePlacementData
    {
        label = "Right Gate",
        gateType = Gate.GateType.Subtract,
        gateValue = 5
    };

    public float zPosition = 20f;
    [Min(0.5f)] public float laneOffsetX = 2.5f;

    [Header("Track Alignment & Bounds")]
    public float roadSurfaceY = 1.2f;
    [Min(2f)] public float trackWidth = 10f;
    [SerializeField] private bool buildOnStart = false;

    [Header("References")]
    public SquadManager squadManager;

    public event Action<GatePair, Gate> OnPairActivated;

    public Gate LeftGate => leftGateInstance;
    public Gate RightGate => rightGateInstance;
    public bool IsPairConsumed { get; private set; }

    private Gate leftGateInstance;
    private Gate rightGateInstance;

    private void Start()
    {
        if (buildOnStart && leftGateInstance == null && rightGateInstance == null)
        {
            BuildPair();
        }
    }

    private void OnDisable()
    {
        UnsubscribeGateEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeGateEvents();
    }

    public void Configure(
        GatePairPlacementData data,
        TrackConfiguration trackConfig,
        SquadManager targetSquadManager = null)
    {
        if (data == null)
        {
            Debug.LogWarning($"GatePair ({name}): Null GatePairPlacementData provided.", this);
            return;
        }

        if (trackConfig != null)
        {
            roadSurfaceY = trackConfig.roadSurfaceY;
            trackWidth = trackConfig.trackWidth;
        }

        if (targetSquadManager != null)
        {
            squadManager = targetSquadManager;
        }

        zPosition = data.zPosition;
        laneOffsetX = data.laneOffsetX;
        leftGateConfig = data.leftGate ?? new GatePlacementData { gateType = Gate.GateType.Add, gateValue = 5 };
        rightGateConfig = data.rightGate ?? new GatePlacementData { gateType = Gate.GateType.Subtract, gateValue = 5 };

        if (!string.IsNullOrEmpty(data.pairLabel))
        {
            gameObject.name = data.pairLabel;
        }

        BuildPair();
    }

    public void BuildPair()
    {
        ClearPair();

        if (squadManager == null)
        {
            squadManager = FindFirstObjectByType<SquadManager>();
        }

        IsPairConsumed = false;
        float clampedOffset = ComputeSafeLaneOffset(laneOffsetX);

        transform.SetPositionAndRotation(new Vector3(0f, roadSurfaceY, zPosition), Quaternion.identity);

        leftGateInstance = SpawnSideGate("LeftGate", -clampedOffset, leftGateConfig);
        rightGateInstance = SpawnSideGate("RightGate", clampedOffset, rightGateConfig);

        if (leftGateInstance != null && rightGateInstance != null)
        {
            leftGateInstance.SetPairedGate(rightGateInstance);
            rightGateInstance.SetPairedGate(leftGateInstance);
        }

        SubscribeGateEvents();
    }

    public void ClearPair()
    {
        UnsubscribeGateEvents();

        if (leftGateInstance != null)
        {
            DestroyGateObject(leftGateInstance.gameObject);
            leftGateInstance = null;
        }

        if (rightGateInstance != null)
        {
            DestroyGateObject(rightGateInstance.gameObject);
            rightGateInstance = null;
        }

        IsPairConsumed = false;
    }

    private Gate SpawnSideGate(string fallbackName, float localX, GatePlacementData config)
    {
        Gate.GateType type = config != null ? config.gateType : Gate.GateType.Add;
        int val = config != null ? Mathf.Max(0, config.gateValue) : 5;
        string gateName = config != null && !string.IsNullOrEmpty(config.label) ? config.label : fallbackName;

        GameObject prefab = SelectPrefab(type, val);
        GameObject gateGo;

        if (prefab != null)
        {
            gateGo = Instantiate(prefab, transform);
        }
        else
        {
            Debug.LogWarning($"GatePair ({name}): Missing prefab for {type} ({val}); creating runtime fallback trigger.", this);
            gateGo = new GameObject(gateName);
            gateGo.transform.SetParent(transform, false);
        }

        gateGo.name = gateName;
        gateGo.transform.localPosition = new Vector3(localX, 0f, 0f);
        gateGo.transform.localRotation = Quaternion.identity;

        EnsureTriggerCollider(gateGo);
        Gate gate = EnsureGateComponent(gateGo, type, val);
        EnsureTmpLabel(gateGo, FormatGateLabel(type, val));

        return gate;
    }

    private GameObject SelectPrefab(Gate.GateType type, int value)
    {
        switch (type)
        {
            case Gate.GateType.Multiply:
                if (value >= 5 && multiply5GatePrefab != null)
                    return multiply5GatePrefab;
                return multiply2GatePrefab != null ? multiply2GatePrefab : multiply5GatePrefab;

            case Gate.GateType.Subtract:
                if (value == 3 && subtract3GatePrefab != null)
                    return subtract3GatePrefab;
                return subtract5GatePrefab != null ? subtract5GatePrefab : subtract3GatePrefab;

            case Gate.GateType.Add:
            default:
                return addGatePrefab;
        }
    }

    private void EnsureTriggerCollider(GameObject gateGo)
    {
        BoxCollider bc = gateGo.GetComponent<BoxCollider>();
        if (bc == null)
        {
            bc = gateGo.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.0009f, 0f);
            bc.size = new Vector3(GateHalfWidth * 2f, 2.0017f, 0.4997f);
        }

        bc.isTrigger = true;
    }

    private Gate EnsureGateComponent(GameObject gateGo, Gate.GateType type, int value)
    {
        Gate gate = gateGo.GetComponent<Gate>();
        if (gate == null)
        {
            gate = gateGo.AddComponent<Gate>();
        }

        gate.gateType = type;
        gate.gateValue = Mathf.Max(0, value);
        if (squadManager != null)
        {
            gate.squadManager = squadManager;
        }

        return gate;
    }

    private void EnsureTmpLabel(GameObject gateGo, string labelText)
    {
        TextMeshPro[] existingTmps = gateGo.GetComponentsInChildren<TextMeshPro>(true);
        if (existingTmps != null && existingTmps.Length > 0)
        {
            TextMeshPro primary = existingTmps[0];
            primary.text = labelText;
            primary.fontStyle = FontStyles.Bold;
            primary.color = Color.white;
            primary.alignment = TextAlignmentOptions.Center;
            primary.transform.localRotation = Quaternion.identity;

            // Remove or disable any extra/back-side TMP labels so text only appears on the front.
            for (int i = 1; i < existingTmps.Length; i++)
            {
                if (existingTmps[i] != null)
                {
                    existingTmps[i].gameObject.SetActive(false);
                }
            }
            return;
        }

        GameObject labelGo = new GameObject("Label");
        labelGo.transform.SetParent(gateGo.transform, false);
        TextMeshPro tmp = labelGo.AddComponent<TextMeshPro>();

        if (fallbackFontAsset != null)
        {
            tmp.font = fallbackFontAsset;
        }

        tmp.text = labelText;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 8.5f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform rt = tmp.rectTransform;
        rt.sizeDelta = new Vector2(2.05f, 1.05f);
        rt.localPosition = new Vector3(0f, 1.05f, StarterGatePanelFrontZ);
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;
    }

    public static string FormatGateLabel(Gate.GateType type, int value)
    {
        int safeValue = Mathf.Max(0, value);
        switch (type)
        {
            case Gate.GateType.Multiply:
                return $"\u00D7{safeValue}";
            case Gate.GateType.Subtract:
                return $"\u2212{safeValue}";
            case Gate.GateType.Add:
            default:
                return $"+{safeValue}";
        }
    }

    private float ComputeSafeLaneOffset(float requestedOffset)
    {
        float halfTrack = Mathf.Max(GateHalfWidth * 2f, trackWidth * 0.5f);
        float maxSafeCenter = Mathf.Max(0f, halfTrack - GateHalfWidth);
        float minSafeCenter = Mathf.Min(GateHalfWidth + 0.05f, maxSafeCenter);
        return Mathf.Clamp(Mathf.Abs(requestedOffset), minSafeCenter, maxSafeCenter);
    }

    private void SubscribeGateEvents()
    {
        if (leftGateInstance != null)
            leftGateInstance.OnGateActivated += HandleGateActivated;

        if (rightGateInstance != null)
            rightGateInstance.OnGateActivated += HandleGateActivated;
    }

    private void UnsubscribeGateEvents()
    {
        if (leftGateInstance != null)
            leftGateInstance.OnGateActivated -= HandleGateActivated;

        if (rightGateInstance != null)
            rightGateInstance.OnGateActivated -= HandleGateActivated;
    }

    private void HandleGateActivated(Gate activatedGate)
    {
        IsPairConsumed = true;

        if (activatedGate == leftGateInstance && rightGateInstance != null)
        {
            rightGateInstance.Deactivate();
        }
        else if (activatedGate == rightGateInstance && leftGateInstance != null)
        {
            leftGateInstance.Deactivate();
        }

        OnPairActivated?.Invoke(this, activatedGate);
    }

    private void DestroyGateObject(GameObject go)
    {
        if (go == null) return;

        Gate gate = go.GetComponent<Gate>();
        if (gate != null)
        {
            gate.Deactivate();
        }
        go.SetActive(false);

        if (Application.isPlaying)
        {
            Destroy(go);
        }
        else
        {
            DestroyImmediate(go);
        }
    }
}
