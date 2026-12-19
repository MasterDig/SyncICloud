using System.Windows;

namespace SyncICloud.Interface;

public partial class APropos : Window
{
    public APropos()
    {
        InitializeComponent();
    }

    private void Fermer_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}