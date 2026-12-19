using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SyncICloud.Core;
using SyncICloud.Interface;

internal static class VerificationBoutonsInterface
{
    public static int Executer(string moteur)
    {
        string racine = AppContext.BaseDirectory;
        if (!racine.Contains(".verification-v02", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Les essais doivent utiliser une compilation isolée.");
        foreach (string extension in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
            File.Copy(Path.Combine(Path.GetDirectoryName(moteur)!, "SyncICloud" + extension),
                Path.Combine(racine, "SyncICloud" + extension), true);
        var dossier = new DossierConfiguration { Titre = "Boutons de test",
            Source = Path.Combine(racine, "source-boutons"), Destination = Path.Combine(racine, "destination-boutons") };
        Directory.CreateDirectory(dossier.Source); Directory.CreateDirectory(dossier.Destination);
        File.WriteAllText(Path.Combine(dossier.Source, "boutons.txt"), "Test boutons EchoJu");
        string config = Path.Combine(racine, "config.json");
        string original = JsonSerializer.Serialize(new Configuration { Simulation = false, Dossiers = new() { dossier } },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        File.WriteAllText(config, original);
        int nombre = 0;
        int code = 0;
        var app = new App(); app.InitializeComponent();
        void Verifier(bool condition, string message)
        { if (!condition) throw new Exception(message); nombre++; }
        void Echouer(Exception e) { Console.Error.WriteLine(e); code = 1; app.Shutdown(1); }
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            try
            {
                var principale = (MainWindow)app.MainWindow!;
                var grille = (DataGrid)principale.FindName("ListeSynchronisations");
                var ajouter = (Button)principale.FindName("BoutonAjouter");
                var enregistrer = (Button)principale.FindName("BoutonEnregistrer");
                var contenu = grille.Columns.OfType<DataGridTemplateColumn>().Last().GetCellContent(grille.Items[0]);
                var boutons = Descendants(contenu).OfType<Button>().ToArray();
                var simuler = boutons.Single(b => AutomationProperties.GetName(b) == "Simuler");
                var lancer = boutons.Single(b => AutomationProperties.GetName(b) == "Lancer manuellement");
                Verifier(simuler.IsEnabled && lancer.IsEnabled, "Boutons réellement activés dans la ligne");
                simuler.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Verifier(!grille.IsEnabled && !ajouter.IsEnabled && !enregistrer.IsEnabled, "Actions bloquées pendant le moteur");
                // Même une seconde notification de clic ne doit pas lancer deux traitements.
                simuler.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                principale.Close();
                Verifier(principale.IsLoaded, "Fermeture différée pendant le traitement");
                var debut = DateTime.UtcNow;
                int etape = 0;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                timer.Tick += (_, _) =>
                {
                    try
                    {
                        if (!grille.IsEnabled)
                        {
                            if ((DateTime.UtcNow - debut).TotalSeconds > 15) throw new Exception("Traitement bloqué.");
                            return;
                        }
                        if (etape == 0)
                        {
                            Verifier(!Directory.EnumerateFileSystemEntries(dossier.Destination).Any(), "Clic Simuler sans copie");
                            Verifier(ajouter.IsEnabled && enregistrer.IsEnabled, "Actions réactivées après simulation");
                            var lignes = File.ReadAllLines(app.Journal.Chemin);
                            Verifier(lignes.Count(l => l.Contains(app.Journal.Session) && l.Contains("[EXECUTION_DEMANDEE]")) == 1,
                                "Double clic ignoré par l'interface");
                            lancer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            etape = 1; debut = DateTime.UtcNow;
                            Verifier(!grille.IsEnabled, "Clic Lancer démarre un traitement asynchrone");
                            return;
                        }
                        timer.Stop();
                        Verifier(File.ReadAllText(Path.Combine(dossier.Destination, "boutons.txt")) == "Test boutons EchoJu",
                            "Clic Lancer utilise réellement Robocopy");
                        Verifier(File.ReadAllText(config) == original, "Clics n'enregistrent pas les réglages");
                        Verifier(!Directory.GetFiles(racine, "config.execution.*.json").Any(), "Fichiers temporaires supprimés");
                        Verifier(File.ReadAllText(app.Journal.Chemin).Contains("mode=SYNCHRONISATION MANUELLE"), "Libellé manuel journalisé");
                        Verifier(((TextBlock)principale.FindName("TexteEtat")).Text.Contains("terminée"), "Résultat visible dans l'interface");
                        app.Shutdown();
                    }
                    catch (Exception e) { timer.Stop(); Echouer(e); }
                };
                timer.Start();
            }
            catch (Exception e) { Echouer(e); }
        }));
        app.Run();
        if (code == 0) Console.WriteLine($"{nombre} vérifications des clics dans l'interface réussies.");
        return code;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var enfant = VisualTreeHelper.GetChild(parent, i);
            yield return enfant;
            foreach (var descendant in Descendants(enfant)) yield return descendant;
        }
    }
}
