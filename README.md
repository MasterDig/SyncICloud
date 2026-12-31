# SyncICloud

**Une interface simple pour planifier et suivre vos copies Robocopy sous Windows.**

![Version](https://img.shields.io/badge/version-V0.2.1__beta-B94374)
![Plateforme](https://img.shields.io/badge/plateforme-Windows-96375D)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Licence](https://img.shields.io/badge/licence-GPL%20v3-blue)

**Français** · [English](#english)

SyncICloud copie automatiquement vos dossiers vers la destination de votre choix : iCloud Drive, un NAS, un disque externe ou un partage réseau. Chaque synchronisation a sa propre planification, et chaque exécution est tracée dans un journal consultable depuis l'interface.

Le logiciel est né pour envoyer des dossiers du Bureau vers iCloud Drive, d'où son nom. Il fonctionne aujourd'hui avec n'importe quel dossier accessible sous Windows.

La copie est **unidirectionnelle** : la source fait référence, et rien n'est jamais supprimé dans la destination.

![Fenêtre principale de SyncICloud](docs/capture-interface.png)

Pour modifier :pencil2:

Pour supprimer :wastebasket:

Pour lancer manuellement :arrow_forward:

> ⚠️ Version bêta. Testez d'abord vos synchronisations avec le bouton **Simuler :mag_right:** avant de lancer une vraie copie.


---

## Fonctionnalités

- **Gestion des synchronisations** : ajout, modification et suppression de couples source → destination depuis l'interface.
- **Simulation et lancement manuel** : chaque synchronisation peut être simulée (rien n'est copié) ou lancée immédiatement.
- **Ouverture des dossiers** : une icône devant chaque source et chaque destination ouvre le dossier dans l'Explorateur Windows.
- **Planification par synchronisation**, traduite en tâches du Planificateur de tâches Windows :
  - Manuelle, Une fois, Intervalle (minutes ou heures), Quotidienne, Hebdomadaire (jours au choix) ;
  - rattrapage des exécutions manquées (PC éteint ou en veille) ;
  - exécution silencieuse ou avec fenêtre ;
  - aucun mot de passe enregistré.
- **Journalisation** commune à l'interface et au moteur, avec niveau, origine, session et événement.
- **Consultation des journaux** : journal courant coloré, archives classées par année, mois et jour, export TXT ou HTML.
- **Configuration contrôlée** : le fichier `config.json` est vérifié au chargement et avant chaque enregistrement.

<p align="center">
  <img src="docs/capture-journaux.png" alt="Fenêtre Journaux : succès en vert, erreurs en rouge, sessions colorées" width="720">
</p>

## Fonctionnement

SyncICloud se compose de deux programmes, à garder dans le même dossier :

| Programme | Rôle |
|---|---|
| `SyncICloud.Interface.exe` | Interface de gestion : création, planification, lancement manuel, consultation des journaux. |
| `SyncICloud.exe` | Moteur de synchronisation basé sur Robocopy. Il est lancé par l'interface ou par le Planificateur de tâches Windows, sans fenêtre. |

Les réglages sont enregistrés dans `config.json`, à côté des programmes. Les journaux sont écrits dans le sous-dossier `logs`.

## Installation

1. Téléchargez la dernière version dans la page [Releases](https://github.com/MasterDig/SyncICloud/releases).
2. Décompressez-la dans un dossier où vous avez le droit d'écrire (évitez `C:\Program Files`).
3. Lancez `SyncICloud.Interface.exe`.

Au premier lancement, un `config.json` vide est créé en mode simulation.

## Utilisation

1. Ajoutez une synchronisation : un titre, un dossier source et un dossier de destination. Les deux dossiers doivent déjà exister.
2. Choisissez sa planification, ou laissez-la en « Manuelle ».
3. Cliquez sur **Enregistrer** : `config.json` est sauvegardé et les tâches Windows sont créées ou mises à jour.
4. Utilisez **Simuler** pour voir ce qui serait copié, puis **Lancer manuellement** pour copier réellement.
5. Consultez le résultat dans **Journaux**.

<p align="center">
  <img src="docs/capture-edition.png" alt="Fenêtre de création d'une synchronisation avec sa planification" width="480">
</p>

### Bon à savoir

- Les tâches planifiées s'exécutent avec votre session Windows : elles ne tournent que lorsque vous êtes connecté.
- Un traitement Robocopy réussi confirme que les fichiers sont arrivés dans le dossier de destination. Si ce dossier est synchronisé avec un service en ligne (iCloud Drive, OneDrive…), l'envoi dans le cloud dépend ensuite de l'application de ce service.
- Pour un NAS, un disque externe ou un partage réseau, la destination doit être accessible au moment de l'exécution : appareil allumé, disque branché, partage connecté.
- Les tâches Windows pointent vers l'emplacement du logiciel. **Avant de déplacer le dossier**, repassez les synchronisations planifiées en « Manuelle » et cliquez sur **Enregistrer**, puis reconfigurez-les au nouvel endroit.

### Désinstallation

Repassez les synchronisations en « Manuelle » (ou supprimez-les), cliquez sur **Enregistrer** pour retirer les tâches Windows, puis supprimez le dossier du logiciel.

## Utilisation du moteur en ligne de commande

Sans argument, `SyncICloud.exe` traite toutes les synchronisations de `config.json`.

| Argument | Effet |
|---|---|
| `--config <chemin>` | Fichier de configuration à utiliser |
| `--dossier <id>` | Traiter une seule synchronisation |
| `--simuler` | Simulation forcée (Robocopy `/L`), lancement manuel |
| `--manuel` | Copie réelle, lancement manuel |
| `--planifie` | Lancement par le Planificateur de tâches Windows |
| `--avec-fenetre` | Afficher une fenêtre pendant l'exécution |

Codes de sortie : `0` = succès, `1` = échec, `2` = synchronisation déjà en cours (lancement ignoré).

## Compiler depuis les sources

Prérequis : Windows et le [SDK .NET 10](https://dotnet.microsoft.com/download).

```
git clone https://github.com/MasterDig/SyncICloud.git
cd SyncICloud
dotnet build SyncICloud.slnx -c Release
```

### Organisation du code

| Projet | Contenu |
|---|---|
| `SyncICloud.Interface` | Interface WPF |
| `SyncICloud` | Moteur Robocopy |
| `SyncICloud.Core` | Modèles, configuration et journalisation partagés |
| `SyncICloud.Planification.Windows` | Création des tâches du Planificateur Windows |
| `SyncICloud.Verifications` | Programme de vérifications automatiques |

Documentation technique : [PLANIFICATION.md](PLANIFICATION.md) et [JOURNALISATION.md](JOURNALISATION.md).

## Feuille de route

- Page « Paramètres » de l'interface
- Thèmes clair et sombre
- Export des journaux pour la supervision
- Publication en fichier exécutable unique
- Signature de l'exécutable

L'historique complet des versions se trouve dans [History.txt](History.txt).

## Licence

SyncICloud est un logiciel libre, distribué sous licence [GNU GPL v3](LICENSE).

Vous pouvez l'utiliser, l'étudier, le modifier et le redistribuer librement. Toute version modifiée ou tout logiciel qui en reprend le code doit à son tour être distribué sous GPL v3, avec son code source : ce qui est partagé reste partagé.

Copyright © 2026 MasterDig

---

<a id="english"></a>

# SyncICloud — English

[Français](#syncicloud) · **English**

**A simple interface to schedule and monitor your Robocopy copies on Windows.**

SyncICloud automatically copies your folders to the destination of your choice: iCloud Drive, a NAS, an external drive or a network share. Each synchronization has its own schedule, and every run is recorded in a log you can view from the interface.

The software was born to send Desktop folders to iCloud Drive, hence its name. It now works with any folder reachable from Windows.

Copying is **one-way**: the source is the reference, and nothing is ever deleted from the destination.

![SyncICloud main window](docs/capture-interface.png)

To modify :pencil2:

To delete :wastebasket:

To launch manually :arrow_forward:

> ⚠️ Beta version. Test your synchronizations with the **Simuler** (Simulate) button before running a real copy.

> ℹ️ The interface is currently available in French only.

## Features

- **Synchronization management**: add, edit and delete source → destination pairs from the interface.
- **Simulation and manual run**: each synchronization can be simulated (nothing is copied) or run immediately.
- **Folder access**: an icon next to each source and destination opens the folder in Windows Explorer.
- **Per-synchronization scheduling**, translated into Windows Task Scheduler tasks:
  - Manual, Once, Interval (minutes or hours), Daily, Weekly (days of your choice);
  - catch-up of missed runs (PC off or asleep);
  - silent run or with a window;
  - no password stored.
- **Logging** shared by the interface and the engine, with level, origin, session and event.
- **Log viewer**: color-coded current log, archives sorted by year, month and day, export to TXT or HTML.
- **Validated configuration**: `config.json` is checked when loaded and before each save.

<p align="center">
  <img src="docs/capture-journaux.png" alt="Logs window: successes in green, errors in red, color-coded sessions" width="720">
</p>

## How it works

SyncICloud is made of two programs, which must stay in the same folder:

| Program | Role |
|---|---|
| `SyncICloud.Interface.exe` | Management interface: creation, scheduling, manual runs, log viewing. |
| `SyncICloud.exe` | Robocopy-based synchronization engine. It is started by the interface or by Windows Task Scheduler, without a window. |

Settings are saved in `config.json`, next to the programs. Logs are written to the `logs` subfolder.

## Installation

1. Download the latest version from the [Releases](https://github.com/MasterDig/SyncICloud/releases) page.
2. Extract it to a folder you can write to (avoid `C:\Program Files`).
3. Run `SyncICloud.Interface.exe`.

On first launch, an empty `config.json` is created in simulation mode.

## Usage

1. Add a synchronization: a title, a source folder and a destination folder. Both folders must already exist.
2. Choose its schedule, or leave it on "Manuelle" (Manual).
3. Click **Enregistrer** (Save): `config.json` is saved and the Windows tasks are created or updated.
4. Use **Simuler** (Simulate) to see what would be copied, then **Lancer manuellement** (Run manually) to actually copy.
5. Check the result in **Journaux** (Logs).

<p align="center">
  <img src="docs/capture-edition.png" alt="Synchronization editing window with its schedule settings" width="480">
</p>

### Good to know

- Scheduled tasks run under your Windows session: they only run while you are signed in.
- A successful Robocopy run confirms that the files have reached the destination folder. If that folder is synced with an online service (iCloud Drive, OneDrive…), uploading to the cloud then depends on that service's app.
- For a NAS, an external drive or a network share, the destination must be reachable when the run starts: device powered on, drive plugged in, share connected.
- Windows tasks point to the software's location. **Before moving the folder**, set scheduled synchronizations back to "Manuelle" (Manual) and click **Enregistrer** (Save), then set them up again in the new location.

### Uninstalling

Set synchronizations back to "Manuelle" (Manual) or delete them, click **Enregistrer** (Save) to remove the Windows tasks, then delete the software folder.

## Command-line engine usage

Without arguments, `SyncICloud.exe` processes every synchronization in `config.json`.

| Argument | Effect |
|---|---|
| `--config <path>` | Configuration file to use |
| `--dossier <id>` | Process a single synchronization |
| `--simuler` | Forced simulation (Robocopy `/L`), manual run |
| `--manuel` | Real copy, manual run |
| `--planifie` | Run by Windows Task Scheduler |
| `--avec-fenetre` | Show a window during the run |

Exit codes: `0` = success, `1` = failure, `2` = synchronization already running (run skipped).

## Building from source

Requirements: Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/MasterDig/SyncICloud.git
cd SyncICloud
dotnet build SyncICloud.slnx -c Release
```

### Code layout

| Project | Content |
|---|---|
| `SyncICloud.Interface` | WPF interface |
| `SyncICloud` | Robocopy engine |
| `SyncICloud.Core` | Shared models, configuration and logging |
| `SyncICloud.Planification.Windows` | Windows Task Scheduler integration |
| `SyncICloud.Verifications` | Automated checks program |

Technical documentation (in French): [PLANIFICATION.md](PLANIFICATION.md) and [JOURNALISATION.md](JOURNALISATION.md).

## Roadmap

- "Paramètres" (Settings) page in the interface
- Light and dark themes
- Log export for monitoring
- Single-file executable release
- Executable code signing

The full version history is in [History.txt](History.txt) (in French).

## License

SyncICloud is free software, released under the [GNU GPL v3](LICENSE) license.

You are free to use, study, modify and redistribute it. Any modified version, or any software that reuses its code, must in turn be distributed under the GPL v3, with its source code: what is shared stays shared.

Copyright © 2026 MasterDig

---

*EchoJu Soft*
