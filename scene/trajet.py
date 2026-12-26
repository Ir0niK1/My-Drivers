"""Scène 3D de My Drivers : un trajet de nuit sous la pluie, en quatre ambiances. Rendue avec Blender (pip install bpy==5.2.5).

  python trajet.py sortie/ --images 0-1439 --large 1920 --echantillons 96 --gpu   le trajet entier, une image tous les 50 cm
  python trajet.py sortie/ --images 80,480,800,1180 --large 1280                  quelques vues fixes
  python trajet.py sortie/ --images 80,800,980,1180,1360 --matin             les endroits où la voiture s'arrête, au petit matin

    0 à 210 m  centre-ville    210 à 360 m  tunnel    360 à 570 m  pont suspendu    570 à 720 m  quartier calme

La rue tourne et monte un peu. Son cap revient à zéro au bout de LONG mètres : le trajet recommence sans raccord visible.
"""
import argparse, math, os, random, sys, time
import bpy

LONG, TUNNEL, PONT, CALME = 720, 210, 360, 570
PAR_METRE = 2                                   # images par mètre
p = argparse.ArgumentParser()
p.add_argument("sortie"); p.add_argument("--images", default="0"); p.add_argument("--large", type=int, default=1920)
p.add_argument("--echantillons", type=int, default=48); p.add_argument("--matin", action="store_true"); p.add_argument("--fils", type=int, default=0); p.add_argument("--gpu", action="store_true")
a = p.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else None)   # « blender -b --python trajet.py -- sortie … »
os.makedirs(a.sortie, exist_ok=True)
MATIN = a.matin
ICI = os.path.dirname(os.path.abspath(__file__))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.preferences.addon_enable(module="cycles")
sc = bpy.context.scene
col = sc.collection

# ------------------------------------------------------------------ le tracé
def cap(s): t = 2 * math.pi * s / LONG; return math.radians(13) * math.sin(t + .5) - math.radians(8) * math.sin(2 * t + .35)
def bosse(s, d, f): return .5 - .5 * math.cos(2 * math.pi * (s - d) / (f - d)) if d < s < f else 0.0
def haut(s): s %= LONG; return -4.5 * bosse(s, TUNNEL + 12, PONT) + 5 * bosse(s, PONT, CALME)
axe = [(0.0, 0.0)]
for i in range(LONG * 2): t = cap((i + .5) / 2); axe.append((axe[-1][0] + .5 * math.sin(t), axe[-1][1] + .5 * math.cos(t)))
TOUR = axe[-1]                                  # d'un tour au suivant, tout le décor est décalé d'autant
def point(s):
    k, u = divmod(s, LONG); i = min(int(u * 2), LONG * 2 - 1); f = u * 2 - i; (x0, y0), (x1, y1) = axe[i], axe[i + 1]
    return x0 + (x1 - x0) * f + k * TOUR[0], y0 + (y1 - y0) * f + k * TOUR[1]
def monde(x, s, z, repere=None):
    """x : écart à l'axe de la rue, s : mètres parcourus. Avec un repère, l'objet reste rigide ; sinon il épouse la courbe."""
    r = s if repere is None else repere; px, py = point(r); t = cap(r); d = s - r
    return px + x * math.cos(t) + d * math.sin(t), py - x * math.sin(t) + d * math.cos(t), z + haut(r)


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
        f = s.math("SUBTRACT", 1.0, s.math("EXPONENT", s.math("DIVIDE", d, -(900.0 if MATIN else 430.0) * loin)))
        z = s.n("SeparateXYZ"); s.lier(s.n("NewGeometry").outputs["Position"], z.inputs[0])
        h = s.math("EXPONENT", s.math("DIVIDE", s.math("MAXIMUM", z.outputs[2], 0.0), -85.0 if not MATIN else -120.0))
        c = s.n("MixRGB"); s.lier(h, c.inputs[0])
        c.inputs[1].default_value = (0.004, 0.013, 0.018, 1) if not MATIN else (0.16, 0.24, 0.27, 1)
        c.inputs[2].default_value = (0.030, 0.026, 0.021, 1) if not MATIN else (0.80, 0.47, 0.30, 1)
        e = s.n("Emission"); s.lier(c.outputs[0], e.inputs[0])
        vue = s.n("LightPath").outputs["Is Camera Ray"]
        mel = s.n("MixShader"); s.lier(s.math("MULTIPLY", f, vue), mel.inputs[0]); s.lier(surface, mel.inputs[1]); s.lier(e.outputs[0], mel.inputs[2])
        s.lier(mel.outputs[0], s.sortie.inputs[0])
        return s.m


def objet(nom, sommets, faces, mat, graines=None, reperes=None):
    """Un maillage donné en coordonnées de rue, posé dans le monde."""
    m = bpy.data.meshes.new(nom); rep = reperes or [None] * len(sommets)
    m.from_pydata([monde(*v, r) for v, r in zip(sommets, rep)], [], faces); m.materials.append(mat)
    m.attributes.new("place", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", [c for v in sommets for c in v])
    if graines: m.attributes.new("graine", "FLOAT", "POINT").data.foreach_set("value", graines)
    m.update(); return m


class Tas:
    """Accumule des volumes dans un seul maillage. repere : l'endroit de la rue auquel les suivants sont accrochés."""
    def __init__(s): s.v, s.f, s.a, s.r, s.repere = [], [], [], [], None
    def noter(s, v, f, graine=0.0): i = len(s.v); s.v += v; s.f += [tuple(i + k for k in q) for q in f]; s.a += [graine] * len(v); s.r += [s.repere] * len(v)
    def pave(s, x0, x1, y0, y1, z0, z1, graine=0.0):
        x0, x1 = min(x0, x1), max(x0, x1)
        s.noter([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
                [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (3, 2, 1, 0)], graine)
    def long(s, x0, x1, y0, y1, z0, z1, pas=4.0):
        """Un pavé qui suit la courbe de la rue."""
        s.extrude([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1, pas, True)
    def extrude(s, profil, y0, y1, pas=4.0, ferme=False):
        n, k = len(profil), max(1, round((y1 - y0) / pas)); s.repere = None
        s.noter([(x, y0 + (y1 - y0) * i / k, z) for i in range(k + 1) for x, z in profil],
                [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(k) for j in range(n if ferme else n - 1)] + ([tuple(range(n)), tuple(range(k * n, k * n + n))] if ferme else []))
    def tube(s, pts, r, n=6, graine=0.0):
        v = []
        for k, (x, y, z) in enumerate(pts):
            rr = r[k] if isinstance(r, (list, tuple)) else r
            q = pts[min(k+1, len(pts)-1)]; o = pts[max(k-1, 0)]
            d = [q[j]-o[j] for j in range(3)]; l = math.sqrt(sum(c*c for c in d)) or 1; d = [c/l for c in d]
            u = (d[2], 0, -d[0]) if abs(d[1]) < .9 else (1, 0, 0); lu = math.sqrt(sum(c*c for c in u)) or 1; u = [c/lu for c in u]
            w = (d[1]*u[2]-d[2]*u[1], d[2]*u[0]-d[0]*u[2], d[0]*u[1]-d[1]*u[0])
            for j in range(n): t = 2*math.pi*j/n; v.append(tuple((x, y, z)[c] + rr*(u[c]*math.cos(t)+w[c]*math.sin(t)) for c in range(3)))
        s.noter(v, [(k*n+j, k*n+(j+1) % n, (k+1)*n+(j+1) % n, (k+1)*n+j) for k in range(len(pts)-1) for j in range(n)], graine)
    def maille(s, nom, mat): return objet(nom, s.v, s.f, mat, s.a, s.r)


def poser(m, x=0, y=0, z=0, parent=None):
    o = bpy.data.objects.new(m.name, m); o.location = (x, y, z)
    if parent: o.parent = parent
    col.objects.link(o); return o


# ------------------------------------------------------------------ matériaux
def lumiere(nom, c, force, loin=1.0):
    n = N(nom); e = n.n("Emission"); e.inputs[0].default_value = (*c, 1); e.inputs[1].default_value = force
    return n.fin(e.outputs[0], loin)


def mat_simple(nom, c, rug, metal=0.0):
    n = N(nom); b = n.n("BsdfPrincipled"); b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = rug; b.inputs["Metallic"].default_value = metal
    return n.fin(b.outputs[0])


def mat_immeuble(nom, pas_x, pas_z, allumees, force, loin=1.0, vitre=0.72, froid=1.0):
    """Façade : une grille de fenêtres, chacune allumée ou non, avec sa teinte et sa force."""
    n = N(nom); co = n.n("Attribute", attribute_name="place").outputs["Vector"]; s = n.n("SeparateXYZ"); n.lier(co, s.inputs[0])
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
    # Derrière la vitre, la lampe est au plafond et un rideau cache parfois un côté : pas un rectangle uni.
    dedans = n.math("MULTIPLY", n.math("ADD", .18, n.math("MULTIPLY", n.math("POWER", fv, 3.0), 1.7)), n.math("ADD", .25, n.math("MULTIPLY", n.math("GREATER_THAN", fu, n.math("MULTIPLY", tirage.outputs[1], .7)), .75)))
    puiss = n.math("MULTIPLY", puiss, dedans)
    e = n.n("Emission"); n.lier(teinte.outputs[0], e.inputs[0]); n.lier(puiss, e.inputs[1])
    mur = n.n("BsdfPrincipled"); mur.inputs["Base Color"].default_value = (.018, .024, .027, 1)
    n.lier(n.math("SUBTRACT", .65, n.math("MULTIPLY", cadre, .5)), mur.inputs["Roughness"])
    add = n.n("AddShader"); n.lier(mur.outputs[0], add.inputs[0]); n.lier(e.outputs[0], add.inputs[1])
    return n.fin(add.outputs[0], loin)


def mat_route():
    n = N("bitume"); s = n.n("SeparateXYZ"); n.lier(n.n("Attribute", attribute_name="place").outputs["Vector"], s.inputs[0])
    # Le bruit est enroulé sur un cylindre d'un PAS de tour : la route se raccorde avec elle-même.
    ang = n.math("MULTIPLY", s.outputs[1], 2 * math.pi / LONG); R = LONG / (2 * math.pi)
    c = n.n("CombineXYZ"); n.lier(s.outputs[0], c.inputs[0]); n.lier(n.math("MULTIPLY", n.math("COSINE", ang), R), c.inputs[1]); n.lier(n.math("MULTIPLY", n.math("SINE", ang), R), c.inputs[2])
    def bruit(ech, det):
        b = n.n("TexNoise"); b.inputs["Scale"].default_value = ech; b.inputs["Detail"].default_value = det; n.lier(c.outputs[0], b.inputs["Vector"]); return b.outputs[0]
    flaque = n.n("ValToRGB"); flaque.color_ramp.elements[0].position = .28; flaque.color_ramp.elements[1].position = .64; n.lier(bruit(.55, 4), flaque.inputs[0])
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
acier = mat_simple("acier", (.035, .06, .062), .42, .3)
feuille = mat_simple("feuille", (.012, .022, .016), .5)
laque = mat_simple("laque", (.004, .005, .006), .09)
verre = mat_simple("verre", (.003, .005, .006), .04)
sodium = lumiere("sodium", (1, .29, .045), 620 * nuit + .4)
feu = lumiere("feu", (1, .02, .012), 16)
phare = lumiere("phare", (1, .74, .46), 120)
vert = lumiere("vert", (.05, 1, .55), 26 * nuit + .5)
ampoule = lumiere("ampoule", (1, .50, .17), 26 * nuit + .5)
tubes = lumiere("tubes", (.52, 1, .82), 6)
neons = {k: lumiere("neon_" + k, c, f * nuit + .15) for k, c, f in (("bleu", (.03, .5, .6), 3), ("ambre", (1, .33, .06), 4.5), ("rouge", (1, .05, .02), 4))}
vitrine = mat_immeuble("vitrine", 1.7, 3.6, .5 * (nuit + .1), .45 * nuit + .1, vitre=.9, froid=.5)
facade = mat_immeuble("facade", 2.1, 3.3, .075 * (nuit + .15), 1.0 * nuit + .4)
facade2 = mat_immeuble("facade2", 3.4, 3.0, .08 * (nuit + .15), .8 * nuit + .4, vitre=.86)
maison = mat_immeuble("maison", 3.1, 3.2, .13 * (nuit + .15), .8 * nuit + .3, vitre=.5, froid=.3)
tours = mat_immeuble("tours", 3.7, 4.1, .21 * (nuit + .1), 2.7 * nuit + .5, loin=4.2, vitre=.6)
balise = lumiere("balise", (1, .04, .03), 14 * nuit + 1, 6)

def mat_carreaux():
    """Le tunnel : des carreaux blancs vernis, salis vers le bas, qui étirent chaque lampe."""
    n = N("carreaux"); s = n.n("SeparateXYZ"); n.lier(n.n("Attribute", attribute_name="place").outputs["Vector"], s.inputs[0])
    b = n.n("BsdfPrincipled"); c = n.n("CombineXYZ"); n.lier(s.outputs[1], c.inputs[0]); n.lier(s.outputs[2], c.inputs[1])
    br = n.n("TexBrick", offset=0.0); n.lier(c.outputs[0], br.inputs["Vector"]); br.inputs["Scale"].default_value = 1; br.inputs["Brick Width"].default_value = .6; br.inputs["Row Height"].default_value = .3; br.inputs["Mortar Size"].default_value = .012
    br.inputs["Color1"].default_value = (.20, .23, .21, 1); br.inputs["Color2"].default_value = (.13, .16, .15, 1); br.inputs["Mortar"].default_value = (.03, .035, .033, 1)
    sale = n.n("TexNoise"); sale.inputs["Scale"].default_value = .35; sale.inputs["Detail"].default_value = 6; n.lier(c.outputs[0], sale.inputs["Vector"])
    noir = n.n("MixRGB", blend_type="MULTIPLY"); noir.inputs[0].default_value = 1; n.lier(br.outputs[0], noir.inputs[1])
    r = n.n("ValToRGB"); r.color_ramp.elements[0].position = .32; r.color_ramp.elements[1].position = .72; r.color_ramp.elements[0].color = (.16, .16, .15, 1); n.lier(sale.outputs[0], r.inputs[0]); n.lier(r.outputs[0], noir.inputs[2])
    n.lier(noir.outputs[0], b.inputs["Base Color"]); n.lier(n.math("ADD", .10, n.math("MULTIPLY", sale.outputs[0], .3)), b.inputs["Roughness"])
    return n.fin(b.outputs[0])

def mat_eau():
    n = N("eau"); b = n.n("BsdfPrincipled"); b.inputs["Base Color"].default_value = (.002, .006, .008, 1); b.inputs["Roughness"].default_value = .07
    t = n.n("TexNoise"); t.inputs["Scale"].default_value = .45; t.inputs["Detail"].default_value = 5; n.lier(n.n("NewGeometry").outputs["Position"], t.inputs["Vector"])
    o = n.n("Bump"); o.inputs["Strength"].default_value = .5; o.inputs["Distance"].default_value = .22; n.lier(t.outputs[0], o.inputs["Height"]); n.lier(o.outputs[0], b.inputs["Normal"])
    return n.fin(b.outputs[0], 2.5)

pieces = []
def piece(m): pieces.append(m)

# ------------------------------------------------------------------ la chaussée, d'un bout à l'autre
t = Tas(); t.extrude([(-13, 0), (-6, 0), (1, 0), (9.2, 0)], 0, LONG, 2); piece(t.maille("route", mat_route()))
t = Tas()
for y0, y1, bord in ((0, TUNNEL + 4, 90), (PONT - 1, PONT + 12, 90), (CALME - 3, LONG, 46)):
    t.long(-bord, -13, y0, y1, -12, .17); t.long(9.2, bord, y0, y1, -12, .17)
for x0, x1 in ((-14.6, -13), (9.2, 10.8)): t.long(x0, x1, PONT, CALME, -.9, .24)
t.long(-14.6, 10.8, PONT, CALME, -1.6, -.12)
piece(t.maille("trottoirs", beton))

# ------------------------------------------------------------------ les immeubles
bati, bati2, details, vitr, petites = Tas(), Tas(), Tas(), Tas(), Tas()
def immeubles(cote, graine, debut, fin, hauteurs, recul, calme=False):
    r = random.Random(graine); y = debut
    while y < fin - 1:
        l = min(r.choice((9, 12, 14, 17)), fin - y)
        if fin - y - l < 6: l = fin - y
        h = r.choice(hauteurs); x = recul + r.uniform(0, 3.5); face = x if cote > 0 else -x - 4; s = -cote; ou = petites if calme else r.choice((bati, bati2))
        for q in (ou, details, vitr): q.repere = y + l / 2
        trou = r.uniform(1.5, 4) if calme else .15
        ou.pave(face, face - s * (10 if calme else 24), y + trou, y + l - trou, 0, h, r.random())
        details.pave(face, face + s * .5, y + trou, y + l - trou, min(4.3, h - .3), min(4.75, h + .1))
        if not calme: details.pave(face - s * 2, face - s * 6, y + 2, y + 5, h, h + r.uniform(1, 3))
        if h > 30 and r.random() < .6: ou.pave(face - s * 3, face - s * 18, y + 2, y + l - 2, h, h * 1.25, r.random())
        if not calme and r.random() < .42: vitr.pave(face, face + s * .06, y + 1.2, y + l - 1.4, .9, 3.5)
        y += l
VILLE = (13, 17, 24, 31, 38, 46, 58)
for cote, g in ((1, 21), (-1, 8)):                                     # la ville monte peu à peu quand on revient du quartier calme
    immeubles(cote, g, 0, 45, (7, 9, 13), 16); immeubles(cote, g + 1, 45, 90, (17, 24, 31), 14.5); immeubles(cote, g + 2, 90, TUNNEL, VILLE, 14.5)
immeubles(1, 4, TUNNEL + 3, PONT - 10, (24, 31, 46, 62), 13); immeubles(-1, 5, TUNNEL + 3, PONT - 10, (24, 31, 46, 62), 13)
immeubles(1, 11, CALME + 8, LONG, (3.4, 3.8, 4.2, 6), 23, True); immeubles(-1, 12, CALME + 8, LONG, (3.4, 3.8, 4.2, 6), 24, True)
# Au-dessus de l'entrée du tunnel, la ville continue ; sur l'autre rive, une ligne de quais éclairés.
for y, x0, x1, h, g in ((TUNNEL + 26, -34, -5, 38, .31), (TUNNEL + 34, -3, 21, 57, .77), (TUNNEL + 60, 22, 40, 74, .12)): bati.repere = y; bati.pave(x0, x1, y, y + 20, 11, h, g)
r = random.Random(3)
for cote in (-1, 1):
    x = 62 if cote > 0 else 190
    while x < 430:
        l = r.uniform(12, 30); q = r.choice((bati, bati2)); q.repere = CALME; q.pave(cote * x, cote * (x + l - 2), CALME + 6, CALME + 26, -9, r.choice((5, 7, 9, 14, 22, 34)), r.random()); x += l
for q, nom, m in ((bati, "bati", facade), (bati2, "bati2", facade2), (petites, "maisons", maison), (vitr, "vitrines", vitrine)): piece(q.maille(nom, m))

# ------------------------------------------------------------------ peu d'enseignes, chacune une seule fois par trajet
def enseigne(mot, police, couleur, cote, y, z, taille, debout, cx):
    cv = bpy.data.curves.new("mot_" + mot, "FONT"); cv.body = "\n".join(mot) if debout else mot; cv.size = taille; cv.align_x = "CENTER"; cv.space_line = .82
    cv.font = bpy.data.fonts.load(os.path.join(ICI, "..", "polices", police)); cv.fill_mode = "NONE"; cv.bevel_depth = (.03 if debout else .022) * taille; cv.resolution_u = 4
    o = bpy.data.objects.new("tmp", cv); col.objects.link(o); bpy.context.view_layer.update()
    m = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    v = [q.co.copy() for q in m.vertices]; x0, x1 = min(q.x for q in v), max(q.x for q in v); z0, z1 = min(q.y for q in v), max(q.y for q in v)
    piece(objet("enseigne", [(cx + q.x - (x0 + x1) / 2, y - .2 + q.z, z + q.y - z0) for q in v], [tuple(q.vertices) for q in m.polygons], neons[couleur], None, [y] * len(v)))
    j = taille * .28; details.repere = y
    details.pave(cx - (x1 - x0) / 2 - j, cx + (x1 - x0) / 2 + j, y - .08, y + .14, z - j, z + z1 - z0 + j); details.pave(cx, cote * 22, y - .03, y + .06, z + (z1 - z0) * .7, z + (z1 - z0) * .7 + .1)
enseigne("HOTEL", "Barlow-Medium.ttf", "rouge", 1, 118, 7.5, 1.5, True, 12.9)
enseigne("Bar", "Yellowtail-Regular.ttf", "ambre", -1, 62, 5.0, 2.3, False, -16.2)
enseigne("Motel", "Yellowtail-Regular.ttf", "bleu", 1, CALME + 92, 6.0, 2.6, False, 14.6)
details.repere = CALME + 92; details.tube([(14.6, CALME + 92.1, 0), (14.6, CALME + 92.1, 6)], .12)

# ------------------------------------------------------------------ lampadaires, feux, métro aérien, fils
mat, tete, verts, chaud, vieux = Tas(), Tas(), Tas(), Tas(), Tas()
def lampadaire(cote, y):
    x = 10.2 if cote > 0 else -14.0; s = -cote; mat.repere = tete.repere = y
    mat.tube([(x, y, 0), (x, y, 7.6), (x + s * .12, y, 8.5), (x + s * .55, y, 9.15), (x + s * 1.25, y, 9.5), (x + s * 2.9, y, 9.72)], [.11, .08, .07, .065, .06, .055], 8)
    mat.pave(x + s * 2.7, x + s * 3.65, y - .17, y + .17, 9.66, 9.84); xa, xb = sorted((x + s * 2.7, x + s * 3.65)); tete.pave(xa + .12, xb - .08, y - .12, y + .12, 9.615, 9.655)
for y in range(8, TUNNEL - 20, 30): lampadaire(1, y); lampadaire(-1, y + 15)
for y in range(PONT + 23, CALME, 60): lampadaire(1, y)
for k, y in enumerate(range(CALME + 8, LONG - 10, 45)): lampadaire(1 if k % 2 else -1, y)
mat.repere = verts.repere = 92                                          # un carrefour : les feux sont au vert
mat.tube([(10.6, 92, 0), (10.6, 92, 6.6), (10.2, 92, 6.8), (-2.5, 92, 7.1)], [.12, .1, .08, .06], 8)
for x in (-1.9, 3.6): mat.pave(x - .19, x + .19, 91.85, 92.15, 5.75, 6.95); verts.tube([(x, 91.83, 5.98), (x, 91.80, 5.98)], .13, 14); verts.noter([(x + .13 * math.cos(i * .628), 91.8, 5.98 + .13 * math.sin(i * .628)) for i in range(10)], [tuple(range(10))])
details.repere = vieux.repere = 158                                     # le métro aérien passe au-dessus de la rue
details.pave(-60, 60, 153, 163, 9.0, 10.3); details.pave(-60, 60, 152.8, 153.1, 10.3, 11.1)
for x in (-14.2, 10.6): details.pave(x - .6, x + .6, 156.5, 159.5, 0, 9)
for k in range(4): vieux.pave(-46 + k * 15.2, -31.6 + k * 15.2, 155.5, 158.5, 10.9, 14.2, .4 + k * .01)
piece(vieux.maille("metro", mat_immeuble("wagons", 1.9, 3.75, .95, 1.6 * nuit + .2, vitre=.75, froid=.45)))

# ------------------------------------------------------------------ le tunnel
profil = [(9.8, -.1), (9.8, 3.6), (9.2, 4.9), (7.6, 5.9), (4.5, 6.6), (-1.9, 6.9), (-8.3, 6.6), (-11.4, 5.9), (-13.0, 4.9), (-13.6, 3.6), (-13.6, -.1)]
t = Tas(); t.extrude(profil, TUNNEL, PONT, 2); piece(t.maille("tunnel", mat_carreaux()))
t = Tas(); t.long(9.2, 9.8, TUNNEL, PONT, 0, .5, 2); t.long(-13.6, -13, TUNNEL, PONT, 0, .5, 2)
for y in (TUNNEL, PONT):
    t.repere = y; e = (0, 1.2) if y == TUNNEL else (-1.2, 0)
    t.pave(-90, -13.6, y + e[0], y + e[1], -.1, 11); t.pave(9.8, 90, y + e[0], y + e[1], -.1, 11); t.pave(-13.6, 9.8, y + e[0], y + e[1], 6.9, 11)
    for d in e:                                                         # les écoinçons de la voûte
        t.noter([(9.8, y + d, 6.9)] + [(x, y + d, z) for x, z in profil[1:6]], [tuple(range(6))]); t.noter([(-13.6, y + d, 6.9)] + [(x, y + d, z) for x, z in profil[5:10]], [tuple(range(6))])
piece(t.maille("portails", beton))
t = Tas()
for y in range(TUNNEL + 3, PONT - 5, 6):
    for x in (-7.4, 3.6): t.long(x - .09, x + .09, y, y + 4.7, 6.38, 6.44, 2.4)
piece(t.maille("tubes", tubes))
for y in (TUNNEL + 40, TUNNEL + 100):
    for x in (-3.4, -.4): mat.repere = y; mat.tube([(x, y, 5.9), (x, y + 3.4, 5.9)], .52, 16)

# ------------------------------------------------------------------ le pont suspendu
t, amp, rouges = Tas(), Tas(), Tas(); G, D = -14.9, 11.1; P1, P2 = PONT + 58, CALME - 50; HAUT = 46
for y in (P1, P2):
    t.repere = rouges.repere = y
    for x in (G, D):
        t.pave(x - 1.1, x + 1.1, y - 1.6, y + 1.6, -12, HAUT); rouges.pave(x - .3, x + .3, y - 1.9, y - 1.6, HAUT + .2, HAUT + .8); rouges.pave(x - .2, x + .2, y - 1.8, y - 1.6, 21, 21.4)
    for z in (11, 28, HAUT - 2.5): t.pave(G, D, y - 1, y + 1, z, z + 2.2)
    for q in (0, 1):                                                    # croisillons
        for z0, z1 in ((13.2, 28), (30.2, HAUT - 2.5)): t.tube([(G if q else D, y, z0), (D if q else G, y, z1)], .28, 6)
def cable(y):
    if y < P1: return 3 + (HAUT - 3) * ((y - PONT) / (P1 - PONT)) ** 1.5
    if y > P2: return 3 + (HAUT - 3) * ((CALME - y) / (CALME - P2)) ** 1.5
    return 5 + (HAUT - 5) * ((y - (P1 + P2) / 2) / ((P2 - P1) / 2)) ** 2
t.repere = None
for x in (G, D):
    t.tube([(x, y, cable(y)) for y in range(PONT, CALME + 1, 3)], .24, 7)
    for y in range(PONT + 6, CALME - 3, 6):
        if min(abs(y - P1), abs(y - P2)) > 2: t.tube([(x, y, 0), (x, y, cable(y))], .045, 4)
        z = cable(y) + .42; amp.repere = y; amp.pave(x - .13, x + .13, y - .13, y + .13, z - .13, z + .13)
    for z in (.62, .95, 1.25): t.long(x + (.25 if x < 0 else -.32), x + (.32 if x < 0 else -.25), PONT, CALME, z, z + .06, 3)
    for y in range(PONT, CALME, 3): t.pave(x + (.22 if x < 0 else -.36), x + (.36 if x < 0 else -.22), y - .06, y + .06, 0, 1.3)
    t.long(x - .45, x + .45, PONT, CALME, -2.3, -.4, 3)
piece(t.maille("pont", acier)); piece(amp.maille("ampoules", ampoule)); piece(rouges.maille("rouges", balise))

# ------------------------------------------------------------------ le quartier calme : palmiers, poteaux de bois, voitures garées
def palmier(graine, x, y, tr, fe):
    r = random.Random(graine); tr.repere = fe.repere = y; h = r.uniform(11, 17); px, py = r.uniform(-.7, .7), r.uniform(-.5, .5)
    tr.tube([(x + px * (z / h) ** 2, y + py * (z / h) ** 2, z) for z in (0, h * .3, h * .6, h * .85, h)], [.2, .16, .13, .12, .15], 7)
    for i in range(34):
        an = i * 2.4 + r.uniform(-.2, .2); mont = r.uniform(-.55, 1.0); lg = r.uniform(2.0, 2.9); pts = []
        for q in range(7):
            u = q / 6; d = lg * u; pts.append((x + px + math.cos(an) * d, y + py + math.sin(an) * d, h + .1 + mont * d - .42 * d * d * (.9 if mont > 0 else .5)))
        for q in range(6):
            (ax, ay, az), (bx, by, bz) = pts[q], pts[q + 1]
            for c in (-1, 1):       # folioles
                for w in (.15, .5, .85):
                    mx, my, mz = ax + (bx - ax) * w, ay + (by - ay) * w, az + (bz - az) * w; lf = .75 * (1 - .55 * (q + w) / 6)
                    nx, ny = -math.sin(an) * c, math.cos(an) * c
                    fe.noter([(mx - math.cos(an) * .05, my - math.sin(an) * .05, mz), (mx + math.cos(an) * .05, my + math.sin(an) * .05, mz), (mx + nx * lf + math.cos(an) * .35, my + ny * lf + math.sin(an) * .35, mz - lf * .5)], [(0, 1, 2)])

tr, fe = Tas(), Tas()
for g, (x, y) in enumerate([(12.6, 41), (-16.4, 86), (13.2, 141)] + [(12.4 + (k % 3) * .5, CALME + 14 + k * 17) for k in range(8)] + [(-16.6 + (k % 2) * .7, CALME + 6 + k * 19) for k in range(8)]): palmier(g + 1, x, y, tr, fe)
piece(tr.maille("troncs", metal)); piece(fe.maille("palmes", feuille))
ys = list(range(CALME + 12, LONG, 32))
for y in ys: mat.repere = y; mat.tube([(-15.2, y, 0), (-15.2, y, 11)], [.17, .12], 7); mat.pave(-16.5, -13.9, y - .07, y + .07, 10.1, 10.25); mat.pave(-16.2, -14.2, y - .07, y + .07, 9.2, 9.33)
mat.repere = None
for y, q in zip(ys, ys[1:]):
    for x, z in ((-16.4, 10.3), (-15.7, 10.3), (-14.0, 10.3), (-14.4, 9.4)): mat.tube([(x, y + (q - y) * k / 8, z - 1.1 * (1 - (k / 4 - 1) ** 2)) for k in range(9)], .018, 4)
piece(mat.maille("mats", metal)); piece(tete.maille("tetes", sodium)); piece(verts.maille("verts", vert)); piece(details.maille("details", beton))

for tour in range(-1, 3):
    for m in pieces: poser(m, tour * TOUR[0], tour * TOUR[1])

# ------------------------------------------------------------------ ce qui suit la voiture : la ville au loin et l'eau à ses pieds
cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera")); col.objects.link(cam); sc.camera = cam
suite = bpy.data.objects.new("suite", None); col.objects.link(suite)
def brut(nom, v, f, mat, graines=None):
    m = bpy.data.meshes.new(nom); m.from_pydata(v, [], f); m.materials.append(mat)
    m.attributes.new("place", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", [c for q in v for c in q])
    if graines: m.attributes.new("graine", "FLOAT", "POINT").data.foreach_set("value", graines)
    m.update(); return m
r = random.Random(77); t = Tas(); b = Tas()
for k in range(1000):
    y = r.uniform(900, 2300); ang = r.uniform(-1.12, .92); x = y * math.tan(ang)
    centre = math.exp(-((ang + .24) / .18) ** 2) + .55 * math.exp(-((ang - .22) / .1) ** 2)      # deux quartiers d'affaires
    h = (r.uniform(30, 80) + centre * r.uniform(20, 1) ** .9 * 13 + centre * 60) * (y / 1500); l, p2 = r.uniform(26, 62), r.uniform(26, 62); g = r.random()
    t.pave(x - l / 2, x + l / 2, y, y + p2, -10, h, g)
    if h > 150:
        t.pave(x - l / 3, x + l / 3, y + 4, y + p2 - 4, h, h * 1.1, g)
        if r.random() < .5: t.pave(x - .8, x + .8, y + 9, y + 11, h * 1.1, h * 1.28, g); b.pave(x - 1.3, x + 1.3, y + 8, y + 10, h * 1.28, h * 1.28 + 2.6)
poser(brut("ville", t.v, t.f, tours, t.a), parent=suite); poser(brut("balises", b.v, b.f, balise), parent=suite)
poser(brut("eau", [(-3000, -400, -9), (3000, -400, -9), (3000, 3000, -9), (-3000, 3000, -9)], [(0, 1, 2, 3)], mat_eau()), parent=suite)

# ------------------------------------------------------------------ les autres voitures
def fabriquer(face):
    """Une berline ; face : on la voit de devant, phares allumés."""
    ms = []
    def profil(pts, l, mat, nom):
        n = len(pts); m = brut(nom, [(-l / 2, q[0], q[1]) for q in pts] + [(l / 2, q[0], q[1]) for q in pts], [tuple(range(n)), tuple(reversed(range(n, 2 * n)))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mat)
        for q in m.polygons: q.use_smooth = True
        ms.append((m, True))
    profil([(.12, .2), (0, .45), (0, .86), (.1, .96), (4.3, .8), (4.45, .3)], 1.84, laque, "caisse"); profil([(.35, .97), (1.0, 1.38), (2.3, 1.4), (3.2, .92)], 1.5, verre, "habitacle")
    t = Tas()
    for s in (-1, 1): t.pave(s * .66 - .2, s * .66 + .2, -.035, -.02, .70, .775)
    t.pave(-.8, .8, -.03, -.02, .77, .783); ms.append((brut("feux", t.v, t.f, feu), False)); t = Tas()
    for s in (-1, 1): t.pave(s * .68 - .12, s * .68 + .12, 4.44, 4.47, .56, .68)
    if face: ms.append((brut("phares", t.v, t.f, phare), False))
    t = Tas()
    for s in (-1, 1): t.pave(s * .76 - .12, s * .76 + .12, .5, 1.1, 0, .5); t.pave(s * .76 - .12, s * .76 + .12, 3.3, 3.9, 0, .5)
    ms.append((brut("roues", t.v, t.f, metal), False)); return ms
dos, faces = fabriquer(False), fabriquer(True)
mobiles = []            # (objet, écart à l'axe, sa place quand nous avons parcouru im mètres, demi-tour)
def voiture(x, ou, venant=False):
    e = bpy.data.objects.new("auto", None); col.objects.link(e); mobiles.append((e, x, ou, venant))
    for m, arrondi in (faces if venant else dos):
        o = poser(m, parent=e)
        if arrondi: bv = o.modifiers.new("arrondi", "BEVEL"); bv.width = .07; bv.segments = 3
for x, d, ampl, ph in ((1.75, 46, 15, 0), (-3.7, 88, 22, 2.1), (1.9, 150, 20, 4.0)): voiture(x, lambda im, d=d, m=ampl, ph=ph: im + d + m * math.sin(2 * math.pi * im / LONG + ph))
for x, s0 in ((-8.0, 70), (-8.2, 230), (-11.2, 335), (-7.9, 520), (-8.1, 690)):        # en face, aussi vite que nous : tout revient en place au tour suivant
    for k in (0, 1, 2): voiture(x, lambda im, s0=s0 + k * LONG: s0 - im, True)
for x, s in ((8.1, 24), (8.1, 31), (8.2, 132), (8.1, CALME + 34), (8.0, CALME + 62), (8.2, CALME + 121)):        # garées, feux éteints
    for k in (0, 1):
        voiture(x, lambda im, s=s + k * LONG: s)
        for o in mobiles[-1][0].children:
            if o.data.name.startswith("feux"): o.hide_render = True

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

# ------------------------------------------------------------------ prise de vue : point de fuite au nombre d'or, focale de cinéma
c = cam.data; c.lens = 40; c.sensor_width = 36; c.clip_end = 4000
c.shift_x = -(.618 - .5); c.shift_y = .055
c.dof.use_dof = True; c.dof.focus_distance = 30; c.dof.aperture_fstop = .2       # les lumières lointaines deviennent des disques
mien = bpy.data.lights.new("nos_phares", "SPOT"); mien.energy = 900 * nuit; mien.color = (1, .78, .52); mien.spot_size = math.radians(56); mien.spot_blend = 1; mien.shadow_soft_size = .1
o = bpy.data.objects.new("nos_phares", mien); o.parent = cam; o.location = (0, -.8, -2.2); o.rotation_euler = (math.radians(-3), 0, 0); col.objects.link(o)

lot = []
for m in a.images.split(","):
    d, _, f = m.partition("-"); lot += range(int(d), int(f or d) + 1)
cles = sorted({k for im in lot for k in (im - 1, im, im + 1)}); mobiles = [m for m in mobiles if m[0].children]
def cle(o, im, lieu, angles): o.location = lieu; o.rotation_euler = angles; o.keyframe_insert("location", frame=im); o.keyframe_insert("rotation_euler", frame=im)
for im in cles:
    ici = im / PAR_METRE
    cle(cam, im, monde(1.35, ici, 1.42), (math.radians(90) + .5 * math.atan((haut(ici + 9) - haut(ici)) / 9), 0, -cap(ici + 6)))
    cle(suite, im, (*point(ici), 0), (0, 0, 0))
    for o, x, ou, venant in mobiles: s = ou(ici); cle(o, im, monde(x, s, 0), (math.atan((haut(s + 2) - haut(s - 2)) / 4) * (-1 if venant else 1), 0, -cap(s) + (math.pi if venant else 0)))
for act in bpy.data.actions:
    for f in (act.fcurves if hasattr(act, "fcurves") else [f for l in act.layers for s in l.strips for b in s.channelbags for f in b.fcurves]):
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

for im in lot:
    f = os.path.join(os.path.abspath(a.sortie), ("matin-" if MATIN else "") + "%04d" % im + ".exr")
    if os.path.exists(f) and len(lot) > 1: continue
    t0 = time.time(); sc.frame_set(im); re.filepath = f[:-4] + "_encours.exr"; bpy.ops.render.render(write_still=True); os.replace(re.filepath, f)   # un arrêt en plein calcul ne laisse pas d'image abîmée
    print("IMAGE", im, "%.1f s" % (time.time() - t0), flush=True)
