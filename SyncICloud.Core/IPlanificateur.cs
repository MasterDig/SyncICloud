namespace SyncICloud.Core;

// Chaque OS implémentera ce contrat. Le JSON et le moteur restent communs.
public interface IPlanificateur
{
    void Valider(string cheminConfiguration, IReadOnlyList<DossierConfiguration> dossiers,
        string executable);
    ResultatPlanification Appliquer(string cheminConfiguration,
        IReadOnlyList<DossierConfiguration> dossiers, string executable);
}

public record ResultatPlanification(int Configurees, int Supprimees);
