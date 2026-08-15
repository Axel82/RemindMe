using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace ReminderManager;

/// <summary>
/// Logique d'interaction pour HistoryWindow.xaml.
/// Permet de consulter, filtrer et vider le journal d'historique.
/// </summary>
public partial class HistoryWindow : Window
{
    private readonly HistoryStore _historyStore;
    private readonly ICollectionView _view;

    public HistoryWindow(HistoryStore historyStore)
    {
        InitializeComponent();
        _historyStore = historyStore;

        _view = CollectionViewSource.GetDefaultView(_historyStore.Entries);
        _view.Filter = FilterLogEntry;
        HistoryGrid.ItemsSource = _view;
    }

    private bool FilterLogEntry(object obj)
    {
        if (obj is not NotificationLogEntry entry)
            return false;

        // Filtre par type d'événement
        if (EventFilterCombo != null && EventFilterCombo.SelectedIndex > 0)
        {
            var selectedType = EventFilterCombo.SelectedIndex switch
            {
                1 => NotificationEventType.Triggered,
                2 => NotificationEventType.Acknowledged,
                3 => NotificationEventType.Snoozed,
                4 => NotificationEventType.Missed,
                _ => (NotificationEventType?)null
            };

            if (selectedType.HasValue && entry.EventType != selectedType.Value)
                return false;
        }

        // Filtre texte (recherche)
        string query = SearchBox?.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(query))
        {
            bool matchName = entry.ReminderName.Contains(query, StringComparison.OrdinalIgnoreCase);
            bool matchDetails = entry.Details.Contains(query, StringComparison.OrdinalIgnoreCase);
            if (!matchName && !matchDetails)
                return false;
        }

        return true;
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _view?.Refresh();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox != null)
        {
            SearchBox.Text = string.Empty;
            SearchBox.Focus();
        }
    }

    private void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Êtes-vous sûr de vouloir effacer l'ensemble de l'historique des notifications ?",
            "Effacer l'historique",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            _historyStore.Clear();
            _view.Refresh();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
