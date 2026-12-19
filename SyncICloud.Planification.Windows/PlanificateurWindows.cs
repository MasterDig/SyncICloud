using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Xml.Linq;
using SyncICloud.Core;

namespace SyncICloud.Planification.Windows;

public sealed class PlanificateurWindows : IPlanificateur
{
    private static string Utilisateur => WindowsIdentity.GetCurrent().User?.Value
        ?? throw new InvalidOperationException("Utilisateur Windows indisponible.");

    public void Valider(string config, IReadOnlyList<DossierConfiguration> dossiers, string executable)
    {
        if (dossiers.Any(d => d.Id == Guid.Empty) || dossiers.Select(d => d.Id).Distinct().Count() != dossiers.Count)
            throw new InvalidDataException("Les identifiants des synchronisations doivent être uniques.");
        var plans = dossiers.Where(d => d.Planification?.Frequence is not (null or "Manuelle")).ToArray();
        if (plans.Length > 0 && !File.Exists(executable))
            throw new FileNotFoundException("Le moteur SyncICloud.exe doit accompagner l'interface.", executable);
        foreach (var dossier in plans)
            DefinitionTacheWindows.Construire(dossier, config, executable, Utilisateur);
    }

    public ResultatPlanification Appliquer(string config, IReadOnlyList<DossierConfiguration> dossiers, string executable)
    {
        Valider(config, dossiers, executable);
        string utilisateur = Utilisateur;
        var definitions = dossiers.Where(d => d.Planification?.Frequence is not (null or "Manuelle"))
            .ToDictionary(d => d.Id.ToString("D"), d => DefinitionTacheWindows.Construire(d, config, executable, utilisateur));
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")
            ?? throw new InvalidOperationException("Planificateur Windows indisponible."))!;
        object? dossierCom = null;
        try
        {
            service.Connect();
            string chemin = DefinitionTacheWindows.DossierTaches(config, utilisateur);
            dossierCom = OuvrirDossier(service, chemin, definitions.Count > 0);
            if (dossierCom is null) return new(0, 0);
            dynamic dossier = dossierCom;
            Dictionary<string, string> existantes = LireTaches(dossier);
            string source = DefinitionTacheWindows.Source(config);
            bool Possedee(string nom, string xml) => Guid.TryParseExact(nom, "D", out _)
                && XDocument.Parse(xml).Root?.Element(DefinitionTacheWindows.Ns + "RegistrationInfo")
                    ?.Element(DefinitionTacheWindows.Ns + "Source")?.Value == source;
            foreach (string nom in definitions.Keys)
                if (existantes.TryGetValue(nom, out var xml) && !Possedee(nom, xml))
                    throw new InvalidOperationException("Une tâche étrangère porte le même identifiant.");
            var anciennes = existantes.Where(t => Possedee(t.Key, t.Value)).ToDictionary();
            var modifiees = new List<string>();
            var supprimees = new List<string>();
            try
            {
                foreach (var definition in definitions)
                {
                    if (anciennes.TryGetValue(definition.Key, out string? precedente)
                        && DefinitionTacheWindows.Correspond(precedente, definition.Value))
                        continue;
                    // CREATE_OR_UPDATE=6, INTERACTIVE_TOKEN=3 : aucun mot de passe.
                    object tache = dossier.RegisterTask(definition.Key, definition.Value, 6, utilisateur, null, 3, null);
                    Liberer(tache);
                    modifiees.Add(definition.Key);
                }
                foreach (var ancienne in anciennes.Where(t => !definitions.ContainsKey(t.Key)))
                {
                    dossier.DeleteTask(ancienne.Key, 0);
                    supprimees.Add(ancienne.Key);
                }
            }
            catch (Exception erreur)
            {
                var erreurs = new List<Exception> { erreur };
                foreach (var nom in modifiees.Concat(supprimees).Distinct())
                {
                    try
                    {
                        if (anciennes.TryGetValue(nom, out string? xml))
                        {
                            object tache = dossier.RegisterTask(nom, xml, 6, utilisateur, null, 3, null);
                            Liberer(tache);
                        }
                        else dossier.DeleteTask(nom, 0);
                    }
                    catch (Exception restauration) { erreurs.Add(restauration); }
                }
                throw new AggregateException("Application des tâches Windows interrompue. Réessaie Enregistrer. "
                    + (erreurs.Count == 1 ? "Les anciennes tâches ont été restaurées." : "La restauration est incomplète."), erreurs);
            }
            return new(definitions.Count, supprimees.Count);
        }
        finally { Liberer(dossierCom); Liberer(service); }
    }

    private static object? OuvrirDossier(dynamic service, string chemin, bool creer)
    {
        dynamic courant = service.GetFolder(@"\");
        try
        {
            foreach (string segment in chemin.Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                object suivant;
                try { suivant = courant.GetFolder(segment); }
                catch (Exception ex) when (ex.HResult is unchecked((int)0x80070002) or unchecked((int)0x80070003))
                {
                    if (!creer) { Liberer(courant); return null; }
                    suivant = courant.CreateFolder(segment, null);
                }
                Liberer(courant);
                courant = suivant;
            }
            return courant;
        }
        catch { Liberer(courant); throw; }
    }

    private static Dictionary<string, string> LireTaches(dynamic dossier)
    {
        dynamic collection = dossier.GetTasks(1);
        try
        {
            var resultat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i <= collection.Count; i++)
            {
                dynamic tache = collection[i];
                try { resultat.Add((string)tache.Name, (string)tache.Xml); }
                finally { Liberer(tache); }
            }
            return resultat;
        }
        finally { Liberer(collection); }
    }

    private static void Liberer(object? objet)
    {
        if (objet is not null && Marshal.IsComObject(objet)) Marshal.ReleaseComObject(objet);
    }
}
