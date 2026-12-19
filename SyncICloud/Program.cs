using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using SyncICloud.Core;

// Le fichier de configuration accompagne l'exécutable.
string cheminConfig = Path.Combine(AppContext.BaseDirectory, "config.json");
Guid? identifiant = null;
bool planifie = false;
bool avecFenetre = false;
bool? simulationForcee = null;
string mode = "PLANIFICATION";
StreamWriter? journalExecution = null;
FileStream? verrou = null;
string repertoireJournal = AppContext.BaseDirectory;
TextWriter sortieOrigine = Console.Out;
TextWriter erreurOrigine = Console.Error;
JournalApplication? journalCommun = null;

try
{
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--config" when i + 1 < args.Length:
                cheminConfig = Path.GetFullPath(args[++i]); break;
            case "--dossier" when i + 1 < args.Length:
                identifiant = Guid.Parse(args[++i]); break;
            case "--planifie": planifie = true; break;
            case "--avec-fenetre": avecFenetre = true; break;
            case "--simuler":
            case "--manuel":
                if (simulationForcee is not null) throw new InvalidDataException("Choisis un seul mode d'exécution.");
                simulationForcee = args[i] == "--simuler";
                mode = simulationForcee.Value ? "SIMULATION" : "SYNCHRONISATION MANUELLE";
                break;
            default: throw new InvalidDataException("Argument inconnu ou incomplet : " + args[i]);
        }
    }
    if (simulationForcee is not null && (planifie || identifiant is null))
        throw new InvalidDataException("Un lancement manuel exige un identifiant et ne peut pas être planifié.");
    if (avecFenetre)
    {
        ExecutionConsole.Ouvrir();
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
    }
    repertoireJournal = Path.Combine(Path.GetDirectoryName(cheminConfig)!, "logs");
    Directory.CreateDirectory(repertoireJournal);
    journalExecution = new StreamWriter(Path.Combine(repertoireJournal,
        $"execution_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_{Guid.NewGuid():N}.log")) { AutoFlush = true };
    Console.SetOut(new JournalConsole(Console.Out, journalExecution));
    Console.SetError(new JournalConsole(Console.Error, journalExecution));
    journalCommun = new JournalApplication(cheminConfig, "Moteur");
    journalCommun.Ecrire("MOTEUR_DEBUT", $"Moteur lancé ; synchro={identifiant?.ToString() ?? "toutes"} ; mode={mode} ; planifiée={planifie}.");
    Console.WriteLine($"Configuration : {cheminConfig}");
    if (identifiant is not null || planifie)
    {
        if (identifiant is null) throw new InvalidDataException("Identifiant requis pour le cron.");
        try
        {
            verrou = new FileStream(Path.Combine(repertoireJournal, $"{identifiant:D}.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException erreur) when (erreur.HResult == unchecked((int)0x80070020))
        {
            Console.WriteLine("Synchronisation déjà en cours : déclenchement ignoré.");
            journalCommun.Ecrire("EXECUTION_IGNOREE", $"Synchro={identifiant} ; mode={mode} : déjà en cours.");
            Environment.ExitCode = simulationForcee is null ? 0 : 2;
            return;
        }
    }
    string json = File.ReadAllText(cheminConfig);

    Configuration configuration = LecteurConfiguration.Lire(json);
    bool simulation = simulationForcee ?? configuration.Simulation;
    if (simulationForcee is null) mode = simulation ? "SIMULATION" : "SYNCHRONISATION PLANIFIÉE";

    if (configuration.Dossiers is null || configuration.Dossiers.Count == 0)
        throw new InvalidDataException("Aucun dossier n'est configuré.");

    Console.WriteLine("Mode " + mode);

    bool toutEstOk = true;
    var selection = SelectionSynchronisation.Selectionner(configuration, identifiant, planifie);
    if (selection.Count == 0)
        journalCommun.Ecrire("EXECUTION_IGNOREE", $"Synchro={identifiant} : planification manuelle ou désactivée.");

    foreach (var dossier in selection)
    {
        if (dossier is null)
        {
            Console.WriteLine("Erreur : une entrée de configuration est vide.");
            toutEstOk = false;
            continue;
        }

        bool resultat = Synchroniser(dossier, simulation, repertoireJournal, avecFenetre, journalCommun, mode);

        if (!resultat)
            toutEstOk = false;
    }

    Console.WriteLine();
    Console.WriteLine(toutEstOk
        ? "Tous les traitements sont terminés sans erreur."
        : "Au moins un traitement a rencontré une erreur.");

    Environment.ExitCode = toutEstOk ? 0 : 1;
    journalCommun.Ecrire("MOTEUR_FIN", $"Moteur terminé ; mode={mode} ; {selection.Count} synchro(s) traitée(s) ; code={Environment.ExitCode}.", toutEstOk ? "INFO" : "ERREUR");
}
catch (Exception erreur)
{
    Console.Error.WriteLine($"Erreur : {erreur.Message}");
    Environment.ExitCode = 1;
    try
    {
        journalCommun ??= new JournalApplication(cheminConfig, "Moteur");
        journalCommun.Ecrire("MOTEUR_ERREUR", $"Synchro={identifiant?.ToString() ?? "toutes"} ; mode={mode} : {erreur.Message}", "ERREUR");
    }
    catch (Exception erreurJournal)
    { Console.Error.WriteLine("Journal commun indisponible : " + erreurJournal.Message); }
}
finally
{
    verrou?.Dispose();
    Console.Out.Flush();
    Console.Error.Flush();
    Console.SetOut(sortieOrigine);
    Console.SetError(erreurOrigine);
    journalExecution?.Dispose();
    if (avecFenetre) ExecutionConsole.Fermer();
}

// Fonction commune de copie
static bool Synchroniser(DossierConfiguration dossier, bool simulation, string repertoireLogs, bool avecFenetre,
    JournalApplication journal, string mode)
{
    string titre = string.IsNullOrWhiteSpace(dossier.Titre)
        ? Path.GetFileName(dossier.Source.TrimEnd('\\', '/'))
        : dossier.Titre;

    Console.WriteLine();
    Console.WriteLine($"=== {titre} ===");

    if (!string.IsNullOrWhiteSpace(dossier.Commentaire))
        Console.WriteLine(dossier.Commentaire);

    Console.WriteLine($"Source      : {dossier.Source}");
    Console.WriteLine($"Destination : {dossier.Destination}");

    try
    {
        journal.Ecrire("SYNCHRONISATION_DEBUT", $"Synchro={dossier.Id} ; titre={titre} ; mode={mode}.");
        if (string.IsNullOrWhiteSpace(dossier.Source)
            || string.IsNullOrWhiteSpace(dossier.Destination))
        {
            throw new InvalidDataException("Source ou destination non renseignée.");
        }

        if (!Path.IsPathFullyQualified(dossier.Source)
            || !Path.IsPathFullyQualified(dossier.Destination))
        {
            throw new InvalidDataException("Les chemins doivent être absolus.");
        }

        if (!Directory.Exists(dossier.Source))
        {
            throw new DirectoryNotFoundException($"Source introuvable : {dossier.Source}");
        }

        if (!Directory.Exists(dossier.Destination))
        {
            throw new DirectoryNotFoundException($"Destination introuvable : {dossier.Destination}");
        }

        Directory.CreateDirectory(repertoireLogs);

        string nomDossier = Path.GetFileName(
            dossier.Source.TrimEnd('\\', '/'));

        string cheminLog = Path.Combine(
            repertoireLogs,
            $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_{dossier.Id:N}_{nomDossier}.log");

        Console.WriteLine($"Journal : {cheminLog}");

        var commande = new ProcessStartInfo
        {
            FileName = "robocopy",
            UseShellExecute = false,
            CreateNoWindow = !avecFenetre
        };

        commande.ArgumentList.Add(dossier.Source);
        commande.ArgumentList.Add(dossier.Destination);
        commande.ArgumentList.Add("/E");

        if (simulation)
            commande.ArgumentList.Add("/L");

        commande.ArgumentList.Add("/R:1");
        commande.ArgumentList.Add("/W:1");
        
        commande.ArgumentList.Add($"/UNILOG:{cheminLog}");
        commande.ArgumentList.Add("/TEE");
        commande.ArgumentList.Add("/NP");

        using Process processus = Process.Start(commande)
            ?? throw new InvalidOperationException(
                "Impossible de lancer Robocopy.");

        processus.WaitForExit();

        int code = processus.ExitCode;
        Console.WriteLine($"Code de retour Robocopy : {code}");

        string niveau = ResultatRobocopy.Niveau(code);
        string evenement = niveau == "ERREUR" ? "SYNCHRONISATION_ERREUR"
            : niveau == "AVERTISSEMENT" ? "SYNCHRONISATION_AVERTISSEMENT" : "SYNCHRONISATION_OK";
        journal.Ecrire(evenement, $"Synchro={dossier.Id} ; titre={titre} ; mode={mode}"
            + $" ; code Robocopy={code} ; détails={cheminLog}.", niveau);
        return ResultatRobocopy.Reussi(code);
    }
    catch (Exception erreur)
    {
        Console.WriteLine($"Erreur : {erreur.Message}");
        // Si le journal lui-même est inaccessible, remonter jusqu'au traitement global.
        journal.Ecrire("SYNCHRONISATION_ERREUR", $"Synchro={dossier.Id} ; titre={titre} ; mode={mode} : {erreur.Message}", "ERREUR");
        return false;
    }
}


