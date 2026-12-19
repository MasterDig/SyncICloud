using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using SyncICloud.Interface;
using SyncICloud.Core;

internal static class VerificationVisionnageArchives
{
    public static void Executer()
    {
        string racine = Path.Combine(Path.GetTempPath(), "SyncICloud-lecture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(racine);
        int total = 0;
        void Verifier(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            total++;
        }
        try
        {
            var vide = new ArchivesJournaux(Path.Combine(racine, "absent"));
            Verifier(((TextBlock)vide.FindName("EtatArchives")).Text.Contains("Aucune archive"), "Dossier absent géré");
            var fenetreVide = new ArchivesJournaux(racine);
            Verifier(((TreeView)fenetreVide.FindName("ListeArchives")).Items.Count == 0, "Dossier vide géré");
            string fichier = Path.Combine(racine, "application_2026-10-14_ABC.log");
            const string session = "78a1f65f43fb47f2a506b864dec5ccda";
            string contenu = $"[session={session}] [SYNCHRONISATION_OK] Réussite\n[SYNCHRONISATION_ERREUR] Échec";
            File.WriteAllText(fichier, contenu);
            File.WriteAllText(Path.Combine(racine, "application_2026-10-12_DEF.log"), "ancien");
            File.WriteAllText(Path.Combine(racine, "application_2026-10-14_GHI.log"), "autre partie");
            File.WriteAllText(Path.Combine(racine, "application_2026-10-15_X.log.tmp"), "incomplet");
            File.WriteAllText(Path.Combine(racine, "application_2026-09-30.log"), "septembre");
            File.WriteAllText(Path.Combine(racine, "application_2025-12-31.log"), "année précédente");
            var liste = new ArchivesJournaux(racine);
            var arbre = (TreeView)liste.FindName("ListeArchives");
            var annee = (TreeViewItem)arbre.Items[0];
            var mois = (TreeViewItem)annee.Items[0];
            var elements = mois.Items.Cast<TreeViewItem>().Select(j => ((ToggleButton)j.Header).DataContext).ToArray();
            Verifier(arbre.Items.Count == 2 && ((ToggleButton)annee.Header).Content.ToString() == "2026"
                && ((ToggleButton)((TreeViewItem)arbre.Items[1]).Header).Content.ToString() == "2025", "Années triées par ordre décroissant");
            Verifier(annee.Items.Count == 2 && ((ToggleButton)mois.Header).Content.ToString() == "Octobre"
                && ((ToggleButton)((TreeViewItem)annee.Items[1]).Header).Content.ToString() == "Septembre", "Mois français triés par ordre décroissant");
            var boutonAnnee = (ToggleButton)annee.Header;
            var boutonMois = (ToggleButton)mois.Header;
            Verifier(!annee.IsExpanded && !mois.IsExpanded, "Branches initialement pliées");
            boutonAnnee.IsChecked = true;
            boutonMois.IsChecked = true;
            Verifier(annee.IsExpanded && mois.IsExpanded, "Dépliage par les boutons");
            liste.Measure(new Size(700, 520));
            liste.Arrange(new Rect(0, 0, 700, 520));
            liste.UpdateLayout();
            var boutonJour = (ToggleButton)((TreeViewItem)mois.Items[0]).Header;
            Verifier(boutonAnnee.ActualWidth > arbre.ActualWidth - 40
                && boutonMois.ActualWidth > arbre.ActualWidth - 60
                && boutonJour.ActualWidth > arbre.ActualWidth - 80,
                "Bandes colorées étirées à chaque niveau");
            var jour = (TreeViewItem)mois.Items[0];
            var texteIntegre = (RichTextBox)jour.Items[0];
            Verifier(!jour.IsExpanded && !new TextRange(texteIntegre.Document.ContentStart,
                texteIntegre.Document.ContentEnd).Text.Contains("Réussite"), "Archive non chargée avant dépliage");
            boutonJour.IsChecked = true;
            Verifier(jour.IsExpanded && new TextRange(texteIntegre.Document.ContentStart,
                texteIntegre.Document.ContentEnd).Text.Contains("Réussite"), "Dépliage et lecture directement sous la journée");
            string affichageArchive = new TextRange(texteIntegre.Document.ContentStart, texteIntegre.Document.ContentEnd).Text;
            Verifier(affichageArchive.Contains("[session=78a1f6]") && !affichageArchive.Contains(session),
                "Session abrégée à six caractères dans les archives");
            var couleursIntegrees = texteIntegre.Document.Blocks.OfType<Paragraph>().Single().Inlines.OfType<Run>().ToArray();
            Verifier(couleursIntegrees.Any(r => r.Text == "78a1f6"
                && r.Foreground is SolidColorBrush couleur && couleur.Color == Color.FromRgb(0x78, 0xa1, 0xf6)),
                "Les six caractères de session portent leur propre couleur hexadécimale");
            Verifier(texteIntegre.Background == Brushes.White && texteIntegre.IsReadOnly
                && couleursIntegrees.Any(r => r.Foreground == Brushes.LimeGreen)
                && couleursIntegrees.Any(r => r.Foreground == Brushes.Red), "Lecture intégrée sur fond blanc avec les couleurs");
            boutonJour.IsChecked = false;
            Verifier(!jour.IsExpanded, "Repliage du contenu de la journée");
            boutonMois.IsChecked = false;
            boutonAnnee.IsChecked = false;
            Verifier(!annee.IsExpanded && !mois.IsExpanded, "Repliage par les boutons");
            Verifier(((SolidColorBrush)boutonAnnee.Background).Color != ((SolidColorBrush)boutonMois.Background).Color,
                "Nuances distinctes pour années et mois");
            string Propriete(object objet, string nom) => objet.GetType().GetProperty(nom)!.GetValue(objet)!.ToString()!;
            Verifier(elements.Length == 2, "Une archive par jour, fichiers temporaires exclus");
            Verifier(Propriete(elements[0], "Libelle") == "Journal du 14/10/2026"
                && Propriete(elements[1], "Libelle") == "Journal du 12/10/2026", "Dates lisibles et tri décroissant");
            fichier = Path.Combine(racine, "application_2026-10-14.log");
            contenu = File.ReadAllText(fichier);
            Verifier(contenu.Contains("autre partie") && contenu.Contains("Réussite")
                && Directory.GetFiles(racine, "application_2026-10-14*.log").Length == 1,
                "Contenus fusionnés dans un seul fichier quotidien");
            var grille = (Grid)liste.Content;
            var boutons = grille.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().ToArray();
            Verifier(boutons.Length == 2 && boutons.All(b => !b.IsEnabled)
                && boutons[0].Content.ToString() == "Exporter en TXT"
                && boutons[1].Content.ToString() == "Exporter en HTML", "Deux exports désactivés sans sélection");
            boutonJour.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Verifier(jour.IsSelected && boutons.All(b => b.IsEnabled), "Clic sur la journée active les exports");
            boutonAnnee.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Verifier(annee.IsSelected && boutons.All(b => b.IsEnabled), "Sélection de l'année pour exporter ses archives");
            var sectionsExport = new[]
            {
                new SectionJournal("Journal <test>", $"[session={session}] [SYNCHRONISATION_OK] Réussi & terminé\n[SYNCHRONISATION_ERREUR] <script>alert('test')</script>"),
                new SectionJournal("Deuxième journal", "Autre journée")
            };
            string txtExport = ExporteurJournal.Texte(sectionsExport);
            string htmlExport = ExporteurJournal.Html(sectionsExport);
            Verifier(txtExport.Contains(session) && txtExport.Contains(sectionsExport[0].Texte)
                && txtExport.Contains("Autre journée"), "TXT conserve tous les textes et les sessions complètes");
            Verifier(htmlExport.Contains("<span class=\"ok\">[SYNCHRONISATION_OK]</span>")
                && htmlExport.Contains("<span class=\"erreur\">[SYNCHRONISATION_ERREUR]</span>")
                && htmlExport.Contains(".ok{color:#32cd32}") && htmlExport.Contains(".erreur{color:#ff0000}"),
                "HTML conserve les couleurs verte et rouge");
            Verifier(htmlExport.Contains("color:#78a1f6") && !htmlExport.Contains(session), "HTML utilise les sessions abrégées colorées");
            Verifier(!htmlExport.Contains("<script>") && htmlExport.Contains("&lt;script&gt;")
                && htmlExport.Contains("Journal &lt;test&gt;") && htmlExport.Contains("&amp;"),
                "Titres et contenu HTML échappés");
            var lecture = new Journaux(fichier, estArchive: true);
            var texte = (RichTextBox)lecture.FindName("TexteJournal");
            Verifier(((StackPanel)lecture.FindName("ZoneArchives")).Visibility == Visibility.Collapsed, "Pas de navigation récursive depuis une archive");
            var runs = texte.Document.Blocks.OfType<Paragraph>().Single().Inlines.OfType<Run>().ToArray();
            Verifier(runs.Any(r => r.Text == "[SYNCHRONISATION_OK]" && r.Foreground == Brushes.LimeGreen)
                && runs.Any(r => r.Text == "[SYNCHRONISATION_ERREUR]" && r.Foreground == Brushes.Red), "Couleurs conservées");
            Verifier(File.ReadAllText(fichier) == contenu && texte.IsReadOnly, "Consultation sans modification de l'archive");
            var courant = new Journaux(fichier);
            var texteCourant = (RichTextBox)courant.FindName("TexteJournal");
            string affichageCourant = new TextRange(texteCourant.Document.ContentStart, texteCourant.Document.ContentEnd).Text;
            Verifier(affichageCourant.Contains("[session=78a1f6]") && File.ReadAllText(fichier).Contains(session),
                "Session abrégée à l'écran et complète dans le fichier");
            Verifier(((StackPanel)courant.FindName("ZoneArchives")).Visibility == Visibility.Visible, "Bouton archives disponible depuis le journal");
            Console.WriteLine($"{total} vérifications de consultation des archives réussies.");
        }
        finally { Directory.Delete(racine, recursive: true); }
    }
}

