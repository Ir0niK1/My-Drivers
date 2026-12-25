"""Met les images étalonnées bout à bout, en JPEG : route.mjpg (la boucle de nuit) et matin.mjpg. python assembler.py dossier_png"""
import sys, os, glob
from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))
for nom, motif, qualite in (("route.mjpg", "[0-9]*.png", 66), ("matin.mjpg", "matin-*.png", 82)):
    with open(os.path.join(ICI, nom), "wb") as s:
        for f in sorted(glob.glob(os.path.join(sys.argv[1], motif))): Image.open(f).convert("RGB").save(s, "JPEG", quality=qualite, optimize=True)
    print(nom, os.path.getsize(os.path.join(ICI, nom)) // 1024, "Ko")
