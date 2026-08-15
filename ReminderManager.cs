using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace ReminderManager;

/// <summary>
/// Gestion des rappels : persistance JSON (<exe_dir>\reminders.json),
/// opérations CRUD et sélection des rappels dus.
/// </summary>
public class ReminderStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>Répertoire de stockage : dossier de l'exécutable.</summary>
    public static string StorageDirectory => AppContext.BaseDirectory;

    /// <summary>Chemin complet du fichier reminders.json.</summary>
    public static string FilePath => Path.Combine(StorageDirectory, "reminders.json");

    /// <summary>Collection observable liée à l'UI.</summary>
    public ObservableCollection<Reminder> Reminders { get; } = new();

    /// <summary>
    /// Charge les rappels depuis le disque. Crée dossier + fichier vide si absent.
    /// En cas de JSON corrompu, sauvegarde une copie « .corrupt.bak », renvoie une
    /// liste vide et lève <see cref="ReminderLoadException"/> pour signaler l'erreur.
    /// </summary>
    public void Load()
    {
        Reminders.Clear();
        Directory.CreateDirectory(StorageDirectory);

        if (!File.Exists(FilePath))
        {
            // Fichier créé automatiquement (liste vide) au premier lancement.
            File.WriteAllText(FilePath, "[]");
            return;
        }

        string json = File.ReadAllText(FilePath);
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            var loaded = JsonSerializer.Deserialize<List<Reminder>>(json, JsonOptions);
            if (loaded != null)
                foreach (var r in loaded)
                    Reminders.Add(r);
        }
        catch (JsonException ex)
        {
            // Sauvegarde de la copie corrompue puis réinitialisation.
            string backup = FilePath + ".corrupt.bak";
            try { File.Copy(FilePath, backup, overwrite: true); } catch { /* best effort */ }
            File.WriteAllText(FilePath, "[]");
            throw new ReminderLoadException(backup, ex);
        }
    }

    /// <summary>Sauvegarde immédiate de la collection vers le disque.</summary>
    public void Save()
    {
        Directory.CreateDirectory(StorageDirectory);
        string json = JsonSerializer.Serialize(Reminders.ToList(), JsonOptions);
        File.WriteAllText(FilePath, json);
    }

    public void Add(Reminder reminder)
    {
        Reminders.Add(reminder);
        Save();
    }

    /// <summary>Met à jour un rappel existant (identifié par Id) et sauvegarde.</summary>
    public void Update(Reminder edited)
    {
        var existing = Reminders.FirstOrDefault(r => r.Id == edited.Id);
        if (existing == null)
            return;
        existing.CopyValuesFrom(edited);
        // Modifier un rappel réarme sa notification.
        existing.LastNotified = null;
        Save();
    }

    public void Remove(Reminder reminder)
    {
        Reminders.Remove(reminder);
        Save();
    }

    public void ToggleActive(Reminder reminder)
    {
        reminder.IsActive = !reminder.IsActive;
        Save();
    }

    /// <summary>
    /// Renvoie les rappels actifs dus à l'instant <paramref name="now"/>.
    /// <see cref="DateCalculator.ComputeTriggerDateTime"/> renvoie déjà la prochaine
    /// occurrence strictement postérieure à <see cref="Reminder.LastNotified"/> (tous types
    /// confondus, réarmement automatique), il suffit donc de comparer à <paramref name="now"/>.
    /// Inclut les rappels manqués (PC éteint) grâce au test « &lt;= now ».
    /// </summary>
    public IReadOnlyList<Reminder> GetDueReminders(DateTime now)
    {
        var due = new List<Reminder>();
        foreach (var r in Reminders)
        {
            if (!r.IsActive)
                continue;

            var trigger = DateCalculator.ComputeTriggerDateTime(r);
            if (trigger <= now)
                due.Add(r);
        }
        return due;
    }

    /// <summary>Marque un rappel comme notifié à l'instant donné, annule tout report en cours, et sauvegarde.</summary>
    public void MarkNotified(Reminder reminder, DateTime when)
    {
        reminder.SnoozeUntil = null;
        reminder.LastNotified = when;
        Save();
    }

    /// <summary>
    /// Reporte le rappel de <paramref name="delay"/> (« Me rappeler dans 10 min ») sans avancer
    /// sa planification normale. Persisté dans le fichier JSON.
    /// </summary>
    public void Snooze(Reminder reminder, TimeSpan delay)
    {
        reminder.SnoozeUntil = DateTime.Now.Add(delay);
        Save();
    }

    /// <summary>Exporte les rappels vers un fichier JSON externe.</summary>
    public void ExportTo(string destinationFilePath)
    {
        string json = JsonSerializer.Serialize(Reminders.ToList(), JsonOptions);
        File.WriteAllText(destinationFilePath, json);
    }

    /// <summary>Importe les rappels depuis un fichier JSON externe (fusionne ou remplace).</summary>
    public int ImportFrom(string sourceFilePath, bool replaceExisting)
    {
        string json = File.ReadAllText(sourceFilePath);
        var imported = JsonSerializer.Deserialize<List<Reminder>>(json, JsonOptions);
        if (imported == null || imported.Count == 0)
            return 0;

        if (replaceExisting)
        {
            Reminders.Clear();
            foreach (var r in imported)
                Reminders.Add(r);
        }
        else
        {
            foreach (var r in imported)
            {
                var existing = Reminders.FirstOrDefault(x => x.Id == r.Id);
                if (existing != null)
                {
                    existing.CopyValuesFrom(r);
                }
                else
                {
                    Reminders.Add(r);
                }
            }
        }

        Save();
        return imported.Count;
    }
}

/// <summary>Exception levée lorsque le fichier JSON est corrompu et a été sauvegardé.</summary>
public class ReminderLoadException : Exception
{
    public string BackupPath { get; }

    public ReminderLoadException(string backupPath, Exception inner)
        : base($"Le fichier reminders.json est corrompu. Une copie a été sauvegardée : {backupPath}", inner)
        => BackupPath = backupPath;
}
