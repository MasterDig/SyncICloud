using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SyncICloud.Core;

// Réglages communs du cron, indépendants de Windows.
public class PlanificationConfiguration
{
    public string Frequence { get; set; } = "Manuelle";
    public bool Active { get; set; } = true;
    public DateTime DateDebut { get; set; } = DateTime.Today;
    public string Heure { get; set; } = "01:00";
    public int Intervalle { get; set; } = 15;
    public string UniteIntervalle { get; set; } = "Minutes";
    public int TousLesJours { get; set; } = 1;
    public int ToutesLesSemaines { get; set; } = 1;
    // DayOfWeek : dimanche = 0, lundi = 1, ... samedi = 6.
    public List<int> JoursSemaine { get; set; } = new();
    public bool RattraperExecution { get; set; } = false;
    public string Affichage { get; set; } = "Silencieux";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ProprietesSupplementaires { get; set; }

    public string ConstruireResume()
    {
        if (Frequence == "Manuelle")
            return "Manuelle";

        string resume = Frequence switch
        {
            "Une fois" => $"Le {DateDebut:dd/MM/yyyy} à {Heure}",
            "Intervalle" => $"Toutes les {Intervalle} "
                + (UniteIntervalle == "Heures" ? "h" : "min"),
            "Quotidienne" => TousLesJours == 1
                ? $"Chaque jour à {Heure}"
                : $"Tous les {TousLesJours} jours à {Heure}",
            "Hebdomadaire" => ResumeHebdomadaire(),
            _ => "Fréquence inconnue"
        };

        return Active ? resume : $"Désactivée — {resume}";
    }

    private string ResumeHebdomadaire()
    {
        string[] noms = { "dim.", "lun.", "mar.", "mer.", "jeu.", "ven.", "sam." };
        string jours = string.Join(", ", (JoursSemaine ?? new List<int>())
            .Where(jour => jour >= 0 && jour <= 6)
            .Distinct()
            .OrderBy(jour => jour == 0 ? 7 : jour)
            .Select(jour => noms[jour]));

        if (string.IsNullOrEmpty(jours))
            jours = "Aucun jour";

        string repetition = ToutesLesSemaines > 1
            ? $" / {ToutesLesSemaines} semaines" : "";

        return $"{jours} à {Heure}{repetition}";
    }
}

