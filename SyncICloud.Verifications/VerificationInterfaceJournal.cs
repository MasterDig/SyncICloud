using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using SyncICloud.Core;
using SyncICloud.Interface;

internal static class VerificationInterfaceJournal
{
    [STAThread]
    public static int Executer()
    {
        if (!AppContext.BaseDirectory.Contains(".verification-v02", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Cet essai doit utiliser un dossier de compilation isolé.");
        string config = Path.Combine(AppContext.BaseDirectory, "config.json");
        var configuration = new Configuration { Simulation = true, Dossiers = new() {
            new() { Titre = "Test chargement", Source = Path.Combine(AppContext.BaseDirectory, "source-test"),
                Destination = Path.Combine(AppContext.BaseDirectory, "destination-test") } } };
        File.WriteAllText(config, JsonSerializer.Serialize(configuration,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        var app = new App(); app.InitializeComponent();
        int nombre = 0;
        int code = 0;
        void Verifier(bool condition, string message)
        { if (!condition) throw new Exception(message); nombre++; }
        void Echouer(Exception e) { Console.Error.WriteLine(e); code = 1; app.Shutdown(1); }
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            try
            {
                var principale = (MainWindow)app.MainWindow!;
                principale.Hide();
                var lignes = File.ReadAllLines(app.Journal.Chemin).Where(l => l.Contains(app.Journal.Session)).ToArray();
                Verifier(lignes.Count(l => l.Contains("[DEMARRAGE_OK]")) == 1, "Lancement réel journalisé une fois");
                Verifier(lignes.Count(l => l.Contains("[PARAMETRES_OK]")) == 1, "Paramètres chargés journalisés");
                Verifier(lignes.Count(l => l.Contains("[SYNCHRONISATIONS_OK]")) == 1, "Liste validée journalisée");
                Verifier(lignes.All(l => !l.Contains("[ERREUR]")), "Aucune fausse erreur au lancement");
                int avant = lignes.Count(l => l.Contains("[ENREGISTREMENT_OK]"));
                typeof(MainWindow).GetMethod("Enregistrer_Click", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(principale, new object[] { principale, new RoutedEventArgs() });
                // Les tâches Windows sont en cours d'application : la croix ne doit pas couper l'enregistrement.
                principale.Close();
                Verifier(new System.Windows.Interop.WindowInteropHelper(principale).Handle != IntPtr.Zero,
                    "Fermeture refusée pendant l'enregistrement");
                var debut = DateTime.UtcNow;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                timer.Tick += (_, _) =>
                {
                    try
                    {
                        if (!principale.IsEnabled)
                        {
                            if ((DateTime.UtcNow - debut).TotalSeconds > 10) throw new Exception("Enregistrement bloqué.");
                            return;
                        }
                        timer.Stop();
                        var apres = File.ReadAllLines(app.Journal.Chemin).Where(l => l.Contains(app.Journal.Session)).ToArray();
                        Verifier(apres.Count(l => l.Contains("[ENREGISTREMENT_OK]")) == avant + 1, "Un événement par sauvegarde réelle");
                        Verifier(apres.Any(l => l.Contains("[PLANIFICATIONS_OK]")), "Application des tâches distinguée de la sauvegarde JSON");
                        Verifier(File.Exists(config + ".bak"), "Sauvegarde JSON de sécurité conservée");
                        Verifier(LecteurConfiguration.Lire(File.ReadAllText(config)).Dossiers!.Count == 1, "JSON enregistré conforme");
                        app.Shutdown();
                    }
                    catch (Exception e) { timer.Stop(); Echouer(e); }
                };
                timer.Start();
            }
            catch (Exception e) { Echouer(e); }
        }));
        app.Run();
        if (code == 0) Console.WriteLine($"{nombre} vérifications du lancement et de l'enregistrement réussies.");
        return code;
    }
}
