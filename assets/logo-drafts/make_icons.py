"""Generate Swivel logo draft SVGs. Run: python3 make_icons.py (no dependencies)."""
import math
import os

OUT = os.path.dirname(os.path.abspath(__file__))


def arrow_arc(cx, cy, r, a0, a1, width, color, head=1.0):
    """Clockwise arc (screen coords, degrees, 0 = right, 90 = down) from a0 to a1,
    ending in a triangular arrowhead pointing along the direction of travel."""
    hl = width * 1.7 * head  # head length
    hw = width * 1.55 * head  # half-width of head base
    # shorten the arc so the head tip lands at a1
    a_end = a1 - math.degrees(hl / r) * 0.75
    p = lambda a, rr=r: (cx + rr * math.cos(math.radians(a)), cy + rr * math.sin(math.radians(a)))
    x0, y0 = p(a0)
    x1, y1 = p(a_end)
    large = 1 if (a_end - a0) % 360 > 180 else 0
    arc = (f'<path d="M{x0:.1f} {y0:.1f} A{r} {r} 0 {large} 1 {x1:.1f} {y1:.1f}" '
           f'fill="none" stroke="{color}" stroke-width="{width}" stroke-linecap="round"/>')
    # head: base centred on the arc at a_end, tip at a1 along tangent
    tip = p(a1)
    bx, by = p(a_end - math.degrees(hl / r) * 0.25)
    bo, bi = (cx + (r + hw) * math.cos(math.radians(a_end - math.degrees(hl / r) * 0.25)),
              cy + (r + hw) * math.sin(math.radians(a_end - math.degrees(hl / r) * 0.25))), \
             (cx + (r - hw) * math.cos(math.radians(a_end - math.degrees(hl / r) * 0.25)),
              cy + (r - hw) * math.sin(math.radians(a_end - math.degrees(hl / r) * 0.25)))
    head_path = (f'<path d="M{bo[0]:.1f} {bo[1]:.1f} L{tip[0]:.1f} {tip[1]:.1f} L{bi[0]:.1f} {bi[1]:.1f} Z" '
                 f'fill="{color}" stroke="{color}" stroke-width="{width*0.35:.1f}" stroke-linejoin="round"/>')
    return arc + head_path


# ---------- glyphs: each returns SVG markup in a 256 box, plus a tight viewBox for tray use ----------

def glyph_a(c, ghost=None):
    """Pair: landscape screen top-left, portrait screen bottom-right, one curved arrow between."""
    return (
        f'<rect x="34" y="54" width="108" height="72" rx="16" fill="{c}"/>'
        f'<rect x="162" y="130" width="60" height="88" rx="14" fill="{c}"/>'
        + arrow_arc(146, 126, 62, 282, 352, 20, c)
    ), "26 26 204 204"


def glyph_b(c, ghost):
    """Turn: solid portrait screen over a faint landscape ghost, rotate arrows round the corners."""
    return (
        f'<rect x="66" y="92" width="124" height="76" rx="16" fill="{ghost}"/>'
        f'<rect x="90" y="68" width="76" height="124" rx="16" fill="{c}"/>'
        + arrow_arc(128, 130, 94, 250, 340, 21, c)
        + arrow_arc(128, 130, 94, 70, 160, 21, c)
    ), "16 16 224 224"


def glyph_c(c, ghost=None):
    """Loop: one bold circular arrow wrapped around a single landscape screen."""
    return (
        arrow_arc(128, 128, 84, 300, 600, 22, c, head=1.15)
        + f'<rect x="80" y="96" width="96" height="64" rx="13" fill="{c}"/>'
    ), "20 20 216 216"


def glyph_b_long(sweep, small=False):
    """Turn with longer arrows. sweep = degrees per arc. small = 16px/tray cut:
    no ghost, thicker strokes, glyph fills the canvas."""
    def fn(c, ghost):
        if small:
            r, w, screen = 100, 30, '<rect x="98" y="80" width="60" height="96" rx="14" fill="{c}"/>'
            vb = "4 4 248 248"
        else:
            r, w, screen = 94, 21, '<rect x="90" y="68" width="76" height="124" rx="16" fill="{c}"/>'
            vb = "16 16 224 224"
        ghost_rect = '' if (small or not ghost) else f'<rect x="66" y="92" width="124" height="76" rx="16" fill="{ghost}"/>'
        cy = 128 if small else 130
        return (ghost_rect + screen.format(c=c)
                + arrow_arc(128, cy, r, 340 - sweep, 340, w, c)
                + arrow_arc(128, cy, r, 160 - sweep, 160, w, c)), vb
    return fn


VARIANTS = {
    "a-pair": dict(fn=glyph_a, accent="#E8553F", bg="#FFF6EE", ghost=None),
    "b-turn": dict(fn=glyph_b, accent="#0E9E8A", bg="#ECF7F3", ghost="#A9DCD2"),
    "c-loop": dict(fn=glyph_c, accent="#5A52E0", bg="#F1F0FF", ghost=None),
}
TEAL = dict(accent="#0E9E8A", bg="#ECF7F3", ghost="#A9DCD2")
B_LONG = {"b2-turn": 120, "b3-turn": 150}


def small_svg(fn, color):
    g, vb = fn(color, None)
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{vb}">{g}</svg>\n'


def app_svg(v):
    g, _ = v["fn"](v["accent"], v["ghost"])
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">'
            f'<rect x="8" y="8" width="240" height="240" rx="56" fill="{v["bg"]}"/>{g}</svg>\n')


def tray_svg(v, color):
    ghost = None
    if v["ghost"]:
        ghost = color  # drawn at reduced opacity via wrapper below
    g, vb = v["fn"](color, "GHOST")
    # ghost shapes blur at tray sizes, so drop them there
    import re
    g = re.sub(r'<rect[^>]*fill="GHOST"/>', '', g)
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{vb}">{g}</svg>\n'


if __name__ == "__main__":
    for name, v in VARIANTS.items():
        with open(os.path.join(OUT, f"{name}.svg"), "w") as f:
            f.write(app_svg(v))
        for tone, col in (("white", "#FFFFFF"), ("black", "#000000")):
            with open(os.path.join(OUT, f"{name}-tray-{tone}.svg"), "w") as f:
                f.write(tray_svg(v, col))
    for name, sweep in B_LONG.items():
        v = dict(TEAL, fn=glyph_b_long(sweep))
        small = glyph_b_long(sweep, small=True)
        with open(os.path.join(OUT, f"{name}.svg"), "w") as f:
            f.write(app_svg(v))
        with open(os.path.join(OUT, f"{name}-small.svg"), "w") as f:
            f.write(small_svg(small, TEAL["accent"]))
        # 16px app icon: background square kept, thick glyph enlarged to fill it
        g, _ = small(TEAL["accent"], None)
        with open(os.path.join(OUT, f"{name}-16plate.svg"), "w") as f:
            f.write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">'
                    f'<rect width="256" height="256" rx="56" fill="{TEAL["bg"]}"/>'
                    f'<g transform="translate(128 128) scale(0.82) translate(-128 -128)">{g}</g></svg>\n')
        for tone, col in (("white", "#FFFFFF"), ("black", "#000000")):
            with open(os.path.join(OUT, f"{name}-tray-{tone}.svg"), "w") as f:
                f.write(small_svg(small, col))
    print("ok")
