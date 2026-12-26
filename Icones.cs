using System.Drawing;
using System.Drawing.Drawing2D;

namespace MesPilotes
{
    public enum Icone { Aucune, Note, Retour, Suite, Processeur, Graphique, Memoire, Disque, CarteMere, Reseau, Bluetooth, Son, Ecran, Batterie, Appareil, Logiciel, Calendrier, PleinEcran, Langue, Fiche, Propre, Horloge, Bouclier, Coche, Alerte, Recul, Telecharger }

    /// <summary>Les icônes de l'application, au trait, toutes sur la même grille de 24 et avec la même épaisseur.</summary>
    static class Icones
    {
        /// <summary>L'icône d'une catégorie de composant, dans son nom français (celui du code).</summary>
        public static Icone De(string categorie)
        {
            switch (categorie)
            {
                case "Processeur": return Icone.Processeur;
                case "Carte graphique": case "NVIDIA": return Icone.Graphique;
                case "Mémoire": return Icone.Memoire;
                case "Disque": case "Stockage": return Icone.Disque;
                case "Carte mère": case "BIOS": case "Chipset et carte mère": return Icone.CarteMere;
                case "Réseau": return Icone.Reseau;
                case "Bluetooth": return Icone.Bluetooth;
                case "Son": return Icone.Son;
                case "Écran": case "Windows": return Icone.Ecran;
                case "Batterie": return Icone.Batterie;
                case "Logiciel": return Icone.Logiciel;
                default: return Icone.Appareil;
            }
        }

        static PointF[] L(params float[] n) { var p = new PointF[n.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(n[2 * i], n[2 * i + 1]); return p; }

        public static void Dessiner(Graphics g, Icone icone, Color encre, float x, float y, float taille)
        {
            var avant = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y); g.ScaleTransform(taille / 24, taille / 24);
            using (var s = new Pen(encre, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(encre)) Tracer(g, icone, s, b);
            g.Restore(avant);
        }

        static void Cadre(Graphics g, Pen s, float x, float y, float l, float h, float r) { using (var p = Bouton.Gelule(new RectangleF(x, y, l, h), r)) g.DrawPath(s, p); }
        static void Pattes(Graphics g, Pen s, float a, float b, float debut, float pas, int n)
        {
            for (int i = 0; i < n; i++) { float t = debut + i * pas; g.DrawLine(s, t, a, t, a + 2.5f); g.DrawLine(s, t, b, t, b - 2.5f); g.DrawLine(s, a, t, a + 2.5f, t); g.DrawLine(s, b, t, b - 2.5f, t); }
        }

        static void Tracer(Graphics g, Icone icone, Pen s, Brush b)
        {
            switch (icone)
            {
                case Icone.Note: g.DrawLines(s, L(9, 17.5f, 9, 5.5f, 19, 3.5f, 19, 15.5f)); g.DrawEllipse(s, 4, 15, 5, 5); g.DrawEllipse(s, 14, 13, 5, 5); break;
                case Icone.Retour: g.DrawLines(s, L(14.5f, 5, 7.5f, 12, 14.5f, 19)); break;
                case Icone.Suite: g.DrawLines(s, L(9.5f, 5, 16.5f, 12, 9.5f, 19)); break;
                case Icone.Processeur: Cadre(g, s, 5.5f, 5.5f, 13, 13, 2.5f); Cadre(g, s, 9.5f, 9.5f, 5, 5, 1); Pattes(g, s, 3, 21, 9, 6, 2); break;
                case Icone.Graphique: Cadre(g, s, 3, 6, 18, 11, 2.5f); g.DrawEllipse(s, 5.8f, 8.8f, 5.4f, 5.4f); g.DrawEllipse(s, 12.8f, 8.8f, 5.4f, 5.4f); g.DrawLine(s, 6.5f, 17, 6.5f, 19.5f); g.DrawLine(s, 12.5f, 17, 12.5f, 19.5f); break;
                case Icone.Memoire: Cadre(g, s, 2.5f, 7, 19, 8, 2); g.DrawLine(s, 7, 10, 7, 12); g.DrawLine(s, 12, 10, 12, 12); g.DrawLine(s, 17, 10, 17, 12); g.DrawLine(s, 5.5f, 15, 5.5f, 18); g.DrawLine(s, 9.8f, 15, 9.8f, 18); g.DrawLine(s, 14.2f, 15, 14.2f, 18); g.DrawLine(s, 18.5f, 15, 18.5f, 18); break;
                case Icone.Disque: Cadre(g, s, 3.5f, 5, 17, 14, 3); g.DrawLine(s, 3.5f, 13.5f, 20.5f, 13.5f); g.FillEllipse(b, 15.5f, 15.2f, 2, 2); break;
                case Icone.CarteMere: Cadre(g, s, 3.5f, 3.5f, 17, 17, 3); Cadre(g, s, 7, 7, 5.5f, 5.5f, 1); g.DrawLine(s, 16.5f, 7, 16.5f, 12.5f); g.DrawLine(s, 7, 16.5f, 16.5f, 16.5f); break;
                case Icone.Reseau: g.DrawArc(s, 2, 5.5f, 20, 20, 225, 90); g.DrawArc(s, 5.5f, 9, 13, 13, 225, 90); g.DrawArc(s, 9, 12.5f, 6, 6, 225, 90); g.FillEllipse(b, 10.8f, 16.6f, 2.4f, 2.4f); break;
                case Icone.Bluetooth: g.DrawLines(s, L(7, 8, 17, 16, 12, 20.5f, 12, 3.5f, 17, 8, 7, 16)); break;
                case Icone.Son: g.DrawPolygon(s, L(3.5f, 9.5f, 7, 9.5f, 11.5f, 5.5f, 11.5f, 18.5f, 7, 14.5f, 3.5f, 14.5f)); g.DrawArc(s, 9.5f, 8, 8, 8, -45, 90); g.DrawArc(s, 6.5f, 5, 14, 14, -45, 90); break;
                case Icone.Ecran: Cadre(g, s, 3, 4, 18, 12.5f, 2.5f); g.DrawLine(s, 12, 16.5f, 12, 20); g.DrawLine(s, 8, 20, 16, 20); break;
                case Icone.Batterie: Cadre(g, s, 2.5f, 7.5f, 16.5f, 9, 2.5f); g.DrawLine(s, 21.5f, 10.5f, 21.5f, 13.5f); g.DrawLine(s, 6, 10.5f, 6, 13.5f); g.DrawLine(s, 9.5f, 10.5f, 9.5f, 13.5f); break;
                case Icone.Appareil: g.DrawLine(s, 9, 3.5f, 9, 8); g.DrawLine(s, 15, 3.5f, 15, 8); g.DrawArc(s, 6, 5.5f, 12, 11, 0, 180); g.DrawLines(s, L(6, 11, 6, 8, 18, 8, 18, 11)); g.DrawLine(s, 12, 16.5f, 12, 20.5f); break;
                case Icone.Logiciel: Cadre(g, s, 4, 4, 6.5f, 6.5f, 2); Cadre(g, s, 13.5f, 4, 6.5f, 6.5f, 2); Cadre(g, s, 4, 13.5f, 6.5f, 6.5f, 2); Cadre(g, s, 13.5f, 13.5f, 6.5f, 6.5f, 2); break;
                case Icone.Calendrier: Cadre(g, s, 3.5f, 5, 17, 15, 3); g.DrawLine(s, 3.5f, 10, 20.5f, 10); g.DrawLine(s, 8, 3, 8, 6.5f); g.DrawLine(s, 16, 3, 16, 6.5f); g.FillEllipse(b, 14.5f, 14, 2.6f, 2.6f); break;
                case Icone.PleinEcran: g.DrawLines(s, L(4, 9, 4, 4, 9, 4)); g.DrawLines(s, L(15, 4, 20, 4, 20, 9)); g.DrawLines(s, L(20, 15, 20, 20, 15, 20)); g.DrawLines(s, L(9, 20, 4, 20, 4, 15)); break;
                case Icone.Langue: g.DrawEllipse(s, 3.5f, 3.5f, 17, 17); g.DrawEllipse(s, 8, 3.5f, 8, 17); g.DrawLine(s, 3.5f, 12, 20.5f, 12); break;
                case Icone.Fiche: Cadre(g, s, 5, 3, 14, 18, 2.5f); g.DrawLine(s, 8.5f, 8, 15.5f, 8); g.DrawLine(s, 8.5f, 12, 15.5f, 12); g.DrawLine(s, 8.5f, 16, 12.5f, 16); break;
                case Icone.Propre: g.DrawPolygon(s, L(10, 5, 11.7f, 11.3f, 18, 13, 11.7f, 14.7f, 10, 21, 8.3f, 14.7f, 2, 13, 8.3f, 11.3f)); g.DrawLine(s, 18.5f, 3, 18.5f, 8); g.DrawLine(s, 16, 5.5f, 21, 5.5f); break;
                case Icone.Horloge: g.DrawEllipse(s, 3.5f, 3.5f, 17, 17); g.DrawLines(s, L(12, 7.5f, 12, 12, 15.5f, 14)); break;
                case Icone.Bouclier:
                    using (var p = new GraphicsPath()) { p.AddLine(12, 3, 19.5f, 5.8f); p.AddBezier(19.5f, 5.8f, 19.8f, 13.5f, 17, 18.5f, 12, 21); p.AddBezier(12, 21, 7, 18.5f, 4.2f, 13.5f, 4.5f, 5.8f); p.CloseFigure(); g.DrawPath(s, p); }
                    g.DrawLines(s, L(8.8f, 12, 11.2f, 14.3f, 15.3f, 9.6f)); break;
                case Icone.Coche: g.DrawEllipse(s, 3.5f, 3.5f, 17, 17); g.DrawLines(s, L(8, 12.2f, 10.9f, 15, 16, 9.2f)); break;
                case Icone.Alerte: g.DrawEllipse(s, 3.5f, 3.5f, 17, 17); g.DrawLine(s, 12, 7.8f, 12, 12.6f); g.FillEllipse(b, 10.9f, 15, 2.2f, 2.2f); break;
                case Icone.Recul: g.DrawLines(s, L(8, 4.5f, 4, 8.5f, 8, 12.5f)); g.DrawLine(s, 4, 8.5f, 14.5f, 8.5f); g.DrawArc(s, 9, 8.5f, 11, 11, -90, 180); g.DrawLine(s, 14.5f, 19.5f, 8, 19.5f); break;
                case Icone.Telecharger: g.DrawLine(s, 12, 3.5f, 12, 15); g.DrawLines(s, L(7.5f, 10.5f, 12, 15, 16.5f, 10.5f)); g.DrawLine(s, 4.5f, 20, 19.5f, 20); break;
            }
        }
    }
}
