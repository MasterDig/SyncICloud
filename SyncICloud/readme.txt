SyncICloud - V0.2.1_beta
======================

DESCRIPTION
Application Windows en C# / .NET 10 utilisant Robocopy pour effectuer
des copies unidirectionnelles entre dossiers locaux.
Utilisation initiale : Bureau vers le dossier local iCloud Drive.
L'application iCloud pour Windows assure ensuite le transfert vers le cloud.
Un traitement Robocopy réussi ne confirme pas la fin de ce transfert.

Le logiciel se compose de deux programmes :
- SyncICloud.Interface.exe : interface de gestion (création, modification,
  planification, lancement manuel, consultation des journaux).
- SyncICloud.exe : moteur de synchronisation, lancé par l'interface ou par
  le Planificateur de tâches Windows. Il fonctionne sans fenêtre.

VERSIONNEMENT
Version publique actuelle : V0.2.1_beta
Le nom de version du logiciel ne comporte pas de date.
Versions techniques Windows : 0.2.1.0
Version .NET : 0.2.1-beta
Chaque nouvelle version sera ajoutée en tête de l'historique ci-dessous.
Les anciennes entrées seront conservées.

HISTORIQUE DES VERSIONS
----------------------

V0.2.1_beta - Ouverture des dossiers depuis la liste

- Icône de dossier devant chaque source et chaque destination : un clic
  ouvre le dossier dans l'Explorateur Windows.
- Message dans la barre d'état si le dossier est introuvable ou
  inaccessible, sans bloquer la fenêtre (NAS éteint par exemple).
- Colonnes Source et Destination élargies.

V0.2_beta - Interface de pilotage, planification et journalisation

Interface
- Interface Windows de création, modification et suppression des
  synchronisations, enregistrées dans config.json.
- Boutons « Simuler » et « Lancer manuellement » sur chaque synchronisation :
  le moteur traite uniquement la ligne choisie.
- Fenêtre « Journaux » : journal courant, archives classées par année,
  mois et jour, export TXT ou HTML.
- Fermeture refusée pendant une exécution ou un enregistrement ;
  confirmation demandée si des modifications ne sont pas enregistrées.

Planification
- Planification indépendante pour chaque synchronisation :
  Manuelle, Une fois, Intervalle (minutes ou heures), Quotidienne,
  Hebdomadaire (jours au choix).
- Traduction en tâches du Planificateur de tâches Windows au clic sur
  « Enregistrer », dans le dossier \EchoJu Soft\SyncICloud\.
  En cas d'erreur, les tâches précédentes sont restaurées.
- Les tâches s'exécutent avec la session de l'utilisateur, sans mot de
  passe enregistré : elles ne tournent que lorsque l'utilisateur est connecté.
- Option de rattrapage : lancer dès que possible une exécution manquée
  (PC éteint ou en veille à l'heure prévue).
- Une synchronisation déjà en cours n'est jamais lancée deux fois :
  le nouveau déclenchement est ignoré et journalisé.
- Une tâche restée dans Windows ne copie plus rien si la synchronisation
  a été désactivée ou repassée en « Manuelle » dans config.json.
- Affichage au choix pendant l'exécution : silencieux ou avec fenêtre.

Moteur
- Chaque synchronisation possède un identifiant unique (champ id).
- Nouveaux arguments :
    --config <chemin>   fichier de configuration à utiliser
    --dossier <id>      traiter une seule synchronisation
    --simuler           simulation forcée (Robocopy /L), lancement manuel
    --manuel            copie réelle, lancement manuel
    --planifie          lancement par le Planificateur de tâches Windows
    --avec-fenetre      afficher une fenêtre pendant l'exécution
- Sans argument, le moteur traite toutes les synchronisations de
  config.json, comme en V0.1_beta.
- Codes Robocopy 4 à 7 signalés comme avertissements (toujours non
  bloquants), codes à partir de 8 comme erreurs.
- Code de sortie 2 lors d'un lancement manuel ignoré car la même
  synchronisation est déjà en cours.

Configuration
- Contrôle complet de config.json au chargement et avant chaque
  enregistrement : champs obligatoires, champs en double, chemins
  valides, identifiants uniques, planification cohérente.
- Le paramètre simulation est désormais obligatoire.
- Les fichiers config.json de la V0.1_beta restent acceptés : identifiant
  et planification « Manuelle » sont ajoutés au premier enregistrement.

Journalisation
- Journal global commun à l'interface et au moteur : logs\application.log.
  Chaque ligne indique la date, le niveau, l'origine (Interface ou Moteur),
  la session et l'événement.
- Les erreurs de configuration et de validation sont désormais journalisées.
- Conservation de 2 jours dans le journal courant, puis archivage
  automatique par journée dans logs\archives.
- Journaux Robocopy détaillés et journal de chaque exécution du moteur
  conservés dans logs.

Organisation du code
- Logique commune regroupée dans SyncICloud.Core et planification Windows
  dans SyncICloud.Planification.Windows.

V0.1_beta - Première version fonctionnelle

- Moteur de copie unidirectionnelle utilisant Robocopy.
- Traitement successif de plusieurs couples source/destination.
- Copie récursive, y compris les sous-dossiers vides (/E).
- Conservation des fichiers sources et des fichiers supplémentaires
  présents uniquement en destination : aucune option de suppression.
- La source fait référence : un fichier différent en destination peut
  être remplacé, même si sa date est plus récente que celle de la source.
- Les fichiers considérés identiques par Robocopy sont ignorés.
- Configuration externe dans config.json : titre, commentaire,
  source et destination pour chaque couple de dossiers.
- Option globale simulation : true active /L ; false effectue la copie.
- Vérification des chemins absolus et de l'existence des deux dossiers.
- Exécution silencieuse de l'application et de Robocopy.
- Journaux Robocopy Unicode dans logs, un par dossier et par exécution,
  avec date et heure dans le nom du journal.
- Une nouvelle tentative après une seconde en cas d'échec de copie.
- Codes Robocopy inférieurs à 8 traités comme non bloquants ;
  les codes à partir de 8 signalent un échec.
- Code de sortie global : 0 si tous les traitements réussissent,
  1 si un traitement ou le chargement de la configuration échoue.
- Publication autonome Windows x64 avec ses dépendances.

UTILISATION
-----------
Conserver tous les fichiers ensemble dans un même dossier, où
l'utilisateur a le droit d'écrire (éviter C:\Program Files).
Lancer SyncICloud.Interface.exe.
Au premier lancement, un config.json vide est créé en mode simulation.
Les dossiers source et destination doivent déjà exister.
Ajouter ou modifier les synchronisations dans l'interface, puis cliquer
sur « Enregistrer » pour sauvegarder config.json et appliquer les
planifications dans Windows.
« Simuler » montre ce qui serait copié sans rien copier ;
« Lancer manuellement » effectue la copie.
Consulter le résultat dans « Journaux », ou les fichiers du dossier logs.
Les tâches Windows pointent vers l'emplacement du dossier. Avant de le
déplacer, repasser les synchronisations planifiées en « Manuelle » et
cliquer sur « Enregistrer » ; sinon les anciennes tâches resteront dans
Windows et échoueront. Reconfigurer ensuite les planifications au nouvel
endroit.

DESINSTALLATION
---------------
Repasser les synchronisations en « Manuelle » (ou les supprimer), cliquer
sur « Enregistrer » pour retirer les tâches Windows, puis supprimer le
dossier du logiciel.

LIMITES ET TRAVAUX PREVUS (NON IMPLEMENTES EN V0.2.1_beta)
------------------------------------------------------
- Page « Paramètres » de l'interface.
- Thèmes de l'interface : clair / sombre, configurables dans les paramètres.
- Export des journaux pour de la supervision.
- Publication en fichier exécutable unique.
- Documentation pédagogique approfondie du code et revue des notions C#.
- Signature de l'exécutable à étudier pour une diffusion future.

Les horodatages des journaux restent présents : ils servent au diagnostic
et ne font pas partie du numéro de version du logiciel.
