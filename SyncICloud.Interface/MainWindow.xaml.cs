using SyncICloud.Core;
using SyncICloud.Planification.Windows;
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SyncICloud.Interface;

public partial class MainWindow : Window
{
    private readonly IPlanificateur planificateur = new PlanificateurWindows();
    private Configuration? configurationChargee;
    private readonly JournalApplication journal;
    private bool journalIndisponible;
    private bool executionEnCours;
    private bool enregistrementEnCours;
    private bool modificationsNonEnregistrees;

    private readonly string cheminConfiguration =
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public MainWindow()
    {
        journal = (Application.Current as App)?.Journal
            ?? new JournalApplication(cheminConfiguration, "Interface");
        InitializeComponent();
        Closing += Fenetre_Closing;
    }

    private void Fenetre_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Une exécution ou l'application des tâches Windows ne doit jamais être coupée en plein milieu :
        // désactiver la fenêtre n'empêche pas de cliquer sur la croix de fermeture.
        if (executionEnCours || enregistrementEnCours)
        {
            e.Cancel = true;
            TexteEtat.Text = "Un traitement est en cours. Attends sa fin avant de fermer l'application.";
            TexteEtat.Foreground = Brushes.Red;
            return;
        }

        if (!modificationsNonEnregistrees)
            return;

        var choix = MessageBox.Show(
            this,
            "Des modifications ne sont pas enregistrées.\n\n"
            + "Quitter quand même et les abandonner ?",
            "Modifications non enregistrées",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (choix != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }

        Journaliser("Fermeture : modifications non enregistrées abandonnées.", "FERMETURE_SANS_ENREGISTRER", "AVERTISSEMENT");
    }

    private void Fenetre_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            bool nouvelleConfiguration = !File.Exists(cheminConfiguration);

            if (nouvelleConfiguration)
            {
                configurationChargee = new Configuration();
                Journaliser("Paramètres disponibles initialisés par défaut (simulation activée).", "PARAMETRES_OK");
            }
            else
            {
                string json = File.ReadAllText(cheminConfiguration);

                configurationChargee = LecteurConfiguration.Lire(json,
                    () => Journaliser("Chargement des paramètres disponibles : OK. Les futurs paramètres ne sont pas encore implémentés.", "PARAMETRES_OK"));
            }

            if (configurationChargee.Dossiers is null)
            {
                throw new InvalidDataException(
                    "La liste des synchronisations est absente ou nulle.");
            }

            foreach (var dossier in configurationChargee.Dossiers)
            {
                if (dossier is null)
                {
                    throw new InvalidDataException(
                        "La configuration contient une entrée nulle.");
                }
            }

            // Au premier lancement, on crée la configuration vide.
            if (nouvelleConfiguration)
            {
                EcrireConfiguration();
                Journaliser("Configuration initiale créée.");
            }

            ListeSynchronisations.ItemsSource =
                configurationChargee.Dossiers;

            BoutonAjouter.IsEnabled = true;
            BoutonEnregistrer.IsEnabled = true;

            ActualiserListe();

            Journaliser($"Liste des synchronisations conforme et chargée : {configurationChargee.Dossiers.Count} entrée(s).", "SYNCHRONISATIONS_OK");
            TexteEtat.Text = journalIndisponible ? "Journalisation indisponible." : "";
        }
        catch (Exception erreur)
        {
            configurationChargee = null;

            BoutonAjouter.IsEnabled = false;
            BoutonEnregistrer.IsEnabled = false;

            ListeSynchronisations.ItemsSource = null;
            TexteNombre.Text = "Configuration indisponible";
            TexteEtat.Text = "";

            Journaliser(
                $"Chargement refusé : {erreur.Message}", "CONFIGURATION_ERREUR", "ERREUR");

            AfficherErreur(
                erreur.Message,
                "Impossible de charger la configuration");
        }
    }

    private void Ajouter_Click(object sender, RoutedEventArgs e)
    {
        if (configurationChargee?.Dossiers is not
            List<DossierConfiguration?> dossiers)
        {
            return;
        }

        var fenetre = new EditionSynchronisation(new DossierConfiguration())
        {
            Owner = this,
            Title = "Ajouter une synchronisation"
        };

        if (fenetre.ShowDialog() != true)
            return;

        dossiers.Add(fenetre.Resultat);
        modificationsNonEnregistrees = true;

        ActualiserListe();

        ListeSynchronisations.SelectedItem = fenetre.Resultat;
        ListeSynchronisations.ScrollIntoView(fenetre.Resultat);

        TexteEtat.Text = "Modifications non enregistrées.";
        TexteEtat.Foreground = Brushes.Red;
    }

    private void Modifier_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button bouton
            || bouton.DataContext is not DossierConfiguration dossier)
        {
            return;
        }

        var fenetre = new EditionSynchronisation(dossier)
        {
            Owner = this,
            Title = "Modifier une synchronisation"
        };

        if (fenetre.ShowDialog() != true)
            return;

        dossier.Titre = fenetre.Resultat.Titre;
        dossier.Commentaire = fenetre.Resultat.Commentaire;
        dossier.Source = fenetre.Resultat.Source;
        dossier.Destination = fenetre.Resultat.Destination;
        dossier.Planification = fenetre.Resultat.Planification;
        modificationsNonEnregistrees = true;

        ActualiserListe();

        TexteEtat.Text = "Modifications non enregistrées.";
        TexteEtat.Foreground = Brushes.Red;
    }

    private void Supprimer_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button bouton
            || bouton.DataContext is not DossierConfiguration dossier)
        {
            return;
        }

        if (configurationChargee?.Dossiers is not
            List<DossierConfiguration?> dossiers)
        {
            return;
        }

        string titre = string.IsNullOrWhiteSpace(dossier.Titre)
            ? dossier.Source
            : dossier.Titre;

        var confirmation = MessageBox.Show(
            this,
            $"Retirer la synchronisation « {titre} » de la configuration ?"
            + "\n\nAucun fichier ni dossier ne sera supprimé.",
            "Supprimer une synchronisation",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes)
            return;

        dossiers.Remove(dossier);
        modificationsNonEnregistrees = true;

        ActualiserListe();

        TexteEtat.Text = "Modifications non enregistrées.";
        TexteEtat.Foreground = Brushes.Red;
    }

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        if (configurationChargee is null)
            return;

        bool jsonEnregistre = false;
        enregistrementEnCours = true;
        IsEnabled = false;
        try
        {
            var dossiers = configurationChargee.Dossiers!.Cast<DossierConfiguration>().ToArray();
            string moteur = Path.Combine(AppContext.BaseDirectory, "SyncICloud.exe");
            planificateur.Valider(cheminConfiguration, dossiers, moteur);
            EcrireConfiguration();
            jsonEnregistre = true;
            TexteEtat.Text = "Application des planifications Windows…";
            var resultat = await Task.Run(() => planificateur.Appliquer(cheminConfiguration, dossiers, moteur));

            TexteEtat.Text = $"Configuration enregistrée — {resultat.Configurees} tâche(s) Windows configurée(s).";

            // Même rose foncé que le panneau gauche.
            TexteEtat.Foreground = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString("#96375D"));

            Journaliser($"Planifications Windows appliquées : {resultat.Configurees} tâches configurées, {resultat.Supprimees} supprimées.", "PLANIFICATIONS_OK");
        }
        catch (Exception erreur)
        {
            Journaliser(
                erreur.Message, jsonEnregistre ? "PLANIFICATIONS_ERREUR" : "ENREGISTREMENT_ERREUR", "ERREUR");

            AfficherErreur(
                (jsonEnregistre ? "Le JSON est enregistré, mais les tâches Windows n'ont pas pu être appliquées. Réessaie Enregistrer.\n\n" : "")
                    + erreur.Message,
                jsonEnregistre ? "Planification Windows indisponible" : "Impossible d'enregistrer la configuration");
            TexteEtat.Text = jsonEnregistre ? "JSON enregistré — planifications Windows à réappliquer." : "Modifications non enregistrées.";
            TexteEtat.Foreground = Brushes.Red;
        }
        finally
        {
            enregistrementEnCours = false;
            IsEnabled = true;
            if (journalIndisponible) TexteEtat.Text += " — Journalisation indisponible.";
        }
    }

    private void EcrireConfiguration()
    {
        if (configurationChargee is null)
        {
            throw new InvalidOperationException(
                "Aucune configuration n'est disponible.");
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        LecteurConfiguration.Valider(configurationChargee);

        string json = JsonSerializer.Serialize(
            configurationChargee,
            options);

        string cheminTemporaire = cheminConfiguration + ".tmp";
        string cheminSauvegarde = cheminConfiguration + ".bak";

        // Prépare le nouveau fichier avant de remplacer l'original.
        File.WriteAllText(cheminTemporaire, json);

        if (File.Exists(cheminConfiguration))
        {
            File.Copy(
                cheminConfiguration,
                cheminSauvegarde,
                overwrite: true);
        }

        File.Move(
            cheminTemporaire,
            cheminConfiguration,
            overwrite: true);
        Journaliser("Configuration enregistrée.", "ENREGISTREMENT_OK");
        modificationsNonEnregistrees = false;
    }

    private void ActualiserListe()
    {
        ListeSynchronisations.Items.Refresh();

        int nombre = configurationChargee?.Dossiers?.Count ?? 0;

        TexteNombre.Text = nombre == 1
            ? "1 synchronisation"
            : $"{nombre} synchronisations";
    }

    private void APropos_Click(object sender, RoutedEventArgs e)
    {
        var fenetre = new APropos
        {
            Owner = this
        };

        fenetre.ShowDialog();
    }

    private void Journaux_Click(object sender, RoutedEventArgs e)
    {
        new Journaux(journal.Chemin) { Owner = this }.ShowDialog();
    }

    private async void OuvrirDossier_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string chemin } bouton
            || string.IsNullOrWhiteSpace(chemin))
        {
            return;
        }

        // Évite d'ouvrir plusieurs fenêtres si l'on reclique pendant l'attente.
        bouton.IsEnabled = false;
        try
        {
            // Hors du fil de l'interface : un NAS éteint peut mettre
            // plusieurs secondes à répondre et figerait la fenêtre.
            bool ouvert = await Task.Run(() =>
            {
                if (!Directory.Exists(chemin))
                    return false;

                using var processus = Process.Start(
                    new ProcessStartInfo(chemin) { UseShellExecute = true });
                return true;
            });

            if (!ouvert)
                SignalerDossier($"Dossier introuvable ou inaccessible : {chemin}");
        }
        catch (Exception erreur)
        {
            Journaliser($"Ouverture de {chemin} : {erreur.Message}", "OUVERTURE_DOSSIER_ERREUR", "ERREUR");
            SignalerDossier($"Impossible d'ouvrir le dossier : {chemin}");
        }
        finally
        {
            bouton.IsEnabled = true;
        }
    }

    private void SignalerDossier(string message)
    {
        // Ne remplace pas le message d'un traitement lancé entre-temps.
        if (executionEnCours || enregistrementEnCours)
            return;

        TexteEtat.Text = message
            + (modificationsNonEnregistrees ? " — Modifications non enregistrées." : "");
        TexteEtat.Foreground = Brushes.Red;
    }

    private async void Simuler_Click(object sender, RoutedEventArgs e) => await ExecuterLigneAsync(sender, true);
    private async void Lancer_Click(object sender, RoutedEventArgs e) => await ExecuterLigneAsync(sender, false);

    private async Task ExecuterLigneAsync(object sender, bool simulation)
    {
        if (executionEnCours || configurationChargee is null || sender is not Button bouton
            || bouton.DataContext is not DossierConfiguration dossier) return;
        executionEnCours = true;
        ListeSynchronisations.IsEnabled = false;
        BoutonAjouter.IsEnabled = false;
        BoutonEnregistrer.IsEnabled = false;
        string mode = simulation ? "SIMULATION" : "SYNCHRONISATION MANUELLE";
        try
        {
            TexteEtat.Text = $"{mode} — {dossier.Titre} : traitement en cours…";
            TexteEtat.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#96375D"));
            Journaliser($"Synchro={dossier.Id} ; titre={dossier.Titre} ; mode={mode}.", "EXECUTION_DEMANDEE");
            int code = await LanceurSynchronisation.ExecuterAsync(configurationChargee, dossier, simulation,
                cheminConfiguration, Path.Combine(AppContext.BaseDirectory, "SyncICloud.exe"));
            TexteEtat.Text = code switch {
                0 => $"{mode} — {dossier.Titre} : terminée. Résultat dans Journaux.",
                2 => $"{mode} — {dossier.Titre} : déjà en cours, lancement ignoré.",
                _ => $"{mode} — {dossier.Titre} : échec. Consulte Journaux." };
            if (code != 0) TexteEtat.Foreground = Brushes.Red;
        }
        catch (Exception erreur)
        {
            Journaliser($"Synchro={dossier.Id} ; titre={dossier.Titre} ; mode={mode} : {erreur.Message}", "EXECUTION_ERREUR", "ERREUR");
            TexteEtat.Text = $"{mode} : échec du lancement.";
            TexteEtat.Foreground = Brushes.Red;
            AfficherErreur(erreur.Message, "Impossible de lancer la synchronisation");
        }
        finally
        {
            executionEnCours = false;
            ListeSynchronisations.IsEnabled = true;
            BoutonAjouter.IsEnabled = true;
            BoutonEnregistrer.IsEnabled = true;
            if (modificationsNonEnregistrees) TexteEtat.Text += " — Modifications non enregistrées.";
        }
    }

    private void Journaliser(string message, string evenement = "INFORMATION", string niveau = "INFO")
    {
        try
        {
            journal.Ecrire(evenement, message, niveau);
        }
        catch (Exception erreur)
        {
            if (!journalIndisponible) AfficherErreur(
                $"Impossible d'écrire dans le journal : {erreur.Message}",
                "Journalisation indisponible");
            journalIndisponible = true;
        }
    }

    private void AfficherErreur(string message, string titre)
    {
        MessageBox.Show(
            this,
            message,
            titre,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}


