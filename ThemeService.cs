using System.Windows;
using System.Windows.Media;

namespace ReminderManager;

/// <summary>
/// Service de thème : applique les couleurs du thème clair au démarrage de l'application.
/// </summary>
public static class ThemeService
{
    /// <summary>
    /// Applique le thème clair aux brushes de <see cref="Application.Resources"/>.
    /// À appeler une fois au démarrage, avant l'affichage des fenêtres.
    /// </summary>
    public static void Initialize()
    {
        var resources = Application.Current.Resources;
        SetBrushColor(resources, "AccentBrush",                        "#2D7DD2");
        SetBrushColor(resources, "AccentDarkBrush",                    "#1F5F9E");
        SetBrushColor(resources, "WindowBackgroundBrush",              "#F5F6F8");
        SetBrushColor(resources, "SurfaceBrush",                       "#FFFFFF");
        SetBrushColor(resources, "BorderBrush",                        "#E0E3E8");
        SetBrushColor(resources, "TextBrush",                          "#20242B");
        SetBrushColor(resources, "SubtleTextBrush",                    "#6B7280");
        SetBrushColor(resources, "DangerBrush",                        "#D64545");
        SetBrushColor(resources, "NotificationBackgroundBrush",        "#1F2530");
        SetBrushColor(resources, "NotificationTextBrush",              "#FFFFFF");
        SetBrushColor(resources, "NotificationSubtleTextBrush",        "#C7CDD6");
        SetBrushColor(resources, "NotificationSecondaryBrush",         "#2A303C");
        SetBrushColor(resources, "NotificationSecondaryHoverBrush",    "#353C49");
        SetBrushColor(resources, "PreviewBackgroundBrush",             "#EAF2FB");
    }

    /// <summary>Modifie la couleur d'un brush existant dans les ressources.</summary>
    private static void SetBrushColor(ResourceDictionary resources, string key, string hexColor)
    {
        if (resources[key] is not SolidColorBrush brush)
            return;

        if (ColorConverter.ConvertFromString(hexColor) is not Color color)
            return;

        if (brush.IsFrozen)
            resources[key] = new SolidColorBrush(color);
        else
            brush.Color = color;
    }
}
