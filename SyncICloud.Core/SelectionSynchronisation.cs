namespace SyncICloud.Core;

public static class SelectionSynchronisation
{
    public static IReadOnlyList<DossierConfiguration> Selectionner(Configuration configuration,
        Guid? id, bool planifie)
    {
        var dossiers = configuration.Dossiers
            ?? throw new InvalidDataException("La liste des synchronisations est absente.");
        if (dossiers.Any(d => d is null))
            throw new InvalidDataException("Une synchronisation est vide.");
        if (planifie && id is null)
            throw new InvalidDataException("Une exécution planifiée exige un identifiant.");
        if (id is null)
            return dossiers.Cast<DossierConfiguration>().ToArray();
        var correspondances = dossiers.Where(d => d!.Id == id).ToArray();
        if (correspondances.Length != 1)
            throw new InvalidDataException("Identifiant de synchronisation absent ou dupliqué.");
        var dossier = correspondances[0]!;
        // Une ancienne tâche ne doit pas copier après désactivation dans le JSON.
        if (planifie && (dossier.Planification is null || !dossier.Planification.Active
                || dossier.Planification.Frequence == "Manuelle"))
            return Array.Empty<DossierConfiguration>();
        return new[] { dossier };
    }
}
