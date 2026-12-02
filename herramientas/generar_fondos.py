"""Genera los 10 fondos A4 (SVG) para las hojas de los alumnos."""
import math, random, sys, os

OUT = sys.argv[1]
W, H = 210, 297
PANEL = (16, 16, 178, 265)  # x, y, w, h del recuadro blanco del contenido

# ---------- Motivos (centrados en 0,0, ~12 mm) ----------
def star(c, c2):
    pts = []
    for i in range(10):
        r = 6 if i % 2 == 0 else 2.6
        a = -math.pi / 2 + i * math.pi / 5
        pts.append(f"{r*math.cos(a):.2f},{r*math.sin(a):.2f}")
    return f'<polygon points="{" ".join(pts)}" fill="{c}" stroke="{c2}" stroke-width="0.5" stroke-linejoin="round"/>'

def sparkle(c, c2):
    return f'<path d="M0,-5 Q0.8,-0.8 5,0 Q0.8,0.8 0,5 Q-0.8,0.8 -5,0 Q-0.8,-0.8 0,-5Z" fill="{c}"/>'

def heart(c, c2):
    return (f'<path d="M0,5 C-7,0 -6,-6 -2.6,-6 C-1.2,-6 -0.4,-5 0,-4 C0.4,-5 1.2,-6 2.6,-6 C6,-6 7,0 0,5Z" '
            f'fill="{c}" stroke="{c2}" stroke-width="0.5"/><ellipse cx="-2.6" cy="-3.6" rx="1.1" ry="0.7" fill="#fff" opacity=".7"/>')

def flower(c, c2):
    p = "".join(f'<circle cx="{3.4*math.cos(a):.2f}" cy="{3.4*math.sin(a):.2f}" r="2.9" fill="{c}"/>'
                for a in [i * 2 * math.pi / 5 for i in range(5)])
    return p + f'<circle r="2.3" fill="{c2}"/><circle cx="-.6" cy="-.6" r=".7" fill="#fff" opacity=".7"/>'

def butterfly(c, c2):
    return (f'<ellipse cx="-3.6" cy="-2.4" rx="3.6" ry="3" fill="{c}" transform="rotate(-20 -3.6 -2.4)"/>'
            f'<ellipse cx="3.6" cy="-2.4" rx="3.6" ry="3" fill="{c}" transform="rotate(20 3.6 -2.4)"/>'
            f'<ellipse cx="-2.8" cy="2.6" rx="2.6" ry="2.1" fill="{c2}" transform="rotate(20 -2.8 2.6)"/>'
            f'<ellipse cx="2.8" cy="2.6" rx="2.6" ry="2.1" fill="{c2}" transform="rotate(-20 2.8 2.6)"/>'
            f'<rect x="-.6" y="-4.5" width="1.2" height="9" rx=".6" fill="#5b4b6b"/>'
            f'<path d="M0,-4.4 Q-1.5,-7 -2.6,-7.2 M0,-4.4 Q1.5,-7 2.6,-7.2" stroke="#5b4b6b" stroke-width=".4" fill="none"/>'
            f'<circle cx="-3.8" cy="-2.6" r="1" fill="#fff" opacity=".7"/><circle cx="3.8" cy="-2.6" r="1" fill="#fff" opacity=".7"/>')

def rocket(c, c2):
    return (f'<path d="M-2,4 L-5,7 L-5,2.5 Z M2,4 L5,7 L5,2.5 Z" fill="{c2}"/>'
            f'<path d="M0,-8 C3.2,-5 3,0 2.4,5 L-2.4,5 C-3,0 -3.2,-5 0,-8Z" fill="{c}" stroke="#41506b" stroke-width=".4"/>'
            f'<circle cy="-1.5" r="1.4" fill="#e8f4ff" stroke="#41506b" stroke-width=".4"/>'
            f'<path d="M-1.6,5.2 L0,9 L1.6,5.2Z" fill="#ffb03a"/>')

def planet(c, c2):
    return (f'<circle r="4.6" fill="{c}"/><circle cx="-1.4" cy="-1.6" r="1.2" fill="#fff" opacity=".35"/>'
            f'<ellipse rx="8" ry="2.2" fill="none" stroke="{c2}" stroke-width="1.1" transform="rotate(-18)"/>')

def ball(c, c2):
    return (f'<circle r="5.5" fill="#fff" stroke="#334155" stroke-width=".6"/>'
            f'<polygon points="0,-2 1.9,-0.6 1.2,1.6 -1.2,1.6 -1.9,-0.6" fill="#334155"/>'
            f'<path d="M0,-2 L0,-5.4 M1.9,-0.6 L5.2,-1.6 M1.2,1.6 L3.2,4.4 M-1.2,1.6 L-3.2,4.4 M-1.9,-0.6 L-5.2,-1.6" stroke="#334155" stroke-width=".5"/>')

def dino(c, c2):
    return (f'<path d="M-8,3 Q-5,2 -3,-1 Q-1,-4 2,-3 L3,-7 Q5,-9 7,-7.4 Q8,-6 6.5,-5 L5,-4.6 Q5,0 3,3 '
            f'L3,6 L1.6,6 L1.4,3.6 L-1.4,3.6 L-1.6,6 L-3,6 L-3,3.4 Q-6,4.4 -8,3Z" fill="{c}" stroke="{c2}" stroke-width=".4"/>'
            f'<circle cx="5.4" cy="-7" r=".55" fill="#1f2937"/>'
            f'<path d="M-2.5,-1.4 L-1.6,-3 L-0.6,-1.8 L0.4,-3.6 L1.2,-2.4" fill="none" stroke="{c2}" stroke-width=".7" stroke-linejoin="round"/>')

def leaf(c, c2):
    return f'<path d="M0,-6 Q5,-1 0,6 Q-5,-1 0,-6Z" fill="{c}"/><path d="M0,-5 L0,5.5" stroke="{c2}" stroke-width=".4"/>'

def car(c, c2):
    return (f'<path d="M-8,2 L-8,-1 Q-8,-2 -6.6,-2.2 L-4,-2.6 L-2,-5.4 Q-1.4,-6 0,-6 L3.6,-6 Q4.6,-6 5,-5.2 L6.4,-2.6 '
            f'L7.4,-2.2 Q8,-2 8,-1 L8,2Z" fill="{c}" stroke="#334155" stroke-width=".4"/>'
            f'<path d="M-1.4,-2.8 L0,-5 L2.4,-5 L2.4,-2.8Z M3.2,-2.8 L3.2,-5 L4.4,-5 L5.4,-2.8Z" fill="#dbeafe"/>'
            f'<circle cx="-4.4" cy="2.2" r="2" fill="#334155"/><circle cx="-4.4" cy="2.2" r=".8" fill="#cbd5e1"/>'
            f'<circle cx="4.4" cy="2.2" r="2" fill="#334155"/><circle cx="4.4" cy="2.2" r=".8" fill="#cbd5e1"/>'
            f'<rect x="-8" y="-1" width="1.4" height="1" fill="{c2}"/>')

def bolt(c, c2):
    return f'<polygon points="1.5,-8 -4,1 -0.5,1 -2,8 4,-1.5 0.6,-1.5" fill="{c}" stroke="{c2}" stroke-width=".5" stroke-linejoin="round"/>'

def crown(c, c2):
    return (f'<path d="M-7,4 L-7,-3 L-3.5,0 L0,-5 L3.5,0 L7,-3 L7,4Z" fill="{c}" stroke="{c2}" stroke-width=".5" stroke-linejoin="round"/>'
            f'<rect x="-7" y="2.4" width="14" height="1.6" fill="{c2}" opacity=".6"/>'
            f'<circle cx="-7" cy="-3.6" r="1" fill="{c2}"/><circle cy="-5.6" r="1" fill="{c2}"/><circle cx="7" cy="-3.6" r="1" fill="{c2}"/>'
            f'<circle cy="0.6" r="1" fill="#fff" opacity=".8"/>')

def cloud(c, c2):
    return (f'<g fill="{c}"><circle cx="-4" cy="1" r="3"/><circle cx="0" cy="-1.4" r="4"/><circle cx="4" cy="1" r="3"/>'
            f'<rect x="-4" y="1" width="8" height="3" /></g>')

def rainbow(c, c2):
    cols = ["#f87171", "#fbbf24", "#34d399", "#60a5fa", "#a78bfa"]
    arcs = "".join(f'<path d="M{-8+i*1.3},3 A{8-i*1.3},{8-i*1.3} 0 0 1 {8-i*1.3},3" fill="none" stroke="{col}" stroke-width="1.3"/>'
                   for i, col in enumerate(cols))
    return arcs + cloud("#fff", c2).replace('<g ', '<g transform="translate(-7,3) scale(.45)" ') + \
        cloud("#fff", c2).replace('<g ', '<g transform="translate(7,3) scale(.45)" ')

def moon(c, c2):
    return f'<path d="M2,-6 A6,6 0 1 0 6,3 A4.6,4.6 0 1 1 2,-6Z" fill="{c}" stroke="{c2}" stroke-width=".4"/>'

def pencil(c, c2):
    return (f'<g transform="rotate(-35)"><rect x="-8" y="-1.6" width="12" height="3.2" fill="{c}" stroke="#334155" stroke-width=".3"/>'
            f'<rect x="-10" y="-1.6" width="2" height="3.2" fill="#f9a8d4" stroke="#334155" stroke-width=".3"/>'
            f'<path d="M4,-1.6 L8,0 L4,1.6Z" fill="#fde7c7" stroke="#334155" stroke-width=".3"/><path d="M6.8,-.5 L8,0 L6.8,.5Z" fill="#334155"/></g>')

def crayon(c, c2):
    return (f'<g transform="rotate(30)"><rect x="-6" y="-1.8" width="10" height="3.6" rx=".6" fill="{c}"/>'
            f'<rect x="-3" y="-1.8" width="4" height="3.6" fill="#fff" opacity=".35"/><path d="M4,-1.8 L7,-0.6 L7,0.6 L4,1.8Z" fill="{c}"/></g>')

def ruler(c, c2):
    ticks = "".join(f'<path d="M{-8+i*2},-2 L{-8+i*2},{-0.6 if i%2 else 0.2}" stroke="#334155" stroke-width=".25"/>' for i in range(9))
    return f'<g transform="rotate(20)"><rect x="-9" y="-2" width="18" height="4.4" rx=".5" fill="{c}" stroke="#334155" stroke-width=".3"/>{ticks}</g>'

MOTIVOS = dict(star=star, sparkle=sparkle, heart=heart, flower=flower, butterfly=butterfly, rocket=rocket, planet=planet,
               ball=ball, dino=dino, leaf=leaf, car=car, bolt=bolt, crown=crown, cloud=cloud, rainbow=rainbow, moon=moon,
               pencil=pencil, crayon=crayon, ruler=ruler)

# ---------- Temas ----------
TEMAS = {
    "nene-1": dict(nombre="Espacio", bg1="#e6f0ff", bg2="#d7e7ff", borde="#3b82f6",
                   motivos=["rocket", "planet", "star", "sparkle", "moon", "pencil"],
                   colores=[("#60a5fa", "#ef4444"), ("#fbbf24", "#f59e0b"), ("#a78bfa", "#7c3aed"), ("#f97316", "#fdba74")]),
    "nene-2": dict(nombre="Dinosaurios", bg1="#eafbe7", bg2="#d9f5d3", borde="#16a34a",
                   motivos=["dino", "leaf", "dino", "leaf", "sparkle", "crayon"],
                   colores=[("#4ade80", "#15803d"), ("#86efac", "#166534"), ("#fbbf24", "#a16207"), ("#2dd4bf", "#0f766e")]),
    "nene-3": dict(nombre="Fútbol", bg1="#e9f7ee", bg2="#d6efdf", borde="#059669",
                   motivos=["ball", "star", "ball", "sparkle", "pencil", "ruler"],
                   colores=[("#34d399", "#047857"), ("#60a5fa", "#1d4ed8"), ("#fbbf24", "#b45309")]),
    "nene-4": dict(nombre="Autos", bg1="#eef4fb", bg2="#e1ebf7", borde="#0284c7",
                   motivos=["car", "sparkle", "car", "cloud", "pencil", "star"],
                   colores=[("#ef4444", "#fca5a5"), ("#38bdf8", "#0369a1"), ("#facc15", "#ca8a04"), ("#22c55e", "#15803d")]),
    "nene-5": dict(nombre="Súper héroe", bg1="#fff4e6", bg2="#ffe7cc", borde="#f08a24",
                   motivos=["bolt", "star", "bolt", "sparkle", "crayon", "ruler"],
                   colores=[("#fbbf24", "#d97706"), ("#3b82f6", "#1e40af"), ("#ef4444", "#991b1b"), ("#f97316", "#c2410c")]),
    "nena-1": dict(nombre="Mariposas y flores", bg1="#fff0f6", bg2="#ffe1ee", borde="#ec4899",
                   motivos=["butterfly", "flower", "flower", "sparkle", "leaf", "pencil"],
                   colores=[("#f9a8d4", "#db2777"), ("#c4b5fd", "#7c3aed"), ("#fde68a", "#f59e0b"), ("#a7f3d0", "#059669")]),
    "nena-2": dict(nombre="Arcoíris", bg1="#f5f0ff", bg2="#ebe2ff", borde="#8b5cf6",
                   motivos=["rainbow", "cloud", "star", "sparkle", "heart", "crayon"],
                   colores=[("#c4b5fd", "#8b5cf6"), ("#f9a8d4", "#ec4899"), ("#fde68a", "#f59e0b"), ("#ffffff", "#c4b5fd")]),
    "nena-3": dict(nombre="Corazones", bg1="#fff1f2", bg2="#ffe4e6", borde="#f43f5e",
                   motivos=["heart", "sparkle", "heart", "flower", "pencil", "heart"],
                   colores=[("#fb7185", "#e11d48"), ("#f9a8d4", "#be185d"), ("#fda4af", "#f43f5e"), ("#c4b5fd", "#7c3aed")]),
    "nena-4": dict(nombre="Estrellas y lunas", bg1="#f3efff", bg2="#e7e0ff", borde="#6d28d9",
                   motivos=["moon", "star", "sparkle", "star", "cloud", "crayon"],
                   colores=[("#fde68a", "#f59e0b"), ("#c4b5fd", "#6d28d9"), ("#f9a8d4", "#db2777")]),
    "nena-5": dict(nombre="Princesa", bg1="#fff5ec", bg2="#ffe8f1", borde="#e879f9",
                   motivos=["crown", "sparkle", "heart", "flower", "star", "ruler"],
                   colores=[("#fcd34d", "#d97706"), ("#f0abfc", "#c026d3"), ("#f9a8d4", "#db2777"), ("#a5f3fc", "#0891b2")]),
}

def puntos_borde(paso):
    """Puntos a lo largo de la franja exterior (fuera del panel)."""
    x0, y0, w, h = PANEL
    m = x0 / 2 + 0.5
    pts = []
    for x in range(int(m), W, paso):
        pts += [(x, m), (x, H - m)]
    for y in range(int(m) + paso, H - paso, paso):
        pts += [(m, y), (W - m, y)]
    return pts

def generar(clave, t):
    rnd = random.Random(clave)
    partes = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}mm" height="{H}mm">',
              '<defs>',
              f'<linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="{t["bg1"]}"/><stop offset="1" stop-color="{t["bg2"]}"/></linearGradient>',
              '</defs>',
              f'<rect width="{W}" height="{H}" fill="url(#g)"/>']
    # Confetti suave
    for _ in range(140):
        x, y = rnd.uniform(0, W), rnd.uniform(0, H)
        c = rnd.choice(t["colores"])[0]
        partes.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{rnd.uniform(.4, 1.1):.2f}" fill="{c}" opacity=".45"/>')
    # Motivos en el borde
    for i, (x, y) in enumerate(puntos_borde(19)):
        nombre = t["motivos"][rnd.randrange(len(t["motivos"]))]
        c, c2 = rnd.choice(t["colores"])
        s = rnd.uniform(.8, 1.1)
        rot = rnd.uniform(-25, 25)
        partes.append(f'<g transform="translate({x + rnd.uniform(-2, 2):.1f},{y + rnd.uniform(-2, 2):.1f}) rotate({rot:.0f}) scale({s:.2f})">{MOTIVOS[nombre](c, c2)}</g>')
    # Panel blanco del contenido
    x0, y0, w, h = PANEL
    partes.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="{h}" rx="7" fill="#ffffff" opacity=".94"/>')
    # Encabezado ondulado de color (ahi van el logo y el titulo)
    partes.append(f'<clipPath id="cp"><rect x="{x0}" y="{y0}" width="{w}" height="{h}" rx="7"/></clipPath>')
    partes.append(f'<g clip-path="url(#cp)"><path d="M{x0},{y0} H{x0+w} V{y0+36} C{x0+w*0.75},{y0+44} {x0+w*0.55},{y0+30} {x0+w*0.35},{y0+38} '
                  f'S{x0+w*0.1},{y0+34} {x0},{y0+40} Z" fill="{t["bg2"]}"/>'
                  f'<path d="M{x0},{y0+40} C{x0+w*0.1},{y0+34} {x0+w*0.2},{y0+36} {x0+w*0.35},{y0+38} S{x0+w*0.75},{y0+44} {x0+w},{y0+36}" '
                  f'fill="none" stroke="{t["borde"]}" stroke-width=".8" opacity=".6"/></g>')
    # Marca de agua en el centro
    c, c2 = t["colores"][0]
    partes.append(f'<g transform="translate({W/2},{H/2+20}) scale(7)" opacity=".06">{MOTIVOS[t["motivos"][0]](t["borde"], t["borde"])}</g>')
    partes.append(f'<rect x="{x0 + 2}" y="{y0 + 2}" width="{w - 4}" height="{h - 4}" rx="5.5" fill="none" stroke="{t["borde"]}" stroke-width=".5" stroke-dasharray="2 1.6" opacity=".7"/>')
    # Motivos grandes que "asoman" en las esquinas del panel
    esquinas = [(x0 + 5, y0 + h - 7, -15), (x0 + w - 7, y0 + h - 9, 12)]
    for (x, y, rot), nombre in zip(esquinas, [t["motivos"][0], t["motivos"][1]]):
        c, c2 = t["colores"][0]
        partes.append(f'<g transform="translate({x},{y}) rotate({rot}) scale(1.9)" opacity=".95">{MOTIVOS[nombre](c, c2)}</g>')
    partes.append('</svg>')
    return "\n".join(partes)

os.makedirs(OUT, exist_ok=True)
for clave, t in TEMAS.items():
    with open(os.path.join(OUT, clave + ".svg"), "w", encoding="utf-8") as f:
        f.write(generar(clave, t))
    print(clave, t["nombre"])
