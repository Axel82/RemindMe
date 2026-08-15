using System.Windows;
using System.Windows.Threading;

namespace ReminderManager;

/// <summary>
/// Point d'entrée : charge les rappels, installe l'icône de la barre système,
/// démarre le timer de vérification (1 min) et déclenche les notifications dues.
/// </summary>
public partial class App : Application
{
    private const string MutexName = "RemindMe.SingleInstance.Mutex";

    private Mutex? _mutex;
    private ReminderStore _manager = null!;
    private HistoryStore _historyStore = null!;
    private NotificationService _notifications = null!;
    private DispatcherTimer _timer = null!;
    private System.Windows.Forms.NotifyIcon _trayIcon = null!;
    private MainWindow _mainWindow = null!;
    private readonly HashSet<string> _activeNotifications = new();
    private DateTime _startupTime;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _startupTime = DateTime.Now;

        // Instance unique : évite plusieurs timers/icônes concurrents.
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool isNew);
        if (!isNew)
        {
            MessageBox.Show("RemindMe est déjà en cours d'exécution.", "RemindMe",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        ThemeService.Initialize();

        _manager = new ReminderStore();
        _historyStore = new HistoryStore();
        _notifications = new NotificationService();

        try
        {
            _manager.Load();
        }
        catch (ReminderLoadException ex)
        {
            MessageBox.Show(ex.Message, "RemindMe — fichier corrompu",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        _historyStore.Load();

        _mainWindow = new MainWindow(_manager, _historyStore);
        _mainWindow.Show();

        SetupTrayIcon();

        // Vérification immédiate (rappels manqués : PC éteint, etc.).
        CheckDueReminders();

        // Puis vérification périodique chaque minute.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => CheckDueReminders();
        _timer.Start();
    }

    private void SetupTrayIcon()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Ouvrir", null, (_, _) => ShowMainWindow());
        menu.Items.Add("Quitter", null, (_, _) => QuitApplication());

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Information,
            Text = "RemindMe",
            Visible = true,
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    private void ShowMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void QuitApplication()
    {
        _mainWindow.AllowClose = true;
        Shutdown();
    }

    /// <summary>Affiche toutes les notifications dues (hors popups déjà affichées) et attend l'action de l'utilisateur.</summary>
    private void CheckDueReminders()
    {
        var now = DateTime.Now;
        foreach (var reminder in _manager.GetDueReminders(now))
        {
            // Évite de rouvrir une popup pour un rappel déjà affiché et en attente d'action.
            if (!_activeNotifications.Add(reminder.Id))
                continue;

            var triggerTime = DateCalculator.ComputeTriggerDateTime(reminder);
            bool isMissed = triggerTime <= _startupTime.AddMinutes(-2);

            _historyStore.AddEntry(
                reminder.Id,
                reminder.Name,
                isMissed ? NotificationEventType.Missed : NotificationEventType.Triggered,
                isMissed ? "Rattrapé au démarrage de l'application" : "Déclenché à l'heure prévue");

            _notifications.Show(
                reminder,
                onAcknowledge: () =>
                {
                    _manager.MarkNotified(reminder, DateTime.Now);
                    _activeNotifications.Remove(reminder.Id);
                    _historyStore.AddEntry(
                        reminder.Id,
                        reminder.Name,
                        NotificationEventType.Acknowledged,
                        "Acquitté par l'utilisateur");
                },
                onSnooze: (delay) =>
                {
                    _manager.Snooze(reminder, delay);
                    _activeNotifications.Remove(reminder.Id);
                    string delayDesc = FormatTimeSpan(delay);
                    _historyStore.AddEntry(
                        reminder.Id,
                        reminder.Name,
                        NotificationEventType.Snoozed,
                        $"Reporté de {delayDesc}");
                });
        }
    }

    private static string FormatTimeSpan(TimeSpan span)
    {
        if (span.TotalDays >= 1) return $"{span.TotalDays:0} jour(s)";
        if (span.TotalHours >= 1) return $"{span.TotalHours:0} heure(s)";
        return $"{span.TotalMinutes:0} min";
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
