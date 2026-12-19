using System.Diagnostics;
using System.IO;
using System.Text.Json;
using SyncICloud.Core;
using SyncICloud.Interface;

internal static class VerificationExecutionManuelle
{
    public static async Task ExecuterAsync(string racine, string moteur)
    {
        Directory.CreateDirectory(racine);
        int nombre = 0;
        void Verifier(bool condition, string message)
        { if (!condition) throw new Exception(message); nombre++; }
        string config = Path.Combine(racine, "config.json");
        var dossier = new DossierConfiguration { Titre = "Test simulation puis manuel",
            Source = Path.Combine(racine, "source"), Destination = Path.Combine(racine, "destination"),
            Planification = new() { Frequence = "Manuelle", Active = false } };
        var autre = new DossierConfiguration { Titre = "Ne pas lancer", Source = Path.Combine(racine, "autre-source"),
            Destination = Path.Combine(racine, "autre-destination") };
        foreach (string chemin in new[] { dossier.Source, dossier.Destination, autre.Source, autre.Destination })
            Directory.CreateDirectory(chemin);
        File.WriteAllText(Path.Combine(dossier.Source, "exemple.txt"), "Contenu EchoJu à vérifier");
        File.WriteAllText(Path.Combine(autre.Source, "autre.txt"), "Ne doit pas être copié");
        var configuration = new Configuration { Simulation = false, Dossiers = new() { dossier, autre } };
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        string initial = JsonSerializer.Serialize(configuration, options);
        File.WriteAllText(config, initial);
        Verifier(await LanceurSynchronisation.ExecuterAsync(configuration, dossier, true, config, moteur) == 0,
            "Bouton Simuler lance le moteur");
        Verifier(!Directory.EnumerateFileSystemEntries(dossier.Destination).Any(), "Simulation forcée malgré simulation=false");
        string journal = Path.Combine(racine, "logs", "application.log");
        var lignes = File.ReadAllLines(journal);
        Verifier(lignes.Any(l => l.Contains("[SYNCHRONISATION_DEBUT]") && l.Contains("mode=SIMULATION")), "Début de simulation explicite");
        Verifier(lignes.Any(l => l.Contains("[SYNCHRONISATION_OK]") && l.Contains("mode=SIMULATION")), "Résultat de simulation explicite");
        Verifier(File.ReadAllText(config) == initial, "JSON personnel inchangé après simulation");
        Verifier(!Directory.GetFiles(racine, "config.execution.*.json").Any(), "Configuration temporaire retirée après simulation");
        configuration.Simulation = true;
        Verifier(await LanceurSynchronisation.ExecuterAsync(configuration, dossier, false, config, moteur) == 0,
            "Bouton Lancer fonctionne avec cron manuel désactivé");
        Verifier(File.ReadAllText(Path.Combine(dossier.Destination, "exemple.txt")) == "Contenu EchoJu à vérifier",
            "Synchronisation manuelle forcée malgré simulation=true");
        Verifier(!Directory.EnumerateFileSystemEntries(autre.Destination).Any(), "Seule la ligne choisie est exécutée");
        lignes = File.ReadAllLines(journal);
        Verifier(lignes.Any(l => l.Contains("[SYNCHRONISATION_DEBUT]") && l.Contains("mode=SYNCHRONISATION MANUELLE")), "Début manuel explicite");
        Verifier(lignes.Any(l => l.Contains("[SYNCHRONISATION_OK]") && l.Contains("mode=SYNCHRONISATION MANUELLE")), "Résultat manuel explicite");
        Verifier(!lignes.Any(l => l.Contains("COPIE RÉELLE") || l.Contains("COPIE REELLE")), "Libellé choisi par Ju respecté");
        Verifier(File.ReadAllText(config) == initial && configuration.Simulation, "Choix manuel ne change pas les réglages enregistrés ou en mémoire");
        Verifier(!Directory.GetFiles(racine, "config.execution.*.json").Any(), "Configuration temporaire retirée après copie");

        using (var verrou = new FileStream(Path.Combine(racine, "logs", $"{dossier.Id:D}.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Verifier(await LanceurSynchronisation.ExecuterAsync(configuration, dossier, false, config, moteur) == 2,
                "Manuel ignoré si la synchro est déjà en cours");
            Verifier(await LanceurSynchronisation.ExecuterAsync(configuration, dossier, true, config, moteur) == 2,
                "Simulation ignorée si la synchro est déjà en cours");
        }
        Verifier(File.ReadAllText(journal).Contains("[EXECUTION_IGNOREE]"), "Double lancement journalisé");
        Verifier(!Directory.GetFiles(racine, "config.execution.*.json").Any(), "Nettoyage après lancement ignoré");
        dossier.Source = Path.Combine(racine, "absente");
        Verifier(await LanceurSynchronisation.ExecuterAsync(configuration, dossier, true, config, moteur) == 1,
            "Échec moteur retourné à l'interface");
        Verifier(File.ReadAllLines(journal).Any(l => l.Contains("[SYNCHRONISATION_ERREUR]") && l.Contains("mode=SIMULATION")), "Mode présent dans une erreur de simulation");
        Verifier(!Directory.GetFiles(racine, "config.execution.*.json").Any(), "Nettoyage après échec");
        try { await LanceurSynchronisation.ExecuterAsync(configuration, dossier, false, config, moteur + ".absent"); throw new Exception("Moteur absent accepté"); }
        catch (FileNotFoundException) { nombre++; }
        // Options incompatibles : le moteur doit refuser avant toute copie.
        var commande = new ProcessStartInfo(moteur) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in new[] { "--config", config, "--dossier", dossier.Id.ToString(), "--simuler", "--manuel" })
            commande.ArgumentList.Add(arg);
        using (var processus = Process.Start(commande)!)
        {
            await processus.WaitForExitAsync(); Verifier(processus.ExitCode == 1, "Modes contradictoires refusés");
        }
        Verifier(File.ReadAllText(config) == initial, "Configuration conservée après tous les essais");
        Console.WriteLine($"{nombre} vérifications des boutons Simuler et Lancer réussies.");
    }
}
