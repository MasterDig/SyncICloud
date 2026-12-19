using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using SyncICloud.Core;

namespace SyncICloud.Planification.Windows;

public static class DefinitionTacheWindows
{
    public static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    public static bool Correspond(string xmlWindows, string xmlSouhaite)
    {
        // Windows ajoute des valeurs par défaut. On compare uniquement les éléments
        // que nous avons définis, afin de ne pas réarmer un cron inchangé à chaque sauvegarde.
        bool Contient(XElement actuel, XElement souhaite)
        {
            if (actuel.Name != souhaite.Name) return false;
            if (souhaite.Name.LocalName == "TimeTrigger"
                && (actuel.Element(Ns + "Repetition") is null) != (souhaite.Element(Ns + "Repetition") is null))
                return false;
            if (souhaite.Name.LocalName is "DaysOfWeek" or "Triggers" or "Actions"
                && actuel.Elements().Count() != souhaite.Elements().Count()) return false;
            if (!souhaite.HasElements) return actuel.Value == souhaite.Value;
            return souhaite.Elements().All(e => actuel.Elements(e.Name).Any(a => Contient(a, e)));
        }
        return Contient(XDocument.Parse(xmlWindows).Root!, XDocument.Parse(xmlSouhaite).Root!);
    }
    public static string Source(string config) => "EchoJu Soft|" + Path.GetFullPath(config);
    public static string DossierTaches(string config, string utilisateur)
    {
        string cle = utilisateur + "|" + Path.GetFullPath(config).ToUpperInvariant();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cle)))[..24];
        return @"\EchoJu Soft\SyncICloud\" + hash;
    }

    public static string Construire(DossierConfiguration dossier, string config,
        string executable, string utilisateur)
    {
        var plan = dossier.Planification ?? throw new InvalidDataException("Cron absent.");
        if (dossier.Id == Guid.Empty) throw new InvalidDataException("Identifiant vide.");
        if (!Path.IsPathFullyQualified(config) || !Path.IsPathFullyQualified(executable))
            throw new InvalidDataException("Les chemins de la tâche doivent être absolus.");
        if (!TimeSpan.TryParseExact(plan.Heure, @"hh\:mm", CultureInfo.InvariantCulture,
                out var heure) || heure.TotalHours >= 24)
            throw new InvalidDataException("Heure du cron invalide.");
        if (plan.Affichage is not ("Silencieux" or "Avec fenêtre"))
            throw new InvalidDataException("Choix d'affichage inconnu.");

        XElement E(string nom, object? contenu) => new(Ns + nom, contenu);
        var declencheur = E(plan.Frequence is "Une fois" or "Intervalle"
            ? "TimeTrigger" : "CalendarTrigger", null);
        declencheur.Add(E("StartBoundary", plan.DateDebut.Date.Add(heure)
            .ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)));
        switch (plan.Frequence)
        {
            case "Une fois": break;
            case "Intervalle":
                if (plan.UniteIntervalle is not ("Minutes" or "Heures") || plan.Intervalle < 1)
                    throw new InvalidDataException("Intervalle invalide.");
                var intervalle = plan.UniteIntervalle == "Heures"
                    ? TimeSpan.FromHours(plan.Intervalle) : TimeSpan.FromMinutes(plan.Intervalle);
                if (intervalle > TimeSpan.FromDays(31))
                    throw new InvalidDataException("Windows accepte un intervalle maximal de 31 jours (744 heures).");
                declencheur.Add(E("Repetition", new[] {
                    E("Interval", XmlConvert.ToString(intervalle)), E("StopAtDurationEnd", false) }));
                break;
            case "Quotidienne":
                if (plan.TousLesJours is < 1 or > 365)
                    throw new InvalidDataException("Répétition quotidienne invalide.");
                declencheur.Add(E("ScheduleByDay", E("DaysInterval", plan.TousLesJours)));
                break;
            case "Hebdomadaire":
                // Le schéma Windows limite WeeksInterval à 52.
                if (plan.ToutesLesSemaines is < 1 or > 52 || plan.JoursSemaine is null
                    || plan.JoursSemaine.Count == 0 || plan.JoursSemaine.Any(j => j is < 0 or > 6))
                    throw new InvalidDataException("Répétition hebdomadaire invalide.");
                string[] jours = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
                declencheur.Add(E("ScheduleByWeek", new[] {
                    E("WeeksInterval", plan.ToutesLesSemaines),
                    E("DaysOfWeek", plan.JoursSemaine.Distinct().Select(j => E(jours[j], null))) }));
                break;
            default: throw new InvalidDataException("Fréquence du cron inconnue.");
        }
        // Les arguments ne passent pas par un shell. Les chemins Windows ne contiennent pas de guillemets.
        string arguments = $"--config \"{Path.GetFullPath(config)}\" --dossier {dossier.Id:D} --planifie"
            + (plan.Affichage == "Avec fenêtre" ? " --avec-fenetre" : "");
        var document = new XDocument(new XElement(Ns + "Task", new XAttribute("version", "1.3"),
            E("RegistrationInfo", new[] { E("Author", "EchoJu Soft"),
                E("Source", Source(config)), E("Description", dossier.Titre + " — " + plan.ConstruireResume()) }),
            E("Triggers", declencheur),
            E("Principals", new XElement(Ns + "Principal", new XAttribute("id", "Utilisateur"),
                E("UserId", utilisateur), E("LogonType", "InteractiveToken"), E("RunLevel", "LeastPrivilege"))),
            E("Settings", new[] { E("MultipleInstancesPolicy", "IgnoreNew"),
                E("DisallowStartIfOnBatteries", false), E("StopIfGoingOnBatteries", false),
                E("StartWhenAvailable", plan.RattraperExecution), E("Enabled", plan.Active),
                E("ExecutionTimeLimit", "PT0S") }),
            new XElement(Ns + "Actions", new XAttribute("Context", "Utilisateur"),
                E("Exec", new[] { E("Command", Path.GetFullPath(executable)), E("Arguments", arguments),
                    E("WorkingDirectory", Path.GetDirectoryName(Path.GetFullPath(config))) }))));
        return document.ToString();
    }
}
