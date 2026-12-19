# Cron Windows — V0.2_beta

Les réglages restent dans le JSON de l'interface. **Enregistrer** sauvegarde ce JSON
puis applique les tâches Windows. Ajouter, Modifier et Supprimer ne changent pas
les tâches tant que l'utilisateur n'a pas enregistré.

## Organisation C#

- `SyncICloud.Core` contient les modèles communs, les identifiants et `IPlanificateur`.
  Il cible `net10.0` et ne dépend ni de WPF, ni du Planificateur Windows.
- `SyncICloud.Planification.Windows` implémente ce contrat avec l'API COM native de
  Windows et des définitions XML. Aucun paquet externe et aucun mot de passe stocké.
- `SyncICloud.Interface` utilise le contrat et affiche les erreurs d'application.
- `SyncICloud` reste notre moteur Robocopy. Les tâches l'appellent avec
  `--config "chemin absolu du JSON" --dossier IDENTIFIANT --planifie`.

Un futur module Linux ou macOS pourra implémenter `IPlanificateur` sans changer
les modèles. Le moteur de copie et l'interface WPF restent Windows à cette étape.

## Comportement

Chaque synchronisation a un GUID stable dans le JSON. Les anciens JSON reçoivent
leur identifiant en mémoire et le conservent à la prochaine sauvegarde. Les champs
JSON inconnus restent conservés. Modifier une fiche garde son identifiant ; Annuler
ne change pas l'objet original.

Les tâches se trouvent sous `EchoJu Soft\SyncICloud\<identifiant de configuration>`
dans la bibliothèque du Planificateur de tâches. Ce dernier identifiant dépend du
chemin du JSON et de l'utilisateur. Chaque tâche porte le GUID de sa synchronisation.
Les suppressions sont limitées aux tâches marquées comme appartenant à ce JSON.

- Manuelle : aucune tâche, une ancienne tâche correspondante est retirée.
- Une fois : déclencheur horaire unique.
- Intervalle : répétition à partir de la date et de l'heure choisies.
- Quotidienne et Hebdomadaire : déclencheurs calendrier natifs avec les jours choisis.
- Désactivation : la tâche existe mais est désactivée.
- Rattrapage : transmis à `StartWhenAvailable` ; Windows décide du délai de rattrapage.
- Chevauchement : `IgnoreNew`, complété par un verrou dans le moteur pour ce GUID.
- Silencieux : moteur sans console ; Avec fenêtre : console pendant l'exécution.
- Le réglage global `simulation` reste respecté : Robocopy utilise `/L` si activé.

Les tâches s'exécutent lorsque l'utilisateur a une session Windows ouverte, même
si l'interface est fermée. Elles ne réveillent pas le PC. Une session verrouillée
reste ouverte. L'accès à iCloud Drive dépend aussi du fonctionnement du client iCloud.
L'intervalle maximal accepté par Windows est de 31 jours : la fiche limite les
heures à 744. Les minutes restent limitées à 10000 comme dans la préparation.

Un cron inchangé ne réenregistre pas sa tâche. Les journaux du moteur et de Robocopy
sont écrits dans `logs` à côté du JSON utilisé. Aucun chemin de copie n'est inscrit
dans les arguments : le moteur relit le JSON à chaque lancement et cible un seul GUID.
Un GUID absent ou dupliqué bloque le lancement ; un cron devenu manuel ou désactivé
est ignoré par le moteur.

Les définitions sont validées avant la sauvegarde. Si Windows refuse l'application,
les tâches modifiées sont restaurées autant que possible et l'interface indique que
le JSON est enregistré mais que les tâches doivent être réappliquées. Cliquer sur
Enregistrer réessaie l'opération. L'enregistrement du JSON et l'application Windows
ne constituent pas une transaction atomique.

## Distribution et vérification

Le projet de l'interface construit et distribue aussi les fichiers du moteur :
`SyncICloud.exe`, `.dll`, `.deps.json`, `.runtimeconfig.json`. La configuration du moteur
n'est pas copiée sur celle de l'interface. Garder le dossier d'installation à son
emplacement après l'enregistrement ; après déplacement, enregistrer depuis le nouvel
emplacement et retirer les anciennes tâches associées à l'ancien emplacement.

`SyncICloud.Verifications` vérifie les modèles, les définitions et le ciblage. Son option
`--windows` crée des tâches isolées avec une configuration temporaire en simulation,
vérifie leur modification et leur lancement (y compris à l'heure prévue), puis retire
les tâches créées. Elle ne doit être utilisée qu'avec un dossier d'essai distinct.

Documentation de référence :
[schéma du Planificateur Windows](https://learn.microsoft.com/en-us/windows/win32/taskschd/task-scheduler-schema)
et [contexte de sécurité des tâches](https://learn.microsoft.com/en-us/windows/win32/taskschd/security-contexts-for-running-tasks).
