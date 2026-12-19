using System.IO;
using System.Windows;

namespace SyncICloud.Interface;

public partial class Journaux : Window
{
    private readonly string cheminJournal;

    public Journaux(string cheminJournal, bool estArchive = false)
    {
        this.cheminJournal = cheminJournal;
        InitializeComponent();
        if (estArchive)
        {
            Title = "Archive — SyncICloud";
            ZoneArchives.Visibility = Visibility.Collapsed;
        }
        AffichageJournal.Charger(TexteJournal, cheminJournal);
    }

    private void VoirArchives_Click(object sender, RoutedEventArgs e)
    {
        new ArchivesJournaux(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(cheminJournal))!, "archives"))
            { Owner = this }.ShowDialog();
    }

}

