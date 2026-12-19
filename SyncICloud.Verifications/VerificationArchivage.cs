using System.Globalization;
using System.IO;
using SyncICloud.Core;

internal static class VerificationArchivage
{
    public static void Executer()
    {
        string racine = Path.Combine(Path.GetTempPath(), "SyncICloud-archivage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(racine);
        int total = 0;
        void Verifier(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            total++;
        }
        string Ligne(int jours, string message) =>
            "[" + new DateTimeOffset(DateTime.Today.AddDays(jours).AddHours(12))
                .ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture) + "] " + message;
        try
        {
            var journal = new JournalApplication(Path.Combine(racine, "config.json"), "TEST");
            Directory.CreateDirectory(Path.GetDirectoryName(journal.Chemin)!);
            string ancien = Ligne(-2, "ancien — été");
            string hier = Ligne(-1, "hier");
            string aujourdHui = Ligne(0, "aujourd'hui");
            string inconnu = "date illisible : à conserver";
            File.WriteAllLines(journal.Chemin, [ancien, hier, aujourdHui, inconnu]);
            journal.Ecrire("TEST", "nouvelle entrée");
            string courant = File.ReadAllText(journal.Chemin);
            string dossier = Path.Combine(racine, "logs", "archives");
            string[] archives = Directory.GetFiles(dossier, "*.log");
            Verifier(archives.Length == 1, "Une archive pour le jour ancien");
            Verifier(File.ReadAllText(archives[0]) == ancien + Environment.NewLine, "Archive UTF-8 intégrale");
            Verifier(!courant.Contains(ancien) && courant.Contains(hier) && courant.Contains(aujourdHui), "Deux jours calendaires conservés");
            Verifier(courant.Contains(inconnu) && courant.Contains("nouvelle entrée"), "Ligne illisible et nouvelle entrée conservées");
            // Simuler une reprise après la sauvegarde de l'archive, avant la réduction du courant.
            File.AppendAllText(journal.Chemin, ancien + Environment.NewLine);
            new JournalApplication(Path.Combine(racine, "config.json"), "TEST").Ecrire("TEST", "reprise");
            Verifier(Directory.GetFiles(dossier, "*.log").Length == 1, "Reprise sans archive en double");

            string configLongue = Path.Combine(racine, "longue", "config.json");
            var longue = new JournalApplication(configLongue, "TEST", joursConservation: 7);
            Directory.CreateDirectory(Path.GetDirectoryName(longue.Chemin)!);
            File.WriteAllLines(longue.Chemin, [Ligne(-7, "hors délai"), Ligne(-6, "dans délai")]);
            longue.Ecrire("TEST", "sept jours");
            courant = File.ReadAllText(longue.Chemin);
            Verifier(longue.JoursConservation == 7 && courant.Contains("dans délai") && !courant.Contains("hors délai"), "Durée configurable de sept jours");
            bool rejet = false;
            try { _ = new JournalApplication(configLongue, "TEST", 0); }
            catch (ArgumentOutOfRangeException) { rejet = true; }
            Verifier(rejet, "Durée nulle refusée");

            Parallel.For(0, 8, i => new JournalApplication(Path.Combine(racine, "config.json"), "TEST")
                .Ecrire("CONCURRENCE", "écrivain " + i));
            courant = File.ReadAllText(journal.Chemin);
            Verifier(courant.Split("[CONCURRENCE]").Length - 1 == 8, "Huit écrivains sans perte");

            // Un échec de création d'archive doit laisser le journal original intact.
            string configEchec = Path.Combine(racine, "echec", "config.json");
            var echec = new JournalApplication(configEchec, "TEST");
            Directory.CreateDirectory(Path.GetDirectoryName(echec.Chemin)!);
            File.WriteAllText(echec.Chemin, ancien + Environment.NewLine);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(echec.Chemin)!, "archives"), "obstacle");
            bool erreur = false;
            try { echec.Ecrire("TEST", "échec attendu"); }
            catch (IOException) { erreur = true; }
            Verifier(erreur && File.ReadAllText(echec.Chemin) == ancien + Environment.NewLine,
                "Journal préservé si l'archivage échoue");

            var historique = new JournalApplication(Path.Combine(racine, "historique", "config.json"), "TEST");
            Directory.CreateDirectory(Path.GetDirectoryName(historique.Chemin)!);
            string ancienFormat = "[" + DateTime.Today.AddDays(-7)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "] Configuration chargée sans problème";
            string ancienFormatHier = "[" + DateTime.Today.AddDays(-1)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "] À conserver";
            string dateInvalide = "[2026-99-99 14:21:10] Date invalide";
            File.WriteAllLines(historique.Chemin, [ancienFormat, ancienFormatHier, dateInvalide]);
            historique.Ecrire("TEST", "migration");
            courant = File.ReadAllText(historique.Chemin);
            Verifier(!courant.Contains(ancienFormat) && courant.Contains(ancienFormatHier),
                "Ancien format archivé selon la même durée");
            string[] archivesHistoriques = Directory.GetFiles(Path.Combine(Path.GetDirectoryName(historique.Chemin)!, "archives"), "*.log");
            Verifier(archivesHistoriques.Length == 1 && File.ReadAllText(archivesHistoriques[0]) == ancienFormat + Environment.NewLine,
                "Ancienne entrée conservée intégralement dans l'archive");
            Verifier(courant.Contains(dateInvalide), "Date invalide conservée dans le courant");
            Console.WriteLine($"{total} vérifications d'archivage réussies.");
        }
        finally { Directory.Delete(racine, recursive: true); }
    }
}
