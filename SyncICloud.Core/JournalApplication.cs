using System.Text;
using System.Globalization;

namespace SyncICloud.Core;

// Interface et moteur écrivent au même endroit, à côté du JSON utilisé.
public sealed class JournalApplication(string cheminConfiguration, string origine,
    int joursConservation = JournalApplication.JoursConservationParDefaut)
{
    public const int JoursConservationParDefaut = 2;
    // Une seule définition du format, partagée par l'écriture et la relecture.
    private const string FormatHorodatage = "yyyy-MM-dd HH:mm:ss";
    private const string FormatHorodatageDeveloppement = "yyyy-MM-dd HH:mm:ss.fff zzz";
    public int JoursConservation { get; } = joursConservation >= 1
        ? joursConservation
        : throw new ArgumentOutOfRangeException(nameof(joursConservation),
            "Le journal doit conserver au moins un jour d'activité.");
    private DateTime dernierArchivage;
    public string Session { get; } = Guid.NewGuid().ToString("N");
    public string Chemin { get; } = Path.Combine(
        Path.GetDirectoryName(Path.GetFullPath(cheminConfiguration))!, "logs", "application.log");

    public void Ecrire(string evenement, string message, string niveau = "INFO")
    {
        static string Nettoyer(string valeur) => new(valeur.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
        string horodatage = DateTimeOffset.Now.ToString(FormatHorodatage, CultureInfo.InvariantCulture);
        string ligne = $"[{horodatage}] [{Nettoyer(niveau)}]"
            + $" [{Nettoyer(origine)}] [session={Session}] [{Nettoyer(evenement)}] {Nettoyer(message)}{Environment.NewLine}";
        byte[] donnees = Encoding.UTF8.GetBytes(ligne);
        Directory.CreateDirectory(Path.GetDirectoryName(Chemin)!);
        // Un seul écrivain à la fois, y compris entre plusieurs processus.
        // Les lecteurs peuvent garder le journal ouvert pendant une écriture.
        for (int tentative = 0; ; tentative++)
        {
            FileStream flux;
            try { flux = new FileStream(Chemin, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read); }
            catch (IOException) when (tentative < 40)
            { Thread.Sleep(50); continue; }
            using (flux)
            {
                DateTime aujourdHui = DateTime.Today;
                if (dernierArchivage != aujourdHui)
                {
                    Archiver(flux, aujourdHui.AddDays(1 - JoursConservation));
                    dernierArchivage = aujourdHui;
                }
                flux.Seek(0, SeekOrigin.End);
                flux.Write(donnees);
                flux.Flush();
            }
            return;
        }
    }

    private void Archiver(FileStream flux, DateTime debutConservation)
    {
        var conservees = new List<string>();
        var archives = new SortedDictionary<DateTime, List<string>>();
        flux.Position = 0;
        using (var lecteur = new StreamReader(flux, Encoding.UTF8, true, 4096, leaveOpen: true))
        {
            while (lecteur.ReadLine() is { } ligne)
            {
                // Une date inconnue reste visible : aucune ligne illisible n'est jetée.
                if (EssayerLireDate(ligne, out DateTime date)
                    && date < debutConservation)
                {
                    if (!archives.TryGetValue(date.Date, out var lignes))
                        archives[date.Date] = lignes = new List<string>();
                    lignes.Add(ligne);
                }
                else conservees.Add(ligne);
            }
        }
        if (archives.Count == 0) return;

        string dossier = Path.Combine(Path.GetDirectoryName(Chemin)!, "archives");
        Directory.CreateDirectory(dossier);
        foreach (var (date, lignes) in archives)
            ArchivesJournal.Ajouter(dossier, date, lignes);

        // Toutes les archives sont sauvegardées avant de raccourcir le journal partagé.
        byte[] restant = Encoding.UTF8.GetBytes(conservees.Count == 0 ? ""
            : string.Join(Environment.NewLine, conservees) + Environment.NewLine);
        flux.Position = 0;
        flux.Write(restant);
        flux.SetLength(restant.Length);
        flux.Flush(flushToDisk: true);
    }

    private static bool EssayerLireDate(string ligne, out DateTime date)
    {
        date = default;
        int fin = ligne.IndexOf(']');
        if (!ligne.StartsWith('[') || fin < 1) return false;
        string horodatage = ligne.Substring(1, fin - 1);
        // Format actuel, celui qu'écrit Ecrire (et déjà celui de la V0.1_beta).
        if (DateTime.TryParseExact(horodatage, FormatHorodatage,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var actuel))
        {
            date = actuel.Date;
            return true;
        }
        // Compatibilité : format avec millisecondes et fuseau horaire,
        // écrit par des versions de développement intermédiaires de la V0.2.
        if (DateTimeOffset.TryParseExact(horodatage, FormatHorodatageDeveloppement,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var developpement))
        {
            date = developpement.Date;
            return true;
        }
        return false;
    }
}

