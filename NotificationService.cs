using System.Windows;

namespace ReminderManager;

/// <summary>
/// Affiche les popups de rappel (fenêtres WPF personnalisées) et gère leur
/// empilement vertical en bas à droite lorsque plusieurs rappels sont dus.
/// </summary>
public class NotificationService
{
    private const double Gap = 8;
    private readonly List<NotificationWindow> _open = new();

    /// <summary>
    /// Affiche une popup de rappel. <paramref name="onAcknowledge"/> est invoqué si l'utilisateur
    /// clique sur « OK », <paramref name="onSnooze"/> s'il choisit un délai de report.
    /// </summary>
    public void Show(Reminder reminder, Action onAcknowledge, Action<TimeSpan> onSnooze)
    {
        var trigger = DateCalculator.ComputeTriggerDateTime(reminder);
        string message = $"Rappel pour : {reminder.Name}\n" +
                         $"Déclenchement : {trigger:dddd dd/MM/yyyy à HH:mm}";

        var window = new NotificationWindow("Rappel", message);
        window.Acknowledged += (_, _) => onAcknowledge();
        window.SnoozeRequested += (_, delay) => onSnooze(delay);
        window.Dismissed += (_, _) =>
        {
            _open.Remove(window);
            Reposition();
        };

        _open.Add(window);
        window.Show();
        Reposition();
    }

    /// <summary>Réagence les fenêtres ouvertes en pile depuis le bas de l'écran.</summary>
    private void Reposition()
    {
        var area = SystemParameters.WorkArea;
        double bottom = area.Bottom - 12;

        // De la plus récente (en bas) à la plus ancienne (au-dessus).
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            var w = _open[i];
            w.UpdateLayout();
            w.Left = area.Right - w.ActualWidth - 12;
            w.Top = bottom - w.ActualHeight;
            bottom -= w.ActualHeight + Gap;
        }
    }
}
