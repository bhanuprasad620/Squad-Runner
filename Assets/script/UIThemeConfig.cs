using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Centralized ScriptableObject color & styling configuration for Main Menu,
/// Level Selection, and in-game navigation UI elements.
/// </summary>
[CreateAssetMenu(fileName = "UI_Theme_Default", menuName = "Squad Runner/UI Theme Config")]
public class UIThemeConfig : ScriptableObject
{
    [Header("Backgrounds")]
    public Color mainBackground = new Color32(0x17, 0x24, 0x3B, 0xFF);      // Dark Navy #17243B
    public Color secondaryBackground = new Color32(0x22, 0x36, 0x53, 0xFF); // Deep Blue #223653
    public Color cardBackground = new Color32(0xF1, 0xF4, 0xF8, 0xFF);      // Light Gray #F1F4F8

    [Header("Buttons & States")]
    public Color primaryButton = new Color32(0xFF, 0x8A, 0x24, 0xFF);       // Vibrant Orange #FF8A24
    public Color secondaryButton = new Color32(0x18, 0xB6, 0xA4, 0xFF);     // Teal #18B6A4
    public Color completedLevel = new Color32(0x35, 0xB8, 0x6B, 0xFF);      // Green #35B86B
    public Color lockedLevel = new Color32(0x69, 0x75, 0x86, 0xFF);         // Muted Gray #697586

    [Header("Accents & Text")]
    public Color starAndRewardGold = new Color32(0xF5, 0xC5, 0x42, 0xFF);   // Gold #F5C542
    public Color warningErrorRed = new Color32(0xE5, 0x53, 0x53, 0xFF);     // Red #E55353
    public Color textOnDark = new Color32(0xFF, 0xFF, 0xFF, 0xFF);          // White #FFFFFF
    public Color textOnLight = new Color32(0x17, 0x24, 0x3B, 0xFF);         // Dark Navy #17243B

    [Header("Shared Sprites & Typography")]
    public Sprite roundedRectSprite;
    public Sprite starSprite;
    public Sprite lockSprite;
    public Sprite coinSprite;
    public TMP_FontAsset fontAsset;

    public ColorBlock BuildButtonColorBlock(Color baseColor)
    {
        Color highlighted = Color.Lerp(baseColor, Color.white, 0.14f);
        Color pressed = Color.Lerp(baseColor, Color.black, 0.18f);
        Color disabled = new Color(lockedLevel.r, lockedLevel.g, lockedLevel.b, 0.7f);

        return new ColorBlock
        {
            normalColor = baseColor,
            highlightedColor = highlighted,
            pressedColor = pressed,
            selectedColor = baseColor,
            disabledColor = disabled,
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
    }

    public void ApplyButtonStyle(Button button, Color baseColor, TMP_Text label = null, Color? labelColor = null)
    {
        if (button == null) return;

        Image img = button.targetGraphic as Image ?? button.GetComponent<Image>();
        if (img != null)
        {
            if (roundedRectSprite != null)
            {
                img.sprite = roundedRectSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = Color.white;
        }

        button.transition = Selectable.Transition.ColorTint;
        button.colors = BuildButtonColorBlock(baseColor);

        if (label != null)
        {
            label.color = labelColor ?? textOnDark;
            if (fontAsset != null) label.font = fontAsset;
        }
    }

    public void ApplyPanelStyle(Image panelImage, Color color)
    {
        if (panelImage == null) return;

        if (roundedRectSprite != null)
        {
            panelImage.sprite = roundedRectSprite;
            panelImage.type = Image.Type.Sliced;
        }
        panelImage.color = color;
    }
}
