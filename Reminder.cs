using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ReminderManager;

/// <summary>
/// Type de récurrence d'un rappel. <see cref="Annual"/> doit rester la valeur 0
/// afin que les rappels existants (sans champ « reminderType » dans le JSON) soient
/// désérialisés avec ce type par défaut, pour la rétrocompatibilité.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReminderType
{
    /// <summary>Date annuelle, avec décalage en jours ouvrés (<see cref="Reminder.DaysBefore"/>).</summary>
    Annual = 0,
    /// <summary>Tous les jours, à l'heure de déclenchement.</summary>
    Daily,
    /// <summary>Chaque semaine, le jour indiqué par <see cref="Reminder.WeeklyDay"/>.</summary>
    Weekly,
    /// <summary>Chaque mois, le jour indiqué par <see cref="Reminder.MonthlyDay"/> (clampé en fin de mois).</summary>
    Monthly
}

/// <summary>
/// Modèle représentant un rappel récurrent (annuel, quotidien, hebdomadaire ou mensuel).
/// Sérialisé/désérialisé en JSON selon le schéma :
/// { id, name, reminderType, reminderDate (YYYY-MM-DD), daysBefore, weeklyDay, monthlyDay, triggerTime (HH:mm), isActive }
/// Tous les rappels se réarment automatiquement pour leur prochaine occurrence une fois acquittés
/// (voir <see cref="DateCalculator"/>).
/// </summary>
public class Reminder : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private ReminderType _reminderType = ReminderType.Annual;
    private DateOnly _reminderDate = DateOnly.FromDateTime(DateTime.Today);
    private int _daysBefore;
    private DayOfWeek? _weeklyDay;
    private int? _monthlyDay;
    private TimeOnly _triggerTime = new(9, 0);
    private bool _isActive = true;
    private DateTime? _lastNotified;
    private DateTime? _snoozeUntil;

    /// <summary>Identifiant unique (GUID).</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Nom lisible du rappel (ex : « Rappel contrat »).</summary>
    [JsonPropertyName("name")]
    public string Name
    {
        get => _name;
        set { _name = value; OnPropertyChanged(); }
    }

    /// <summary>Type de récurrence du rappel (annuel, quotidien, hebdomadaire, mensuel).</summary>
    [JsonPropertyName("reminderType")]
    public ReminderType ReminderType
    {
        get => _reminderType;
        set { _reminderType = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); OnPropertyChanged(nameof(ScheduleDescription)); }
    }

    /// <summary>Date du rappel (jour/mois/année). Utilisée uniquement pour <see cref="ReminderType.Annual"/>. Sérialisée en « YYYY-MM-DD ».</summary>
    [JsonPropertyName("reminderDate")]
    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly ReminderDate
    {
        get => _reminderDate;
        set { _reminderDate = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); OnPropertyChanged(nameof(ScheduleDescription)); }
    }

    /// <summary>Nombre de jours (ouvrés) avant la date annuelle. Utilisé uniquement pour <see cref="ReminderType.Annual"/>.</summary>
    [JsonPropertyName("daysBefore")]
    public int DaysBefore
    {
        get => _daysBefore;
        set { _daysBefore = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); OnPropertyChanged(nameof(ScheduleDescription)); }
    }

    /// <summary>Jour de la semaine de déclenchement. Utilisé uniquement pour <see cref="ReminderType.Weekly"/>.</summary>
    [JsonPropertyName("weeklyDay")]
    public DayOfWeek? WeeklyDay
    {
        get => _weeklyDay;
        set { _weeklyDay = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); OnPropertyChanged(nameof(ScheduleDescription)); }
    }

    /// <summary>Jour du mois (1-31, clampé au dernier jour du mois). Utilisé uniquement pour <see cref="ReminderType.Monthly"/>.</summary>
    [JsonPropertyName("monthlyDay")]
    public int? MonthlyDay
    {
        get => _monthlyDay;
        set { _monthlyDay = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); OnPropertyChanged(nameof(ScheduleDescription)); }
    }

    /// <summary>Heure de déclenchement. Sérialisée en « HH:mm ».</summary>
    [JsonPropertyName("triggerTime")]
    [JsonConverter(typeof(TimeOnlyJsonConverter))]
    public TimeOnly TriggerTime
    {
        get => _triggerTime;
        set { _triggerTime = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); }
    }

    /// <summary>Rappel actif ou non.</summary>
    [JsonPropertyName("isActive")]
    public bool IsActive
    {
        get => _isActive;
        set { _isActive = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Date/heure du dernier déclenchement notifié. Persisté afin d'éviter les doublons
    /// et de reconnaître les rappels déjà traités après un redémarrage.
    /// </summary>
    [JsonPropertyName("lastNotified")]
    public DateTime? LastNotified
    {
        get => _lastNotified;
        set { _lastNotified = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); }
    }

    /// <summary>Prochaine date/heure de déclenchement calculée (non sérialisée, pour l'affichage/tri).</summary>
    [JsonIgnore]
    public DateTime NextTrigger => DateCalculator.ComputeTriggerDateTime(this);

    /// <summary>
    /// Date/heure jusqu'à laquelle le rappel a été reporté via « Me rappeler dans 10 min ».
    /// Persisté dans le JSON et prioritaire sur le calcul normal tant qu'il est renseigné.
    /// </summary>
    [JsonPropertyName("snoozeUntil")]
    public DateTime? SnoozeUntil
    {
        get => _snoozeUntil;
        set { _snoozeUntil = value; OnPropertyChanged(); OnPropertyChanged(nameof(NextTrigger)); }
    }

    /// <summary>Description lisible du type et des paramètres de récurrence (pour l'affichage en liste).</summary>
    [JsonIgnore]
    public string ScheduleDescription => ReminderType switch
    {
        ReminderType.Daily => "Quotidien",
        ReminderType.Weekly => $"Chaque {FrenchDayName(WeeklyDay ?? DayOfWeek.Monday)}",
        ReminderType.Monthly => DaysBefore > 0
            ? $"Le {MonthlyDay ?? 1} du mois (-{DaysBefore}j ouvrés)"
            : $"Le {MonthlyDay ?? 1} du mois",
        _ => $"Annuel {ReminderDate:dd/MM/yyyy} (-{DaysBefore}j ouvrés)"
    };

    private static string FrenchDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "lundi",
        DayOfWeek.Tuesday => "mardi",
        DayOfWeek.Wednesday => "mercredi",
        DayOfWeek.Thursday => "jeudi",
        DayOfWeek.Friday => "vendredi",
        DayOfWeek.Saturday => "samedi",
        _ => "dimanche"
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Copie superficielle utilisée par la fenêtre d'édition (édition annulable).</summary>
    public Reminder Clone() => new()
    {
        Id = Id,
        Name = Name,
        ReminderType = ReminderType,
        ReminderDate = ReminderDate,
        DaysBefore = DaysBefore,
        WeeklyDay = WeeklyDay,
        MonthlyDay = MonthlyDay,
        TriggerTime = TriggerTime,
        IsActive = IsActive,
        LastNotified = LastNotified,
        SnoozeUntil = SnoozeUntil
    };

    /// <summary>Recopie les valeurs éditables depuis un autre rappel (garde le même Id).</summary>
    public void CopyValuesFrom(Reminder other)
    {
        Name = other.Name;
        ReminderType = other.ReminderType;
        ReminderDate = other.ReminderDate;
        DaysBefore = other.DaysBefore;
        WeeklyDay = other.WeeklyDay;
        MonthlyDay = other.MonthlyDay;
        TriggerTime = other.TriggerTime;
        IsActive = other.IsActive;
    }
}

/// <summary>Convertit une DateOnly au format « YYYY-MM-DD ».</summary>
public class DateOnlyJsonConverter : JsonConverter<DateOnly>
{
    private const string Format = "yyyy-MM-dd";

    public override DateOnly Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
        => DateOnly.ParseExact(reader.GetString()!, Format, CultureInfo.InvariantCulture);

    public override void Write(System.Text.Json.Utf8JsonWriter writer, DateOnly value, System.Text.Json.JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}

/// <summary>Convertit une TimeOnly au format « HH:mm ».</summary>
public class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm";

    public override TimeOnly Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
        => TimeOnly.ParseExact(reader.GetString()!, Format, CultureInfo.InvariantCulture);

    public override void Write(System.Text.Json.Utf8JsonWriter writer, TimeOnly value, System.Text.Json.JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
