using System; using System.Drawing; using System.Diagnostics;
class Vitesse { static void Main() {
 foreach (var v in new[]{new[]{1040,680,100},new[]{1652,1080,159},new[]{1872,1224,180}}) {
  float e=v[2]/100f; if (v[0]==1652) e=1.588f;
  using (var b=new Bitmap(v[0],v[1],System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using(var g=Graphics.FromImage(b)) {
   var a=new Avant.Decor(e); var zone=new Rectangle((int)(420*e),0,v[0]-(int)(420*e),(int)(490*e));
   for(int i=0;i<5;i++){g.SetClip(zone);a.Dessiner(g,0,i*.03,0);g.ResetClip();}
   var c=Stopwatch.StartNew(); for(int i=0;i<40;i++){g.SetClip(zone);a.Dessiner(g,0,i*.03,0);g.ResetClip();} Console.WriteLine("AVANT "+v[0]+"x"+v[1]+" "+c.ElapsedMilliseconds/40.0); }
  using (var t=new MesPilotes.Toile(v[0],v[1])) using(var g=Graphics.FromImage(t.Image)) {
   var a=new MesPilotes.Decor(e,v[0],v[1]);
   for(int i=0;i<5;i++){g.SetClip(a.Scene);a.Dessiner(g,t,0,i*.03,0);g.ResetClip();}
   var c=Stopwatch.StartNew(); for(int i=0;i<40;i++){g.SetClip(a.Scene);a.Dessiner(g,t,0,i*.03,0);g.ResetClip();} Console.WriteLine("APRES "+v[0]+"x"+v[1]+" "+c.ElapsedMilliseconds/40.0); }
 } } }
