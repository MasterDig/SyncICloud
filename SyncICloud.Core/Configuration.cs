using System.Text.Json;
using System.Text.Json.Serialization;

namespace SyncICloud.Core;

public class Configuration
{
    public bool Simulation { get; set; } = true;

    public List<DossierConfiguration?>? Dossiers { get; set; } = new();

    // Conserve les champs JSON supplémentaires lors de l'enregistrement.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ProprietesSupplementaires
    {
        get;
        set;
    }
}

public class DossierConfiguration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Titre { get; set; } = "";
    public string Commentaire { get; set; } = "";
    public string Source { get; set; } = "";
    public string Destination { get; set; } = "";

    // Les anciens JSON reçoivent une planification manuelle par défaut.
    public PlanificationConfiguration? Planification { get; set; } = new();

    // Libellé temporaire, réservé à l'interface.
    [JsonIgnore]
    public string PlanificationAffichee =>
        Planification?.ConstruireResume() ?? "Manuelle";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ProprietesSupplementaires
    {
        get;
        set;
    }
}

