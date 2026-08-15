# RemindMe

Application Windows (WPF / .NET 10) de rappels récurrents (annuels, mensuels, hebdomadaires,
quotidiens). Chaque rappel déclenche une **popup de notification** à une date/heure calculée,
avec gestion des jours ouvrés et des week-ends.

Aucune dépendance externe : uniquement les bibliothèques .NET standard
(`System.Text.Json`, WPF, et `System.Windows.Forms.NotifyIcon` pour l'icône de la barre système).

---

## Compilation & exécution

Prérequis : **.NET 10 SDK** (Windows), la charge de travail Desktop (WPF/WinForms).

```bash
# Depuis le dossier du projet
dotnet build          # compilation
dotnet run            # lancement
```

Ou ouvrez `ReminderManager.sln` dans **Rider** / **Visual Studio** et lancez le projet.

Au lancement, la fenêtre principale s'affiche. **Fermer la fenêtre** réduit l'application dans
la **barre système** (zone de notification) : elle continue de tourner en arrière-plan et
vérifie les rappels chaque minute. Pour quitter réellement : clic droit sur l'icône → **Quitter**.
Double-clic sur l'icône pour rouvrir la fenêtre.

---

## Fonctionnement

- **Liste** des rappels (nom, planification, heure, prochain déclenchement, actif).
- **Ajouter / Modifier / Supprimer / Activer-Désactiver** un rappel.
- **Recherche** par nom et **filtres** par type et par statut.
- **Export / Import** JSON (fusion ou remplacement).
- **Historique** des notifications (500 entrées max).
- Vérification **toutes les minutes** (`DispatcherTimer`).
- Au démarrage, les **rappels manqués** (PC éteint à l'échéance) sont affichés immédiatement.
- Notification via une **fenêtre WPF personnalisée** en bas à droite de l'écran.

---

## Stockage des données (JSON)

Tous les fichiers de configuration et de données se trouvent dans le **dossier de l'exécutable**
(c'est-à-dire `bin\Debug\net10.0-windows\` en développement, ou le dossier d'installation en
production) :

| Fichier           | Contenu                                          |
|-------------------|--------------------------------------------------|
| `reminders.json`  | Liste des rappels (créé automatiquement vide)    |
| `history.json`    | Journal des 500 dernières notifications          |

### Format d'un rappel

```json
{
  "id": "GUID unique",
  "name": "Rappel contrat",
  "reminderDate": "2026-07-09",
  "daysBefore": 2,
  "triggerTime": "14:00",
  "isActive": true,
  "lastNotified": null
}
```

- `reminderDate` : `YYYY-MM-DD`
- `triggerTime` : `HH:mm`
- `lastNotified` : date/heure du dernier déclenchement notifié (évite les doublons après
  un redémarrage).

Les modifications (ajout / édition / suppression) sont **sauvegardées immédiatement**.
Si le fichier est **corrompu**, une copie `reminders.json.corrupt.bak` est créée, un message
d'avertissement s'affiche, et l'application redémarre sur une liste vide.

---

## Logique de calcul des dates (jours ouvrés)

Pour chaque rappel actif, la date/heure de déclenchement est calculée ainsi :

1. Partir de la **date annuelle**.
2. Reculer `daysBefore` fois d'un jour ; **les samedis et dimanches ne comptent pas**
   (on continue de reculer sans décrémenter le compteur).
3. Si la date obtenue tombe elle-même un week-end (cas `daysBefore = 0`),
   reculer au **vendredi précédent**.
4. Appliquer `triggerTime` (heure de déclenchement).

### Exemples (calendrier 2026)

| Date annuelle       | Jours avant | Déclenchement          | Détail                                        |
|---------------------|-------------|------------------------|-----------------------------------------------|
| jeudi 09/07/2026    | 2           | **mardi 07/07/2026**   | Aucun week-end traversé (9 → 8 → 7).           |
| lundi 06/07/2026    | 2           | **jeudi 02/07/2026**   | On saute dim 05 et sam 04 : ven 03 = 1 jour ouvré, jeu 02 = 2ᵉ. |

> **Note.** La règle retenue est le **comptage en jours ouvrés** (résultat `02/07`), plus
> pertinente pour des échéances métier. Pour repasser à une soustraction calendaire, adapter
> `DateCalculator.ComputeTriggerDate`.

---

## Organisation du code

| Fichier                          | Rôle                                                            |
|----------------------------------|-----------------------------------------------------------------|
| `Reminder.cs`                    | Modèle d'un rappel + convertisseurs JSON (date/heure).          |
| `DateCalculator.cs`              | Calcul de la date/heure de déclenchement (jours ouvrés).        |
| `ReminderManager.cs`             | Persistance JSON (`reminders.json`), CRUD, rappels dus.         |
| `HistoryStore.cs`                | Journal des notifications (`history.json`), 500 entrées max.    |
| `ThemeService.cs`                | Applique le thème clair au démarrage.                           |
| `NotificationService.cs`         | Affichage/empilement des popups de notification.                |
| `NotificationWindow.xaml(.cs)`   | Fenêtre de notification personnalisée.                          |
| `AddEditReminderWindow.xaml(.cs)`| Fenêtre de configuration (ajout/modification) + validation.     |
| `HistoryWindow.xaml(.cs)`        | Fenêtre d'historique des notifications.                         |
| `MainWindow.xaml(.cs)`           | Interface principale (liste + actions), réduction en tray.      |
| `App.xaml(.cs)`                  | Démarrage, icône barre système, timer.                          |
