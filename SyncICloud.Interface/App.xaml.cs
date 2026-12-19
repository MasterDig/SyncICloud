using System;
using System.Windows;
using System.IO;
using SyncICloud.Core;

namespace SyncICloud.Interface;

public partial class App : Application
{
    public JournalApplication Journal { get; } = new(
        Path.Combine(AppContext.BaseDirectory, "config.json"), "Interface");
    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            Journal.Ecrire("DEMARRAGE_DEBUT", "Ouverture de SyncICloud.");
            base.OnStartup(e);
            // Création et ouverture explicites de la fenêtre.
            // Cela permet d'intercepter une erreur pendant sa construction.
            var fenetre = new MainWindow();

            MainWindow = fenetre;
            fenetre.Show();
            Journal.Ecrire("DEMARRAGE_OK", "Le lancement de l'application s'est fait sans problème.");
        }
        catch (Exception erreur)
        {
            try { Journal.Ecrire("DEMARRAGE_ERREUR", erreur.ToString(), "ERREUR"); }
            catch (Exception journalErreur)
            { erreur = new AggregateException("Échec du démarrage et de sa journalisation.", erreur, journalErreur); }
            // ToString affiche aussi les causes internes de l'exception.
            MessageBox.Show(
                erreur.ToString(),
                "Erreur au démarrage de SyncICloud",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }
}
