using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace ReminderManager;

/// <summary>
/// Fenêtre principale : liste des rappels, filtrage, recherche, tri et actions CRUD / Import / Export.
/// La fermeture réduit l'application dans la barre système (elle ne quitte pas).
/// </summary>
public partial class MainWindow : Window
{
    private readonly ReminderStore _manager;
    private readonly HistoryStore _historyStore;
    private readonly ICollectionView _remindersView;

    /// <summary>Mis à true par App lorsque l'utilisateur choisit réellement « Quitter ».</summary>
    public bool AllowClose { get; set; }

    public MainWindow(ReminderStore manager) : this(manager, new HistoryStore())
    {
    }

    public MainWindow(ReminderStore manager, HistoryStore historyStore)
    {
        InitializeComponent();
        _manager = manager;
        _historyStore = historyStore;

        _remindersView = CollectionViewSource.GetDefaultView(_manager.Reminders);
        _remindersView.Filter = FilterReminder;
        Grid.ItemsSource = _remindersView;
    }

    private bool FilterReminder(object obj)
    {
        if (obj is not Reminder r)
            return false;

        // Filtre par recherche texte
        string query = SearchBox?.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(query) && !r.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            return false;

        // Filtre par type
        if (TypeFilterCombo != null && TypeFilterCombo.SelectedIndex > 0)
        {
            var targetType = (ReminderType)(TypeFilterCombo.SelectedIndex - 1);
            if (r.ReminderType != targetType)
                return false;
        }

        // Filtre par statut (1 = Actifs, 2 = Inactifs)
        if (StatusFilterCombo != null)
        {
            if (StatusFilterCombo.SelectedIndex == 1 && !r.IsActive)
                return false;
            if (StatusFilterCombo.SelectedIndex == 2 && r.IsActive)
                return false;
        }

        return true;
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _remindersView?.Refresh();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox != null)
        {
            SearchBox.Text = string.Empty;
            SearchBox.Focus();
        }
    }

    private Reminder? Selected => Grid.SelectedItem as Reminder;

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddEditReminderWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _manager.Add(dialog.Result);
            Grid.SelectedItem = dialog.Result;
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Selected != null)
            EditSelected();
    }

    private void EditSelected()
    {
        if (Selected is not { } reminder)
        {
            MessageBox.Show("Sélectionnez un rappel à modifier.", "RemindMe",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new AddEditReminderWindow(reminder) { Owner = this };
        if (dialog.ShowDialog() == true)
            _manager.Update(dialog.Result);
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } reminder)
        {
            MessageBox.Show("Sélectionnez un rappel.", "RemindMe",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _manager.ToggleActive(reminder);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } reminder)
        {
            MessageBox.Show("Sélectionnez un rappel à supprimer.", "RemindMe",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Supprimer le rappel « {reminder.Name} » ?", "RemindMe",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm == MessageBoxResult.Yes)
            _manager.Remove(reminder);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Fichiers JSON (*.json)|*.json|Tous les fichiers (*.*)|*.*",
            FileName = $"reminders_export_{DateTime.Now:yyyyMMdd}.json"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                _manager.ExportTo(dlg.FileName);
                MessageBox.Show("Exportation réussie.", "RemindMe", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors de l'exportation : {ex.Message}", "RemindMe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Fichiers JSON (*.json)|*.json|Tous les fichiers (*.*)|*.*"
        };

        if (dlg.ShowDialog() == true)
        {
            var result = MessageBox.Show(
                "Voulez-vous remplacer les rappels existants ?\n\n- Oui : Remplace complètement la liste.\n- Non : Fusionne les nouveaux rappels.",
                "Importation",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Cancel)
                return;

            bool replace = result == MessageBoxResult.Yes;
            try
            {
                int count = _manager.ImportFrom(dlg.FileName, replace);
                _remindersView?.Refresh();
                MessageBox.Show($"{count} rappel(s) importé(s) avec succès.", "RemindMe", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors de l'importation : {ex.Message}", "RemindMe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        var win = new HistoryWindow(_historyStore) { Owner = this };
        win.ShowDialog();
    }

    /// <summary>Ferme vers la barre système au lieu de quitter, sauf demande explicite.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
