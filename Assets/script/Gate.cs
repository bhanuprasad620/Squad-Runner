
using System;
using UnityEngine;

public class Gate : MonoBehaviour
{
    public enum GateType
    {
        Multiply,
        Add,
        Subtract
    }

    [Header("Gate Settings")]
    public GateType gateType;

    public int gateValue = 5;

    [Header("References")]
    public SquadManager squadManager;

    public event Action<Gate> OnGateActivated;

    public bool IsActivated => activated;

    private bool activated = false;
    private Gate pairedSibling;

    public void SetPairedGate(Gate sibling)
    {
        pairedSibling = sibling;
    }

    public void Deactivate()
    {
        if (activated) return;

        activated = true;
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
        }
    }

    private void Awake()
    {
        if (squadManager == null)
        {
            squadManager = FindFirstObjectByType<SquadManager>();
        }
    }

    private void OnValidate()
    {
        if (gateValue < 0)
        {
            gateValue = 0;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (activated)
            return;

        if (!other.CompareTag("Player"))
            return;

        if (squadManager == null)
        {
            squadManager = FindFirstObjectByType<SquadManager>();
            if (squadManager == null)
            {
                Debug.LogWarning("Gate missing SquadManager reference: " + name, this);
                return;
            }
        }

        activated = true;
        if (pairedSibling != null)
        {
            pairedSibling.Deactivate();
        }

        int safeValue = Mathf.Max(0, gateValue);

        switch (gateType)
        {
            case GateType.Multiply:
                squadManager.MultiplySquad(safeValue);
                break;

            case GateType.Add:
                squadManager.AddSquad(safeValue);
                break;

            case GateType.Subtract:
                squadManager.SubtractSquad(safeValue);
                break;
        }

        OnGateActivated?.Invoke(this);
        Debug.Log("Gate Activated: " + gateType + " (" + safeValue + ")");
    }
}
