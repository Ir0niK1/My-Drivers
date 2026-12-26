using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace MesPilotes
{
    /// <summary>
    /// Ce qu'un pilote apporte, en une phrase, d'après les notes de version du fabricant.
    /// On ne garde que ce qui se dit sans traduire : les jeux pris en charge et le nombre de bugs corrigés. Le détail reste en lien.
    /// </summary>
    public static class Nouveautes
    {
        static string Nu(string h) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(h, "<[^>]+>", " ")), @"\s+", " ").Trim(); }

        static List<string> Puces(string html) { return Regex.Matches(html, @"<li\b[^>]*>(.*?)</li>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Cast<Match>().Select(m => Nu(m.Groups[1].Value)).Where(x => x != "").ToList(); }

        public static string Phrase(List<string> jeux, int bugs)
        {
            jeux = jeux.Where(j => j.Length > 1 && j.Length < 70).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var r = new List<string>();
            if (jeux.Count > 0)
            {
                var l = jeux.Take(3).ToList(); int reste = jeux.Count - l.Count;
                string fin = reste > 0 ? reste + (reste == 1 ? L.T(" autre jeu", " other game") : L.T(" autres jeux", " other games")) : l.Count > 1 ? l.Last() : "";
                if (reste == 0 && l.Count > 1) l.RemoveAt(l.Count - 1);
                r.Add(L.T("Prêt pour ", "Ready for ") + string.Join(", ", l) + (fin == "" ? "" : L.T(" et ", " and ") + fin) + ".");
            }
            if (bugs > 0) r.Add(bugs == 1 ? L.T("1 bug corrigé.", "1 bug fixed.") : bugs + L.T(" bugs corrigés.", " bugs fixed."));
            return string.Join(" ", r);
        }

        public static string Nvidia(string notes)
        {
            var jeux = new List<string>();
            var titre = Regex.Match(notes, @"Game Ready for ([^<]+)", RegexOptions.IgnoreCase); if (titre.Success) jeux.Add(Nu(titre.Groups[1].Value));
            // « … RTX technologies including A, B, and C. »
            var suite = Regex.Match(Nu(notes), @"new games[^.]*? including (.+?)\.(\s|$)", RegexOptions.IgnoreCase);
            if (suite.Success) jeux.AddRange(Regex.Split(suite.Groups[1].Value, @",\s*and\s+|,\s*|\s+and\s+").Select(x => x.Trim()));
            int bugs = Regex.Matches(notes, @"<b>\s*Fixed [^<]*Bugs?\s*</b>(.*?)(?=<b>|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline).Cast<Match>().Sum(m => Puces(m.Groups[1].Value).Count);
            return Phrase(jeux, bugs);
        }

        /// <summary>« 26.12.1 » : l'adresse des notes suit toujours la même forme.</summary>
        public static string PageAmd(string version) { return "https://www.amd.com/en/resources/support-articles/release-notes/RN-RAD-WIN-" + version.Replace('.', '-') + ".html"; }

        public static string Amd(string html)
        {
            Func<string, List<string>> partie = titre =>
            {
                var m = Regex.Match(html, @">\s*" + titre + @"\s*(?:</[^>]+>\s*)*(?:<br\s*/?>\s*)*<ul[^>]*>(.*?)</ul>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                return m.Success ? Puces(m.Groups[1].Value) : new List<string>();
            };
            return Phrase(partie("New Game Support"), partie("Fixed Issues").Count);
        }
    }
}
