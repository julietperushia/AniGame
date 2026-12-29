"""AniGame rarity card frames (Dec 2026): 9 frames, 512x716, transparent centre, ornaments inside the outer 128 px
(the 9-slice border), written to Assets/Art/UserArt/Frames. The band between the corners is the same all along each
edge, so the frame stretches to any card size. God is light so the game's rainbow tint shows.

  pip install cairocffi pillow numpy
  python Tools/ArtGen/frames.py            (from the repo root)
Then Tools > AniGame > Steps > 4. Generate UI Art.
"""
import math, sys, os, colorsys
import cairocffi as cairo
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from icons import to_pil

W, H = 512, 716
R0 = 30          # outer corner radius
O = 6            # outer inset
NAMES = ["common", "uncommon", "rare", "superrare", "ultrarare", "epic", "legendary", "mythic", "god"]
COL = [(0.62, 0.64, 0.68), (0.36, 0.78, 0.40), (0.25, 0.60, 1.00), (0.68, 0.38, 1.00), (1.00, 0.60, 0.15),
       (1.00, 0.30, 0.50), (1.00, 0.82, 0.20), (0.20, 0.95, 0.95), (1.00, 0.97, 0.88)]
BAND = [26, 28, 30, 32, 34, 36, 40, 42, 44]
GOLD = (0.98, 0.80, 0.36)

def mix(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))
def lt(c, t): return mix(c, (1, 1, 1), t)
def dk(c, t): return mix(c, (0, 0, 0), t)

def rr(ctx, d, w=W, h=H):
    r = max(3.0, R0 - (d - O))
    x0, y0, x1, y1 = d, d, w - d, h - d
    ctx.new_sub_path()
    ctx.arc(x1 - r, y0 + r, r, -math.pi / 2, 0)
    ctx.arc(x1 - r, y1 - r, r, 0, math.pi / 2)
    ctx.arc(x0 + r, y1 - r, r, math.pi / 2, math.pi)
    ctx.arc(x0 + r, y0 + r, r, math.pi, 1.5 * math.pi)
    ctx.close_path()

def profile(stops, t):
    for i in range(len(stops) - 1):
        a, ca = stops[i]; b, cb = stops[i + 1]
        if a <= t <= b: return mix(ca, cb, (t - a) / (b - a) if b > a else 0)
    return stops[-1][1]

def band(ctx, tier):
    c = COL[tier]; t = BAND[tier]
    if tier == 7:  # mythic: iridescent cyan -> violet across the band
        stops = [(0, (0.05, 0.10, 0.18)), (0.1, (0.75, 1.0, 1.0)), (0.35, (0.25, 0.85, 0.95)), (0.6, (0.62, 0.42, 1.0)),
                 (0.8, (0.95, 0.65, 1.0)), (0.92, (0.30, 0.20, 0.55)), (1, (0.05, 0.05, 0.12))]
    elif tier == 8:  # god: light metal so the rainbow tint shows
        stops = [(0, (0.55, 0.52, 0.45)), (0.1, (1, 1, 1)), (0.4, (0.95, 0.93, 0.86)), (0.65, (0.78, 0.74, 0.64)),
                 (0.85, (1, 0.99, 0.95)), (1, (0.55, 0.52, 0.45))]
    else:
        stops = [(0, dk(c, 0.75)), (0.1, lt(c, 0.55)), (0.4, c), (0.68, dk(c, 0.5)), (0.86, lt(c, 0.35)), (1, dk(c, 0.7))]
    ctx.set_line_width(1.6)
    for k in range(t * 2):
        d = O + k / 2
        rr(ctx, d); ctx.set_source_rgb(*profile(stops, k / (t * 2 - 1))); ctx.stroke()
    # crisp dark outer and inner edges
    ctx.set_line_width(2.5); rr(ctx, O + 0.5); ctx.set_source_rgba(0, 0, 0, 0.85); ctx.stroke()
    rr(ctx, O + t); ctx.set_source_rgba(0, 0, 0, 0.8); ctx.stroke()
    # engraved groove in the middle of the band from Rare up
    if tier >= 2:
        g = O + t * 0.5
        ctx.set_line_width(2); rr(ctx, g); ctx.set_source_rgba(0, 0, 0, 0.35); ctx.stroke()
        rr(ctx, g + 1.6); ctx.set_source_rgba(1, 1, 1, 0.35 if tier != 8 else 0.6); ctx.stroke()
    # inner trim line (gold) from Super Rare up; double from Legendary
    inner = O + t + 1.5
    if tier >= 3:
        trim = (1, 1, 1) if tier == 8 else (0.85, 0.95, 1.0) if tier == 7 else GOLD
        ctx.set_line_width(3.2); rr(ctx, inner + 2); ctx.set_source_rgb(*dk(trim, 0.45)); ctx.stroke()
        ctx.set_line_width(1.8); rr(ctx, inner + 2); ctx.set_source_rgb(*trim); ctx.stroke()
        if tier >= 6:
            ctx.set_line_width(1.4); rr(ctx, inner + 7); ctx.set_source_rgba(*trim, 0.8); ctx.stroke()
    # soft inner shadow over the art edge (uniform along each edge, so 9-slice safe)
    start = inner + (9 if tier >= 6 else 4 if tier >= 3 else 0)
    for k in range(16):
        ctx.set_line_width(1.2); rr(ctx, start + k)
        ctx.set_source_rgba(0, 0, 0, 0.34 * (1 - k / 16) ** 2); ctx.stroke()

# ------------------------------------------------------------------ corner ornaments (drawn at the top-left, mirrored)

def metal_grad(x0, y0, x1, y1, c, light=0.55, dark=0.55):
    g = cairo.LinearGradient(x0, y0, x1, y1)
    g.add_color_stop_rgb(0, *lt(c, light)); g.add_color_stop_rgb(0.5, *c); g.add_color_stop_rgb(1, *dk(c, dark))
    return g

OUTLINE = [(0, 0, 0, 0.9)]

def outline_fill(ctx, src, lw=2.2, alpha=None):
    ctx.set_source(src) if isinstance(src, cairo.Pattern) else ctx.set_source_rgb(*src)
    oc = OUTLINE[0]
    ctx.fill_preserve(); ctx.set_line_width(lw); ctx.set_source_rgba(oc[0], oc[1], oc[2], oc[3] if alpha is None else alpha); ctx.stroke()

def gem(ctx, x, y, r, col, sides=8, rot=math.pi / 8):
    pts = [(x + r * math.cos(rot + i * 2 * math.pi / sides), y + r * math.sin(rot + i * 2 * math.pi / sides)) for i in range(sides)]
    # setting
    ctx.arc(x, y, r + 4.5, 0, 2 * math.pi); outline_fill(ctx, metal_grad(x - r, y - r, x + r, y + r, GOLD), 2)
    ctx.move_to(*pts[0]); [ctx.line_to(*p) for p in pts[1:]]; ctx.close_path()
    g = cairo.RadialGradient(x - r * 0.35, y - r * 0.4, r * 0.1, x, y, r * 1.1)
    g.add_color_stop_rgb(0, *lt(col, 0.85)); g.add_color_stop_rgb(0.45, *col); g.add_color_stop_rgb(1, *dk(col, 0.6))
    outline_fill(ctx, g, 1.6)
    # facets
    ctx.set_line_width(1); ctx.set_source_rgba(1, 1, 1, 0.35)
    for p in pts: ctx.move_to(x, y); ctx.line_to(*p)
    ctx.stroke()
    ctx.arc(x - r * 0.35, y - r * 0.35, r * 0.22, 0, 2 * math.pi); ctx.set_source_rgba(1, 1, 1, 0.85); ctx.fill()

def rivet(ctx, x, y, r, c):
    ctx.arc(x, y, r, 0, 2 * math.pi)
    g = cairo.RadialGradient(x - r * 0.4, y - r * 0.4, 0.5, x, y, r)
    g.add_color_stop_rgb(0, *lt(c, 0.8)); g.add_color_stop_rgb(1, *dk(c, 0.55))
    outline_fill(ctx, g, 1.5)

def curl(ctx, x, y, s, flip, c, lw=5.0):
    """A filigree scroll starting at (x,y), running along +x (flip=False) or +y (flip=True)."""
    def P(px, py): return (x + py * s, y + px * s) if flip else (x + px * s, y + py * s)
    ctx.move_to(*P(0, 0))
    ctx.curve_to(*P(14, -1), *P(26, 6), *P(28, 15))
    ctx.curve_to(*P(30, 24), *P(20, 27), *P(16, 21))
    ctx.curve_to(*P(13, 17), *P(18, 13), *P(21, 16))
    for width, col, a in ((lw + 3.2, (0, 0, 0), 0.85), (lw, c, 1), (max(1.0, lw * 0.35), lt(c, 0.7), 1)):
        ctx.set_line_width(width); ctx.set_line_cap(cairo.LINE_CAP_ROUND)
        ctx.set_source_rgba(*col, a); ctx.stroke_preserve()
    ctx.new_path()

def leaf(ctx, x, y, ang, L, wd, c):
    ctx.save(); ctx.translate(x, y); ctx.rotate(ang)
    ctx.move_to(0, 0); ctx.curve_to(L * 0.3, -wd, L * 0.75, -wd * 0.8, L, 0); ctx.curve_to(L * 0.75, wd * 0.8, L * 0.3, wd, 0, 0)
    outline_fill(ctx, metal_grad(0, -wd, L, wd, c), 1.6)
    ctx.move_to(2, 0); ctx.line_to(L * 0.85, 0); ctx.set_line_width(1); ctx.set_source_rgba(0, 0, 0, 0.4); ctx.stroke()
    ctx.restore()

def star(ctx, x, y, r1, r2, n, rot=-math.pi / 2):
    for i in range(n * 2):
        r = r1 if i % 2 == 0 else r2
        a = rot + i * math.pi / n
        (ctx.line_to if i else ctx.move_to)(x + r * math.cos(a), y + r * math.sin(a))
    ctx.close_path()

def feather_wing(ctx, x, y, ang, c, n=5, L=62):
    """A small wing of n feathers fanning from (x,y) in direction ang."""
    for i in range(n):
        a = ang + (i - (n - 1) / 2) * 0.17
        l = L * (1 - abs(i - (n - 1) / 2) * 0.16)
        leaf(ctx, x, y, a, l, 7.5, c)

def corner(ctx, tier):
    """Ornament around the local origin (the anchor near the card corner); +x runs along the top edge, +y down the left edge."""
    c = COL[tier]
    gold = (1, 1, 1) if tier == 8 else GOLD
    if tier == 0:
        for a in (0, 1):
            ctx.move_to(14, 0) if a == 0 else ctx.move_to(0, 14)
            ctx.line_to(46, 0) if a == 0 else ctx.line_to(0, 46)
            ctx.set_line_width(4); ctx.set_source_rgb(*dk(c, 0.55)); ctx.stroke_preserve()
            ctx.set_line_width(2); ctx.set_source_rgb(*lt(c, 0.5)); ctx.stroke()
        rivet(ctx, 0, 0, 10, (0.82, 0.84, 0.88))
    elif tier == 1:
        leaf(ctx, 6, 6, math.pi / 4, 40, 9, lt(c, 0.25))
        leaf(ctx, 10, 0, 0.05, 40, 7, lt(c, 0.1)); leaf(ctx, 0, 10, math.pi / 2 - 0.05, 40, 7, lt(c, 0.1))
        rivet(ctx, 0, 0, 11, (0.86, 0.92, 0.86))
    elif tier == 2:
        for a in (0, 1):
            ctx.move_to(16, 3) if a == 0 else ctx.move_to(3, 16)
            ctx.line_to(62, 3) if a == 0 else ctx.line_to(3, 62)
            ctx.set_line_width(5); ctx.set_source_rgb(*dk(c, 0.5)); ctx.stroke_preserve()
            ctx.set_line_width(2.4); ctx.set_source_rgb(*lt(c, 0.6)); ctx.stroke()
        ctx.move_to(0, -22); ctx.line_to(22, 0); ctx.line_to(0, 22); ctx.line_to(-22, 0); ctx.close_path()
        outline_fill(ctx, metal_grad(-22, -22, 22, 22, lt(c, 0.2)), 2)
        gem(ctx, 0, 0, 13, (0.55, 0.88, 1.0), 4, 0)
    elif tier == 3:
        curl(ctx, 18, -2, 1.05, False, gold, 3.8); curl(ctx, -2, 18, 1.05, True, gold, 3.8)
        leaf(ctx, 10, 10, math.pi / 4, 34, 7, gold)
        gem(ctx, 0, 0, 15, (0.82, 0.55, 1.0))
    elif tier == 4:
        curl(ctx, 20, -2, 1.3, False, gold, 4.2); curl(ctx, -2, 20, 1.3, True, gold, 4.2)
        for a in (math.pi / 4 - 0.35, math.pi / 4 + 0.35): leaf(ctx, 10, 10, a, 40, 7.5, gold)
        gem(ctx, 0, 0, 17, (1.0, 0.62, 0.15), 6, 0)
    elif tier == 5:
        curl(ctx, 22, -2, 1.15, False, gold, 4.2); curl(ctx, -2, 22, 1.15, True, gold, 4.2)
        for a in (math.pi / 4 - 0.5, math.pi / 4 + 0.5): leaf(ctx, 8, 8, a, 40, 7.5, gold)
        star(ctx, 0, 0, 30, 13, 4, -math.pi / 4); outline_fill(ctx, metal_grad(-30, -30, 30, 30, lt(c, 0.3)), 2)
        gem(ctx, 0, 0, 17, (1.0, 0.35, 0.55))
    elif tier == 6:
        curl(ctx, 24, -1, 1.02, False, gold, 4.2); curl(ctx, -1, 24, 1.02, True, gold, 4.2)
        for a in (math.pi / 4 - 0.62, math.pi / 4, math.pi / 4 + 0.62): leaf(ctx, 8, 8, a, 44, 8, gold)
        star(ctx, 0, 0, 32, 15, 8, -math.pi / 2); outline_fill(ctx, metal_grad(-32, -32, 32, 32, gold), 2)
        star(ctx, 0, 0, 22, 12, 8, -math.pi / 2 + math.pi / 8); outline_fill(ctx, metal_grad(-22, -22, 22, 22, lt(gold, 0.3)), 1.4)
        gem(ctx, 0, 0, 14, (0.92, 0.18, 0.22))
    elif tier == 7:
        OUTLINE[0] = (0.10, 0.12, 0.30, 0.85)
        glow = cairo.RadialGradient(0, 0, 4, 0, 0, 34)
        glow.add_color_stop_rgba(0, 0.7, 1, 1, 0.8); glow.add_color_stop_rgba(1, 0.7, 1, 1, 0)
        ctx.arc(0, 0, 34, 0, 2 * math.pi); ctx.set_source(glow); ctx.fill()
        for i in reversed(range(5)):   # feather fans along both edges, in front
            for fl, col in ((False, (0.70, 0.96, 1.0)), (True, (0.93, 0.74, 1.0))):
                d = -0.02 + i * 0.19
                leaf(ctx, 10 if not fl else 2, 2 if not fl else 10, d if not fl else math.pi / 2 - d, 54 - i * 6, 7.8, lt(col, i * 0.06))
        star(ctx, 0, 0, 30, 9, 4, -math.pi / 4); outline_fill(ctx, metal_grad(-30, -30, 30, 30, (0.70, 0.95, 1.0), 0.7), 2)
        star(ctx, 0, 0, 22, 7, 4, 0); outline_fill(ctx, metal_grad(-22, -22, 22, 22, (0.95, 0.75, 1.0), 0.6), 1.6)
        gem(ctx, 0, 0, 12, (1.0, 0.45, 0.85))
        OUTLINE[0] = (0, 0, 0, 0.9)
    else:
        OUTLINE[0] = (0.42, 0.36, 0.22, 0.85)
        glow = cairo.RadialGradient(0, 0, 4, 0, 0, 34)
        glow.add_color_stop_rgba(0, 1, 1, 0.95, 0.95); glow.add_color_stop_rgba(1, 1, 1, 0.95, 0)
        ctx.arc(0, 0, 34, 0, 2 * math.pi); ctx.set_source(glow); ctx.fill()
        for i in reversed(range(6)):
            for fl in (False, True):
                d = -0.03 + i * 0.16
                leaf(ctx, 10 if not fl else 2, 2 if not fl else 10, d if not fl else math.pi / 2 - d, 58 - i * 5.5, 8.2, (1, 0.99 - i * 0.01, 0.94 - i * 0.02))
        ctx.arc(0, 0, 27, 0, 2 * math.pi); ctx.set_line_width(5); ctx.set_source_rgba(0.42, 0.36, 0.22, 0.7); ctx.stroke_preserve()
        ctx.set_line_width(3); ctx.set_source_rgb(1, 0.97, 0.85); ctx.stroke()
        star(ctx, 0, 0, 31, 13, 8, -math.pi / 2); outline_fill(ctx, metal_grad(-31, -31, 31, 31, (1, 0.96, 0.84), 0.8, 0.3), 2)
        star(ctx, 0, 0, 21, 9, 8, -math.pi / 2 + math.pi / 8); outline_fill(ctx, metal_grad(-21, -21, 21, 21, (1, 1, 1), 0.9, 0.2), 1.6)
        gem(ctx, 0, 0, 11, (0.98, 0.98, 1.0))
        OUTLINE[0] = (0, 0, 0, 0.9)

KMAX = [1.0, 1.05, 1.1, 1.15, 1.2, 1.25, 1.3, 1.13, 1.08]

ANCHOR = 50

def place(ctx, tier, k):
    ctx.translate(ANCHOR, ANCHOR); ctx.scale(k, k)
    corner(ctx, tier)

def extent(tier, k):
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, 400, 400); ctx = cairo.Context(surf)
    ctx.translate(100, 100); place(ctx, tier, k)
    b = to_pil(surf).split()[3].point(lambda v: 255 if v > 8 else 0).getbbox()
    return (b[0] - 100, b[1] - 100, b[2] - 100, b[3] - 100)

def fit_scale(tier):
    """Largest scale whose ornament stays inside the 9-slice corner (122 px), so nothing gets cut."""
    k = KMAX[tier]
    while k > 0.8:
        surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, 400, 400); ctx = cairo.Context(surf)
        ctx.translate(100, 100); place(ctx, tier, k)
        bbox = to_pil(surf).split()[3].point(lambda v: 255 if v > 8 else 0).getbbox()
        if bbox and bbox[0] >= 101 and bbox[1] >= 101 and bbox[2] <= 224 and bbox[3] <= 224: return k
        k -= 0.05
    return k

def frame(tier):
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    ctx = cairo.Context(surf)
    band(ctx, tier)
    k = KMAX[tier]
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        ctx.save()
        ctx.translate(W if sx < 0 else 0, H if sy < 0 else 0); ctx.scale(sx, sy)
        ctx.rectangle(0, 0, 127, 127); ctx.clip()   # stay inside the 9-slice corner
        place(ctx, tier, k)
        ctx.restore()
    return to_pil(surf)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else 'Assets/Art/UserArt/Frames'
    os.makedirs(out, exist_ok=True)
    for i, n in enumerate(NAMES):
        frame(i).save(f'{out}/frame_{n}.png')
    print('frames ok')
