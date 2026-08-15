using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ReminderManager;

/// <summary>
/// Fenêtre de notification WPF personnalisée (sans dépendance externe),
/// affichée en bas à droite de l'écran principal avec alerte sonore et animations.
/// </summary>
public partial class NotificationWindow : Window
{
    /// <summary>Déclenché à la fermeture (OK, report ou fermeture programmée) pour réagencer la pile.</summary>
    public event EventHandler? Dismissed;

    /// <summary>Déclenché quand l'utilisateur clique sur « OK » (rappel acquitté).</summary>
    public event EventHandler? Acknowledged;

    /// <summary>Déclenché quand l'utilisateur demande un report avec la durée sélectionnée.</summary>
    public event EventHandler<TimeSpan>? SnoozeRequested;

    private bool _dismissedRaised;
    private bool _isClosing;

    public NotificationWindow(string title, string message)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        Loaded += OnLoaded;
        Closed += (_, _) => RaiseDismissed();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Position par défaut : coin bas-droite de la zone de travail.
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 12;
        Top = area.Bottom - ActualHeight - 12;

        try
        {
            System.Media.SystemSounds.Asterisk.Play();
        }
        catch { /* best effort */ }

        AnimateIn();
    }

    private void AnimateIn()
    {
        Opacity = 0;
        WindowTransform.Y = 20;

        var fadeIn = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(0.25)));
        var slideUp = new DoubleAnimation(20, 0, new Duration(TimeSpan.FromSeconds(0.25)))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        BeginAnimation(OpacityProperty, fadeIn);
        WindowTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);
    }

    private void AnimateOutAndClose(Action afterClose)
    {
        if (_isClosing) return;
        _isClosing = true;

        var fadeOut = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(0.2)));
        var slideDown = new DoubleAnimation(0, 20, new Duration(TimeSpan.FromSeconds(0.2)))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        slideDown.Completed += (_, _) =>
        {
            afterClose();
            Close();
        };

        BeginAnimation(OpacityProperty, fadeOut);
        WindowTransform.BeginAnimation(TranslateTransform.YProperty, slideDown);
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        AnimateOutAndClose(() => Acknowledged?.Invoke(this, EventArgs.Empty));
    }

    private void SnoozeButton_Click(object sender, RoutedEventArgs e)
    {
        if (SnoozeContextMenu != null)
        {
            SnoozeContextMenu.PlacementTarget = SnoozeButton;
            SnoozeContextMenu.IsOpen = true;
        }
    }

    private void SnoozeItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is string minutesStr && int.TryParse(minutesStr, out int minutes))
        {
            var delay = TimeSpan.FromMinutes(minutes);
            AnimateOutAndClose(() => SnoozeRequested?.Invoke(this, delay));
        }
    }

    private void RaiseDismissed()
    {
        if (_dismissedRaised)
            return;
        _dismissedRaised = true;
        Dismissed?.Invoke(this, EventArgs.Empty);
    }
}
