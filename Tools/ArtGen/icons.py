"""AniGame talent icons (Dec 2026): one 256x256 badge per talent, written to Assets/Art/UserArt/Talents.

Glyphs: game-icons.net (CC BY 3.0, credit in Assets/Resources/Legal/credits.txt). Badge: circle = active, hexagon =
passive, gold rim = active, silver rim = passive, colour = the talent's type (or its series), series emblem top right,
ATK / DEF marker bottom right. Which glyph each talent gets: mapping.py (add a line for every new talent).

  pip install cairosvg cairocffi pillow numpy
  git clone --depth 1 https://github.com/game-icons/icons.git <folder>
  python Tools/ArtGen/icons.py --icons <folder>            (from the repo root; all talents in Docs/talents.csv)
  python Tools/ArtGen/icons.py --icons <folder> Blaze Flurry   (only these)
Then Tools > AniGame > Steps > 4. Generate UI Art (or the bridge's "talenticons" for new talents only).
"""
import sys, io, os, csv, math, re, colorsys, argparse
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mapping import M
import cairosvg, cairocffi as cairo
from PIL import Image, ImageFilter

GI = ''
NAMES = {}

def load_icons(folder):
    global GI
    GI = folder.rstrip('/\\') + '/'
    for author in sorted(os.listdir(GI)):
        d = os.path.join(GI, author)
        if not os.path.isdir(d) or author.startswith('.'): continue
        for f in sorted(os.listdir(d)):
            if f.endswith('.svg'): NAMES.setdefault(f[:-4], author + '/' + f)
CAT = {"Attack": "E5533D", "Defense": "3F86E0", "Stat boost": "F0A030", "Debuff": "9B59D6",
       "Healing & drain": "3DBB6E", "Control & mana": "22B5C9", "Special": "E0569E"}
SERIES = {"Weather Forecast": ("4FC3F7", "cloudy-fork"), "Lunar Phase": ("B39DDB", "lorc/moon"), "Chess Piece": ("FFD54F", "chess-queen"),
          "Song & Chorus": ("F48FB1", "musical-notes"), "Yin & Yang": ("E0E0E0", "yin-yang"), "Four Symbols": ("80E27E", "dragon-spiral"),
          "Solar System": ("FFA726", "lorc/sun"), "Alchemy": ("4DD0A8", "round-bottom-flask"), "Poker Hand": ("EF5350", "spades")}
S = 512  # work size, saved at 256

def rgb(h): return tuple(int(h[i:i+2], 16) / 255 for i in (0, 2, 4))
def shade(c, v=None, s=None, mul=1.0):
    h, ss, vv = colorsys.rgb_to_hsv(*c)
    if s is not None: ss = s
    vv = (v if v is not None else vv) * mul
    return colorsys.hsv_to_rgb(h, min(1, ss), max(0, min(1, vv)))

def glyph_mask(name, size):
    path = GI + (name + '.svg' if '/' in name else NAMES[name])
    svg = open(path).read()
    svg = svg.replace('<path d="M0 0h512v512H0z"/>', '')
    png = cairosvg.svg2png(bytestring=svg.encode(), output_width=size, output_height=size)
    return Image.open(io.BytesIO(png)).convert('RGBA').split()[3]

def unpremul(im):
    import numpy as np
    a = np.asarray(im).astype('float32')
    al = a[..., 3:4] / 255.0
    rgbv = np.where(al > 0, a[..., :3] / np.maximum(al, 1e-6), 0)
    out = np.concatenate([np.clip(rgbv, 0, 255), a[..., 3:4]], axis=2).astype('uint8')
    return Image.fromarray(out, 'RGBA')

def new_ctx(w, h):
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h)
    return surf, cairo.Context(surf)

def to_pil(surf):
    w, h = surf.get_width(), surf.get_height()
    im = Image.frombuffer('RGBA', (w, h), bytes(surf.get_data()), 'raw', 'BGRA', surf.get_stride(), 1)
    return unpremul(im.copy())

def shape_path(ctx, active, cx, cy, r):
    if active:
        ctx.arc(cx, cy, r, 0, 2 * math.pi)
    else:  # hexagon, flat top/bottom like before (vertices left/right)
        for i in range(6):
            a = math.radians(60 * i)
            x, y = cx + r * math.cos(a), cy + r * math.sin(a)
            ctx.line_to(x, y) if i else ctx.move_to(x, y)
        ctx.close_path()

def fill_rgb(ctx, c, a=1.0): ctx.set_source_rgba(c[0], c[1], c[2], a)

def mini_badge(img, center, radius, col, glyph_name, ring_col=(0.08, 0.08, 0.1)):
    surf, ctx = new_ctx(S, S)
    cx, cy = center
    ctx.arc(cx, cy, radius + 7, 0, 2 * math.pi); fill_rgb(ctx, ring_col, 0.9); ctx.fill()
    g = cairo.LinearGradient(cx, cy - radius, cx, cy + radius)
    g.add_color_stop_rgb(0, *shade(col, mul=1.15)); g.add_color_stop_rgb(1, *shade(col, mul=0.55))
    ctx.arc(cx, cy, radius, 0, 2 * math.pi); ctx.set_source(g); ctx.fill()
    ctx.arc(cx, cy, radius, 0, 2 * math.pi); ctx.set_line_width(3); ctx.set_source_rgba(1, 1, 1, 0.55); ctx.stroke()
    layer = to_pil(surf)
    img.alpha_composite(layer)
    gs = int(radius * 1.35)
    m = glyph_mask(glyph_name, gs)
    full = Image.new('L', (S, S), 0); full.paste(m, (int(cx - gs / 2), int(cy - gs / 2)))
    sh = full.filter(ImageFilter.MaxFilter(5))
    img.alpha_composite(Image.merge('RGBA', (Image.new('L', (S, S), 15),) * 3 + (sh.point(lambda v: v * 0.8),)))
    img.alpha_composite(Image.merge('RGBA', (Image.new('L', (S, S), 255),) * 3 + (full,)))

THEME = {"Blaze": "F0592A", "Infernus": "E8401C", "Elemental Fury": "F06A1E", "Frostbite": "4FB6E8", "Poison": "5FBF3A", "Rot": "7A8F2C",
         "Hemorrhage": "C0263A", "Blood Pact": "B0203A", "Blood Surge": "C8304A", "Bloodthirster": "A01E3C", "Leech": "8E2448", "Life Sap": "B0305A",
         "Paralysis": "E8C21E", "Overcharge": "E8B81E", "Charge Strike": "E0B020", "Blind": "6A6F86", "Silence": "5B6B8C", "Nothingness": "4A4E60",
         "Shadow's Grip": "5A3F8F", "Hex": "7E3FB8", "Cursed": "6E2F9E", "Gamble": "2FA36B", "Lucky Coin": "D8A21E", "Unlucky Coin": "7A6A9A"}

def icon(talent):
    name, active, series, group = talent['name'], talent['active'], talent.get('series'), talent.get('group') or 'Special'
    cands = M.get(name)
    if not cands: print(f'  {name}: not in mapping.py, using a star (add a line)'); cands = ['rainbow-star']
    gname = next((n for n in cands if (n in NAMES) or ('/' in n and os.path.exists(GI + n + '.svg'))), 'rainbow-star')
    base = rgb(SERIES[series][0]) if series else rgb(THEME.get(name) or CAT.get(group, CAT['Special']))
    top = shade(base, v=0.92, s=max(0.45, colorsys.rgb_to_hsv(*base)[1]))
    bot = shade(base, v=0.30, s=min(1, colorsys.rgb_to_hsv(*base)[1] + 0.15))
    if series == "Yin & Yang": top, bot = (0.62, 0.64, 0.70), (0.12, 0.12, 0.16)
    cx = cy = S / 2; R = 206 if active else 222
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    # glow
    surf, ctx = new_ctx(S, S); shape_path(ctx, active, cx, cy, R + 8); fill_rgb(ctx, shade(base, v=1.0), 0.85); ctx.fill()
    glow = to_pil(surf).filter(ImageFilter.GaussianBlur(14)); glow.putalpha(glow.split()[3].point(lambda v: int(v * 0.7)))
    img.alpha_composite(glow)
    surf, ctx = new_ctx(S, S)
    # metal rim (gold for actives, silver for passives)
    metal = [(1.0, 0.93, 0.62), (0.80, 0.56, 0.16), (0.98, 0.84, 0.42), (0.45, 0.28, 0.06)] if active else \
            [(0.97, 0.98, 1.0), (0.55, 0.60, 0.68), (0.88, 0.91, 0.96), (0.25, 0.28, 0.34)]
    shape_path(ctx, active, cx, cy, R); fill_rgb(ctx, (0.04, 0.04, 0.06)); ctx.fill()
    g = cairo.LinearGradient(cx - R, cy - R, cx + R, cy + R)
    for i, c in enumerate(metal): g.add_color_stop_rgb(i / 3, *c)
    shape_path(ctx, active, cx, cy, R - 5); ctx.set_source(g); ctx.fill()
    shape_path(ctx, active, cx, cy, R - 24); fill_rgb(ctx, (0.05, 0.04, 0.05)); ctx.fill()
    # inner fill: radial light from top
    rg = cairo.RadialGradient(cx, cy - R * 0.45, R * 0.1, cx, cy, R)
    rg.add_color_stop_rgb(0, *shade(top, mul=1.12)); rg.add_color_stop_rgb(0.55, *top); rg.add_color_stop_rgb(1, *bot)
    shape_path(ctx, active, cx, cy, R - 29); ctx.set_source(rg); ctx.fill()
    # faint pattern ring + inner bevel
    shape_path(ctx, active, cx, cy, R - 46); ctx.set_line_width(2.5); ctx.set_source_rgba(1, 1, 1, 0.16); ctx.stroke()
    shape_path(ctx, active, cx, cy, R - 30); ctx.set_line_width(4); ctx.set_source_rgba(0, 0, 0, 0.35); ctx.stroke()
    img.alpha_composite(to_pil(surf))
    # glyph
    gs = 250 if active else 262
    m = glyph_mask(gname, gs)
    full = Image.new('L', (S, S), 0); full.paste(m, (int(cx - gs / 2), int(cy - gs / 2 + 4)))
    shadow = full.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(5))
    sh = Image.new('L', (S, S), 0); sh.paste(shadow, (0, 7))
    img.alpha_composite(Image.merge('RGBA', (Image.new('L', (S, S), 0),) * 3 + (sh.point(lambda v: int(v * 0.75)),)))
    outline = full.filter(ImageFilter.MaxFilter(7))
    dark = shade(bot, mul=0.5)
    img.alpha_composite(Image.merge('RGBA', tuple(Image.new('L', (S, S), int(c * 255)) for c in dark) + (outline,)))
    # glyph gradient white -> pale tint
    grad = Image.linear_gradient('L').resize((S, S))
    tint = shade(base, v=1.0, s=0.18)
    gl = Image.merge('RGB', tuple(grad.point(lambda y, c=c: int(255 - (255 - c * 255) * (y / 255) ** 1.4)) for c in tint))
    gl.putalpha(full); img.alpha_composite(gl)
    # gloss highlight (top arc) clipped to the inner shape
    surf, ctx = new_ctx(S, S)
    shape_path(ctx, active, cx, cy, R - 29); ctx.clip()
    hg = cairo.LinearGradient(0, cy - R, 0, cy - R * 0.05)
    hg.add_color_stop_rgba(0, 1, 1, 1, 0.38); hg.add_color_stop_rgba(1, 1, 1, 1, 0.0)
    ctx.save(); ctx.translate(cx, cy - R * 0.62); ctx.scale(1.0, 0.55); ctx.arc(0, 0, R * 0.95, 0, 2 * math.pi); ctx.restore()
    ctx.set_source(hg); ctx.fill()
    img.alpha_composite(to_pil(surf))
    # series emblem (top right) and ATK / DEF marker (bottom right)
    if series:
        col, g2 = SERIES[series]
        mini_badge(img, (cx + R * 0.70, cy - R * 0.70), 50, rgb(col), g2)
    if name.endswith(' ATK') or name.endswith(' DEF'):
        atk = name.endswith(' ATK')
        mini_badge(img, (cx + R * 0.70, cy + R * 0.70), 46, rgb("E5533D" if atk else "3F86E0"), "broadsword" if atk else "sbed/shield")
    return img.resize((256, 256), Image.LANCZOS)

def slug(n):  # UITheme.IconKey: lower-case letters and digits only
    return re.sub(r'[^a-z0-9]', '', n.lower())

GROUP = {"Stat Boost": "Stat boost", "Healing": "Healing & drain", "Control": "Control & mana"}
SERIES_NAMES = {s.upper(): s for s in SERIES}

def load_talents(path):
    out = []
    with open(path, encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            desc = row[next(k for k in row if k.startswith('Description'))]
            m = re.search(r'THIS CARD is in (.+?) series', desc)
            out.append({'name': row['Talent'], 'active': row['Type'] == 'Active', 'group': GROUP.get(row['Category'], row['Category']),
                        'series': SERIES_NAMES.get(m.group(1).upper()) if m else None})
    return out

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--icons', required=True, help='a clone of github.com/game-icons/icons')
    ap.add_argument('--talents', default='Docs/talents.csv')
    ap.add_argument('--out', default='Assets/Art/UserArt/Talents')
    ap.add_argument('only', nargs='*')
    a = ap.parse_args()
    load_icons(a.icons)
    os.makedirs(a.out, exist_ok=True)
    n = 0
    for t in load_talents(a.talents):
        if a.only and t['name'] not in a.only: continue
        icon(t).save(f"{a.out}/talent_{slug(t['name'])}.png"); n += 1
    print(n, 'icons ->', a.out)
