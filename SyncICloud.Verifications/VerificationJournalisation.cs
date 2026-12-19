using System.Diagnostics;
using System.IO;
using System.Text.Json;
using SyncICloud.Core;

internal static class VerificationJournalisation
{
    public static int Executer(string racine, string moteur)
    {
        int nombre = 0;
        void Verifier(bool condition, string message)
        { if (!condition) throw new Exception(message); nombre++; }
        void Rejeter(string json, string message)
        {
            try { LecteurConfiguration.Lire(json); }
            catch (Exception e) when (e is InvalidDataException or JsonException or ArgumentException)
            { nombre++; return; }
            throw new Exception(message);
        }
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        string config = Path.Combine(racine, "config.json");
        string source = Path.Combine(racine, "source");
        string destination = Path.Combine(racine, "destination");
        Directory.CreateDirectory(source); Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(source, "exemple.txt"), "Test simulation");
        var dossier = new DossierConfiguration { Titre = "Synchro journal", Source = source, Destination = destination,
            Planification = new() { Frequence = "Une fois", Active = true } };
        var c = new Configuration { Simulation = true, Dossiers = new() { dossier } };
        string Serialiser() => JsonSerializer.Serialize(c, options);
        string valide = Serialiser();
        int parametres = 0;
        Verifier(LecteurConfiguration.Lire(valide, () => parametres++).Dossiers!.Count == 1 && parametres == 1,
            "Configuration valide et paramètres validés");
        Verifier(LecteurConfiguration.Lire("{\"simulation\":true,\"dossiers\":[]}").Dossiers!.Count == 0, "Liste vide valide");
        string legacy = "{\"simulation\":false,\"dossiers\":[{\"source\":" + JsonSerializer.Serialize(source)
            + ",\"destination\":" + JsonSerializer.Serialize(destination) + ",\"futur\":123}],\"futur\":true}";
        var ancienne = LecteurConfiguration.Lire(legacy);
        Verifier(ancienne.Dossiers![0]!.Id != Guid.Empty && ancienne.Dossiers[0]!.Planification!.Frequence == "Manuelle",
            "Anciens JSON sans cron ni identifiant compatibles");
        Verifier(ancienne.ProprietesSupplementaires!.ContainsKey("futur") && ancienne.Dossiers[0]!.ProprietesSupplementaires!.ContainsKey("futur"), "Champs futurs conservés");
        foreach (string mauvais in new[] {
            "", "null", "[]", "{", "{}", "{\"simulation\":true}",
            "{\"simulation\":\"false\",\"dossiers\":[]}", "{\"simulation\":null,\"dossiers\":[]}",
            "{\"simulation\":true,\"dossiers\":null}", "{\"simulation\":true,\"dossiers\":{}}",
            "{\"simulation\":true,\"dossiers\":[null]}", "{\"simulation\":true,\"dossiers\":[3]}",
            "{\"simulation\":true,\"dossiers\":[{}]}", "{\"simulation\":true,\"Simulation\":false,\"dossiers\":[]}" })
            Rejeter(mauvais, "Configuration corrompue acceptée : " + mauvais);
        var objet = System.Text.Json.Nodes.JsonNode.Parse(valide)!;
        void Corrompre(string chemin, object? valeur)
        {
            var copie = objet.DeepClone();
            var clefs = chemin.Split('.');
            System.Text.Json.Nodes.JsonNode noeud = copie["dossiers"]![0]!;
            foreach (string cle in clefs[..^1]) noeud = noeud[cle]!;
            noeud[clefs[^1]] = valeur is null ? null : JsonSerializer.SerializeToNode(valeur);
            Rejeter(copie.ToJsonString(), chemin + " corrompu accepté");
        }
        Corrompre("source", "relatif"); Corrompre("destination", ""); Corrompre("source", null);
        Corrompre("source", source + "\\invalide*?"); Corrompre("destination", destination + "\\invalide:nom");
        Corrompre("titre", 42); Corrompre("commentaire", null); Corrompre("id", Guid.Empty);
        Corrompre("id", "pas-un-guid"); Corrompre("planification", null);
        Corrompre("planification.frequence", "Mensuelle"); Corrompre("planification.active", "oui");
        Corrompre("planification.heure", "24:00"); Corrompre("planification.heure", "1:00");
        Corrompre("planification.dateDebut", "invalide"); Corrompre("planification.intervalle", 0);
        Corrompre("planification.intervalle", 1.5); Corrompre("planification.uniteIntervalle", "Jours");
        Corrompre("planification.tousLesJours", 366); Corrompre("planification.toutesLesSemaines", 53);
        Corrompre("planification.joursSemaine", new[] { 7 }); Corrompre("planification.joursSemaine", new[] { 1, 1 });
        Corrompre("planification.joursSemaine", null); Corrompre("planification.affichage", "Invisible");
        c.Dossiers.Add(dossier); Rejeter(Serialiser(), "Identifiants dupliqués acceptés"); c.Dossiers.RemoveAt(1);
        dossier.Planification!.Frequence = "Hebdomadaire";
        Rejeter(Serialiser(), "Hebdomadaire sans jour accepté"); dossier.Planification.Frequence = "Une fois";
        var retire = System.Text.Json.Nodes.JsonNode.Parse(valide)!;
        retire["dossiers"]![0]!["planification"]!.AsObject().Remove("active");
        Rejeter(retire.ToJsonString(), "Activation absente acceptée");
        string doublon = valide.Replace("\"titre\":\"Synchro journal\"", "\"titre\":\"A\",\"Titre\":\"B\"");
        Rejeter(doublon, "Doublon dans une synchronisation accepté");
        int phases = 0;
        try { LecteurConfiguration.Lire("{\"simulation\":true,\"dossiers\":null}", () => phases++); }
        catch (InvalidDataException) { }
        Verifier(phases == 1, "Paramètres OK indépendants de la liste corrompue");
        phases = 0;
        try { LecteurConfiguration.Lire("{\"simulation\":\"oui\",\"dossiers\":[]}", () => phases++); }
        catch (InvalidDataException) { }
        Verifier(phases == 0, "Pas de faux succès des paramètres");

        File.WriteAllText(config, valide);
        var journal = new JournalApplication(config, "Interface");
        Directory.CreateDirectory(Path.GetDirectoryName(journal.Chemin)!);
        File.WriteAllText(journal.Chemin, "Ancien historique à conserver" + Environment.NewLine);
        journal.Ecrire("ENREGISTREMENT_OK", "Configuration enregistrée.");
        journal.Ecrire("TEST", "Première ligne\r\nFaux événement\tfin");
        Verifier(File.ReadAllLines(journal.Chemin).Length == 3, "Une seule ligne par événement");
        Verifier(File.ReadAllLines(journal.Chemin)[0] == "Ancien historique à conserver", "Historique conservé");
        var autres = Enumerable.Range(0, 6).Select(i => new JournalApplication(config, "Moteur" + i)).ToArray();
        Parallel.ForEach(autres, j => { for (int i = 0; i < 20; i++) j.Ecrire("CONCURRENCE", "Écriture complète " + i); });
        Verifier(File.ReadAllLines(journal.Chemin).Count(l => l.Contains("[CONCURRENCE]")) == 120, "Écritures concurrentes complètes");
        Verifier(autres.Select(j => j.Session).Distinct().Count() == 6, "Sessions distinguées");
        using (var bloque = new FileStream(journal.Chemin, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var attente = Task.Run(() => journal.Ecrire("REPRISE", "Écriture après déverrouillage."));
            Thread.Sleep(100); bloque.Dispose(); attente.GetAwaiter().GetResult();
        }
        Verifier(File.ReadAllText(journal.Chemin).Contains("[REPRISE]"), "Réessai après journal momentanément verrouillé");
        for (int code = 0; code <= 16; code++)
        {
            Verifier(ResultatRobocopy.Reussi(code) == (code < 8), "Code retour Robocopy " + code);
            Verifier(ResultatRobocopy.Niveau(code) == (code >= 8 ? "ERREUR" : code >= 4 ? "AVERTISSEMENT" : "INFO"), "Niveau Robocopy " + code);
        }
        Verifier(!ResultatRobocopy.Reussi(-1), "Code Robocopy négatif rejeté");

        int ExecuterMoteur(Guid? selection = null)
        {
            var commande = new ProcessStartInfo("dotnet") { UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            foreach (string argument in new[] { moteur, "--config", config, "--dossier", (selection ?? dossier.Id).ToString(), "--planifie" })
                commande.ArgumentList.Add(argument);
            using var processus = Process.Start(commande)!;
            var sortie = processus.StandardOutput.ReadToEndAsync(); var erreur = processus.StandardError.ReadToEndAsync();
            if (!processus.WaitForExit(20000)) { processus.Kill(true); throw new Exception("Moteur bloqué."); }
            Task.WaitAll(sortie, erreur);
            return processus.ExitCode;
        }
        Verifier(ExecuterMoteur() == 0, "Moteur simulation réussi");
        string commun = File.ReadAllText(journal.Chemin);
        Verifier(commun.Contains("[Interface]") && commun.Contains("[Moteur]"), "Même journal interface et moteur");
        Verifier(commun.Contains("[SYNCHRONISATION_OK]") && commun.Contains("mode=SIMULATION") && commun.Contains("code Robocopy="), "Résultat détaillé de simulation");
        Verifier(!Directory.EnumerateFileSystemEntries(destination).Any(), "Simulation sans copie");
        dossier.Source = Path.Combine(racine, "absente"); File.WriteAllText(config, Serialiser());
        Verifier(ExecuterMoteur() == 1, "Source inaccessible retourne un échec");
        Verifier(File.ReadAllText(journal.Chemin).Contains("[SYNCHRONISATION_ERREUR]"), "Échec moteur dans le journal commun");
        File.WriteAllText(config, "{\"simulation\":true,\"dossiers\":null}");
        Verifier(ExecuterMoteur() == 1, "Moteur refuse le JSON corrompu");
        Verifier(File.ReadAllText(journal.Chemin).Contains("[MOTEUR_ERREUR]"), "Erreur de configuration moteur journalisée");
        dossier.Source = source; dossier.Planification.Active = false; File.WriteAllText(config, Serialiser());
        int resultatsAvant = File.ReadAllLines(journal.Chemin).Count(l => l.Contains("[SYNCHRONISATION_OK]"));
        Verifier(ExecuterMoteur() == 0, "Synchro désactivée ignorée sans échec");
        Verifier(File.ReadAllText(journal.Chemin).Contains("[EXECUTION_IGNOREE]"), "Exécution ignorée journalisée");
        Verifier(File.ReadAllLines(journal.Chemin).Count(l => l.Contains("[SYNCHRONISATION_OK]")) == resultatsAvant, "Pas de faux succès pour une synchro ignorée");
        var simultanees = Enumerable.Range(0, 4).Select(i => new DossierConfiguration {
            Titre = "Concurrente " + i, Source = source, Destination = destination,
            Planification = new() { Frequence = "Une fois", Active = true } }).ToArray();
        c.Dossiers = simultanees.Cast<DossierConfiguration?>().ToList(); File.WriteAllText(config, Serialiser());
        var executions = simultanees.Select(d => Task.Run(() => ExecuterMoteur(d.Id))).ToArray();
        for (int i = 0; i < 20; i++) journal.Ecrire("INTERFACE_CONCURRENTE", "Interface toujours ouverte " + i);
        Task.WaitAll(executions);
        Verifier(executions.All(e => e.Result == 0), "Quatre moteurs et interface écrivent simultanément");
        var lignes = File.ReadAllLines(journal.Chemin);
        Verifier(lignes.Count(l => l.Contains("[SYNCHRONISATION_OK]")) == resultatsAvant + 4, "Quatre résultats interprocessus conservés");
        Verifier(lignes.Count(l => l.Contains("[INTERFACE_CONCURRENTE]")) == 20, "Événements interface interprocessus conservés");
        Console.WriteLine($"{nombre} vérifications journalisation réussies.");
        return 0;
    }
}
