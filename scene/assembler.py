"""Rassemble les images étalonnées pour l'application. python assembler.py dossier_images [qualité]   (demande ffmpeg et pillow)

  route.mp4    le trajet de nuit, en H.264 ; plus la qualité est basse, plus c'est net et lourd (23 par défaut)
  nuit.mjpg    les endroits où la voiture s'arrête, de nuit, en JPEG mis bout à bout
  matin.mjpg   les mêmes au petit matin
"""
import sys, os, glob, subprocess
from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__)); de = sys.argv[1]; crf = sys.argv[2] if len(sys.argv) > 2 else "23"
fin = os.path.splitext(glob.glob(os.path.join(de, "[0-9]*"))[0])[1]
ARRETS = (80, 260, 800, 980, 1180, 1360)
# Valeurs de 0 à 255 (pas 16 à 235) et aq-mode 3 : les dégradés sombres gardent leurs nuances.
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-i", os.path.join(de, "%04d" + fin), "-vf", "scale=1920:800:out_color_matrix=bt709:out_range=full,format=yuv420p",
    "-c:v", "libx264", "-preset", "veryslow", "-tune", "film", "-crf", crf, "-bf", "2", "-g", "240", "-x264-params", "aq-mode=3:fullrange=on", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "pc", "-an", "-movflags", "+faststart", os.path.join(ICI, "route.mp4")], check=True)
for nom, motif, qualite in (("nuit.mjpg", "%04d", 80), ("matin.mjpg", "matin-%04d", 82)):
    with open(os.path.join(ICI, nom), "wb") as s:
        for n in ARRETS: Image.open(os.path.join(de, motif % n + fin)).convert("RGB").resize((1920, 800), Image.LANCZOS).save(s, "JPEG", quality=qualite, optimize=True)
for nom in ("route.mp4", "nuit.mjpg", "matin.mjpg"): print(nom, os.path.getsize(os.path.join(ICI, nom)) // 1024, "Ko")
