using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Displays and manages interaction for a single stat upgrade card inside the Upgrade Shop.
/// Reads configuration, cost, and bonus values exclusively from UpgradeManager and UIThemeConfig.
/// </summary>
public class UpgradeShopItemUI : MonoBehaviour, IPointerClickHandler
{
    [Header("Card Layout")]
    public Image cardBackgroundImage;
    public Image levelBadgeImage;
    public Image costBadgeImage;
    public Image coinIconImage;
    public Image progressTrackImage;
    public Image progressFillImage;

    [Header("Text Elements")]
    public TMP_Text titleText;
    public TMP_Text levelText;
    public TMP_Text currentBonusText;
    public TMP_Text nextBonusText;
    public TMP_Text costText;

    [Header("Action")]
    public Button upgradeButton;
    public TMP_Text upgradeButtonText;

    public UpgradeType AssignedType { get; private set; }
    public bool IsMaxLevel { get; private set; }
    public bool CanAfford { get; private set; }

    private Action<UpgradeType> onUpgradeRequested;
    private Action<UpgradeType> onUnavailableClicked;

    private void Awake()
    {
        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveListener(HandleUpgradeClicked);
            upgradeButton.onClick.AddListener(HandleUpgradeClicked);
        }
    }

    private void OnDestroy()
    {
        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveListener(HandleUpgradeClicked);
        }
    }

    public void Configure(
        UpgradeType upgradeType,
        UpgradeManager upgradeManager,
        UIThemeConfig theme,
        Action<UpgradeType> onPurchaseClicked,
        Action<UpgradeType> onUnavailableAttempted = null)
    {
        AssignedType = upgradeType;
        onUpgradeRequested = onPurchaseClicked;
        onUnavailableClicked = onUnavailableAttempted;
        Refresh(upgradeManager, theme);
    }

    public void Refresh(UpgradeManager upgradeManager, UIThemeConfig theme)
    {
        if (upgradeManager == null) return;

        UpgradeStatConfig cfg = upgradeManager.GetConfig(AssignedType);
        int level = upgradeManager.GetUpgradeLevel(AssignedType);
        int maxLevel = upgradeManager.GetMaxLevel(AssignedType);
        bool isMax = upgradeManager.IsMaxLevel(AssignedType);
        int cost = upgradeManager.GetUpgradeCost(AssignedType);
        bool canAfford = !isMax && upgradeManager.CanAffordUpgrade(AssignedType);

        IsMaxLevel = isMax;
        CanAfford = canAfford;

        string displayName = cfg != null && !string.IsNullOrEmpty(cfg.displayName)
            ? cfg.displayName
            : AssignedType.ToString();

        if (titleText != null)
            titleText.text = displayName;

        if (levelText != null)
            levelText.text = isMax ? "MAX" : $"LV {level} / {maxLevel}";

        if (progressFillImage != null)
            progressFillImage.fillAmount = maxLevel > 0 ? Mathf.Clamp01((float)level / maxLevel) : 0f;

        UpdateBonusLabels(upgradeManager, cfg, isMax);
        UpdateCostDisplay(cost, isMax);
        ApplyThemeVisuals(theme, isMax, canAfford);

        if (upgradeButton != null)
            upgradeButton.interactable = !isMax && canAfford;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (IsMaxLevel || CanAfford || upgradeButton == null || eventData == null)
            return;

        RectTransform buttonRect = upgradeButton.GetComponent<RectTransform>();
        if (buttonRect != null && RectTransformUtility.RectangleContainsScreenPoint(buttonRect, eventData.position, eventData.pressEventCamera))
        {
            onUnavailableClicked?.Invoke(AssignedType);
        }
    }

    private void HandleUpgradeClicked()
    {
        if (IsMaxLevel) return;
        onUpgradeRequested?.Invoke(AssignedType);
    }

    private void UpdateBonusLabels(UpgradeManager upgradeManager, UpgradeStatConfig cfg, bool isMax)
    {
        float step = cfg != null ? cfg.bonusPerLevel : 0f;
        string currentLabel;
        string nextLabel;

        switch (AssignedType)
        {
            case UpgradeType.StartingSquadCount:
            {
                int current = upgradeManager.GetStartingSquadBonus();
                int next = current + Mathf.RoundToInt(step);
                currentLabel = $"Current: +{current} Members";
                nextLabel = isMax ? "MAX LEVEL REACHED" : $"Next: +{next} Members";
                break;
            }
            case UpgradeType.MemberHealth:
            {
                float current = upgradeManager.GetMemberHealthBonus();
                float next = current + step;
                currentLabel = $"Current: +{FormatNumber(current)} HP / Member";
                nextLabel = isMax ? "MAX LEVEL REACHED" : $"Next: +{FormatNumber(next)} HP / Member";
                break;
            }
            case UpgradeType.SquadDamage:
            {
                float current = upgradeManager.GetSquadDamageBonus();
                float next = current + step;
                currentLabel = $"Current: +{FormatNumber(current)} Damage / Member";
                nextLabel = isMax ? "MAX LEVEL REACHED" : $"Next: +{FormatNumber(next)} Damage / Member";
                break;
            }
            case UpgradeType.AttackSpeed:
            {
                float current = upgradeManager.GetAttackSpeedMultiplier();
                float next = current + step;
                currentLabel = $"Combat Pace: {current:0.0}x";
                nextLabel = isMax ? "MAX LEVEL REACHED" : $"Next: {next:0.0}x Pace";
                break;
            }
            default:
            {
                float current = upgradeManager.GetTotalBonus(AssignedType);
                float next = current + step;
                currentLabel = $"Current: +{FormatNumber(current)}";
                nextLabel = isMax ? "MAX LEVEL REACHED" : $"Next: +{FormatNumber(next)}";
                break;
            }
        }

        if (currentBonusText != null)
            currentBonusText.text = currentLabel;

        if (nextBonusText != null)
            nextBonusText.text = nextLabel;
    }

    private void UpdateCostDisplay(int cost, bool isMax)
    {
        if (coinIconImage != null)
            coinIconImage.gameObject.SetActive(!isMax);

        if (costText != null)
            costText.text = isMax || cost < 0 ? "MAX" : cost.ToString("N0", CultureInfo.InvariantCulture);

        if (upgradeButtonText != null)
            upgradeButtonText.text = isMax ? "MAX" : "UPGRADE";
    }

    private void ApplyThemeVisuals(UIThemeConfig theme, bool isMax, bool canAfford)
    {
        if (theme == null) return;

        theme.ApplyPanelStyle(cardBackgroundImage, theme.cardBackground);

        if (titleText != null)
        {
            titleText.color = theme.textOnLight;
            if (theme.fontAsset != null) titleText.font = theme.fontAsset;
        }

        if (currentBonusText != null)
        {
            currentBonusText.color = theme.textOnLight;
            if (theme.fontAsset != null) currentBonusText.font = theme.fontAsset;
        }

        if (nextBonusText != null)
        {
            nextBonusText.color = isMax ? theme.completedLevel : theme.secondaryBackground;
            if (theme.fontAsset != null) nextBonusText.font = theme.fontAsset;
        }

        theme.ApplyPanelStyle(levelBadgeImage, isMax ? theme.completedLevel : theme.secondaryBackground);
        if (levelText != null)
        {
            levelText.color = theme.textOnDark;
            if (theme.fontAsset != null) levelText.font = theme.fontAsset;
        }

        theme.ApplyPanelStyle(progressTrackImage, new Color(theme.lockedLevel.r, theme.lockedLevel.g, theme.lockedLevel.b, 0.25f));
        if (progressFillImage != null)
        {
            progressFillImage.type = Image.Type.Filled;
            progressFillImage.fillMethod = Image.FillMethod.Horizontal;
            progressFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFillImage.color = isMax ? theme.completedLevel : theme.secondaryButton;
        }

        theme.ApplyPanelStyle(costBadgeImage, isMax ? theme.completedLevel : theme.secondaryBackground);
        if (coinIconImage != null)
        {
            if (theme.coinSprite != null) coinIconImage.sprite = theme.coinSprite;
            coinIconImage.color = theme.starAndRewardGold;
        }

        if (costText != null)
        {
            costText.color = isMax ? theme.textOnDark : theme.starAndRewardGold;
            if (theme.fontAsset != null) costText.font = theme.fontAsset;
        }

        if (upgradeButton != null)
        {
            Color btnBaseColor = (!isMax && canAfford) ? theme.primaryButton : theme.lockedLevel;
            theme.ApplyButtonStyle(upgradeButton, btnBaseColor, upgradeButtonText, theme.textOnDark);

            // Keep disabled muted-gray buttons crisp and readable on the light card
            if (isMax || !canAfford)
            {
                ColorBlock cb = upgradeButton.colors;
                cb.disabledColor = theme.lockedLevel;
                upgradeButton.colors = cb;
            }
        }
    }

    private static string FormatNumber(float value)
    {
        return Mathf.Approximately(value, Mathf.Round(value))
            ? Mathf.RoundToInt(value).ToString("N0", CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
