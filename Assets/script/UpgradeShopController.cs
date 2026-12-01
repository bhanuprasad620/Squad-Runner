using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages the Upgrade Shop screen inside MainMenuCanvas: populates the four upgrade cards
/// in canonical order, delegates purchases exclusively to UpgradeManager, and notifies listeners
/// when coin balance or upgrade levels change.
/// </summary>
public class UpgradeShopController : MonoBehaviour
{
    private static readonly UpgradeType[] ShopUpgradeOrder =
    {
        UpgradeType.StartingSquadCount,
        UpgradeType.MemberHealth,
        UpgradeType.SquadDamage,
        UpgradeType.AttackSpeed
    };

    [Header("Theme")]
    public UIThemeConfig theme;

    [Header("Header UI")]
    public Button backButton;
    public TMP_Text headerTitleText;
    public TMP_Text coinsText;
    public Image coinIconImage;

    [Header("Card List")]
    public Transform cardsContainer;
    public UpgradeShopItemUI upgradeCardPrefab;

    [Header("Feedback")]
    public TMP_Text feedbackText;

    private readonly List<UpgradeShopItemUI> spawnedCards = new List<UpgradeShopItemUI>();
    private Action onBackRequested;
    private Action onShopUpdated;

    private void Awake()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
            backButton.onClick.AddListener(HandleBackClicked);
        }
    }

    private void OnDestroy()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
        }
    }

    public void Initialize(UIThemeConfig sharedTheme, Action backCallback, Action updatedCallback)
    {
        if (sharedTheme != null)
            theme = sharedTheme;

        onBackRequested = backCallback;
        onShopUpdated = updatedCallback;
        ApplyThemeStyling();
    }

    public void OpenShop()
    {
        ApplyThemeStyling();
        ClearFeedback();
        EnsureCardsPopulated();
        RefreshShop();
    }

    public void RefreshShop()
    {
        RefreshCoins();

        UpgradeManager upgradeManager = UpgradeManager.Instance;
        if (upgradeManager == null)
        {
            ShowWarning("UpgradeManager is not available.");
            return;
        }

        EnsureCardsPopulated();

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            UpgradeShopItemUI card = spawnedCards[i];
            if (card != null && i < ShopUpgradeOrder.Length)
            {
                card.Refresh(upgradeManager, theme);
            }
        }
    }

    public bool AttemptPurchase(UpgradeType type)
    {
        UpgradeManager upgradeManager = UpgradeManager.Instance;
        if (upgradeManager == null)
        {
            ShowWarning("UpgradeManager missing in scene.");
            return false;
        }

        if (upgradeManager.IsMaxLevel(type))
        {
            ShowWarning("Already at max level.");
            RefreshShop();
            return false;
        }

        bool purchased = upgradeManager.TryPurchaseUpgrade(type);
        if (purchased)
        {
            ClearFeedback();
            RefreshShop();
            onShopUpdated?.Invoke();
            return true;
        }

        ShowWarning("Not enough coins!");
        RefreshShop();
        onShopUpdated?.Invoke();
        return false;
    }

    private void EnsureCardsPopulated()
    {
        if (cardsContainer == null || upgradeCardPrefab == null)
        {
            Debug.LogWarning("UpgradeShopController: Missing cardsContainer or upgradeCardPrefab reference.", this);
            return;
        }

        UpgradeManager upgradeManager = UpgradeManager.Instance;

        while (spawnedCards.Count < ShopUpgradeOrder.Length)
        {
            UpgradeShopItemUI card = Instantiate(upgradeCardPrefab, cardsContainer);
            card.name = $"UpgradeCard_{ShopUpgradeOrder[spawnedCards.Count]}";
            spawnedCards.Add(card);
        }

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            UpgradeShopItemUI card = spawnedCards[i];
            if (card == null) continue;

            if (i < ShopUpgradeOrder.Length)
            {
                card.gameObject.SetActive(true);
                card.Configure(ShopUpgradeOrder[i], upgradeManager, theme, HandlePurchaseClick, HandleUnavailableClick);
            }
            else
            {
                card.gameObject.SetActive(false);
            }
        }
    }

    private void HandlePurchaseClick(UpgradeType type)
    {
        AttemptPurchase(type);
    }

    private void HandleUnavailableClick(UpgradeType type)
    {
        UpgradeManager upgradeManager = UpgradeManager.Instance;
        if (upgradeManager != null && upgradeManager.IsMaxLevel(type))
            return;

        ShowWarning("Not enough coins!");
    }

    private void HandleBackClicked()
    {
        ClearFeedback();
        onBackRequested?.Invoke();
    }

    private void RefreshCoins()
    {
        int coins = SaveManager.Instance != null ? SaveManager.Instance.TotalCoins : 0;
        if (coinsText != null)
            coinsText.text = coins.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void ApplyThemeStyling()
    {
        if (theme == null) return;

        if (backButton != null)
            theme.ApplyButtonStyle(backButton, theme.secondaryButton, backButton.GetComponentInChildren<TMP_Text>(), theme.textOnDark);

        if (headerTitleText != null)
        {
            headerTitleText.color = theme.textOnDark;
            if (theme.fontAsset != null) headerTitleText.font = theme.fontAsset;
        }

        if (coinIconImage != null)
        {
            if (theme.coinSprite != null) coinIconImage.sprite = theme.coinSprite;
            coinIconImage.color = theme.starAndRewardGold;
        }

        if (coinsText != null)
        {
            coinsText.color = theme.starAndRewardGold;
            if (theme.fontAsset != null) coinsText.font = theme.fontAsset;
        }

        if (feedbackText != null)
        {
            feedbackText.color = theme.warningErrorRed;
            if (theme.fontAsset != null) feedbackText.font = theme.fontAsset;
        }
    }

    private void ShowWarning(string message)
    {
        if (feedbackText != null)
        {
            feedbackText.text = message;
            feedbackText.gameObject.SetActive(true);
            if (theme != null) feedbackText.color = theme.warningErrorRed;
        }
    }

    private void ClearFeedback()
    {
        if (feedbackText != null)
        {
            feedbackText.text = string.Empty;
            feedbackText.gameObject.SetActive(false);
        }
    }
}
