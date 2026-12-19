using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SyncICloud.Interface;

internal static class AffichageJournal
{
    public static void Charger(RichTextBox zone, string chemin)
    {
        string texte;
        try
        {
            using var fichier = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var lecteur = new StreamReader(fichier, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            texte = lecteur.ReadToEnd();
        }
        catch (FileNotFoundException) { texte = "Aucun journal disponible pour le moment."; }
        catch (DirectoryNotFoundException) { texte = "Aucun journal disponible pour le moment."; }
        catch (Exception erreur) { texte = "Impossible de lire le journal : " + erreur.Message; }

        // Raccourci visuel uniquement : le fichier garde son identifiant complet.
        texte = Regex.Replace(texte, @"\[session=([0-9a-fA-F]{6})[0-9a-fA-F]{26}\]", "[session=$1]");

        var paragraphe = new Paragraph { Margin = new Thickness(0) };
        int position = 0;
        foreach (Match marqueur in Regex.Matches(texte,
                     @"\[SYNCHRONISATION_(?:OK|ERREUR)\]|(?<=\[session=)[0-9a-fA-F]{6}(?=\])"))
        {
            paragraphe.Inlines.Add(new Run(texte[position..marqueur.Index]));
            paragraphe.Inlines.Add(new Run(marqueur.Value)
            {
                Foreground = marqueur.Value switch
                {
                    "[SYNCHRONISATION_OK]" => Brushes.LimeGreen,
                    "[SYNCHRONISATION_ERREUR]" => Brushes.Red,
                    _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + marqueur.Value))
                }
            });
            position = marqueur.Index + marqueur.Length;
        }
        paragraphe.Inlines.Add(new Run(texte[position..]));
        var mesure = new FormattedText(texte, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(zone.FontFamily,
                FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            zone.FontSize, zone.Foreground, VisualTreeHelper.GetDpi(zone).PixelsPerDip);
        zone.Document = new FlowDocument(paragraphe)
        {
            PagePadding = new Thickness(0),
            PageWidth = Math.Max(1, mesure.WidthIncludingTrailingWhitespace + 20)
        };
    }
}
