using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SyncICloud.Core;

public sealed record SectionJournal(string Titre, string Texte);

public static class ExporteurJournal
{
    public static string Texte(IEnumerable<SectionJournal> sections) => string.Join(
        Environment.NewLine + Environment.NewLine,
        sections.Select(s => s.Titre + Environment.NewLine + s.Texte));

    public static string Html(IEnumerable<SectionJournal> sections)
    {
        var resultat = new StringBuilder("<!doctype html><html lang=\"fr\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            + "<title>Archives — SyncICloud</title><style>"
            + "body{font-family:Segoe UI,sans-serif;background:#f7f5f7;color:#302731;margin:24px}"
            + "h1,h2{color:#96375d}pre{background:white;padding:16px;overflow:auto;border:1px solid #e9e0e6}"
            + ".ok{color:#32cd32}.erreur{color:#ff0000}</style></head><body>"
            + "<h1>Archives des journaux — SyncICloud</h1>");
        foreach (var section in sections)
        {
            resultat.Append("<h2>").Append(WebUtility.HtmlEncode(section.Titre)).Append("</h2><pre>");
            int position = 0;
            foreach (Match marqueur in Regex.Matches(section.Texte,
                         @"\[SYNCHRONISATION_(?:OK|ERREUR)\]|\[session=([0-9a-fA-F]{6})[0-9a-fA-F]{26}\]"))
            {
                resultat.Append(WebUtility.HtmlEncode(section.Texte[position..marqueur.Index]));
                if (marqueur.Groups[1].Success)
                {
                    string session = marqueur.Groups[1].Value;
                    resultat.Append("[session=<span style=\"color:#").Append(session).Append("\">")
                        .Append(session).Append("</span>]");
                }
                else
                    resultat.Append("<span class=\"")
                        .Append(marqueur.Value == "[SYNCHRONISATION_OK]" ? "ok" : "erreur")
                        .Append("\">").Append(WebUtility.HtmlEncode(marqueur.Value)).Append("</span>");
                position = marqueur.Index + marqueur.Length;
            }
            resultat.Append(WebUtility.HtmlEncode(section.Texte[position..])).Append("</pre>");
        }
        return resultat.Append("<footer>EchoJu Soft — SyncICloud</footer></body></html>").ToString();
    }
}
