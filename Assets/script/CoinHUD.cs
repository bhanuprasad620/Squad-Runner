using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Live HUD counter displaying RewardManager.RunCollectedCoins with scale punch animation
/// and lightweight pooled "+N" floating popups styled by UIThemeConfig.
/// </summary>
public class CoinHUD : MonoBehaviour
{
    [Header("Theme & References")]
    public UIThemeConfig theme;
    public Image backgroundImage;
    public Image coinIconImage;
    public TMP_Text counterText;
    public RectTransform punchTarget;

    [Header("Counter Punch Animation")]
    [Min(1f)] public float punchPeakScale = 1.18f;
    [Min(0.05f)] public float punchDuration = 0.16f;

    [Header("Floating +Coin Feedback")]
    public RectTransform floatingSpawnAnchor;
    public Vector2 floatingTravelOffset = new Vector2(0f, -52f);
    [Min(0.15f)] public float floatingDuration = 0.6f;
    [Min(1)] public int maxPopupPoolSize = 6;
    [Min(0f)] public float floatingCooldown = 0.05f;

    private RewardManager subscribedRewardManager;
    private int displayedCoins = -1;
    private float punchTimer = -1f;
    private float lastPopupSpawnTime = -10f;

    private struct ActiveFloatingPopup
    {
        public TMP_Text label;
        public RectTransform rect;
        public Vector2 startPos;
        public float elapsed;
    }

    private readonly Queue<TMP_Text> popupPool = new Queue<TMP_Text>();
    private readonly List<ActiveFloatingPopup> activePopups = new List<ActiveFloatingPopup>();

    private void Awake()
    {
        if (punchTarget == null)
            punchTarget = transform as RectTransform;

        ApplyThemeStyling();
    }

    private void OnEnable()
    {
        ApplyThemeStyling();
        EnsureSubscribed();
        RefreshInitialCount();
    }

    private void Start()
    {
        EnsureSubscribed();
        RefreshInitialCount();
    }

    private void OnDisable()
    {
        Unsubscribe();
        ClearPopupsToPool();
        ResetPunchScale();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Update()
    {
        if (subscribedRewardManager == null && RewardManager.Instance != null)
        {
            EnsureSubscribed();
            RefreshInitialCount();
        }

        UpdatePunchAnimation();
        UpdateFloatingPopups();
    }

    public void ApplyThemeStyling()
    {
        if (theme == null) return;

        theme.ApplyPanelStyle(backgroundImage, theme.secondaryBackground);

        if (coinIconImage != null)
        {
            if (theme.coinSprite != null) coinIconImage.sprite = theme.coinSprite;
            coinIconImage.color = theme.starAndRewardGold;
        }

        if (counterText != null)
        {
            counterText.color = theme.starAndRewardGold;
            if (theme.fontAsset != null) counterText.font = theme.fontAsset;
        }
    }

    private void EnsureSubscribed()
    {
        RewardManager current = RewardManager.Instance;
        if (current == null || subscribedRewardManager == current)
            return;

        Unsubscribe();
        current.OnRunCoinsChanged += HandleRunCoinsChanged;
        subscribedRewardManager = current;
    }

    private void Unsubscribe()
    {
        if (subscribedRewardManager != null)
        {
            subscribedRewardManager.OnRunCoinsChanged -= HandleRunCoinsChanged;
            subscribedRewardManager = null;
        }
    }

    private void RefreshInitialCount()
    {
        int current = RewardManager.Instance != null ? RewardManager.Instance.RunCollectedCoins : 0;
        displayedCoins = current;
        UpdateCounterLabel(current);
    }

    private void HandleRunCoinsChanged(int newTotal)
    {
        int delta = (displayedCoins >= 0) ? (newTotal - displayedCoins) : 0;
        displayedCoins = newTotal;
        UpdateCounterLabel(newTotal);

        if (delta > 0)
        {
            TriggerPunch();
            SpawnFloatingPopup(delta);
        }
        else if (newTotal == 0)
        {
            ClearPopupsToPool();
            ResetPunchScale();
        }
    }

    private void UpdateCounterLabel(int value)
    {
        if (counterText != null)
        {
            counterText.text = Mathf.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    private void TriggerPunch()
    {
        punchTimer = 0f;
    }

    private void UpdatePunchAnimation()
    {
        if (punchTimer < 0f || punchTarget == null)
            return;

        punchTimer += Time.unscaledDeltaTime;
        float t = punchDuration > 0f ? Mathf.Clamp01(punchTimer / punchDuration) : 1f;

        // Smooth triangle pulse: 1 -> peak -> 1
        float wave = t <= 0.35f ? (t / 0.35f) : (1f - ((t - 0.35f) / 0.65f));
        float scale = Mathf.Lerp(1f, punchPeakScale, Mathf.Clamp01(wave));
        punchTarget.localScale = new Vector3(scale, scale, 1f);

        if (t >= 1f)
        {
            ResetPunchScale();
        }
    }

    private void ResetPunchScale()
    {
        punchTimer = -1f;
        if (punchTarget != null)
        {
            punchTarget.localScale = Vector3.one;
        }
    }

    private void SpawnFloatingPopup(int delta)
    {
        if (delta <= 0) return;

        float now = Time.unscaledTime;
        if (now - lastPopupSpawnTime < floatingCooldown)
            return;
        lastPopupSpawnTime = now;

        TMP_Text label = AcquirePopupLabel();
        if (label == null) return;

        label.text = $"+{delta.ToString("N0", CultureInfo.InvariantCulture)}";
        Color gold = theme != null ? theme.starAndRewardGold : new Color32(0xF5, 0xC5, 0x42, 0xFF);
        gold.a = 1f;
        label.color = gold;

        RectTransform rt = label.rectTransform;
        Vector2 startPos = floatingSpawnAnchor != null
            ? floatingSpawnAnchor.anchoredPosition
            : new Vector2(-20f, -52f);
        rt.anchoredPosition = startPos;
        rt.localScale = Vector3.one;
        label.gameObject.SetActive(true);

        activePopups.Add(new ActiveFloatingPopup
        {
            label = label,
            rect = rt,
            startPos = startPos,
            elapsed = 0f
        });
    }

    private void UpdateFloatingPopups()
    {
        for (int i = activePopups.Count - 1; i >= 0; i--)
        {
            ActiveFloatingPopup popup = activePopups[i];
            if (popup.label == null)
            {
                activePopups.RemoveAt(i);
                continue;
            }

            popup.elapsed += Time.unscaledDeltaTime;
            float t = floatingDuration > 0f ? Mathf.Clamp01(popup.elapsed / floatingDuration) : 1f;
            float eased = 1f - ((1f - t) * (1f - t));

            popup.rect.anchoredPosition = popup.startPos + (floatingTravelOffset * eased);

            Color c = popup.label.color;
            c.a = 1f - t;
            popup.label.color = c;

            if (t >= 1f)
            {
                ReturnPopupToPool(popup.label);
                activePopups.RemoveAt(i);
            }
            else
            {
                activePopups[i] = popup;
            }
        }
    }

    private TMP_Text AcquirePopupLabel()
    {
        while (popupPool.Count > 0)
        {
            TMP_Text pooled = popupPool.Dequeue();
            if (pooled != null) return pooled;
        }

        if (activePopups.Count >= maxPopupPoolSize)
        {
            ActiveFloatingPopup oldest = activePopups[0];
            activePopups.RemoveAt(0);
            if (oldest.label != null) return oldest.label;
        }

        GameObject go = new GameObject("FloatingCoinPopup", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = 34f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Right;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        if (theme != null && theme.fontAsset != null) tmp.font = theme.fontAsset;

        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(180f, 44f);
        return tmp;
    }

    private void ReturnPopupToPool(TMP_Text label)
    {
        if (label == null) return;
        label.gameObject.SetActive(false);
        if (popupPool.Count < maxPopupPoolSize)
        {
            popupPool.Enqueue(label);
        }
        else
        {
            Destroy(label.gameObject);
        }
    }

    private void ClearPopupsToPool()
    {
        for (int i = activePopups.Count - 1; i >= 0; i--)
        {
            if (activePopups[i].label != null)
            {
                ReturnPopupToPool(activePopups[i].label);
            }
        }
        activePopups.Clear();
    }
}
