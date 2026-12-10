"""AniGame game icon: the Spire (stone clock tower) rising out of a sea of clouds under a night sky.
Hand-placed pixel art: a 64 px master (big sizes) and a simplified 32 px master (taskbar sizes)."""
from PIL import Image
import math, sys

BAYER = [[0, 2], [3, 1]]


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


class Canvas:
    def __init__(self, n):
        self.n = n
        self.px = [[(0, 0, 0, 0)] * n for _ in range(n)]

    def put(self, x, y, c, a=1.0):
        if 0 <= x < self.n and 0 <= y < self.n:
            if len(c) == 3:
                c = c + (255,)
            if a < 1.0:
                base = self.px[y][x]
                c = lerp(base[:3], c[:3], a) + (max(base[3], int(255 * a)),)
            self.px[y][x] = c

    def get(self, x, y):
        return self.px[y][x] if 0 <= x < self.n and 0 <= y < self.n else (0, 0, 0, 0)

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.put(x, y, c)

    def image(self):
        im = Image.new("RGBA", (self.n, self.n))
        im.putdata([p for row in self.px for p in row])
        return im


def outline(layer, color, n):
    """1 px outline around the opaque pixels of a layer (4-neighbourhood)."""
    out = Canvas(n)
    for y in range(n):
        for x in range(n):
            if layer.get(x, y)[3] == 0 and any(layer.get(x + dx, y + dy)[3] > 0 for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                out.put(x, y, color)
    return out


def comp(dst, src):
    for y in range(dst.n):
        for x in range(dst.n):
            c = src.px[y][x]
            if c[3] > 0:
                dst.put(x, y, c[:3], c[3] / 255)


# ---------------------------------------------------------------- palette
OUT = (20, 14, 38)
SKY = [(14, 12, 40), (30, 22, 74), (62, 38, 108), (112, 58, 128), (168, 92, 140)]
STAR = (255, 246, 220)
STAR_DIM = (150, 140, 200)
MOON = (246, 230, 166)
MOON_SH = (206, 184, 122)
MOON_HI = (255, 250, 222)
STONE_HI = (176, 170, 156)
STONE = (140, 134, 122)
STONE_SH = (100, 96, 98)
STONE_DK = (74, 70, 80)
MORTAR = (90, 86, 90)
LEDGE = (204, 196, 172)
LEDGE_SH = (96, 90, 84)
WIN = (255, 210, 88)
WIN_HI = (255, 242, 176)
WIN_DK = (40, 30, 40)
WOOD = (122, 72, 40)
WOOD_DK = (76, 44, 28)
FACE = (240, 234, 214)
FACE_SH = (196, 188, 168)
HAND = (58, 38, 34)
ROOF = (84, 86, 124)
ROOF_HI = (120, 124, 168)
ROOF_DK = (52, 52, 82)
GEM = (255, 106, 166)
GEM_HI = (255, 200, 226)
GEM_DK = (176, 50, 120)
GLOW = (255, 150, 214)
CLOUD = (176, 156, 214)
CLOUD_HI = (222, 210, 246)
CLOUD_SH = (122, 100, 168)
CLOUD_OUT = (64, 46, 108)


def sky(c, n, top_rows=None):
    bands = SKY
    for y in range(n):
        t = y / (n - 1) * (len(bands) - 1)
        i = min(int(t), len(bands) - 2)
        f = t - i
        for x in range(n):
            # solid bands, checker dither only where two bands meet
            if f < 0.38:
                col = bands[i]
            elif f > 0.62:
                col = bands[i + 1]
            else:
                col = bands[i + 1] if (x + y) % 2 == 0 else bands[i]
            c.put(x, y, col)


def rounded_mask(n, r):
    def inside(x, y):
        cx = min(max(x + 0.5, r), n - r)
        cy = min(max(y + 0.5, r), n - r)
        return (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r
    return inside


def badge(final, n, r):
    inside = rounded_mask(n, r)
    img = Canvas(n)
    for y in range(n):
        for x in range(n):
            if inside(x, y):
                img.put(x, y, final.get(x, y)[:3])
    # dark rim on the edge pixels of the badge, light inner rim at the top
    rim = Canvas(n)
    for y in range(n):
        for x in range(n):
            if inside(x, y) and not all(inside(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                rim.put(x, y, OUT)
    comp(img, rim)
    return img


def disk(c, cx, cy, r, color):
    for y in range(int(cy - r - 1), int(cy + r + 2)):
        for x in range(int(cx - r - 1), int(cx + r + 2)):
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                c.put(x, y, color)


def moon(c, cx, cy, r, cut_dx, cut_dy, cut_r):
    m = Canvas(c.n)
    for y in range(c.n):
        for x in range(c.n):
            d1 = (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2
            d2 = (x + 0.5 - cx - cut_dx) ** 2 + (y + 0.5 - cy - cut_dy) ** 2
            if d1 <= r * r and d2 > cut_r * cut_r:
                # shade near the inner (cut) edge, highlight on the outer rim
                inner = math.sqrt(d2) - cut_r
                outer = r - math.sqrt(d1)
                col = MOON_SH if inner < 1.0 else MOON_HI if outer < 1.0 and x + 0.5 < cx else MOON
                m.put(x, y, col)
    return m


def glow(c, cx, cy, r, color, strength):
    """Stepped rings (pixel-art glow): inner ring strongest, outer ring dithered."""
    for y in range(c.n):
        for x in range(c.n):
            d = math.sqrt((x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2)
            k = d / r
            if k < 0.35:
                a = strength
            elif k < 0.65:
                a = strength * 0.55
            elif k < 1.0:
                a = strength * 0.28 if (x + y) % 2 == 0 else 0
            else:
                a = 0
            if a > 0:
                c.put(x, y, color, a)


def halo(c, cx, cy, r, color, a1, a2, cut=None):
    """Thin light ring just outside the lit part of a crescent (cut = the dark circle (dx, dy, r))."""
    for y in range(c.n):
        for x in range(c.n):
            d = math.sqrt((x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2)
            if cut and math.sqrt((x + 0.5 - cx - cut[0]) ** 2 + (y + 0.5 - cy - cut[1]) ** 2) < cut[2] + 1.5:
                continue
            if r <= d < r + 1.2:
                c.put(x, y, color, a1)
            elif r + 1.2 <= d < r + 2.6 and (x + y) % 2 == 0:
                c.put(x, y, color, a2)


def flare(c, x0, y0, length, color):
    """4-point shine: a plus of light fading out from the centre."""
    for i in range(1, length + 1):
        a = max(0.15, 0.85 - 0.22 * i)
        for dx, dy in ((i, 0), (-i, 0), (0, i), (0, -i)):
            c.put(x0 + dx, y0 + dy, color, a)


def clouds(c, puffs, n):
    layer = Canvas(n)
    for (cx, cy, r) in puffs:
        for y in range(int(cy - r - 1), int(cy + r + 2)):
            for x in range(int(cx - r - 1), int(cx + r + 2)):
                if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                    layer.put(x, y, CLOUD)
    # shading: top edge light, lower part shadow
    shaded = Canvas(n)
    for y in range(n):
        for x in range(n):
            if layer.get(x, y)[3]:
                above = layer.get(x, y - 1)[3]
                above2 = layer.get(x, y - 2)[3]
                below = layer.get(x, y + 1)[3]
                col = CLOUD_HI if not above else CLOUD_HI if not above2 and (x + y) % 2 == 0 else CLOUD
                if not below:
                    col = CLOUD_SH
                shaded.put(x, y, col)
    return shaded


# ================================================================ 64 px master
def draw64():
    n = 64
    c = Canvas(n)
    sky(c, n)
    glow(c, 38, 4.5, 8, GLOW, 0.55)         # the crystal lights the sky
    halo(c, 14, 14, 7.5, (150, 140, 220), 0.3, 0.16, (3.4, -2.6, 6.4))
    comp(c, moon(c, 14, 14, 7.5, 3.4, -2.6, 6.4))
    for (x, y) in [(4, 26), (24, 4), (29, 13), (52, 3), (58, 12), (6, 36), (55, 24), (60, 33), (22, 22), (47, 17)]:
        c.put(x, y, STAR)
    for (x, y) in [(8, 5), (55, 7)]:          # twinkles
        c.put(x, y, STAR)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            c.put(x + dx, y + dy, STAR_DIM)
    # back clouds (behind the tower)
    back = clouds(c, [(5, 53, 6), (15, 51, 6), (25, 55, 5), (50, 54, 5), (55, 50, 6), (63, 53, 6)], n)
    comp(c, outline(back, CLOUD_OUT, n))
    comp(c, back)

    t = Canvas(n)
    L, R = 30, 44                            # body columns (inclusive)
    # body bricks
    for y in range(30, 64):
        row = (y - 30) // 3
        for x in range(L, R + 1):
            col = STONE
            if x <= L + 1:
                col = STONE_HI
            elif x >= R - 1:
                col = STONE_SH if x == R - 1 else STONE_DK
            if (y - 30) % 3 == 2:
                col = MORTAR if L + 1 < x < R - 1 else STONE_DK if x >= R - 1 else STONE_SH
            elif (x - L + (4 if row % 2 else 0)) % 8 == 0 and L + 1 < x < R - 1:
                col = MORTAR
            t.put(x, y, col)
    # ledges
    for ly in (28, 41):
        for x in range(L - 1, R + 2):
            t.put(x, ly, LEDGE if x < R else LEDGE_SH)
            t.put(x, ly + 1, LEDGE_SH)
    # windows (lit) with spill
    cx = (L + R) // 2
    for wy in (32, 45, 53):
        for y in range(wy, wy + 4):
            for x in (cx, cx + 1):
                t.put(x, y, WIN_HI if y == wy else WIN)
        t.put(cx - 1, wy + 3, (196, 170, 110))
        t.put(cx + 2, wy + 3, (150, 128, 96))
    # clock block
    for y in range(16, 28):
        for x in range(L - 1, R + 2):
            t.put(x, y, WOOD if x < R else WOOD_DK)
    for x in range(L - 1, R + 2):
        t.put(x, 27, WOOD_DK)
    fc_x, fc_y, fr = cx + 1.0, 21.5, 5.4
    for y in range(16, 28):
        for x in range(L, R + 1):
            d = math.sqrt((x + 0.5 - fc_x) ** 2 + (y + 0.5 - fc_y) ** 2)
            if d <= fr:
                t.put(x, y, FACE_SH if (x + 0.5 - fc_x) > 2.2 or (y + 0.5 - fc_y) > 3.2 else FACE)
            elif d <= fr + 1.0:
                t.put(x, y, WOOD_DK)
    hx, hy = int(fc_x), int(fc_y)
    for i in range(0, 4):                     # minute hand up
        t.put(hx, hy - i, HAND)
    for i in range(1, 3):                     # hour hand toward 10 o'clock
        t.put(hx - i, hy - (1 if i == 2 else 0), HAND)
    for (dx, dy) in ((0, -4), (4, 0), (0, 4), (-4, 0)):
        t.put(hx + dx, hy + dy, (150, 120, 96))
    # roof
    for y in range(8, 16):
        half = 1 + (y - 8) * 8 // 7
        for x in range(cx + 1 - half, cx + 1 + half):
            col = ROOF_HI if x < cx + 1 - half + 2 else ROOF_DK if x >= cx + 1 + half - 2 else ROOF
            if (y - 8) % 3 == 2 and ROOF_HI != col:
                col = ROOF_DK
            t.put(x, y, col)
    for x in range(L - 2, R + 3):             # eave
        t.put(x, 15, ROOF_DK)
    # crystal on top
    gx, gy = cx + 1, 4
    shape = {(-1, 0): GEM, (0, -2): GEM_HI, (0, -1): GEM_HI, (-1, -1): GEM, (1, -1): GEM_DK, (0, 0): GEM, (1, 0): GEM_DK,
             (-2, 0): GEM, (2, 0): GEM_DK, (-1, 1): GEM, (0, 1): GEM, (1, 1): GEM_DK, (0, 2): GEM_DK, (0, 3): GEM_DK}
    for (dx, dy), col in shape.items():
        t.put(gx + dx, gy + dy, col)
    t.put(gx, 7, ROOF_DK)
    comp(c, outline(t, OUT, n))
    comp(c, t)
    # shine of the crystal
    flare(c, gx, gy - 1, 5, GEM_HI)
    for (x, y) in [(gx - 6, 6), (gx + 6, 1)]:
        c.put(x, y, GEM_HI)
    # front clouds covering the foot of the tower
    front = clouds(c, [(8, 62, 7), (21, 63, 7), (33, 64, 6), (46, 62, 7), (59, 61, 7), (28, 59, 4), (40, 58, 4)], n)
    comp(c, outline(front, CLOUD_OUT, n))
    comp(c, front)
    return badge(c, n, 11)


# ================================================================ 32 px master (taskbar)
def draw32():
    n = 32
    c = Canvas(n)
    sky(c, n)
    glow(c, 20, 2.5, 4.6, GLOW, 0.5)
    halo(c, 7.5, 8, 4.4, (150, 140, 220), 0.25, 0.14, (2.0, -1.5, 3.8))
    comp(c, moon(c, 7.5, 8, 4.4, 2.0, -1.5, 3.8))
    for (x, y) in [(2, 15), (13, 3), (27, 3), (29, 13), (25, 9)]:
        c.put(x, y, STAR)
    back = clouds(c, [(2, 27, 4), (8, 26, 3), (27, 26, 3), (31, 27, 4)], n)
    comp(c, outline(back, CLOUD_OUT, n))
    comp(c, back)
    t = Canvas(n)
    L, R = 16, 23
    for y in range(16, 32):
        for x in range(L, R + 1):
            col = STONE_HI if x == L else STONE_DK if x == R else STONE_SH if x == R - 1 else STONE
            if (y - 16) % 3 == 2 and L < x < R - 1:
                col = MORTAR
            t.put(x, y, col)
    for x in range(L - 1, R + 2):             # ledge
        t.put(x, 15, LEDGE if x < R else LEDGE_SH)
    for wy in (18, 23):                       # lit windows
        t.put(19, wy, WIN_HI); t.put(20, wy, WIN_HI)
        t.put(19, wy + 1, WIN); t.put(20, wy + 1, WIN)
    for y in range(9, 15):                    # clock block
        for x in range(L - 1, R + 2):
            t.put(x, y, WOOD if x < R else WOOD_DK)
    for y in range(10, 14):
        for x in range(18, 22):
            if (x, y) in ((18, 10), (21, 10), (18, 13), (21, 13)):
                continue
            t.put(x, y, FACE if x < 21 and y < 13 else FACE_SH)
    t.put(19, 11, HAND); t.put(19, 10, HAND); t.put(18, 11, HAND)
    for y in range(5, 9):                     # roof
        half = 1 + (y - 5) * 4 // 3
        for x in range(20 - half, 20 + half):
            t.put(x, y, ROOF_HI if x == 20 - half else ROOF_DK if x == 20 + half - 1 else ROOF)
    for (dx, dy), col in {(0, 1): GEM_HI, (0, 2): GEM, (-1, 2): GEM, (1, 2): GEM_DK, (0, 3): GEM_DK}.items():
        t.put(19 + dx, dy, col)
    t.put(20, 2, GEM_DK); t.put(20, 1, GEM)
    comp(c, outline(t, OUT, n))
    comp(c, t)
    flare(c, 19, 2, 2, GEM_HI)
    front = clouds(c, [(4, 32, 4), (12, 32, 4), (20, 33, 4), (28, 31, 4)], n)
    comp(c, outline(front, CLOUD_OUT, n))
    comp(c, front)
    return badge(c, n, 6)


if __name__ == "__main__":
    a = draw64().image()
    b = draw32().image()
    a.save("spire_64.png")
    b.save("spire_32.png")
    # preview sheet
    sheet = Image.new("RGBA", (64 * 8 + 32 * 8 + 64 + 32 * 3, 64 * 8), (60, 64, 80, 255))
    sheet.paste(a.resize((512, 512), Image.NEAREST), (0, 0))
    sheet.paste(b.resize((256, 256), Image.NEAREST), (512 + 16, 0))
    sheet.paste(a, (512 + 16, 300))
    sheet.paste(b, (512 + 16 + 80, 300))
    sheet.paste(b.resize((16, 16), Image.LANCZOS), (512 + 16 + 130, 300))
    sheet.save("preview.png")
    print("ok")
