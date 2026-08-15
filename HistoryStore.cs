using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace ReminderManager;

/// <summary>
/// Gestion du journal d'historique des notifications (par défaut <exe_dir>\history.json).
/// Conserve les 500 événements les plus récents et permet le filtrage et l'effacement.
/// </summary>
public class HistoryStore
{
    public const int MaxEntries = 500;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string FilePath { get; }

    /// <summary>Collection observable des entrées du journal d'historique.</summary>
    public ObservableCollection<NotificationLogEntry> Entries { get; } = new();

    public HistoryStore(string? customFilePath = null)
    {
        FilePath = customFilePath ?? Path.Combine(AppContext.BaseDirectory, "history.json");
    }

    /// <summary>
    /// Charge l'historique depuis le fichier JSON.
    /// </summary>
    public void Load()
    {
        Entries.Clear();
        string? dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        if (!File.Exists(FilePath))
            return;

        string json = File.ReadAllText(FilePath);
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            var loaded = JsonSerializer.Deserialize<List<NotificationLogEntry>>(json, JsonOptions);
            if (loaded != null)
            {
                foreach (var entry in loaded.OrderByDescending(e => e.Timestamp))
                {
                    Entries.Add(entry);
                }
            }
        }
        catch
        {
            // En cas d'erreur de désérialisation, on repart avec un historique vide
        }
    }

    /// <summary>Sauvegarde l'historique sur le disque (limité aux MaxEntries plus récentes).</summary>
    public void Save()
    {
        string? dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var listToSave = Entries.Take(MaxEntries).ToList();
        string json = JsonSerializer.Serialize(listToSave, JsonOptions);
        File.WriteAllText(FilePath, json);
    }

    /// <summary>Ajoute une entrée au début du journal et sauvegarde.</summary>
    public void AddEntry(string reminderId, string reminderName, NotificationEventType eventType, string details = "")
    {
        var entry = new NotificationLogEntry
        {
            ReminderId = reminderId,
            ReminderName = reminderName,
            EventType = eventType,
            Timestamp = DateTime.Now,
            Details = details
        };

        Entries.Insert(0, entry);

        while (Entries.Count > MaxEntries)
        {
            Entries.RemoveAt(Entries.Count - 1);
        }

        Save();
    }

    /// <summary>Efface l'ensemble de l'historique.</summary>
    public void Clear()
    {
        Entries.Clear();
        Save();
    }
}
