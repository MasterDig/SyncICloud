using System.Diagnostics;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Xml.Linq;
using SyncICloud.Core;
using SyncICloud.Planification.Windows;
using System.IO;

if (args.Length == 2 && args[0] == "--regrouper-archives")
{
    ArchivesJournal.Regrouper(Path.GetFullPath(args[1]));
    Console.WriteLine("Archives regroupées par journée.");
    return;
}

if (args.Length > 0 && args[0] == "--visionnage-archives")
{
    Exception? erreurArchives = null;
    var thread = new Thread(() =>
    {
        try { VerificationVisionnageArchives.Executer(); }
        catch (Exception erreur) { erreurArchives = erreur; }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start(); thread.Join();
    if (erreurArchives is not null) throw erreurArchives;
    return;
}

if (args.Length > 0 && args[0] == "--archivage-journal")
{
    VerificationArchivage.Executer();
    return;
}

if (args.Length > 0 && args[0] == "--boutons-interface")
{
    int codeBoutons = 1;
    var threadBoutons = new Thread(() =>
    {
        try { codeBoutons = VerificationBoutonsInterface.Executer(Path.GetFullPath(args[1])); }
        catch (Exception erreur) { Console.Error.WriteLine(erreur); }
    });
    threadBoutons.SetApartmentState(ApartmentState.STA);
    threadBoutons.Start(); threadBoutons.Join();
    Environment.ExitCode = codeBoutons;
    return;
}

if (args.Length > 0 && args[0] == "--execution-manuelle")
{
    await VerificationExecutionManuelle.ExecuterAsync(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
    return;
}

if (args.Length > 0 && args[0] == "--valider-json")
{
    foreach (string chemin in args.Skip(1))
    {
        var configurationLue = LecteurConfiguration.Lire(File.ReadAllText(chemin));
        Console.WriteLine($"Configuration conforme : {chemin} — {configurationLue.Dossiers!.Count} synchro(s).");
    }
    return;
}

if (args.Length > 0 && args[0] == "--interface-journal")
{
    int codeInterface = 1;
    var threadInterface = new Thread(() =>
    {
        try { codeInterface = VerificationInterfaceJournal.Executer(); }
        catch (Exception erreur) { Console.Error.WriteLine(erreur); }
    });
    threadInterface.SetApartmentState(ApartmentState.STA);
    threadInterface.Start(); threadInterface.Join();
    Environment.ExitCode = codeInterface;
    return;
}

if (args.Length > 0 && args[0] == "--journalisation")
{
    string racineJournal = Path.GetFullPath(args[1]);
    Directory.CreateDirectory(racineJournal);
    Environment.ExitCode = VerificationJournalisation.Executer(racineJournal, Path.GetFullPath(args[2]));
    return;
}

int nombre = 0;
void Verifier(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    nombre++;
}
void Rejeter(Action action, string message)
{
    try { action(); }
    catch (InvalidDataException) { nombre++; return; }
    throw new Exception(message);
}
string sid = WindowsIdentity.GetCurrent().User!.Value;
string racine = Path.GetFullPath(args.Length > 0 ? args[0] : ".verification-v02/tests-cron");
Directory.CreateDirectory(racine);
string config = Path.Combine(racine, "config.json");
string moteur = Path.GetFullPath(args.Length > 1 ? args[1]
    : ".verification-v02/artifacts/bin/SyncICloud.Interface/debug/SyncICloud.exe");
var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
void Ecrire(Configuration c) => File.WriteAllText(config, JsonSerializer.Serialize(c, options));
var ancien = JsonSerializer.Deserialize<Configuration>("{\"simulation\":true,\"futur\":42,\"dossiers\":[{\"extra\":123}]}", options)!;
Verifier(ancien.Dossiers![0]!.Id != Guid.Empty, "Identifiant attribué aux anciens JSON");
var relu = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(ancien, options), options)!;
Verifier(relu.Dossiers![0]!.Id == ancien.Dossiers[0]!.Id, "Identifiant stable après sauvegarde");
Verifier(relu.ProprietesSupplementaires!.ContainsKey("futur") && relu.Dossiers[0]!.ProprietesSupplementaires!.ContainsKey("extra"), "Champs JSON inconnus conservés");

var dossiers = new[] { "Une fois", "Intervalle", "Quotidienne", "Hebdomadaire" }
    .Select(f => new DossierConfiguration { Titre = "Test " + f, Planification = new() {
        Frequence = f, DateDebut = DateTime.Today.AddDays(14), Heure = "12:00", Active = true,
        JoursSemaine = new() { 1, 3, 5 }, TousLesJours = 2, ToutesLesSemaines = 2,
        RattraperExecution = true } }).ToArray();
XNamespace ns = DefinitionTacheWindows.Ns;
foreach (var d in dossiers)
{
    var xml = XDocument.Parse(DefinitionTacheWindows.Construire(d, config, moteur, sid));
    Verifier(xml.Descendants(ns + "Arguments").Single().Value.Contains(d.Id.ToString("D")), "Action ciblée " + d.Planification!.Frequence);
    Verifier(xml.Descendants(ns + "MultipleInstancesPolicy").Single().Value == "IgnoreNew", "Ignorer chevauchements");
    Verifier(xml.Descendants(ns + "StartWhenAvailable").Single().Value == "true", "Rattrapage");
    Verifier(xml.Descendants(ns + "LogonType").Single().Value == "InteractiveToken", "Session utilisateur");
}
var hebdoXml = XDocument.Parse(DefinitionTacheWindows.Construire(dossiers[3], config, moteur, sid));
string original = hebdoXml.ToString();
Verifier(DefinitionTacheWindows.Correspond(original, original), "Cron identique non réarmé");
hebdoXml.Descendants(ns + "CalendarTrigger").Single().Add(new XElement(ns + "Enabled", true));
Verifier(DefinitionTacheWindows.Correspond(hebdoXml.ToString(), original), "Valeurs Windows par défaut acceptées");
dossiers[3].Planification!.Heure = "13:00";
Verifier(!DefinitionTacheWindows.Correspond(original, DefinitionTacheWindows.Construire(dossiers[3], config, moteur, sid)), "Changement horaire détecté");
dossiers[3].Planification!.Heure = "12:00";
dossiers[3].Planification!.JoursSemaine = new() { 1, 3 };
Verifier(!DefinitionTacheWindows.Correspond(original, DefinitionTacheWindows.Construire(dossiers[3], config, moteur, sid)), "Jour décoché détecté");
dossiers[3].Planification!.JoursSemaine = new() { 1, 3, 5 };
Verifier(hebdoXml.Descendants(ns + "DaysOfWeek").Single().Elements().Select(e => e.Name.LocalName)
    .SequenceEqual(new[] { "Monday", "Wednesday", "Friday" }), "Jours Windows cochés");
var intervalle = dossiers[1].Planification!;
intervalle.UniteIntervalle = "Heures"; intervalle.Intervalle = 745;
Rejeter(() => DefinitionTacheWindows.Construire(dossiers[1], config, moteur, sid), "Intervalle au-delà de 31 jours rejeté");
intervalle.Intervalle = 744;
Verifier(XDocument.Parse(DefinitionTacheWindows.Construire(dossiers[1], config, moteur, sid))
    .Descendants(ns + "Interval").Single().Value == "P31D", "Limite 31 jours acceptée");
intervalle.UniteIntervalle = "Minutes"; intervalle.Intervalle = 15;
string repetitionXml = DefinitionTacheWindows.Construire(dossiers[1], config, moteur, sid);
intervalle.Frequence = "Une fois";
Verifier(!DefinitionTacheWindows.Correspond(repetitionXml, DefinitionTacheWindows.Construire(dossiers[1], config, moteur, sid)), "Passage intervalle vers une fois détecté");
intervalle.Frequence = "Intervalle";
var configuration = new Configuration { Simulation = true, Dossiers = dossiers.Cast<DossierConfiguration?>().ToList() };
Verifier(SelectionSynchronisation.Selectionner(configuration, dossiers[2].Id, true).Single().Id == dossiers[2].Id, "Une seule synchronisation ciblée");
Rejeter(() => SelectionSynchronisation.Selectionner(configuration, Guid.NewGuid(), true), "Identifiant absent rejeté");
Rejeter(() => SelectionSynchronisation.Selectionner(configuration, null, true), "Cron sans identifiant rejeté");
dossiers[0].Planification!.Active = false;
Verifier(SelectionSynchronisation.Selectionner(configuration, dossiers[0].Id, true).Count == 0, "Désactivation respectée par le moteur");
dossiers[0].Planification!.Active = true;
Verifier(DefinitionTacheWindows.DossierTaches(config, sid) != DefinitionTacheWindows.DossierTaches(config + ".autre", sid), "Configurations isolées");
var planificateur = new PlanificateurWindows();
Rejeter(() => planificateur.Valider(config, new[] { dossiers[0], dossiers[0] }, moteur), "Identifiants dupliqués rejetés");

if (args.Contains("--windows"))
{
    dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
    object? folderCom = null;
    string chemin = DefinitionTacheWindows.DossierTaches(config, sid);
    try
    {
        foreach (var d in dossiers)
        {
            d.Source = Path.Combine(racine, "source-" + d.Id.ToString("N"));
            d.Destination = Path.Combine(racine, "destination-" + d.Id.ToString("N"));
            Directory.CreateDirectory(d.Source); Directory.CreateDirectory(d.Destination);
            File.WriteAllText(Path.Combine(d.Source, "exemple.txt"), "Simulation EchoJu");
        }
        Ecrire(configuration);
        Verifier(planificateur.Appliquer(config, dossiers, moteur).Configurees == 4, "Quatre fréquences enregistrées dans Windows");
        service.Connect();
        folderCom = service.GetFolder(chemin);
        dynamic folder = folderCom;
        for (int i = 0; i < dossiers.Length; i++)
        {
            dynamic tache = folder.GetTask(dossiers[i].Id.ToString("D"));
            try { Verifier((bool)tache.Enabled, "Tâche Windows activée " + i); }
            finally { Marshal.ReleaseComObject(tache); }
        }
        var premier = dossiers[0];
        premier.Planification!.Active = false; Ecrire(configuration);
        planificateur.Appliquer(config, dossiers, moteur);
        dynamic disabled = folder.GetTask(premier.Id.ToString("D"));
        try { Verifier(!(bool)disabled.Enabled, "Désactivation réelle Windows"); }
        finally { Marshal.ReleaseComObject(disabled); }
        premier.Planification.Active = true;
        premier.Planification.Frequence = "Hebdomadaire";
        premier.Planification.JoursSemaine = new() { 2, 4 };
        premier.Planification.Affichage = "Avec fenêtre";
        Ecrire(configuration); planificateur.Appliquer(config, dossiers, moteur);
        dynamic modifiee = folder.GetTask(premier.Id.ToString("D"));
        try
        {
            var xml = XDocument.Parse((string)modifiee.Xml);
            Verifier(xml.Descendants(ns + "Tuesday").Any() && xml.Descendants(ns + "Thursday").Any(), "Modification réelle des jours");
            Verifier(xml.Descendants(ns + "Arguments").Single().Value.Contains("--avec-fenetre"), "Affichage transmis au moteur");
        }
        finally { Marshal.ReleaseComObject(modifiee); }
        premier.Planification.Affichage = "Silencieux";
        Ecrire(configuration); planificateur.Appliquer(config, dossiers, moteur);
        dynamic tacheTest = folder.GetTask(premier.Id.ToString("D"));
        try
        {
            DateTime avant = tacheTest.LastRunTime;
            object execution = tacheTest.Run(null); Marshal.ReleaseComObject(execution);
            var attente = Stopwatch.StartNew();
            bool fini = false;
            while (attente.Elapsed < TimeSpan.FromSeconds(40))
            {
                Thread.Sleep(250);
                if ((DateTime)tacheTest.LastRunTime > avant && (int)tacheTest.State != 4)
                { fini = true; break; }
            }
            Verifier(fini && (int)tacheTest.LastTaskResult == 0, "Moteur lancé par Windows, code retour zéro");
        }
        finally { Marshal.ReleaseComObject(tacheTest); }
        Verifier(dossiers.All(d => !Directory.EnumerateFileSystemEntries(d.Destination).Any()), "Simulation : aucune copie");
        var logs = Directory.GetFiles(Path.Combine(racine, "logs"), "*.log");
        Verifier(logs.Count(f => !Path.GetFileName(f).StartsWith("execution_")
            && Path.GetFileName(f) != "application.log") == 1, "Une seule synchronisation Robocopy exécutée");
        Verifier(logs.Any(f => Path.GetFileName(f).StartsWith("execution_") && File.ReadAllText(f).Contains("Mode SIMULATION")), "Journal du moteur conservé");
        // Cette fois on attend le déclencheur horaire, sans appeler Run().
        var prochain = DateTime.Now.AddMinutes(1);
        premier.Planification.Frequence = "Une fois";
        premier.Planification.DateDebut = prochain.Date;
        premier.Planification.Heure = prochain.ToString("HH:mm");
        premier.Planification.RattraperExecution = false;
        Ecrire(configuration); planificateur.Appliquer(config, dossiers, moteur);
        dynamic horaire = folder.GetTask(premier.Id.ToString("D"));
        try
        {
            DateTime avant = horaire.LastRunTime;
            Console.WriteLine("Attente du déclenchement horaire Windows…");
            var attente = Stopwatch.StartNew();
            bool fini = false;
            while (attente.Elapsed < TimeSpan.FromSeconds(75))
            {
                Thread.Sleep(250);
                if ((DateTime)horaire.LastRunTime > avant && (int)horaire.State != 4)
                { fini = true; break; }
            }
            Verifier(fini && (int)horaire.LastTaskResult == 0, "Déclenchement automatique à l'heure prévue");
            Verifier(dossiers.All(d => !Directory.EnumerateFileSystemEntries(d.Destination).Any()), "Déclenchement automatique en simulation sans copie");
        }
        finally { Marshal.ReleaseComObject(horaire); }
        premier.Planification.Frequence = "Manuelle";
        Ecrire(configuration);
        Verifier(planificateur.Appliquer(config, dossiers, moteur).Supprimees == 1, "Mode manuel retire la tâche Windows");
        Verifier(planificateur.Appliquer(config, Array.Empty<DossierConfiguration>(), moteur).Supprimees == 3, "Suppression des synchronisations retire les tâches");
    }
    finally
    {
        // Nettoyage limité aux tâches de la configuration de test créée ici.
        planificateur.Appliquer(config, Array.Empty<DossierConfiguration>(), moteur);
        if (folderCom is not null) Marshal.ReleaseComObject(folderCom);
        // Retire uniquement le sous-dossier vide de cet essai.
        dynamic parent = service.GetFolder(@"\EchoJu Soft\SyncICloud");
        try { parent.DeleteFolder(chemin.Split('\\').Last(), 0); }
        finally { Marshal.ReleaseComObject(parent); }
        Marshal.ReleaseComObject(service);
    }
}
Console.WriteLine($"{nombre} vérifications cron réussies.");
