using System.Globalization;
using System.Text.Json;

namespace SyncICloud.Core;

public static class LecteurConfiguration
{
    public static Configuration Lire(string json, Action? parametresValides = null)
    {
        using var document = JsonDocument.Parse(json);
        var racine = document.RootElement;
        if (racine.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("La configuration doit être un objet JSON.");
        VerifierDoublons(racine, "configuration");
        var simulation = Propriete(racine, "simulation");
        if (simulation is null || simulation.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("Le paramètre simulation doit être présent et booléen.");
        parametresValides?.Invoke();
        var dossiers = Propriete(racine, "dossiers");
        if (dossiers is null || dossiers.Value.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("La liste dossiers doit être présente et être un tableau JSON.");
        int index = 0;
        foreach (var element in dossiers.Value.EnumerateArray())
        {
            index++;
            if (element.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"La synchronisation n°{index} doit être un objet JSON.");
            foreach (string nom in new[] { "source", "destination" })
            {
                var chemin = Propriete(element, nom);
                if (chemin is null || chemin.Value.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(chemin.Value.GetString()))
                    throw new InvalidDataException($"Synchronisation n°{index} : {nom} absent ou vide.");
            }
            foreach (string nom in new[] { "titre", "commentaire" })
                if (Propriete(element, nom) is { } texte && texte.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException($"Synchronisation n°{index} : {nom} doit être un texte.");
            if (Propriete(element, "planification") is { } plan)
            {
                if (plan.ValueKind != JsonValueKind.Object || Propriete(plan, "frequence") is null)
                    throw new InvalidDataException($"Synchronisation n°{index} : planification absente ou mal formée.");
                var frequence = Propriete(plan, "frequence");
                if (frequence!.Value.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException("La fréquence doit être un texte.");
                if (frequence.Value.GetString() != "Manuelle")
                    foreach (string nom in new[] { "active", "dateDebut", "heure" })
                        if (Propriete(plan, nom) is null)
                            throw new InvalidDataException($"Planification : champ {nom} manquant.");
                string? repetition = frequence.Value.GetString() switch
                { "Intervalle" => "intervalle", "Quotidienne" => "tousLesJours", "Hebdomadaire" => "toutesLesSemaines", _ => null };
                if (repetition is not null && Propriete(plan, repetition) is null)
                    throw new InvalidDataException($"Planification : champ {repetition} manquant.");
                if (frequence.Value.GetString() == "Hebdomadaire" && Propriete(plan, "joursSemaine") is null)
                    throw new InvalidDataException("Planification : joursSemaine manquant.");
            }
        }
        var configuration = JsonSerializer.Deserialize<Configuration>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Valider(configuration);
        return configuration;
    }

    public static void Valider(Configuration configuration)
    {
        if (configuration.Dossiers is null) throw new InvalidDataException("Liste des synchronisations nulle.");
        var ids = new HashSet<Guid>();
        int index = 0;
        foreach (var dossier in configuration.Dossiers)
        {
            index++;
            if (dossier is null) throw new InvalidDataException($"Synchronisation n°{index} nulle.");
            if (dossier.Id == Guid.Empty || !ids.Add(dossier.Id))
                throw new InvalidDataException($"Synchronisation n°{index} : identifiant vide ou dupliqué.");
            foreach (string chemin in new[] { dossier.Source, dossier.Destination })
            {
                if (string.IsNullOrWhiteSpace(chemin) || !Path.IsPathFullyQualified(chemin)
                    || chemin.Any(char.IsControl) || chemin.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                    throw new InvalidDataException($"Synchronisation n°{index} : les chemins doivent être absolus et valides.");
                string racine = Path.GetPathRoot(chemin)!;
                if (chemin[racine.Length..].Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar })
                    .Any(segment => segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                    throw new InvalidDataException($"Synchronisation n°{index} : caractères interdits dans un chemin.");
                _ = Path.GetFullPath(chemin);
            }
            var plan = dossier.Planification ?? throw new InvalidDataException($"Synchronisation n°{index} : cron nul.");
            if (plan.Frequence is not ("Manuelle" or "Une fois" or "Intervalle" or "Quotidienne" or "Hebdomadaire"))
                throw new InvalidDataException($"Synchronisation n°{index} : fréquence inconnue.");
            if (plan.Affichage is not ("Silencieux" or "Avec fenêtre") || plan.UniteIntervalle is not ("Minutes" or "Heures"))
                throw new InvalidDataException($"Synchronisation n°{index} : affichage ou unité inconnue.");
            if (!TimeSpan.TryParseExact(plan.Heure, @"hh\:mm", CultureInfo.InvariantCulture, out var heure)
                || heure.TotalHours >= 24 || plan.DateDebut == DateTime.MinValue)
                throw new InvalidDataException($"Synchronisation n°{index} : date ou heure invalide.");
            if (plan.Intervalle < 1 || plan.Intervalle > (plan.UniteIntervalle == "Heures" ? 744 : 10000)
                || plan.TousLesJours is < 1 or > 365 || plan.ToutesLesSemaines is < 1 or > 52)
                throw new InvalidDataException($"Synchronisation n°{index} : répétition hors limites.");
            if (plan.JoursSemaine is null || plan.JoursSemaine.Any(j => j is < 0 or > 6)
                || plan.JoursSemaine.Distinct().Count() != plan.JoursSemaine.Count
                || (plan.Frequence == "Hebdomadaire" && plan.JoursSemaine.Count == 0))
                throw new InvalidDataException($"Synchronisation n°{index} : jours de semaine invalides.");
        }
    }

    private static JsonElement? Propriete(JsonElement objet, string nom)
    {
        foreach (var propriete in objet.EnumerateObject())
            if (propriete.Name.Equals(nom, StringComparison.OrdinalIgnoreCase)) return propriete.Value;
        return null;
    }
    private static void VerifierDoublons(JsonElement element, string chemin)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var noms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var propriete in element.EnumerateObject())
            {
                if (!noms.Add(propriete.Name)) throw new InvalidDataException($"Champ JSON dupliqué : {chemin}.{propriete.Name}.");
                VerifierDoublons(propriete.Value, chemin + "." + propriete.Name);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var enfant in element.EnumerateArray()) VerifierDoublons(enfant, chemin + "[]");
    }
}
