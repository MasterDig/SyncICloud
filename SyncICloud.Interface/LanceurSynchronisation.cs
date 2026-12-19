using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using SyncICloud.Core;

namespace SyncICloud.Interface;

public static class LanceurSynchronisation
{
    public static async Task<int> ExecuterAsync(Configuration configuration, DossierConfiguration dossier,
        bool simulation, string cheminConfiguration, string moteur)
    {
        if (!File.Exists(moteur)) throw new FileNotFoundException("Le moteur SyncICloud.exe est introuvable.", moteur);
        // Photographie de la ligne affichée, sans enregistrer ni appliquer son cron.
        var selection = new Configuration { Simulation = configuration.Simulation, Dossiers = new() { dossier },
            ProprietesSupplementaires = configuration.ProprietesSupplementaires };
        LecteurConfiguration.Valider(selection);
        string temporaire = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(cheminConfiguration))!,
            $"config.execution.{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(temporaire, JsonSerializer.Serialize(selection,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            var commande = new ProcessStartInfo(moteur) { UseShellExecute = false, CreateNoWindow = true };
            foreach (string argument in new[] { "--config", temporaire, "--dossier", dossier.Id.ToString("D"),
                simulation ? "--simuler" : "--manuel" }) commande.ArgumentList.Add(argument);
            if (dossier.Planification?.Affichage == "Avec fenêtre") commande.ArgumentList.Add("--avec-fenetre");
            using var processus = Process.Start(commande) ?? throw new InvalidOperationException("Impossible de lancer le moteur.");
            await processus.WaitForExitAsync();
            return processus.ExitCode;
        }
        finally { if (File.Exists(temporaire)) File.Delete(temporaire); }
    }
}
