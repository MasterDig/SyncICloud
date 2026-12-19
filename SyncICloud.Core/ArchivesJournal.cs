using System.Globalization;
using System.Text;

namespace SyncICloud.Core;

public static class ArchivesJournal
{
    public static void Regrouper(string dossier) => Executer(dossier, null, null);

    public static void Ajouter(string dossier, DateTime date, IEnumerable<string> lignes)
        => Executer(dossier, date.Date, lignes.ToArray());

    private static void Executer(string dossier, DateTime? dateAjout, string[]? ajout)
    {
        if (!Directory.Exists(dossier) && dateAjout is null) return;
        Directory.CreateDirectory(dossier);
        FileStream verrou;
        for (int tentative = 0; ; tentative++)
        {
            try
            {
                verrou = new FileStream(Path.Combine(dossier, ".archivage.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                break;
            }
            catch (IOException) when (tentative < 40) { Thread.Sleep(50); }
        }
        using (verrou)
        {
            var groupes = Directory.GetFiles(dossier, "application_*.log")
                .Select(chemin => (Chemin: chemin, Date: LireDate(chemin)))
                .Where(f => f.Date.HasValue).GroupBy(f => f.Date!.Value)
                .ToDictionary(g => g.Key, g => g.Select(f => f.Chemin).Order(StringComparer.Ordinal).ToList());
            if (dateAjout is { } date && !groupes.ContainsKey(date)) groupes[date] = [];
            foreach (var (jour, fichiers) in groupes)
            {
                string cible = Path.Combine(dossier, $"application_{jour:yyyy-MM-dd}.log");
                bool avecAjout = dateAjout == jour;
                if (!avecAjout && fichiers.Count == 1 && fichiers[0] == cible) continue;
                var lignes = new List<string>();
                var occurrences = new Dictionary<string, int>();
                // Une reprise peut retrouver les mêmes entrées dans le journal et l'archive.
                // Conserver le maximum d'occurrences par source préserve aussi les doublons internes.
                void Fusionner(IEnumerable<string> source)
                {
                    var compte = new Dictionary<string, int>();
                    foreach (string ligne in source)
                    {
                        compte.TryGetValue(ligne, out int nombre);
                        compte[ligne] = ++nombre;
                        occurrences.TryGetValue(ligne, out int existant);
                        if (nombre > existant) lignes.Add(ligne);
                    }
                    foreach (var (ligne, nombre) in compte)
                        occurrences[ligne] = Math.Max(occurrences.GetValueOrDefault(ligne), nombre);
                }
                foreach (string fichier in fichiers) Fusionner(File.ReadLines(fichier, Encoding.UTF8));
                if (avecAjout) Fusionner(ajout!);
                var ordonnees = lignes.OrderBy(ligne =>
                {
                    int fin = ligne.IndexOf(']');
                    return ligne.StartsWith('[') && fin > 1 ? ligne.Substring(1, fin - 1) : "\uffff";
                }, StringComparer.Ordinal);
                string temporaire = cible + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var sortie = new FileStream(temporaire, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] contenu = Encoding.UTF8.GetBytes(string.Join(Environment.NewLine, ordonnees) + Environment.NewLine);
                        sortie.Write(contenu);
                        sortie.Flush(true);
                    }
                    File.Move(temporaire, cible, overwrite: true);
                    // Le fichier quotidien est en place avant de retirer les anciennes parties.
                    foreach (string fichier in fichiers)
                        if (!string.Equals(fichier, cible, StringComparison.OrdinalIgnoreCase)) File.Delete(fichier);
                }
                finally { if (File.Exists(temporaire)) File.Delete(temporaire); }
            }
        }
    }

    private static DateTime? LireDate(string chemin)
    {
        string nom = Path.GetFileNameWithoutExtension(chemin);
        return nom.Length >= 22 && (nom.Length == 22 || nom[22] == '_')
            && DateTime.TryParseExact(nom.Substring(12, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) ? date : null;
    }
}
