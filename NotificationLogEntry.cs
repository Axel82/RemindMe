using System.Text.Json.Serialization;

namespace ReminderManager;

/// <summary>
/// Type d'événement de notification dans le journal d'historique.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationEventType
{
    Triggered,
    Acknowledged,
    Snoozed,
    Missed
}

/// <summary>
/// Représente un événement journalisé concernant une notification de rappel.
/// </summary>
public class NotificationLogEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("reminderId")]
    public string ReminderId { get; set; } = string.Empty;

    [JsonPropertyName("reminderName")]
    public string ReminderName { get; set; } = string.Empty;

    [JsonPropertyName("eventType")]
    public NotificationEventType EventType { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.Now;

    [JsonPropertyName("details")]
    public string Details { get; set; } = string.Empty;

    /// <summary>Libellé français lisible du type d'événement pour l'affichage en DataGrid.</summary>
    [JsonIgnore]
    public string EventTypeDescription => EventType switch
    {
        NotificationEventType.Triggered => "Déclenché",
        NotificationEventType.Acknowledged => "Acquitté",
        NotificationEventType.Snoozed => "Reporté",
        NotificationEventType.Missed => "Rattrapé (manqué)",
        _ => EventType.ToString()
    };
}
