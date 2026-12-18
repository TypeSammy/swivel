"""Final Swivel icon (B2, 120-degree arrows), hand-tuned per pixel size.
Writes SVGs to logo-drafts/final/. No dependencies. Then run render_final.sh."""
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "final")
TEAL, MINT, GHOST = "#0E9E8A", "#ECF7F3", "#A9DCD2"
SWEEP, TIPS = 120, (340, 160)  # each arrow ends at these angles (0 = right, clockwise)


def arrow(cx, cy, r, a0, a1, sw, hl, hw, col, hwi=None):
    """Arc of radius r from a0 to a1 (clockwise) plus a flat triangular head.
    hl = head length (px along arc), hw = half-width of head base (px)."""
    P = lambda a, rr: (cx + rr * math.cos(math.radians(a)), cy + rr * math.sin(math.radians(a)))
    da = math.degrees(hl / r)
    base = a1 - da
    x0, y0 = P(a0, r)
    x1, y1 = P(base + 0.5, r)  # tuck the line end under the head
    large = 1 if (base - a0) % 360 > 180 else 0
    tip, bo, bi = P(a1, r), P(base, r + hw), P(base, r - (hwi if hwi is not None else hw))
    return (f'<path d="M{x0:.2f} {y0:.2f} A{r} {r} 0 {large} 1 {x1:.2f} {y1:.2f}" fill="none" '
            f'stroke="{col}" stroke-width="{sw}" stroke-linecap="round"/>'
            f'<path d="M{bo[0]:.2f} {bo[1]:.2f} L{tip[0]:.2f} {tip[1]:.2f} L{bi[0]:.2f} {bi[1]:.2f} Z" fill="{col}"/>')


def glyph(p, col, ghost=None):
    c = p["c"]
    sx, sy, sw_, sh, srx = p["scr"]
    g = ""
    if ghost:
        g += f'<rect x="{sy}" y="{sx}" width="{sh}" height="{sw_}" rx="{srx}" fill="{ghost}"/>'
    g += f'<rect x="{sx}" y="{sy}" width="{sw_}" height="{sh}" rx="{srx}" fill="{col}"/>'
    for t in TIPS:
        t += p.get("turn", 0)  # small sizes: tips sit a little further round, where there is room
        g += arrow(c, c, p["r"], t - SWEEP, t, p["sw"], p["hl"], p["hw"], col, p.get("hwi"))
    return g


def svg(n, body):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{n}" height="{n}" viewBox="0 0 {n} {n}">{body}</svg>\n'


# Per-size tuning, all in real pixels. scr = (x, y, w, h, rx) on whole pixels; strokes are whole px
# and radii chosen so stroke edges land on pixel edges at the top/bottom of each arc.
APP = {  # mint plate + teal glyph
    16: dict(plate=(0, 3.5), c=8, scr=(6, 5, 4, 6, 1), r=6, sw=2, hl=3.2, hw=3.4, hwi=1.6, turn=12),
    20: dict(plate=(0, 4.5), c=10, scr=(8, 6, 4, 8, 1), r=7, sw=2, hl=3.6, hw=3.4, hwi=2, turn=12),
    24: dict(plate=(0, 5.5), c=12, scr=(9, 7, 6, 10, 1.5), r=9, sw=2, hl=4.2, hw=3.8, hwi=2.4, turn=10),
    32: dict(plate=(1, 7), c=16, scr=(12, 10, 8, 12, 2), r=10.5, sw=3, hl=5.8, hw=5.4, hwi=3.2, turn=8),
    40: dict(plate=(1, 9), c=20, scr=(15, 12, 10, 16, 2.5), r=13.5, sw=3, hl=6.3, hw=5.4, hwi=4, turn=4),
    48: dict(plate=(2, 10.5), c=24, scr=(17, 13, 14, 22, 3), r=17, sw=4, hl=8.4, hw=6.8, ghost=True),
}
TRAY = {  # glyph only, fills the square
    16: dict(c=8, scr=(6, 5, 4, 6, 1), r=6, sw=2, hl=3.2, hw=3.2, hwi=1.6, turn=12),
    20: dict(c=10, scr=(8, 6, 4, 8, 1), r=8, sw=2, hl=4, hw=3.4, hwi=2.2, turn=12),
    24: dict(c=12, scr=(9, 7, 6, 10, 1.5), r=9, sw=3, hl=5.2, hw=4.4, hwi=2.8, turn=10),
    32: dict(c=16, scr=(12, 9, 8, 14, 2), r=12, sw=3, hl=6.4, hw=5.4, hwi=3.6, turn=8),
}


def master():
    """The big B2 design (same as b2-turn.svg), used for 64 px and up."""
    p = dict(c=128, scr=(90, 66, 76, 124, 16), r=94, sw=21, hl=21 * 2.0, hw=21 * 1.75)
    g = (f'<rect x="8" y="8" width="240" height="240" rx="56" fill="{MINT}"/>'
         f'<rect x="66" y="90" width="124" height="76" rx="16" fill="{GHOST}"/>'
         + glyph(p, TEAL))
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">{g}</svg>\n'


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    # master = the approved B2 design, unchanged
    open(os.path.join(OUT, "master.svg"), "w").write(open(os.path.join(HERE, "b2-turn.svg")).read())
    for n, p in APP.items():
        m, rx = p["plate"]
        body = f'<rect x="{m}" y="{m}" width="{n-2*m}" height="{n-2*m}" rx="{rx}" fill="{MINT}"/>'
        body += glyph(p, TEAL, GHOST if p.get("ghost") else None)
        open(os.path.join(OUT, f"app-{n}.svg"), "w").write(svg(n, body))
    for n, p in TRAY.items():
        for tone, col in (("white", "#FFFFFF"), ("black", "#000000")):
            open(os.path.join(OUT, f"tray-{tone}-{n}.svg"), "w").write(svg(n, glyph(p, col)))
    print("ok")
