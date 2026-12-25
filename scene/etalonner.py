"""Étalonne les images rendues : halo optique, courbe de film, teintes nuit. python etalonner.py dossier_exr dossier_png [--jpeg] [--part 0/3]"""
import sys, os, glob
import numpy as np, bpy

def lire(f):
    im = bpy.data.images.load(f); im.colorspace_settings.name = "Non-Color"
    l, h = im.size; p = np.empty(l * h * 4, np.float32); im.pixels.foreach_get(p); bpy.data.images.remove(im)
    return p.reshape(h, l, 4)[::-1, :, :3].copy()

def flou(x, r):
    """Trois moyennes glissantes : presque une gaussienne."""
    for _ in range(3):
        for axe in (0, 1):
            p = np.pad(x, [(r + 1, r) if i == axe else (0, 0) for i in range(3)], mode="edge"); c = np.cumsum(p, axe, dtype=np.float64); n = x.shape[axe]
            x = ((np.take(c, range(2 * r + 1, 2 * r + 1 + n), axe) - np.take(c, range(0, n), axe)) / (2 * r + 1)).astype(np.float32)
    return x

def reduire(x, k):
    h, l = x.shape[0] // k * k, x.shape[1] // k * k; return x[:h, :l].reshape(h // k, k, l // k, k, 3).mean((1, 3))

def agrandir(x, h, l):
    yy = np.clip((np.arange(h) + .5) * x.shape[0] / h - .5, 0, x.shape[0] - 1); xx = np.clip((np.arange(l) + .5) * x.shape[1] / l - .5, 0, x.shape[1] - 1)
    y0, x0 = yy.astype(int), xx.astype(int); y1, x1 = np.minimum(y0 + 1, x.shape[0] - 1), np.minimum(x0 + 1, x.shape[1] - 1); fy, fx = (yy - y0)[:, None, None], (xx - x0)[None, :, None]
    return (x[y0][:, x0] * (1 - fx) + x[y0][:, x1] * fx) * (1 - fy) + (x[y1][:, x0] * (1 - fx) + x[y1][:, x1] * fx) * fy

def etalonner(x, matin=False):
    h, l = x.shape[:2]; e = l / 1920
    clair = x * np.minimum(1, 30.0 / (x.max(2, keepdims=True) + 1e-6)); q = reduire(clair, 4)
    vif = q * (q.max(2, keepdims=True) > .35)
    lueur = sum(p * agrandir(flou(vif, max(1, int(r * e / 4))), h, l) for r, p in ((7, .10), (26, .075), (90, .055)))
    x = x + lueur * (.35 if matin else 1.0)
    x = x * (1.6 if matin else 1.25)
    film = lambda v: np.clip((v * (2.51 * v + .03)) / (v * (2.43 * v + .59) + .14), 0, 1)
    # Une lumière très forte garde sa couleur au lieu de virer au blanc.
    m = x.max(2, keepdims=True) + 1e-6; x = (.86 * x / m * film(m) + .14 * film(x)) ** (1 / 2.2)
    lum = (x * (.25, .6, .15)).sum(2, keepdims=True)
    ombre, haute = np.clip(1 - lum * 2.2, 0, 1), np.clip(lum * 1.6 - .5, 0, 1)
    if not matin: x = x + ombre * np.array([-.010, .004, .010]) + haute * np.array([.02, .0, -.03])
    x = (x - .035) / .965   # des noirs vraiment noirs
    return np.clip(x, 0, 1).astype(np.float32)

def ecrire(x, f):
    """Enregistre avec Blender lui-même : rien d'autre à installer sur la machine de calcul."""
    h, l = x.shape[:2]; im = bpy.data.images.new("sortie", l, h); p = np.ones((h, l, 4), np.float32); p[:, :, :3] = x[::-1]
    im.pixels.foreach_set(p.ravel()); im.file_format = "JPEG" if f.endswith(".jpg") else "PNG"; im.save(filepath=f, quality=95); bpy.data.images.remove(im)

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    de, vers = map(os.path.abspath, args[:2]); os.makedirs(vers, exist_ok=True); fin = ".jpg" if "--jpeg" in args else ".png"
    k, n = map(int, args[args.index("--part") + 1].split("/")) if "--part" in args else (0, 1)
    for f in sorted(glob.glob(de + "/*.exr"))[k::n]:
        if "_encours" in f: continue
        s = os.path.join(vers, os.path.basename(f)[:-4] + fin)
        if "--tout" not in args and os.path.exists(s) and os.path.getmtime(s) > os.path.getmtime(f): continue
        x = etalonner(lire(f), "matin" in f); g = np.random.default_rng(1).random(x.shape[:2])[:, :, None]
        ecrire(np.floor(x * 255 + g).clip(0, 255) / 255, s)
