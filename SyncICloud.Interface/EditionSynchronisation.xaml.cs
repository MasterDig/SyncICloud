using Microsoft.Win32;
using SyncICloud.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace SyncICloud.Interface;

public partial class EditionSynchronisation : Window
{
    public DossierConfiguration Resultat { get; private set; } = new();
    private readonly PlanificationConfiguration planificationOrigine;
    private readonly Guid identifiant;
    // Les événements de saisie sont ignorés pendant le remplissage initial.
    private bool initialisation = true;

    public EditionSynchronisation(DossierConfiguration dossier)
    {
        InitializeComponent();
        identifiant = dossier.Id;
        ChampTitre.Text = dossier.Titre ?? "";
        ChampCommentaire.Text = dossier.Commentaire ?? "";
        ChampSource.Text = dossier.Source ?? "";
        ChampDestination.Text = dossier.Destination ?? "";
        planificationOrigine = dossier.Planification ?? new PlanificationConfiguration();
        var plan = planificationOrigine;
        ChoisirElement(ChoixFrequence, plan.Frequence);
        ChoisirElement(ChoixUnite, plan.UniteIntervalle);
        ChoisirElement(ChoixAffichage, plan.Affichage);
        CaseActive.IsChecked = plan.Active;
        ChampDate.SelectedDate = plan.DateDebut.Date;
        ChampHeure.Text = plan.Heure;
        ChampIntervalle.Text = plan.Intervalle.ToString();
        ChampJours.Text = plan.TousLesJours.ToString();
        ChampSemaines.Text = plan.ToutesLesSemaines.ToString();
        CaseRattrapage.IsChecked = plan.RattraperExecution;
        var jours = plan.JoursSemaine ?? new List<int>();
        JourLundi.IsChecked = jours.Contains(1);
        JourMardi.IsChecked = jours.Contains(2);
        JourMercredi.IsChecked = jours.Contains(3);
        JourJeudi.IsChecked = jours.Contains(4);
        JourVendredi.IsChecked = jours.Contains(5);
        JourSamedi.IsChecked = jours.Contains(6);
        JourDimanche.IsChecked = jours.Contains(0);
        initialisation = false;
        ActualiserPlanification();
    }

    private static void ChoisirElement(ComboBox liste, string? valeur)
    {
        foreach (ComboBoxItem element in liste.Items)
        {
            if (element.Content?.ToString() == valeur)
            {
                liste.SelectedItem = element;
                return;
            }
        }
        liste.SelectedIndex = 0;
    }

    private static string LireChoix(ComboBox liste) =>
        (liste.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";

    private void Reglage_Changed(object sender, RoutedEventArgs e)
    {
        if (!initialisation)
            ActualiserPlanification();
    }

    private void ActualiserPlanification()
    {
        string frequence = LireChoix(ChoixFrequence);
        bool manuelle = frequence == "Manuelle";
        CaseActive.IsEnabled = !manuelle;
        PanneauDateHeure.Visibility = manuelle ? Visibility.Collapsed : Visibility.Visible;
        PanneauIntervalle.Visibility = frequence == "Intervalle" ? Visibility.Visible : Visibility.Collapsed;
        PanneauQuotidien.Visibility = frequence == "Quotidienne" ? Visibility.Visible : Visibility.Collapsed;
        PanneauHebdomadaire.Visibility = frequence == "Hebdomadaire" ? Visibility.Visible : Visibility.Collapsed;
        PanneauRattrapage.Visibility = manuelle ? Visibility.Collapsed : Visibility.Visible;
        LibelleDate.Text = frequence == "Une fois" ? "Date d'exécution" : "Date de début";
        LibelleHeure.Text = frequence == "Intervalle"
            ? "Heure du premier lancement (HH:mm)" : "Heure (HH:mm)";
        try
        {
            var plan = LirePlanification();
            TexteResume.Text = plan.ConstruireResume();
            if (!manuelle && frequence != "Une fois")
                TexteResume.Text += $" — à partir du {plan.DateDebut:dd/MM/yyyy}";
            TexteResume.Text += $" — {plan.Affichage.ToLowerInvariant()}";
        }
        catch (InvalidDataException)
        {
            // Pas de boîte d'erreur à chaque touche : le résumé attend une saisie valide.
            TexteResume.Text = "Complétez les réglages de planification.";
        }
    }

    private PlanificationConfiguration LirePlanification()
    {
        string frequence = LireChoix(ChoixFrequence);
        // Copie indépendante : Annuler ne modifie jamais la planification d'origine.
        // Les réglages des autres fréquences sont conservés lors d'un changement de mode.
        var plan = new PlanificationConfiguration
        {
            Frequence = frequence,
            Active = frequence != "Manuelle" && CaseActive.IsChecked == true,
            RattraperExecution = frequence != "Manuelle" && CaseRattrapage.IsChecked == true,
            Affichage = LireChoix(ChoixAffichage),
            DateDebut = ChampDate.SelectedDate?.Date ?? planificationOrigine.DateDebut,
            Heure = ChampHeure.Text.Trim(),
            Intervalle = planificationOrigine.Intervalle,
            UniteIntervalle = LireChoix(ChoixUnite),
            TousLesJours = planificationOrigine.TousLesJours,
            ToutesLesSemaines = planificationOrigine.ToutesLesSemaines,
            JoursSemaine = new List<int>(),
            ProprietesSupplementaires = planificationOrigine.ProprietesSupplementaires is null
                ? null : new Dictionary<string, JsonElement>(planificationOrigine.ProprietesSupplementaires)
        };
        if (JourLundi.IsChecked == true) plan.JoursSemaine.Add(1);
        if (JourMardi.IsChecked == true) plan.JoursSemaine.Add(2);
        if (JourMercredi.IsChecked == true) plan.JoursSemaine.Add(3);
        if (JourJeudi.IsChecked == true) plan.JoursSemaine.Add(4);
        if (JourVendredi.IsChecked == true) plan.JoursSemaine.Add(5);
        if (JourSamedi.IsChecked == true) plan.JoursSemaine.Add(6);
        if (JourDimanche.IsChecked == true) plan.JoursSemaine.Add(0);
        if (int.TryParse(ChampIntervalle.Text, out int intervalle) && intervalle > 0 && intervalle <= 10000)
            plan.Intervalle = intervalle;
        if (int.TryParse(ChampJours.Text, out int jours) && jours > 0 && jours <= 365)
            plan.TousLesJours = jours;
        if (int.TryParse(ChampSemaines.Text, out int semaines) && semaines > 0 && semaines <= 52)
            plan.ToutesLesSemaines = semaines;
        if (frequence == "Manuelle")
            return plan;
        if (ChampDate.SelectedDate is null)
            throw new InvalidDataException("Choisis une date de début.");
        if (!TimeSpan.TryParseExact(plan.Heure, @"hh\:mm", CultureInfo.InvariantCulture,
                out TimeSpan horaire) || horaire.TotalHours >= 24)
            throw new InvalidDataException("L'heure doit être au format HH:mm, de 00:00 à 23:59.");
        switch (frequence)
        {
            case "Une fois":
                break;
            case "Intervalle":
                plan.Intervalle = LireNombre(ChampIntervalle.Text, "L'intervalle",
                    plan.UniteIntervalle == "Heures" ? 744 : 10000);
                break;
            case "Quotidienne":
                plan.TousLesJours = LireNombre(ChampJours.Text, "Le nombre de jours", 365);
                break;
            case "Hebdomadaire":
                plan.ToutesLesSemaines = LireNombre(ChampSemaines.Text, "Le nombre de semaines", 52);
                if (plan.JoursSemaine.Count == 0)
                    throw new InvalidDataException("Sélectionne au moins un jour de la semaine.");
                break;
            default:
                throw new InvalidDataException("Choisis une fréquence reconnue.");
        }
        return plan;
    }

    private static int LireNombre(string texte, string libelle, int maximum)
    {
        if (!int.TryParse(texte, out int nombre) || nombre < 1 || nombre > maximum)
            throw new InvalidDataException($"{libelle} doit être un entier entre 1 et {maximum}.");
        return nombre;
    }

    private void ParcourirSource_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new OpenFolderDialog { Title = "Choisir le dossier source", Multiselect = false };
        if (dialogue.ShowDialog(this) == true)
            ChampSource.Text = dialogue.FolderName;
    }

    private void ParcourirDestination_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new OpenFolderDialog { Title = "Choisir le dossier destination", Multiselect = false };
        if (dialogue.ShowDialog(this) == true)
            ChampDestination.Text = dialogue.FolderName;
    }

    private void Valider_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string source = ChampSource.Text.Trim();
            string destination = ChampDestination.Text.Trim();
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
                throw new InvalidDataException("Renseigne la source et la destination.");
            if (!Path.IsPathFullyQualified(source) || !Path.IsPathFullyQualified(destination))
                throw new InvalidDataException("Les deux chemins doivent être absolus.");
            if (!Directory.Exists(source))
                throw new InvalidDataException("Le dossier source est introuvable ou inaccessible.");
            if (!Directory.Exists(destination))
                throw new InvalidDataException("Le dossier destination est introuvable ou inaccessible.");
            Resultat = new DossierConfiguration
            {
                Id = identifiant,
                Titre = ChampTitre.Text.Trim(), Commentaire = ChampCommentaire.Text,
                Source = source, Destination = destination,
                Planification = LirePlanification()
            };
            DialogResult = true;
        }
        catch (Exception erreur)
        {
            MessageBox.Show(this, erreur.Message, "Vérification des champs",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
