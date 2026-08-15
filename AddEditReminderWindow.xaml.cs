using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ReminderManager;

/// <summary>
/// Fenêtre de configuration d'un rappel (ajout ou modification), pour les quatre types
/// de récurrence : Annuel, Quotidien, Hebdomadaire et Mensuel.
/// Renvoie le rappel saisi via <see cref="Result"/> quand DialogResult == true.
/// </summary>
public partial class AddEditReminderWindow : Window
{
    private readonly Reminder _reminder;
    private readonly bool _isEdit;

    /// <summary>Le rappel résultant après validation.</summary>
    public Reminder Result => _reminder;

    /// <param name="existing">Rappel à modifier, ou null pour une création.</param>
    public AddEditReminderWindow(Reminder? existing = null)
    {
        InitializeComponent();

        _isEdit = existing != null;
        _reminder = existing?.Clone() ?? new Reminder();

        HeaderText.Text = _isEdit ? "Modifier le rappel" : "Nouveau rappel";
        Title = HeaderText.Text;

        NameBox.Text = _reminder.Name;
        TypeCombo.SelectedIndex = (int)_reminder.ReminderType;
        DatePick.SelectedDate = _reminder.ReminderDate.ToDateTime(TimeOnly.MinValue);
        DaysBox.Text = _reminder.DaysBefore.ToString(CultureInfo.InvariantCulture);
        WeeklyDayCombo.SelectedIndex = (int)(_reminder.WeeklyDay ?? DayOfWeek.Monday);
        MonthlyDayBox.Text = (_reminder.MonthlyDay ?? 1).ToString(CultureInfo.InvariantCulture);
        MonthlyDaysBeforeBox.Text = (_reminder.ReminderType == ReminderType.Monthly ? _reminder.DaysBefore : 0).ToString(CultureInfo.InvariantCulture);
        HourCombo.ItemsSource = Enumerable.Range(0, 24).Select(h => h.ToString("D2", CultureInfo.InvariantCulture)).ToList();
        MinuteCombo.ItemsSource = Enumerable.Range(0, 60).Select(m => m.ToString("D2", CultureInfo.InvariantCulture)).ToList();
        HourCombo.SelectedItem = _reminder.TriggerTime.Hour.ToString("D2", CultureInfo.InvariantCulture);
        MinuteCombo.SelectedItem = _reminder.TriggerTime.Minute.ToString("D2", CultureInfo.InvariantCulture);
        ActiveCheck.IsChecked = _reminder.IsActive;

        UpdateTypeVisibility();
        Loaded += (_, _) => UpdatePreview();
    }

    private ReminderType SelectedType => (ReminderType)TypeCombo.SelectedIndex;

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateTypeVisibility();
        UpdatePreview();
    }

    /// <summary>Affiche uniquement les champs pertinents pour le type de rappel sélectionné.</summary>
    private void UpdateTypeVisibility()
    {
        if (AnnualPanel == null)
            return; // appelé avant initialisation complète

        AnnualPanel.Visibility = SelectedType == ReminderType.Annual ? Visibility.Visible : Visibility.Collapsed;
        WeeklyPanel.Visibility = SelectedType == ReminderType.Weekly ? Visibility.Visible : Visibility.Collapsed;
        MonthlyPanel.Visibility = SelectedType == ReminderType.Monthly ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DaysBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !Regex.IsMatch(e.Text, "^[0-9]+$");

    private void AnyInput_Changed(object sender, RoutedEventArgs e) => UpdatePreview();

    private void Increment_Click(object sender, RoutedEventArgs e)
    {
        DaysBox.Text = (ParseDays() + 1).ToString(CultureInfo.InvariantCulture);
        UpdatePreview();
    }

    private void Decrement_Click(object sender, RoutedEventArgs e)
    {
        DaysBox.Text = Math.Max(0, ParseDays() - 1).ToString(CultureInfo.InvariantCulture);
        UpdatePreview();
    }

    private void MonthlyIncrement_Click(object sender, RoutedEventArgs e)
    {
        MonthlyDaysBeforeBox.Text = (ParseMonthlyDaysBefore() + 1).ToString(CultureInfo.InvariantCulture);
        UpdatePreview();
    }

    private void MonthlyDecrement_Click(object sender, RoutedEventArgs e)
    {
        MonthlyDaysBeforeBox.Text = Math.Max(0, ParseMonthlyDaysBefore() - 1).ToString(CultureInfo.InvariantCulture);
        UpdatePreview();
    }

    private int ParseDays()
        => int.TryParse(DaysBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) ? Math.Max(0, d) : 0;

    private int ParseMonthlyDaysBefore()
        => int.TryParse(MonthlyDaysBeforeBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) ? Math.Max(0, d) : 0;

    private int ParseMonthlyDay()
        => int.TryParse(MonthlyDayBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d)
            ? Math.Clamp(d, 1, 31)
            : 1;

    private bool TryParseTime(out TimeOnly time)
    {
        time = default;
        if (HourCombo.SelectedItem is not string hourText ||
            MinuteCombo.SelectedItem is not string minuteText ||
            !int.TryParse(hourText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int hour) ||
            !int.TryParse(minuteText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minute))
        {
            return false;
        }

        time = new TimeOnly(hour, minute);
        return true;
    }

    /// <summary>Construit un rappel temporaire à partir des valeurs saisies, pour l'aperçu et la validation.</summary>
    private Reminder? BuildCandidate(out string? error)
    {
        error = null;

        if (SelectedType == ReminderType.Annual && DatePick.SelectedDate == null)
        {
            error = "La date annuelle est obligatoire.";
            return null;
        }

        if (!TryParseTime(out var time))
        {
            error = "L'heure doit être au format HH:mm (ex : 14:00).";
            return null;
        }

        var candidate = _reminder.Clone();
        candidate.ReminderType = SelectedType;
        candidate.TriggerTime = time;

        if (SelectedType == ReminderType.Annual)
        {
            candidate.ReminderDate = DateOnly.FromDateTime(DatePick.SelectedDate!.Value);
            candidate.DaysBefore = ParseDays();
        }
        else if (SelectedType == ReminderType.Weekly)
        {
            candidate.WeeklyDay = (DayOfWeek)WeeklyDayCombo.SelectedIndex;
        }
        else if (SelectedType == ReminderType.Monthly)
        {
            candidate.MonthlyDay = ParseMonthlyDay();
            candidate.DaysBefore = ParseMonthlyDaysBefore();
        }

        return candidate;
    }

    /// <summary>Met à jour l'aperçu du déclenchement calculé (ou affiche pourquoi il est indisponible).</summary>
    private void UpdatePreview()
    {
        if (PreviewText == null)
            return; // appelé avant initialisation complète

        var candidate = BuildCandidate(out _);
        if (candidate == null)
        {
            PreviewText.Text = "—";
            return;
        }

        // Aperçu basé sur un rappel jamais notifié : première occurrence à venir.
        candidate.LastNotified = null;
        var trigger = DateCalculator.ComputeTriggerDateTime(candidate);
        PreviewText.Text = trigger.ToString("dddd dd/MM/yyyy 'à' HH:mm", CultureInfo.GetCultureInfo("fr-FR"));
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ShowError("Le nom est obligatoire.");
            return;
        }

        var candidate = BuildCandidate(out var error);
        if (candidate == null)
        {
            ShowError(error ?? "Saisie invalide.");
            return;
        }

        // Les déclenchements dans le passé sont autorisés.
        candidate.LastNotified = _reminder.LastNotified;
        var trigger = DateCalculator.ComputeTriggerDateTime(candidate);


        _reminder.Name = NameBox.Text.Trim();
        _reminder.ReminderType = candidate.ReminderType;
        _reminder.ReminderDate = candidate.ReminderDate;
        _reminder.DaysBefore = candidate.DaysBefore;
        _reminder.WeeklyDay = candidate.WeeklyDay;
        _reminder.MonthlyDay = candidate.MonthlyDay;
        _reminder.TriggerTime = candidate.TriggerTime;
        _reminder.IsActive = ActiveCheck.IsChecked == true;

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
