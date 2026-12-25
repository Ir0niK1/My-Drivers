"""Scène 3D de My Drivers : un boulevard mouillé, la nuit. Rendue avec Blender (pip install bpy==5.2.5).

  python route.py sortie/ --images 0-89 --large 1920 --echantillons 96 --gpu  la boucle de nuit
  python route.py sortie/ --images 12,42,72 --matin                           les trois endroits où la voiture s'arrête, au petit matin

Le décor se répète tous les PAS mètres : après IMAGES images, on retombe exactement sur la première.
"""
import argparse, math, os, random, sys, time
import bpy

PAS, IMAGES, BLOCS = 90.0, 90, 8
p = argparse.ArgumentParser()
p.add_argument("sortie"); p.add_argument("--images", default="0"); p.add_argument("--large", type=int, default=1920)
p.add_argument("--echantillons", type=int, default=48); p.add_argument("--matin", action="store_true"); p.add_argument("--fils", type=int, default=0); p.add_argument("--gpu", action="store_true")
a = p.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else None)   # « blender -b --python route.py -- sortie … »
os.makedirs(a.sortie, exist_ok=True)
MATIN = a.matin

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.preferences.addon_enable(module="cycles")
sc = bpy.context.scene
col = sc.collection
hasard = random.Random(5)


# ------------------------------------------------------------------ petits outils
class N:
    """Raccourcis pour écrire un matériau en nœuds."""
    def __init__(s, nom):
        s.m = bpy.data.materials.new(nom)
        try: s.m.use_nodes = True
        except Exception: pass
        s.t = s.m.node_tree; s.t.nodes.clear()
        s.sortie = s.t.nodes.new("ShaderNodeOutputMaterial")
    def n(s, genre, **k):
        x = s.t.nodes.new("ShaderNode" + genre)
        for c, v in k.items(): setattr(x, c, v)
        return x
    def lier(s, de, vers): s.t.links.new(de, vers)
    def math(s, op, x, y=None, z=None):
        n = s.n("Math", operation=op)
        for i, v in enumerate((x, y, z)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: s.lier(v, n.inputs[i])
        return n.outputs[0]
    def fin(s, surface, loin=1.0):
        """Ajoute la brume : plus c'est loin, plus ça se fond dans la lueur de la ville."""
        d = s.n("CameraData").outputs["View Distance"]
        f = s.math("SUBTRACT", 1.0, s.math("EXPONENT", s.math("DIVIDE", d, -430.0 * loin)))
        z = s.n("SeparateXYZ"); s.lier(s.n("NewGeometry").outputs["Position"], z.inputs[0])
        h = s.math("EXPONENT", s.math("DIVIDE", s.math("MAXIMUM", z.outputs[2], 0.0), -85.0 if not MATIN else -120.0))
        c = s.n("MixRGB"); s.lier(h, c.inputs[0])
        c.inputs[1].default_value = (0.004, 0.013, 0.018, 1) if not MATIN else (0.16, 0.24, 0.27, 1)
        c.inputs[2].default_value = (0.062, 0.030, 0.014, 1) if not MATIN else (0.85, 0.46, 0.22, 1)
        e = s.n("Emission"); s.lier(c.outputs[0], e.inputs[0])
        vue = s.n("LightPath").outputs["Is Camera Ray"]
        mel = s.n("MixShader"); s.lier(s.math("MULTIPLY", f, vue), mel.inputs[0]); s.lier(surface, mel.inputs[1]); s.lier(e.outputs[0], mel.inputs[2])
        s.lier(mel.outputs[0], s.sortie.inputs[0])
        return s.m


def objet(nom, sommets, faces, mat, attr=None):
    m = bpy.data.meshes.new(nom); m.from_pydata(sommets, [], faces); m.materials.append(mat)
    if attr is not None:
        at = m.attributes.new("graine", "FLOAT", "POINT"); at.data.foreach_set("value", attr)
    m.update(); return m


def poser(m, x=0, y=0, z=0, rz=0, parent=None):
    o = bpy.data.objects.new(m.name, m); o.location = (x, y, z); o.rotation_euler[2] = rz
    if parent: o.parent = parent
    col.objects.link(o); return o


class Tas:
    """Accumule des pavés dans un seul maillage."""
    def __init__(s): s.v, s.f, s.a = [], [], []
    def pave(s, x0, x1, y0, y1, z0, z1, graine=0.0):
        i = len(s.v)
        s.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        s.f += [(i, i+1, i+5, i+4), (i+1, i+2, i+6, i+5), (i+2, i+3, i+7, i+6), (i+3, i, i+4, i+7), (i+4, i+5, i+6, i+7)]
        s.a += [graine] * 8
    def tube(s, pts, r, n=6, graine=0.0):
        i0 = len(s.v)
        for k, (x, y, z) in enumerate(pts):
            rr = r[k] if isinstance(r, (list, tuple)) else r
            q = pts[min(k+1, len(pts)-1)]; o = pts[max(k-1, 0)]
            d = [q[j]-o[j] for j in range(3)]; l = math.sqrt(sum(c*c for c in d)) or 1; d = [c/l for c in d]
            u = (d[2], 0, -d[0]) if abs(d[1]) < .9 else (1, 0, 0); lu = math.sqrt(sum(c*c for c in u)) or 1; u = [c/lu for c in u]
            w = (d[1]*u[2]-d[2]*u[1], d[2]*u[0]-d[0]*u[2], d[0]*u[1]-d[1]*u[0])
            for j in range(n):
                t = 2*math.pi*j/n; s.v.append((x+rr*(u[0]*math.cos(t)+w[0]*math.sin(t)), y+rr*(u[1]*math.cos(t)+w[1]*math.sin(t)), z+rr*(u[2]*math.cos(t)+w[2]*math.sin(t)))); s.a.append(graine)
        for k in range(len(pts)-1):
            for j in range(n): s.f.append((i0+k*n+j, i0+k*n+(j+1) % n, i0+(k+1)*n+(j+1) % n, i0+(k+1)*n+j))
    def maille(s, nom, mat): return objet(nom, s.v, s.f, mat, s.a)


# ------------------------------------------------------------------ matériaux
def lumiere(nom, c, force, loin=1.0):
    n = N(nom); e = n.n("Emission"); e.inputs[0].default_value = (*c, 1); e.inputs[1].default_value = force
    return n.fin(e.outputs[0], loin)


def mat_simple(nom, c, rug, metal=0.0):
    n = N(nom); b = n.n("BsdfPrincipled"); b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = rug; b.inputs["Metallic"].default_value = metal
    return n.fin(b.outputs[0])


def mat_immeuble(nom, pas_x, pas_z, allumees, force, loin=1.0, vitre=0.72, froid=1.0):
    """Façade : une grille de fenêtres, chacune allumée ou non, avec sa teinte et sa force."""
    n = N(nom); co = n.n("TexCoord").outputs["Object"]; s = n.n("SeparateXYZ"); n.lier(co, s.inputs[0])
    g = n.n("Attribute", attribute_name="graine").outputs["Fac"]
    no = n.n("SeparateXYZ"); n.lier(n.n("TexCoord").outputs["Normal"], no.inputs[0])
    cote = n.math("GREATER_THAN", n.math("ABSOLUTE", no.outputs[0]), .5); dessus = n.math("GREATER_THAN", no.outputs[2], .5)
    u = n.math("ADD", n.math("MULTIPLY", s.outputs[1], cote), n.math("MULTIPLY", s.outputs[0], n.math("SUBTRACT", 1.0, cote)))
    u = n.math("DIVIDE", n.math("ADD", u, 1000.0), pas_x); v = n.math("DIVIDE", s.outputs[2], pas_z)
    cel = n.n("CombineXYZ"); n.lier(n.math("FLOOR", u), cel.inputs[0]); n.lier(n.math("FLOOR", v), cel.inputs[1]); n.lier(n.math("ADD", n.math("MULTIPLY", g, 97.0), n.math("MULTIPLY", cote, 13.0)), cel.inputs[2])
    bruit = n.n("TexWhiteNoise", noise_dimensions="3D"); n.lier(cel.outputs[0], bruit.inputs[0])
    tirage = n.n("SeparateColor"); n.lier(bruit.outputs["Color"], tirage.inputs[0])
    # Des étages entiers restent allumés (bureaux), d'autres sont vides.
    et = n.n("CombineXYZ"); n.lier(n.math("FLOOR", v), et.inputs[0]); n.lier(n.math("MULTIPLY", g, 31.0), et.inputs[1])
    etage = n.n("TexWhiteNoise", noise_dimensions="2D"); n.lier(et.outputs[0], etage.inputs[0])
    seuil = n.math("MULTIPLY", allumees, n.math("ADD", .35, n.math("MULTIPLY", n.math("POWER", etage.outputs[0], 3.0), 2.6)))
    allume = n.math("LESS_THAN", tirage.outputs[0], seuil)
    fu, fv = n.math("FRACT", u), n.math("FRACT", v); b = (1 - vitre) / 2
    cadre = n.math("MULTIPLY", n.math("MULTIPLY", n.math("GREATER_THAN", fu, b), n.math("LESS_THAN", fu, 1 - b)), n.math("MULTIPLY", n.math("GREATER_THAN", fv, .3), n.math("LESS_THAN", fv, .86)))
    cadre = n.math("MULTIPLY", cadre, n.math("SUBTRACT", 1.0, dessus))
    teinte = n.n("ValToRGB"); r = teinte.color_ramp
    r.elements[0].position = 0; r.elements[0].color = (1, .42, .12, 1); r.elements[1].position = 1; r.elements[1].color = (.22, .85, .8, 1)
    for pos, c in ((.45, (1, .58, .24, 1)), (.72, (1, .8, .55, 1)), (.86, (.75, .95, .9, 1))): r.elements.new(pos).color = c
    n.lier(n.math("MULTIPLY", tirage.outputs[1], froid), teinte.inputs[0])
    puiss = n.math("MULTIPLY", n.math("MULTIPLY", allume, cadre), n.math("MULTIPLY", n.math("MULTIPLY", force, n.math("ADD", .3, n.math("MULTIPLY", n.math("FRACT", n.math("MULTIPLY", g, 53.0)), 1.0))), n.math("ADD", .12, n.math("POWER", tirage.outputs[2], 2.5))))
    e = n.n("Emission"); n.lier(teinte.outputs[0], e.inputs[0]); n.lier(puiss, e.inputs[1])
    mur = n.n("BsdfPrincipled"); mur.inputs["Base Color"].default_value = (.018, .024, .027, 1)
    n.lier(n.math("SUBTRACT", .65, n.math("MULTIPLY", cadre, .5)), mur.inputs["Roughness"])
    add = n.n("AddShader"); n.lier(mur.outputs[0], add.inputs[0]); n.lier(e.outputs[0], add.inputs[1])
    return n.fin(add.outputs[0], loin)


def mat_route():
    n = N("bitume"); s = n.n("SeparateXYZ"); n.lier(n.n("TexCoord").outputs["Object"], s.inputs[0])
    # Le bruit est enroulé sur un cylindre d'un PAS de tour : la route se raccorde avec elle-même.
    ang = n.math("MULTIPLY", s.outputs[1], 2 * math.pi / PAS); R = PAS / (2 * math.pi)
    c = n.n("CombineXYZ"); n.lier(s.outputs[0], c.inputs[0]); n.lier(n.math("MULTIPLY", n.math("COSINE", ang), R), c.inputs[1]); n.lier(n.math("MULTIPLY", n.math("SINE", ang), R), c.inputs[2])
    def bruit(ech, det):
        b = n.n("TexNoise"); b.inputs["Scale"].default_value = ech; b.inputs["Detail"].default_value = det; n.lier(c.outputs[0], b.inputs["Vector"]); return b.outputs[0]
    flaque = n.n("ValToRGB"); flaque.color_ramp.elements[0].position = .33; flaque.color_ramp.elements[1].position = .56; n.lier(bruit(.55, 4), flaque.inputs[0])
    grain, gros = bruit(28, 4), bruit(3.2, 5)
    sec = flaque.outputs[0]
    b = n.n("BsdfPrincipled")
    base = n.n("MixRGB"); n.lier(gros, base.inputs[0]); base.inputs[1].default_value = (.006, .008, .009, 1); base.inputs[2].default_value = (.026, .029, .03, 1)
    # Marquages usés
    x, y = s.outputs[0], s.outputs[1]
    def bande(cx, l): return n.math("LESS_THAN", n.math("ABSOLUTE", n.math("SUBTRACT", x, cx)), l)
    tirets = n.math("LESS_THAN", n.math("FRACT", n.math("DIVIDE", y, 10.0)), .3)
    marque = n.math("MAXIMUM", n.math("MULTIPLY", n.math("MAXIMUM", bande(-1.85, .07), bande(5.35, .07)), tirets), n.math("MAXIMUM", bande(-5.5, .07), bande(-5.8, .07)))
    marque = n.math("MULTIPLY", marque, n.math("GREATER_THAN", grain, .44))
    peint = n.n("MixRGB"); n.lier(marque, peint.inputs[0]); n.lier(base.outputs[0], peint.inputs[1]); peint.inputs[2].default_value = (.62, .55, .42, 1)
    n.lier(peint.outputs[0], b.inputs["Base Color"])
    n.lier(n.math("ADD", .05, n.math("MULTIPLY", sec, n.math("ADD", .2, n.math("MULTIPLY", gros, .3)))), b.inputs["Roughness"])
    b.inputs["Specular IOR Level"].default_value = .85
    bosse = n.n("Bump"); bosse.inputs["Strength"].default_value = .32; bosse.inputs["Distance"].default_value = .012
    n.lier(n.math("MULTIPLY", n.math("ADD", grain, n.math("MULTIPLY", gros, .5)), n.math("ADD", .05, sec)), bosse.inputs["Height"]); n.lier(bosse.outputs[0], b.inputs["Normal"])
    return n.fin(b.outputs[0])


nuit = 0.0 if MATIN else 1.0
beton = mat_simple("beton", (.03, .035, .037), .55)
metal = mat_simple("metal", (.012, .015, .017), .4, .6)
feuille = mat_simple("feuille", (.012, .022, .016), .5)
laque = mat_simple("laque", (.004, .005, .006), .09)
verre = mat_simple("verre", (.003, .005, .006), .04)
sodium = lumiere("sodium", (1, .29, .045), 620 * nuit + .4)
feu = lumiere("feu", (1, .02, .012), 16)
neons = {k: lumiere("neon_" + k, c, f * nuit + .15) for k, c, f in (("rose", (1, .045, .22), 5.5), ("cyan", (.03, .55, .6), 2.6), ("ambre", (1, .33, .06), 4.5), ("rouge", (1, .03, .02), 4))}
vitrine = mat_immeuble("vitrine", 1.7, 3.6, .75 * (nuit + .1), .8 * nuit + .1, vitre=.9, froid=.6)
facade = mat_immeuble("facade", 2.1, 3.3, .15 * (nuit + .15), 1.5 * nuit + .4)
facade2 = mat_immeuble("facade2", 3.4, 3.0, .17 * (nuit + .15), 1.1 * nuit + .4, vitre=.86)
tours = mat_immeuble("tours", 3.7, 4.1, .40 * (nuit + .1), 2.7 * nuit + .5, loin=4.2, vitre=.6)
balise = lumiere("balise", (1, .04, .03), 14 * nuit + 1, 6)

# ------------------------------------------------------------------ un bloc de boulevard, répété à l'identique
pieces = []
def piece(m, x=0, y=0, z=0): pieces.append((m, x, y, z))

piece(objet("route", [(-13, 0, 0), (9.2, 0, 0), (9.2, PAS, 0), (-13, PAS, 0)], [(0, 1, 2, 3)], mat_route()))
t = Tas()
for x0, x1 in ((-24, -13), (9.2, 20)): t.pave(x0, x1, 0, PAS, -.2, .17)
piece(t.maille("trottoirs", beton))

def immeubles(cote, graine):
    r = random.Random(graine); y = 0; tas = [Tas(), Tas()]; lum = Tas(); det = Tas()
    while y < PAS - 1:
        l = min(r.choice((9, 12, 14, 17)), PAS - y)
        if PAS - y - l < 6: l = PAS - y
        h = r.choice((6.5, 7.5, 9, 11, 13, 17, 24)); prof = r.uniform(0, 3.5); x = 18 + prof
        x0, x1 = (x, x + 22) if cote > 0 else (-x - 26, -x - 4)
        r.choice(tas).pave(x0, x1, y + .15, y + l - .15, 0, h, r.random())
        face = x0 if cote > 0 else x1; s = -1 if cote > 0 else 1
        det.pave(min(face, face + s * .5), max(face, face + s * .5), y + .15, y + l - .15, 4.3, 4.75)          # auvent
        det.pave(min(face, face - s * 3), max(face, face - s * 3), y + 2, y + 5, h, h + r.uniform(1, 3))          # toit
        if r.random() < .5: lum.pave(min(face, face + s * .06), max(face, face + s * .06), y + 1.2, y + l - 1.4, .9, 3.5)
        y += l
    piece(tas[0].maille("bati", facade)); piece(tas[1].maille("bati2", facade2)); piece(det.maille("details", beton))
    if lum.v: piece(lum.maille("vitrines", vitrine))
immeubles(1, 21); immeubles(-1, 8)

def enseigne(mot, police, couleur, cote, y, z, taille, debout, x=None):
    """Un mot en tubes de néon sur un panneau perpendiculaire à la rue."""
    cv = bpy.data.curves.new("mot_" + mot, "FONT"); cv.body = "\n".join(mot) if debout else mot; cv.size = taille; cv.align_x = "CENTER"; cv.space_line = .82
    cv.font = bpy.data.fonts.load(os.path.join(ICI, "..", "polices", police)); cv.fill_mode = "NONE"; cv.bevel_depth = .03 * taille if debout else .022 * taille; cv.resolution_u = 4
    o = bpy.data.objects.new("tmp", cv); col.objects.link(o); bpy.context.view_layer.update()
    m = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    v = [q.co.copy() for q in m.vertices]; x0, x1 = min(q.x for q in v), max(q.x for q in v); z0, z1 = min(q.y for q in v), max(q.y for q in v)
    cx = x if x is not None else (16.4 if cote > 0 else -20.2)
    for q in m.vertices: q.co = (cx + q.co.x - (x0 + x1) / 2, y - .2 + q.co.z, z + q.co.y - z0)
    m.materials.clear(); m.materials.append(neons[couleur]); piece(m)
    f = Tas(); j = taille * .28; f.pave(cx - (x1 - x0) / 2 - j, cx + (x1 - x0) / 2 + j, y - .08, y + .14, z - j, z + z1 - z0 + j); f.pave(min(cx, cote * 22), max(cx, cote * 22), y - .03, y + .06, z + (z1 - z0) * .7, z + (z1 - z0) * .7 + .1); piece(f.maille("panneau", beton))
ICI = os.path.dirname(os.path.abspath(__file__))
enseigne("HOTEL", "Barlow-Medium.ttf", "rose", 1, 30, 5.4, 1.5, True)
enseigne("Bar", "Yellowtail-Regular.ttf", "ambre", 1, 57, 5.0, 2.3, False, 15.6)
enseigne("LIQUOR", "Barlow-Medium.ttf", "rouge", 1, 82, 5.2, 1.15, True)
enseigne("GARAGE", "Barlow-Medium.ttf", "ambre", -1, 47, 5.2, 1.3, True)
enseigne("Motel", "Yellowtail-Regular.ttf", "rose", -1, 16, 5.3, 2.5, False, -18.6)
enseigne("CAFE", "Barlow-Medium.ttf", "cyan", -1, 74, 5.2, 1.3, True)

# Lampadaires : à droite tous les 30 m, à gauche en quinconce.
mat, tete = Tas(), Tas()
for cote, y0 in ((1, 8.0), (-1, 23.0)):
    for k in (0, 30, 60):
        x = 10.2 if cote > 0 else -14.0; y = y0 + k; s = -cote
        pts = [(x, y, 0), (x, y, 7.6), (x + s * .12, y, 8.5), (x + s * .55, y, 9.15), (x + s * 1.25, y, 9.5), (x + s * 2.9, y, 9.72)]
        mat.tube(pts, [.11, .08, .07, .065, .06, .055], 8)
        xa, xb = sorted((x + s * 2.7, x + s * 3.65)); mat.pave(xa, xb, y - .17, y + .17, 9.66, 9.84); tete.pave(xa + .12, xb - .08, y - .12, y + .12, 9.615, 9.655)
piece(mat.maille("mats", metal)); piece(tete.maille("tetes", sodium))

def palmier(graine):
    r = random.Random(graine); tr, fe = Tas(), Tas(); h = r.uniform(12, 17); px, py = r.uniform(-.7, .7), r.uniform(-.5, .5)
    tr.tube([(px * (z / h) ** 2, py * (z / h) ** 2, z) for z in (0, h * .3, h * .6, h * .85, h)], [.2, .16, .13, .12, .15], 7)
    for i in range(34):
        an = i * 2.4 + r.uniform(-.2, .2); mont = r.uniform(-.55, 1.0); lg = r.uniform(2.0, 2.9); pts = []
        for q in range(7):
            u = q / 6; d = lg * u; pts.append((px + math.cos(an) * d, py + math.sin(an) * d, h + .1 + mont * d - .42 * d * d * (.9 if mont > 0 else .5)))
        for q in range(6):
            (ax, ay, az), (bx, by, bz) = pts[q], pts[q + 1]
            for c in (-1, 1):       # folioles
                for w in (.15, .5, .85):
                    mx, my, mz = ax + (bx - ax) * w, ay + (by - ay) * w, az + (bz - az) * w; lf = .75 * (1 - .55 * (q + w) / 6)
                    i0 = len(fe.v); nx, ny = -math.sin(an) * c, math.cos(an) * c
                    fe.v += [(mx - math.cos(an) * .05, my - math.sin(an) * .05, mz), (mx + math.cos(an) * .05, my + math.sin(an) * .05, mz), (mx + nx * lf + math.cos(an) * .35, my + ny * lf + math.sin(an) * .35, mz - lf * .5)]; fe.f.append((i0, i0 + 1, i0 + 2)); fe.a += [0] * 3
    return tr.maille("tronc", metal), fe.maille("palmes", feuille)
for g, x, y in ((1, 12.6, 21), (2, 13.4, 51), (3, -16.6, 5), (4, -17.0, 38), (5, 12.9, 81), (6, -16.4, 68)):
    for m in palmier(g): piece(m, x, y)

for b in range(-1, BLOCS):
    for m, x, y, z in pieces: poser(m, x, y + b * PAS, z)

# ------------------------------------------------------------------ ce qui suit la voiture : ville au loin, voitures devant
cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera")); col.objects.link(cam); sc.camera = cam
suite = bpy.data.objects.new("suite", None); col.objects.link(suite)
r = random.Random(77); t = Tas(); b = Tas()
for k in range(760):
    y = r.uniform(900, 2300); ang = r.uniform(-.95, .62); x = y * math.tan(ang)
    if abs(x) < 26: x += 60 * (1 if x > 0 else -1)
    centre = math.exp(-((ang + .20) / .20) ** 2) + .55 * math.exp(-((ang - .16) / .1) ** 2)      # deux quartiers d'affaires
    h = (r.uniform(30, 80) + centre * r.uniform(20, 1) ** .9 * 13 + centre * 60) * (y / 1500); l, p2 = r.uniform(26, 62), r.uniform(26, 62); g = r.random()
    t.pave(x - l / 2, x + l / 2, y, y + p2, 0, h, g)
    if h > 150:
        t.pave(x - l / 3, x + l / 3, y + 4, y + p2 - 4, h, h * 1.1, g)
        if r.random() < .5: t.pave(x - .8, x + .8, y + 9, y + 11, h * 1.1, h * 1.28, g); b.pave(x - 1.3, x + 1.3, y + 8, y + 10, h * 1.28, h * 1.28 + 2.6)
poser(t.maille("ville", tours), parent=suite)
if b.v: poser(b.maille("balises", balise), parent=suite)

def voiture(x, y, ech=1.0):
    def profil(pts, l, mat, nom):
        n = len(pts); v = [(-l / 2, q[0], q[1]) for q in pts] + [(l / 2, q[0], q[1]) for q in pts]
        f = [tuple(range(n)), tuple(reversed(range(n, 2 * n)))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        m = objet(nom, v, f, mat); o = poser(m, x, y, 0, parent=suite); o.scale = (ech,) * 3
        bv = o.modifiers.new("arrondi", "BEVEL"); bv.width = .07; bv.segments = 3
        for q in m.polygons: q.use_smooth = True
    profil([(.12, .2), (0, .45), (0, .86), (.1, .96), (4.3, .8), (4.45, .3)], 1.84, laque, "caisse")
    profil([(.35, .97), (1.0, 1.38), (2.3, 1.4), (3.2, .92)], 1.5, verre, "habitacle")
    t = Tas()
    for s in (-1, 1): t.pave(s * .66 - .2, s * .66 + .2, -.035, -.02, .70, .775)
    t.pave(-.8, .8, -.03, -.02, .77, .783)
    o = poser(t.maille("feux", feu), x, y, 0, parent=suite); o.scale = (ech,) * 3
    q = Tas()
    for s in (-1, 1): q.pave(s * .76 - .12, s * .76 + .12, .5, 1.1, 0, .5)
    o = poser(q.maille("roues", metal), x, y, 0, parent=suite); o.scale = (ech,) * 3
voiture(1.75, 34); voiture(-3.7, 58); voiture(1.9, 92); voiture(7.0, 74); voiture(-3.6, 118); voiture(1.6, 150); voiture(7.1, 132)

# ------------------------------------------------------------------ ciel
w = bpy.data.worlds.new("ciel"); sc.world = w
try: w.use_nodes = True
except Exception: pass
nt = w.node_tree; nt.nodes.clear()
ou, fo, ra, se, tc, no, mx = (nt.nodes.new("ShaderNode" + x) for x in ("OutputWorld", "Background", "ValToRGB", "SeparateXYZ", "TexCoord", "TexNoise", "Math"))
nt.links.new(tc.outputs["Generated"], se.inputs[0]); nt.links.new(tc.outputs["Generated"], no.inputs["Vector"])
no.inputs["Scale"].default_value = 3.2; no.inputs["Detail"].default_value = 7
mx.operation = "MULTIPLY_ADD"; nt.links.new(no.outputs[0], mx.inputs[0]); mx.inputs[1].default_value = .16; nt.links.new(se.outputs[2], mx.inputs[2])
nt.links.new(mx.outputs[0], ra.inputs[0]); nt.links.new(ra.outputs[0], fo.inputs[0]); nt.links.new(fo.outputs[0], ou.inputs[0])
e = ra.color_ramp.elements
if MATIN: arrets = ((.0, (1.0, .50, .22)), (.12, (.95, .52, .30)), (.22, (.52, .45, .40)), (.42, (.17, .28, .32)), (.8, (.06, .15, .20)))
else: arrets = ((.0, (.042, .024, .013)), (.12, (.026, .019, .014)), (.24, (.0085, .0145, .0165)), (.45, (.003, .0085, .0115)), (.85, (.0012, .0035, .005)))
e[0].position, e[0].color = arrets[0][0], (*arrets[0][1], 1); e[1].position, e[1].color = arrets[-1][0], (*arrets[-1][1], 1)
for q, c in arrets[1:-1]: e.new(q).color = (*c, 1)
if MATIN:
    so = bpy.data.lights.new("soleil", "SUN"); so.energy = 1.6; so.color = (1, .62, .36); so.angle = .03; o = bpy.data.objects.new("soleil", so); o.rotation_euler = (math.radians(-84), 0, math.radians(9)); col.objects.link(o)

# ------------------------------------------------------------------ prise de vue : point de fuite au nombre d'or
c = cam.data; c.lens = 40; c.sensor_width = 36; c.clip_end = 4000
c.shift_x = -(.618 - .5); c.shift_y = .055
cam.rotation_euler = (math.radians(90), 0, 0)
c.dof.use_dof = True; c.dof.focus_distance = 70; c.dof.aperture_fstop = 1.2
for o, haut in ((cam, 1.42), (suite, 0)):
    for im in (-1, IMAGES + 1):
        o.location = (1.35 if o is cam else 0, PAS * im / IMAGES, haut); o.keyframe_insert("location", frame=im)
    act = o.animation_data.action
    courbes = act.fcurves if hasattr(act, "fcurves") else [f for l in act.layers for s in l.strips for b in s.channelbags for f in b.fcurves]
    for f in courbes:
        for k in f.keyframe_points: k.interpolation = "LINEAR"

re = sc.render; re.engine = "CYCLES"; re.resolution_x = a.large; re.resolution_y = int(a.large / 2.4); re.resolution_percentage = 100
re.use_motion_blur = not MATIN; re.motion_blur_shutter = .55
re.image_settings.file_format = "OPEN_EXR"; re.image_settings.color_mode = "RGB"; re.image_settings.color_depth = "16"; re.image_settings.exr_codec = "DWAA"
if a.fils: re.threads_mode = "FIXED"; re.threads = a.fils
re.use_persistent_data = True
cy = sc.cycles; cy.device = "CPU"; cy.samples = a.echantillons; cy.use_adaptive_sampling = True; cy.adaptive_threshold = .02; cy.use_denoising = True; cy.denoiser = "OPENIMAGEDENOISE"
if a.gpu:   # carte NVIDIA : bien plus rapide
    pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = "OPTIX"; pr.get_devices()
    for d in pr.devices: d.use = d.type == "OPTIX"
    cy.device = "GPU"; cy.denoising_use_gpu = True; print("CARTES", [d.name for d in pr.devices if d.use], flush=True)
cy.max_bounces = 4; cy.diffuse_bounces = 1; cy.glossy_bounces = 3; cy.transmission_bounces = 0; cy.sample_clamp_indirect = 4; cy.caustics_reflective = False; cy.caustics_refractive = False; cy.use_light_tree = True; cy.seed = 3
sc.view_settings.view_transform = "Raw"

lot = []
for m in a.images.split(","):
    d, _, f = m.partition("-"); lot += range(int(d), int(f or d) + 1)
for im in lot:
    f = os.path.join(os.path.abspath(a.sortie), ("matin-" if MATIN else "") + "%03d" % im + ".exr")
    if os.path.exists(f) and len(lot) > 1: continue
    t0 = time.time(); sc.frame_set(im); re.filepath = f[:-4] + "_encours.exr"; bpy.ops.render.render(write_still=True); os.replace(re.filepath, f)   # un arrêt en plein calcul ne laisse pas d'image abîmée
    print("IMAGE", im, "%.1f s" % (time.time() - t0), flush=True)
