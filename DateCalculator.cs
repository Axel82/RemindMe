namespace ReminderManager;

/// <summary>
/// Logique de calcul de la prochaine date/heure de déclenchement d'un rappel,
/// selon son <see cref="ReminderType"/>. Tous les types se réarment automatiquement :
/// la prochaine occurrence renvoyée est toujours strictement postérieure à
/// <see cref="Reminder.LastNotified"/> (ou « maintenant/aujourd'hui » si jamais notifié,
/// ce qui permet de rattraper immédiatement les rappels manqués — PC éteint, etc.).
///
/// Règle Annuel : comptage en JOURS OUVRÉS.
/// À partir de la date annuelle, on recule <c>DaysBefore</c> jours ouvrés
/// (les samedis et dimanches ne comptent pas). Si, après ce décompte, la date
/// obtenue tombe elle-même un week-end (cas <c>DaysBefore == 0</c>), on recule
/// au vendredi précédent. L'heure de déclenchement (TriggerTime) est ensuite appliquée.
/// Une fois notifiée, l'occurrence suivante est recherchée l'année suivante (annuel+1).
///
/// Exemples (calendrier 2026) :
///   • Anniv. jeudi 09/07, daysBefore=2 → mardi 07/07 (aucun week-end traversé).
///   • Anniv. lundi 06/07, daysBefore=2 → on saute dim 05 et sam 04 → vendredi 03
///     compte pour 1, puis jeudi 02 compte pour 2 → jeudi 02/07.
/// </summary>
public static class DateCalculator
{
    /// <summary>Vrai si le jour est un samedi ou un dimanche.</summary>
    public static bool IsWeekend(DateOnly date)
        => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>Recule au vendredi précédent si la date est un week-end, sinon inchangé.</summary>
    private static DateOnly RollBackToFriday(DateOnly date)
    {
        while (IsWeekend(date))
            date = date.AddDays(-1);
        return date;
    }

    /// <summary>Calcule la date (jour) de déclenchement selon la règle des jours ouvrés.</summary>
    public static DateOnly ComputeTriggerDate(DateOnly date, int daysBefore)
    {
        var localDate = date;
        var remaining = Math.Max(0, daysBefore);

        while (remaining > 0)
        {
            localDate = localDate.AddDays(-1);
            if (!IsWeekend(localDate))
                remaining--;
        }

        // Cas daysBefore == 0 : la date de rappel lui-même peut tomber un week-end.
        return RollBackToFriday(localDate);
    }

    /// <summary>Calcule la prochaine date/heure de déclenchement, selon le type du rappel.</summary>
    public static DateTime ComputeTriggerDateTime(Reminder reminder)
    {
        // Un report ("Me rappeler dans 10 min") est prioritaire sur le calcul normal.
        if (reminder.SnoozeUntil.HasValue)
            return reminder.SnoozeUntil.Value;

        return reminder.ReminderType switch
        {
            ReminderType.Daily => ComputeNextDaily(reminder),
            ReminderType.Weekly => ComputeNextWeekly(reminder),
            ReminderType.Monthly => ComputeNextMonthly(reminder),
            _ => ComputeNextAnnual(reminder)
        };
    }

    /// <summary>Annuel : cherche la prochaine occurrence (année par année) non encore notifiée.</summary>
    private static DateTime ComputeNextAnnual(Reminder reminder)
    {
        int yearOffset = 0;
        DateTime trigger;
        while (true)
        {
            var annualDate = reminder.ReminderDate.AddYears(yearOffset);
            var day = ComputeTriggerDate(annualDate, reminder.DaysBefore);
            trigger = day.ToDateTime(reminder.TriggerTime);

            if (!reminder.LastNotified.HasValue || trigger > reminder.LastNotified.Value)
                return trigger;

            yearOffset++;
        }
    }

    /// <summary>Quotidien : premier jour (aujourd'hui, ou le lendemain de la dernière notification) à l'heure indiquée.</summary>
    private static DateTime ComputeNextDaily(Reminder reminder)
    {
        var startDate = reminder.LastNotified.HasValue
            ? DateOnly.FromDateTime(reminder.LastNotified.Value.Date).AddDays(1)
            : DateOnly.FromDateTime(DateTime.Today);
        return startDate.ToDateTime(reminder.TriggerTime);
    }

    /// <summary>Hebdomadaire : prochain jour de semaine (<see cref="Reminder.WeeklyDay"/>) à partir d'aujourd'hui ou du lendemain de la dernière notification.</summary>
    private static DateTime ComputeNextWeekly(Reminder reminder)
    {
        var targetDay = reminder.WeeklyDay ?? DayOfWeek.Monday;
        var candidate = reminder.LastNotified.HasValue
            ? DateOnly.FromDateTime(reminder.LastNotified.Value.Date).AddDays(1)
            : DateOnly.FromDateTime(DateTime.Today);

        while (candidate.DayOfWeek != targetDay)
            candidate = candidate.AddDays(1);

        return candidate.ToDateTime(reminder.TriggerTime);
    }

    /// <summary>
    /// Mensuel : prochain jour du mois (<see cref="Reminder.MonthlyDay"/>, clampé en fin de mois),
    /// avec le même décalage en jours ouvrés que l'Annuel (<see cref="Reminder.DaysBefore"/>),
    /// à partir d'aujourd'hui ou du lendemain de la dernière notification.
    /// </summary>
    private static DateTime ComputeNextMonthly(Reminder reminder)
    {
        int targetDayOfMonth = Math.Clamp(reminder.MonthlyDay ?? 1, 1, 31);
        var searchStart = reminder.LastNotified.HasValue
            ? DateOnly.FromDateTime(reminder.LastNotified.Value.Date).AddDays(1)
            : DateOnly.FromDateTime(DateTime.Today);

        int year = searchStart.Year;
        int month = searchStart.Month;
        while (true)
        {
            int clampedDay = Math.Min(targetDayOfMonth, DateTime.DaysInMonth(year, month));
            var anchor = new DateOnly(year, month, clampedDay);
            var triggerDay = ComputeTriggerDate(anchor, reminder.DaysBefore);
            if (triggerDay >= searchStart)
                return triggerDay.ToDateTime(reminder.TriggerTime);

            month++;
            if (month > 12)
            {
                month = 1;
                year++;
            }
        }
    }
}
