using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using SyncICloud.Core;
using Microsoft.Win32;
using System.Text;
using System.Runtime.InteropServices;

namespace SyncICloud.Interface;

public partial class ArchivesJournaux : Window
{
    private EntreeArchive[] selectionExport = [];
    public ArchivesJournaux(string dossierArchives)
    {
        InitializeComponent();
        try
        {
            ArchivesJournal.Regrouper(dossierArchives);
            var fichiers = Directory.Exists(dossierArchives)
                ? Directory.GetFiles(dossierArchives, "application_*.log") : [];
            var archives = fichiers.Select(chemin => new EntreeArchive(chemin))
                .OrderByDescending(archive => archive.Date)
                .ThenBy(archive => archive.Chemin, StringComparer.Ordinal).ToList();
            foreach (var annee in archives.Where(a => a.Date != DateTime.MinValue).GroupBy(a => a.Date.Year))
            {
                var brancheAnnee = CreerBranche(annee.Key.ToString(CultureInfo.InvariantCulture), annee: true);
                brancheAnnee.Tag = annee.ToArray();
                foreach (var mois in annee.GroupBy(a => a.Date.Month))
                {
                    var culture = CultureInfo.GetCultureInfo("fr-FR");
                    string nomMois = culture.DateTimeFormat.GetMonthName(mois.Key);
                    var brancheMois = CreerBranche(culture.TextInfo.ToTitleCase(nomMois));
                    brancheMois.Tag = mois.ToArray();
                    foreach (var archive in mois) AjouterJour(brancheMois, archive);
                    brancheAnnee.Items.Add(brancheMois);
                }
                ListeArchives.Items.Add(brancheAnnee);
            }
            var sansDate = archives.Where(a => a.Date == DateTime.MinValue).ToList();
            if (sansDate.Count > 0)
            {
                var autres = CreerBranche("Autres archives");
                autres.Tag = sansDate.ToArray();
                foreach (var archive in sansDate) AjouterJour(autres, archive);
                ListeArchives.Items.Add(autres);
            }
            EtatArchives.Text = archives.Count == 0 ? "Aucune archive disponible pour le moment."
                : $"{archives.Count} archive(s) — les plus récentes en premier.";
        }
        catch (Exception erreur)
        {
            EtatArchives.Text = "Impossible de lire la liste des archives : " + erreur.Message;
        }
    }

    private static TreeViewItem CreerBranche(string libelle, bool annee = false)
    {
        var branche = new TreeViewItem();
        var bouton = new ToggleButton
        {
            Content = libelle,
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(annee ? "#96375D" : "#E4A8C3")),
            Foreground = annee ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x60, 0x25, 0x40))
        };
        bouton.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(TreeViewItem.IsExpanded))
        {
            Source = branche,
            Mode = BindingMode.TwoWay
        });
        branche.Header = bouton;
        bouton.Click += (_, _) => branche.IsSelected = true;
        return branche;
    }

    private void AjouterJour(TreeViewItem branche, EntreeArchive archive)
    {
        var jour = CreerBranche(archive.Libelle);
        jour.Tag = new[] { archive };
        var bouton = (ToggleButton)jour.Header;
        bouton.DataContext = archive;
        bouton.Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xDC, 0xE8));
        bouton.Foreground = new SolidColorBrush(Color.FromRgb(0x90, 0x36, 0x5E));
        var contenu = new RichTextBox
        {
            IsReadOnly = true,
            IsDocumentEnabled = true,
            Background = Brushes.White,
            Foreground = new SolidColorBrush(Color.FromRgb(0x30, 0x27, 0x31)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            Height = 300,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        jour.Items.Add(contenu);
        // Lire uniquement la journée dépliée, sans charger toutes les archives.
        jour.Expanded += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, jour)) AffichageJournal.Charger(contenu, archive.Chemin);
        };
        branche.Items.Add(jour);
    }

    private void SelectionArchive_Changed(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        var branche = e.NewValue as TreeViewItem;
        // Un clic dans le texte sélectionne son conteneur : remonter à la journée.
        while (branche is not null && branche.Tag is not EntreeArchive[])
            branche = ItemsControl.ItemsControlFromItemContainer(branche) as TreeViewItem;
        selectionExport = branche?.Tag as EntreeArchive[] ?? [];
        ExporterTxt.IsEnabled = ExporterHtml.IsEnabled = selectionExport.Length > 0;
        if (selectionExport.Length > 0 && branche?.Header is ToggleButton bouton)
            EtatArchives.Text = $"Sélection : {bouton.Content} — {selectionExport.Length} archive(s) à exporter.";
    }

    private void ExporterTxt_Click(object sender, RoutedEventArgs e) => Exporter(html: false);
    private void ExporterHtml_Click(object sender, RoutedEventArgs e) => Exporter(html: true);

    private void Exporter(bool html)
    {
        if (selectionExport.Length == 0) return;
        var selection = selectionExport.ToArray();
        var dialogue = new SaveFileDialog
        {
            Title = html ? "Exporter les archives en HTML" : "Exporter les archives en TXT",
            Filter = html ? "Page HTML (*.html)|*.html" : "Fichier texte (*.txt)|*.txt",
            DefaultExt = html ? ".html" : ".txt",
            FileName = "SyncICloud_archives_" + selection.Min(a => a.Date).ToString("yyyy-MM-dd")
                + (html ? ".html" : ".txt"),
            AddExtension = true,
            OverwritePrompt = true
        };
        dialogue.InitialDirectory = ObtenirDossierTelechargements();
        if (dialogue.ShowDialog(this) != true) return;
        string? temporaire = null;
        try
        {
            string cible = Path.GetFullPath(dialogue.FileName);
            if (selection.Any(a => string.Equals(Path.GetFullPath(a.Chemin), cible, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Choisis un autre fichier : une archive source ne peut pas être remplacée par son export.");
            var sections = selection.OrderBy(a => a.Date).Select(a =>
                new SectionJournal(a.Libelle, File.ReadAllText(a.Chemin, Encoding.UTF8))).ToArray();
            string contenu = html ? ExporteurJournal.Html(sections) : ExporteurJournal.Texte(sections);
            temporaire = cible + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporaire, contenu, new UTF8Encoding(false));
            File.Move(temporaire, cible, overwrite: true);
            EtatArchives.Text = $"Export terminé : {selection.Length} archive(s) vers {cible}";
        }
        catch (Exception erreur)
        {
            MessageBox.Show(this, "Impossible d'exporter les archives : " + erreur.Message,
                "Export des archives", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (temporaire is not null && File.Exists(temporaire))
            {
                try { File.Delete(temporaire); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static string ObtenirDossierTelechargements()
    {
        // Le dossier connu Windows respecte un éventuel déplacement par l'utilisateur.
        var identifiant = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr chemin = IntPtr.Zero;
        try
        {
            if (SHGetKnownFolderPath(ref identifiant, 0, IntPtr.Zero, out chemin) >= 0
                && Marshal.PtrToStringUni(chemin) is { Length: > 0 } dossier)
                return dossier;
        }
        finally { Marshal.FreeCoTaskMem(chemin); }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint flags, IntPtr token, out IntPtr path);

    private sealed class EntreeArchive
    {
        public string Chemin { get; }
        public DateTime Date { get; }
        public string Libelle => Date == DateTime.MinValue
            ? "Archive : " + Path.GetFileName(Chemin) : $"Journal du {Date:dd/MM/yyyy}";

        public EntreeArchive(string chemin)
        {
            Chemin = chemin;
            string nom = Path.GetFileName(chemin);
            if (nom.Length >= 22 && DateTime.TryParseExact(nom.Substring(12, 10),
                    "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                Date = date;
        }
    }
}
