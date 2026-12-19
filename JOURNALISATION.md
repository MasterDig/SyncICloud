# Journalisation commune — V0.2_beta

L'interface et le moteur utilisent `logs/application.log` à côté du JSON utilisé.
Pour un lancement habituel avec `dotnet run`, ce fichier se trouve dans
`SyncICloud.Interface/bin/Debug/net10.0-windows/logs/application.log`.
Les anciennes lignes sont conservées. Le détail Robocopy et les journaux d'exécution
du moteur restent dans leurs fichiers distincts.

Chaque nouvelle ligne contient une date avec fuseau, un niveau (`INFO`,
`AVERTISSEMENT`, `ERREUR`), une origine (`Interface`, `Moteur`), un identifiant de
session ou d'exécution et un événement. Les messages occupent une seule ligne.
Un seul processus peut écrire à la fois ; un verrou temporaire provoque un réessai
pendant au plus environ deux secondes, puis une erreur visible.

## Événements

- `DEMARRAGE_DEBUT`, `DEMARRAGE_OK`, `DEMARRAGE_ERREUR` : ouverture de l'application.
- `PARAMETRES_OK` : les paramètres actuellement disponibles sont lisibles et valides.
  Le réglage connu est `simulation`. Aucun succès n'est inventé pour les futurs réglages.
- `SYNCHRONISATIONS_OK` : liste chargée et structure validée, avec son nombre d'entrées.
- `CONFIGURATION_ERREUR` : JSON corrompu ou incohérent ; l'interface interdit alors
  l'ajout et l'enregistrement pour ne pas écraser le fichier problématique.
- `ENREGISTREMENT_OK` : une ligne après chaque écriture effective du JSON,
  sans détailler les changements. `ENREGISTREMENT_ERREUR` signale son échec.
- `PLANIFICATIONS_OK`, `PLANIFICATIONS_ERREUR` : résultat de l'application Windows,
  distingué de la sauvegarde du JSON.
- `MOTEUR_DEBUT`, `MOTEUR_FIN`, `MOTEUR_ERREUR` : cycle de vie du moteur.
- `SYNCHRONISATION_DEBUT`, `SYNCHRONISATION_OK`, `SYNCHRONISATION_AVERTISSEMENT`,
  `SYNCHRONISATION_ERREUR` : GUID, titre, mode simulation/copie et résultat du traitement.
  Après Robocopy, la ligne indique son code et le chemin du journal détaillé.
- `EXECUTION_IGNOREE` : traitement déjà en cours, manuel ou désactivé ; aucun faux
  résultat de copie réussie n'est enregistré pour une tâche ignorée.

Les boutons de ligne utilisent les libellés **SIMULATION** et **SYNCHRONISATION MANUELLE**
au début, au résultat et en cas d'erreur. Une simulation force `/L`, même si le JSON
prévoit une copie ; un lancement manuel force le traitement sans `/L`, même si le
réglage global `simulation` vaut `true`. Les tâches planifiées gardent ce réglage global.

`LanceurSynchronisation` prépare un JSON temporaire contenant la ligne affichée et
appelle notre moteur avec `--dossier GUID --simuler` ou `--dossier GUID --manuel`.
Ce fichier se trouve à côté du JSON habituel pour conserver le même journal et le
même verrou par synchro. Il est retiré à la fin. Le JSON habituel et le cron ne sont
pas enregistrés ou modifiés par ces boutons ; les modifications non enregistrées
peuvent donc être essayées telles qu'elles sont affichées.

L'interface attend le moteur avec `await`, bloque les actions sur les synchros pendant
le traitement et garde Journaux accessible. Une fermeture est différée jusqu'à la fin.
Le moteur refuse aussi les lancements simultanés d'un même GUID, y compris lorsqu'une
tâche Windows est déjà en cours. Le code moteur `2` signifie alors « lancement ignoré »
pour les boutons ; le journal l'explicite. Le code `1` indique un échec et le code `0`
un traitement terminé. Ces codes du moteur sont distincts du code détaillé Robocopy.

Les codes Robocopy 0 à 7 ne sont pas des échecs de copie. Les codes 4 à 7 sont
signalés comme avertissements pour les différences détectées ; les codes 8 et plus
signalent une erreur. Le code 1 peut donc être un succès, et non une erreur.
[Référence Microsoft](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/robocopy)

Une tâche que Windows n'arrive pas à lancer ne peut pas écrire depuis le moteur.
Une interruption brutale peut laisser un événement de début sans événement de fin.
L'historique Windows reste utile pour ces situations ; le journal commun enregistre
les traitements dont le processus a effectivement démarré.

## Validation du JSON

`LecteurConfiguration` est partagé entre l'interface et le moteur. Il refuse un
JSON mal formé, une racine non objet, un paramètre `simulation` absent ou non booléen,
une liste `dossiers` absente ou non tableau, les objets nuls, les champs dupliqués
(même avec une casse différente), les types erronés, les GUID vides ou répétés,
les chemins relatifs ou contenant des caractères interdits, les fréquences inconnues,
les dates/heures invalides, les répétitions hors limites et les jours incohérents.

Une liste vide est valide. Les anciens JSON sans GUID ni cron reçoivent les valeurs
compatibles existantes. Titre et commentaire peuvent être omis, mais doivent être
des textes s'ils sont présents. Les propriétés supplémentaires restent conservées.
Une planification présente doit indiquer sa fréquence et les champs nécessaires
à celle-ci. Un cron hebdomadaire doit sélectionner au moins un jour.

La validité de la configuration n'implique pas que chaque dossier soit accessible
à cet instant : un disque externe ou un partage réseau peut être indisponible.
Le moteur vérifie cette accessibilité et journalise l'échec au moment de l'exécution.
Le fichier invalide est conservé pour correction ; il n'est pas réparé automatiquement.

## Organisation C# et essais

### Archivage du journal commun

`JournalApplication` conserve par défaut deux jours calendaires (aujourd'hui et
hier) dans `logs/application.log`. À la première écriture de chaque journée pour
une instance, les lignes plus anciennes sont transférées dans `logs/archives`.
L'interface et le moteur utilisent le même mécanisme et le même verrou d'écriture.
Il ne s'agit pas d'une minuterie : sans nouvelle écriture, le fichier reste tel quel.

Le constructeur accepte `joursConservation`, positif, avec
`JoursConservationParDefaut = 2`. Ce point permettra de brancher les futurs
paramètres ; aucune propriété du JSON n'est ajoutée pour le moment.

Les archives UTF-8 sont regroupées dans un seul fichier par date,
`application_AAAA-MM-JJ.log`. `ArchivesJournal` fusionne aussi les anciennes parties
à l'ouverture de la liste, sous un verrou partagé entre processus. Le fichier
quotidien est remplacé via un fichier temporaire avant le retrait des anciennes
parties. Les écritures suivantes complètent ce même fichier. Une reprise ne
duplique pas les entrées identiques déjà présentes (maximum d'occurrences par source).
Elles sont sauvegardées avant de réduire le journal courant ; une reprise reconnaît
une archive identique. Les lignes sans horodatage reconnu restent dans le courant.
Les archives ne sont ni purgées ni compressées. Les journaux détaillés du moteur et
de Robocopy restent inchangés. Le bouton « Voir les archives… » ouvre une liste par
date décroissante dans une arborescence année / mois / journée. Les années et les
mois se plient et se déplient par leur bouton ou leur flèche, et sont initialement
pliés. Les années utilisent un rose foncé, les mois un rose intermédiaire, les
journées un rose clair. Chaque journée se plie et se déplie pour afficher directement
son archive en lecture seule sur fond blanc, avec les couleurs du journal courant.
Le contenu est chargé au dépliage et dispose de barres de défilement. Le formateur
`AffichageJournal` est partagé avec le journal courant. Une journée correspond à une seule archive.
Deux boutons « Exporter en TXT » et « Exporter en HTML » exportent la journée,
le mois ou l'année sélectionnés, via « Enregistrer sous ». Sans sélection,
ils sont désactivés. Les journées sont réunies par ordre chronologique.
Le TXT UTF-8 conserve les textes et les sessions complètes. Le HTML autonome
conserve les marqueurs verts et rouges, les sessions abrégées sur six caractères
avec leur couleur hexadécimale, et échappe le contenu du journal. L'export ne
modifie pas les archives sources ; l'annulation de la boîte de dialogue n'écrit rien.

`--visionnage-archives` vérifie les fenêtres WPF sur des fichiers temporaires :
dossiers vide/absent, tri, parties, exclusion des fichiers temporaires, couleurs,
lecture seule et boutons désactivés.

`--archivage-journal` vérifie sur des fichiers temporaires la conservation, les
accents, la durée configurable, la reprise, les écritures concurrentes et la
préservation du journal si la création des archives échoue.

`JournalApplication` centralise l'écriture et le format. `LecteurConfiguration`
sépare la lecture syntaxique et la validation métier. `ResultatRobocopy` interprète
les codes sans dépendre de WPF. Ces trois classes appartiennent à `SyncICloud.Core`.

`SyncICloud.Verifications` propose `--journalisation DOSSIER_TEST CHEMIN_MOTEUR_DLL`
pour les fichiers corrompus, écritures concurrentes et traitements en simulation.
`--interface-journal` teste un démarrage et un enregistrement réels ; cette option
exige une compilation dans `.verification-v02`, crée sa propre configuration et
referme l'interface automatiquement. Les essais n'utilisent pas les données personnelles.
