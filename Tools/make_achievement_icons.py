"""Generates the pixel-art achievement icons (unlocked + locked) and their background.
The art lives on a 128x128 pixel grid. Shapes are written in 64-unit coordinates (x2 internally) so half-units give fine detail.
Outputs: Assets/Sprites/Achievements/AchievementBackground(_Locked).png and Icons/Ach_<Name>(_Locked).png at 512x512,
plus Icons/Steam256/ copies at 256x256 for the Steamworks partner site.
Run from the project root:  python Tools/make_achievement_icons.py   (needs Pillow)"""
import math, os
from PIL import Image, ImageDraw

G = 128                       # pixel grid
OUT_DIR = 'Assets/Sprites/Achievements/'
ICON_DIR = OUT_DIR + 'Icons/'
STEAM_DIR = ICON_DIR + 'Steam256/'
for p in (ICON_DIR, STEAM_DIR): os.makedirs(p, exist_ok=True)

# ---- palette (matches the military logo) ----
DARK = (24, 29, 17); OLIVE = (52, 60, 38); OLIVE_HI = (64, 74, 47); OLIVE_FACE = (68, 79, 52)
TAN = (200, 190, 150); TAN_HI = (222, 213, 176); TAN_LO = (140, 132, 98)
CREAM = (238, 232, 205); CREAM_HI = (252, 249, 235)
GOLD = (232, 192, 64); GOLD_HI = (255, 228, 125); GOLD_LO = (170, 128, 34)
RED = (214, 72, 56); RED_HI = (244, 128, 106); RED_LO = (146, 40, 36)
ORANGE = (240, 140, 50); ORANGE_LO = (196, 84, 36)
BLUE = (112, 190, 220); BLUE_HI = (196, 238, 252); BLUE_LO = (58, 126, 168)
STEEL = (140, 142, 130); STEEL_LO = (92, 94, 84)

# ---- background ----
def make_background():
    im = Image.new('RGB', (G, G), DARK)
    px = im.load()
    c = (G - 1) / 2
    for y in range(G):
        for x in range(G):
            if 8 <= x <= 119 and 8 <= y <= 119:
                r = math.hypot(x - c, y - c)
                v = OLIVE
                if (x + y) % 12 < 3: v = OLIVE_HI                         # faint diagonal stripes
                k = 1 - 0.20 * (r / 90) ** 2                               # vignette
                v = tuple(int(ch * k) for ch in v)
                if r <= 47: v = tuple(int(ch * (1.08 - 0.25 * (r / 47) ** 2)) for ch in OLIVE_FACE)   # lighter well
                px[x, y] = v
    d = ImageDraw.Draw(im)
    # frame: cream, tan, dark, with bevel
    d.rectangle((1, 1, 126, 126), fill=CREAM)
    d.rectangle((3, 3, 124, 124), fill=TAN)
    d.rectangle((5, 5, 122, 122), fill=DARK)
    d.line([(1, 126), (126, 126), (126, 1)], fill=TAN_HI); d.line([(1, 1), (126, 1)], fill=CREAM_HI); d.line([(1, 1), (1, 126)], fill=CREAM_HI)
    d.line([(3, 124), (124, 124), (124, 3)], fill=TAN_LO)
    for (x, y) in [(1, 1), (126, 1), (1, 126), (126, 126)]: d.point((x, y), fill=DARK)
    # re-draw the panel inside the frame (the frame fill above covered it)
    panel = make_panel()
    im.paste(panel, (0, 0))
    d = ImageDraw.Draw(im)
    # well ring
    for y in range(G):
        for x in range(G):
            r = math.hypot(x - c, y - c)
            if 47 < r <= 51:
                hi = (x + y) < G                                      # lit from the top-left
                im.putpixel((x, y), TAN_HI if (hi and r <= 49) else (TAN if r <= 50 else TAN_LO))
            elif 51 < r <= 53: im.putpixel((x, y), DARK)
            elif 45.5 < r <= 47: im.putpixel((x, y), DARK)
    # compass notches on the ring
    for ang in (0, 90, 180, 270):
        a = math.radians(ang)
        for t in range(46, 54):
            x = c + t * math.sin(a); y = c - t * math.cos(a)
            d.rectangle((x - 1, y - 1, x, y), fill=CREAM if t < 52 else DARK)
    # corner bolts
    for (x, y) in [(14, 14), (113, 14), (14, 113), (113, 113)]:
        d.ellipse((x - 4, y - 4, x + 4, y + 4), fill=TAN, outline=DARK)
        d.ellipse((x - 2, y - 2, x + 1, y + 1), fill=CREAM_HI)
        d.line([(x - 2, y + 2), (x + 2, y - 2)], fill=TAN_LO)
    return im

def make_panel():
    # the olive panel (inside the frame), drawn again so the frame fill above doesn't hide it
    im = Image.new('RGB', (G, G), DARK)
    px = im.load(); c = (G - 1) / 2
    for y in range(G):
        for x in range(G):
            if 8 <= x <= 119 and 8 <= y <= 119:
                r = math.hypot(x - c, y - c)
                v = OLIVE_HI if (x + y) % 12 < 3 else OLIVE
                v = tuple(int(ch * (1 - 0.20 * (r / 90) ** 2)) for ch in v)
                if r <= 47: v = tuple(min(255, int(ch * (1.08 - 0.25 * (r / 47) ** 2))) for ch in OLIVE_FACE)
                px[x, y] = v
    d = ImageDraw.Draw(im)
    d.rectangle((1, 1, 126, 126), outline=CREAM); d.rectangle((2, 2, 125, 125), outline=CREAM)
    d.rectangle((3, 3, 124, 124), outline=TAN); d.rectangle((4, 4, 123, 123), outline=TAN)
    d.rectangle((5, 5, 122, 122), outline=DARK); d.rectangle((6, 6, 121, 121), outline=DARK); d.rectangle((7, 7, 120, 120), outline=DARK)
    d.line([(1, 1), (126, 1)], fill=CREAM_HI); d.line([(1, 1), (1, 126)], fill=CREAM_HI)
    d.line([(3, 123), (123, 123), (123, 3)], fill=TAN_LO)
    for (x, y) in [(1, 1), (126, 1), (1, 126), (126, 126)]: d.point((x, y), fill=DARK)
    return im

# ---- drawing helpers (coordinates in 64-unit space) ----
S = 2
def P(pts): return [(x * S, y * S) for x, y in pts]
def poly(d, pts, fill, outline=DARK): d.polygon(P(pts), fill=fill, outline=outline)
def ell(d, box, fill, outline=DARK, w=1):
    x0, y0, x1, y1 = box; d.ellipse((x0 * S, y0 * S, x1 * S + 1, y1 * S + 1), fill=fill, outline=outline, width=w)
def rect(d, box, fill, outline=DARK):
    x0, y0, x1, y1 = box; d.rectangle((x0 * S, y0 * S, x1 * S + 1, y1 * S + 1), fill=fill, outline=outline)
def line(d, pts, fill, w=1): d.line(P(pts), fill=fill, width=int(w * S), joint='curve')
def dot(d, x, y, c, n=1): d.rectangle((x * S, y * S, x * S + n - 1, y * S + n - 1), fill=c)
def outline_poly(d, pts, c=DARK): d.polygon(P(pts), outline=c)

def star_pts(cx, cy, R, r):
    return [(cx + (R if i % 2 == 0 else r) * math.cos(-math.pi / 2 + i * math.pi / 5),
             cy + (R if i % 2 == 0 else r) * math.sin(-math.pi / 2 + i * math.pi / 5)) for i in range(10)]

def star(d, cx, cy, R, base=GOLD, hi=GOLD_HI):
    poly(d, star_pts(cx, cy, R, R * 0.42), base)
    poly(d, [(cx, cy - R * 0.9), (cx + R * 0.18, cy - R * 0.2), (cx, cy), (cx - R * 0.18, cy - R * 0.2)], hi, None)

def sparkle(d, x, y, r=3, c=CREAM_HI):
    line(d, [(x - r, y), (x + r, y)], c, 0.5); line(d, [(x, y - r), (x, y + r)], c, 0.5)
    dot(d, x - 0.5, y - 0.5, c, 2)

def rot(pts, cx, cy, ang):
    a = math.radians(ang); ca, sa = math.cos(a), math.sin(a)
    return [(cx + px * ca - py * sa, cy + px * sa + py * ca) for px, py in pts]

def bullet(d, x, y, ang, scale=1.0):
    def sh(pts): return [(px * scale, py * scale) for px, py in pts]
    poly(d, rot(sh([(-7, -2.6), (0, -2.6), (0, 2.6), (-7, 2.6)]), x, y, ang), GOLD)
    poly(d, rot(sh([(-7, -2.6), (0, -2.6), (0, -0.8), (-7, -0.8)]), x, y, ang), GOLD_HI, None)
    poly(d, rot(sh([(-7, 1.2), (0, 1.2), (0, 2.6), (-7, 2.6)]), x, y, ang), GOLD_LO, None)
    poly(d, rot(sh([(0, -2.6), (3.2, -1.7), (5.5, 0), (3.2, 1.7), (0, 2.6)]), x, y, ang), ORANGE)
    poly(d, rot(sh([(0, -2.2), (3, -1.4), (4.6, 0), (0, -0.4)]), x, y, ang), RED_HI, None)

def chevron(d, cx, y, w, h, t, base, hi, lo):
    pts = [(cx - w, y + h), (cx, y), (cx + w, y + h), (cx + w, y + h + t), (cx, y + t), (cx - w, y + h + t)]
    poly(d, pts, base)
    poly(d, [(cx - w, y + h), (cx, y), (cx + w, y + h), (cx + w - 1, y + h + 1), (cx, y + 1), (cx - w + 1, y + h + 1)], hi, None)
    poly(d, [(cx - w, y + h + t), (cx, y + t), (cx + w, y + h + t), (cx + w, y + h + t - 1), (cx, y + t - 1), (cx - w, y + h + t - 1)], lo, None)

def card(d, pivot, angle, face, w=14, h=22, reach=17, mark=None):
    a = math.radians(angle)
    cx = pivot[0] + reach * math.sin(a); cy = pivot[1] - reach * math.cos(a)
    pts = rot([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], cx, cy, angle)
    poly(d, pts, face)
    inner = rot([(-w / 2 + 1.2, -h / 2 + 1.2), (w / 2 - 1.2, -h / 2 + 1.2), (w / 2 - 1.2, h / 2 - 1.2), (-w / 2 + 1.2, h / 2 - 1.2)], cx, cy, angle)
    outline_poly(d, inner, TAN_LO if face == CREAM else TAN)
    if mark: mark(d, cx, cy)

icons = {}
def icon(name):
    def deco(f): icons[name] = f; return f
    return deco

@icon('FirstBlood')
def _(d):
    poly(d, [(32, 10), (22, 31), (42, 31)], RED_LO)
    ell(d, (20, 24, 44, 48), RED_LO)
    poly(d, [(32, 11), (23.5, 30), (40, 30)], RED, None)
    ell(d, (22, 25, 41, 45), RED, None)
    ell(d, (25, 30, 32, 41), RED_HI, None); ell(d, (26, 31, 31, 39), (252, 170, 150), None)
    for (x, y, r) in [(47, 17, 2), (16, 42, 1.5), (49, 38, 1.5)]: ell(d, (x - r, y - r, x + r, y + r), RED, DARK)

@icon('MatchPoint')
def _(d):
    for x0, x1, s in [(13, 23, 1), (41, 51, 1)]:
        ell(d, (x0, 16, x1, 31), None, GOLD_LO, 4); ell(d, (x0 + 1, 17, x1 - 1, 30), None, GOLD, 2)
    poly(d, [(20, 13), (44, 13), (41, 31), (36, 37), (28, 37), (23, 31)], GOLD)
    poly(d, [(33, 14), (43, 14), (40.5, 31), (36, 36), (33, 36)], GOLD_LO, None)
    poly(d, [(22, 14), (28, 14), (27, 31), (24, 31)], GOLD_HI, None)
    rect(d, (19, 12, 45, 15), GOLD_HI); rect(d, (30, 37, 34, 43), GOLD)
    rect(d, (22, 43, 42, 47), GOLD); rect(d, (19, 47, 45, 50), GOLD_LO)
    star(d, 32, 24, 5, CREAM, CREAM_HI)

@icon('Flawless')
def _(d):
    poly(d, [(15, 28), (23, 18), (41, 18), (49, 28), (32, 50)], BLUE_LO)
    poly(d, [(15, 28), (23, 18), (27, 18), (29.5, 28)], BLUE_HI, None)       # crown left
    poly(d, [(27, 18), (37, 18), (34.5, 28), (29.5, 28)], CREAM_HI, None)    # table
    poly(d, [(37, 18), (41, 18), (49, 28), (34.5, 28)], BLUE, None)          # crown right
    poly(d, [(15, 28), (29.5, 28), (32, 50)], BLUE, None)                    # pavilion left
    poly(d, [(29.5, 28), (34.5, 28), (32, 50)], BLUE_HI, None)               # pavilion middle
    poly(d, [(34.5, 28), (49, 28), (32, 50)], BLUE_LO, None)                 # pavilion right
    outline_poly(d, [(15, 28), (23, 18), (41, 18), (49, 28), (32, 50)])
    line(d, [(15, 28), (49, 28)], DARK, 0.5)
    sparkle(d, 49, 14, 4, GOLD_HI); sparkle(d, 15, 16, 3, CREAM_HI); sparkle(d, 50, 42, 2, CREAM_HI)

@icon('Comeback')
def _(d):
    path = [(16, 48), (16, 36), (24, 27), (35, 27)]
    line(d, path, DARK, 6.5); line(d, path, CREAM, 4.5); line(d, [(15, 47), (15, 36), (23, 26), (34, 26)], CREAM_HI, 1)
    line(d, [(17.5, 47), (17.5, 36.5), (24.5, 29.5), (34, 29.5)], TAN, 1)
    poly(d, [(34, 17), (50, 27), (34, 37)], GOLD)
    poly(d, [(34, 17), (50, 27), (34, 25)], GOLD_HI, None)
    for i, y in enumerate((50, 54)): dot(d, 16 - 0.5, y, TAN_LO, 3)


def patch(d):
    poly(d, [(17, 12), (47, 12), (47, 38), (47, 41), (32, 52), (17, 41), (17, 38)], (40, 48, 30), TAN)
    outline_poly(d, [(19, 14), (45, 14), (45, 38), (45, 40), (32, 49.5), (19, 40), (19, 38)], TAN_LO)

@icon('Rookie')
def _(d):
    patch(d); chevron(d, 32, 23, 12, 8, 5, CREAM, CREAM_HI, TAN)
    for x in (22, 42): dot(d, x, 16, TAN, 2)

@icon('Sergeant')
def _(d):
    patch(d)
    for y in (16, 24.5, 33): chevron(d, 32, y, 12, 6, 3, CREAM, CREAM_HI, TAN)

@icon('Veteran')
def _(d):
    patch(d); star(d, 32, 19, 6.5)
    for y in (26.5, 33.5, 40.5): chevron(d, 32, y, 11, 5, 2.5, GOLD, GOLD_HI, GOLD_LO)

@icon('Streak')
def _(d):
    poly(d, [(32, 8), (38, 19), (46, 29), (46, 41), (38, 50), (26, 50), (18, 41), (18, 30), (24, 22), (27, 14)], ORANGE_LO)
    poly(d, [(32, 11), (37, 21), (44, 30), (43.5, 40), (36.5, 48), (27.5, 48), (20.5, 40), (20.5, 31), (25.5, 24), (28, 17)], ORANGE, None)
    poly(d, [(32, 24), (38, 33), (38, 42), (33, 47), (27, 46), (25, 40), (26, 33), (29, 29)], GOLD, None)
    poly(d, [(32, 34), (35.5, 40), (33.5, 45), (30, 45), (28.5, 40)], GOLD_HI, None)
    poly(d, [(32, 39), (33.5, 42), (32, 44.5), (30.5, 42)], CREAM_HI, None)
    for (x, y) in [(44, 15), (19, 20), (47, 23), (15, 34)]: dot(d, x, y, GOLD_HI, 2)

@icon('Ricochet')
def _(d):
    rect(d, (11, 44, 53, 51), TAN)
    for x in range(11, 53, 8): line(d, [(x, 44), (x, 51)], TAN_LO, 0.5)
    line(d, [(11, 47.5), (53, 47.5)], TAN_LO, 0.5); line(d, [(11, 45), (53, 45)], TAN_HI, 0.5)
    line(d, [(15, 11), (29.5, 41)], CREAM_HI, 1.5); line(d, [(29.5, 41), (42, 22)], CREAM_HI, 1.5)
    for (a, b) in [((17.2, 15.2), (18.2, 17.2)), ((21, 23), (22, 25))]: pass
    for (x, y) in [(23, 40), (36, 40), (29.5, 36), (25, 36), (34, 36)]: dot(d, x, y, GOLD_HI, 2)
    poly(d, star_pts(29.5, 42, 6, 2.5), GOLD, None)
    bullet(d, 43, 20, -56, 1.25)


@icon('SelfTermination')
def _(d):
    line(d, [(13, 44), (51, 20)], DARK, 6); line(d, [(13, 44), (51, 20)], TAN, 4)
    line(d, [(13, 20), (51, 44)], DARK, 6); line(d, [(13, 20), (51, 44)], TAN, 4)
    for (x, y) in [(13, 44), (51, 20), (13, 20), (51, 44)]: ell(d, (x - 3, y - 3, x + 3, y + 3), TAN)
    ell(d, (19, 12, 45, 38), CREAM); rect(d, (24, 33, 40, 46), CREAM)
    poly(d, [(33, 13), (43, 17), (45, 26), (42, 33), (33, 36)], TAN, None)
    ell(d, (19, 12, 45, 38), None, DARK); rect(d, (24, 33, 40, 46), None, DARK)
    ell(d, (22.5, 22.5, 30.5, 31), DARK); ell(d, (33.5, 22.5, 41.5, 31), DARK)
    dot(d, 26.5, 27, RED, 3); dot(d, 37.5, 27, RED, 3)
    poly(d, [(32, 31), (29, 37), (35, 37)], DARK, None)
    for x in (28, 32, 36): line(d, [(x, 40), (x, 46)], DARK, 0.5)
    line(d, [(24, 40), (40, 40)], DARK, 0.5)
    ell(d, (31, 15, 34, 18), DARK, None); line(d, [(32.5, 15), (35, 12.5)], DARK, 0.5); line(d, [(31, 17), (28, 19)], DARK, 0.5)

@icon('PointBlank')
def _(d):
    ell(d, (14, 14, 50, 50), None, CREAM, 3); ell(d, (18, 18, 46, 46), None, TAN, 2)
    for a, b in [((32, 8), (32, 25)), ((32, 39), (32, 56)), ((8, 32), (25, 32)), ((39, 32), (56, 32))]:
        line(d, [a, b], DARK, 3.5); line(d, [a, b], CREAM, 2)
    for k in (14, 50):
        for j in (14, 50):
            dx = 4 if k < 32 else -4; dy = 4 if j < 32 else -4
            line(d, [(k, j + dy * 1.5), (k, j), (k + dx * 1.5, j)], GOLD, 1.2)
    ell(d, (28, 28, 36, 36), RED_LO); ell(d, (29, 29, 35, 35), RED); ell(d, (30, 30, 32, 32), RED_HI, None)


@icon('Untouchable')
def _(d):
    outer = [(32, 9), (49, 15), (49, 32), (32, 54), (15, 32), (15, 15)]
    poly(d, outer, TAN_LO)
    poly(d, [(32, 10), (48, 16), (48, 32), (32, 52), (16, 32), (16, 16)], CREAM, None)
    poly(d, [(32, 10), (48, 16), (48, 32), (32, 52)], TAN_HI, None)
    poly(d, [(32, 16), (43, 20), (43, 31), (32, 46), (21, 31), (21, 20)], OLIVE_FACE, TAN_LO)
    poly(d, [(32, 16), (43, 20), (43, 31), (32, 46)], (56, 68, 42), None)
    star(d, 32, 29, 8)
    for (x, y) in [(18, 18), (46, 18)]: dot(d, x, y, DARK, 2)
    line(d, [(18, 18), (18, 31)], CREAM_HI, 0.5)

@icon('CloseCall')
def _(d):
    rect(d, (12, 33, 18, 52), STEEL_LO); rect(d, (30, 33, 36, 52), STEEL_LO)
    for y in range(35, 52, 3): line(d, [(12, y), (18, y)], DARK, 0.5); line(d, [(30, y), (36, y)], DARK, 0.5)
    rect(d, (18, 34, 30, 51), TAN); rect(d, (18, 34, 30, 38), TAN_HI); rect(d, (18, 47, 30, 51), TAN_LO)
    rect(d, (22.5, 22, 25.5, 40), CREAM); rect(d, (21.5, 20, 26.5, 23), STEEL)
    ell(d, (19, 37, 29, 47), CREAM); ell(d, (21, 39, 27, 45), TAN)
    for k, (a, b) in enumerate([((52, 8), (42, 25)), ((55, 14), (45, 31)), ((48, 6), (40, 20))]):
        line(d, [a, b], STEEL if k < 2 else STEEL_LO, 0.8)
    bullet(d, 38, 31, 120, 1.3)
    sparkle(d, 47, 46, 3, RED_HI); sparkle(d, 50, 22, 2, GOLD_HI)

@icon('Sharpshooter')
def _(d):
    for r, c in [(22, CREAM), (17.5, RED), (13, CREAM), (8.5, RED)]:
        ell(d, (32 - r, 32 - r, 32 + r, 32 + r), c)
    ell(d, (28, 28, 36, 36), GOLD); ell(d, (29.5, 29.5, 34.5, 34.5), GOLD_HI, None)
    holes = [(32, 32), (34.5, 29.5), (29.5, 30), (30, 34.5), (34, 34), (36.5, 32), (27.5, 32.5), (32, 27.5), (32, 36.5), (33, 31)]
    for (x, y) in holes: dot(d, x - 0.5, y - 0.5, DARK, 2)
    line(d, [(12, 20), (17, 14)], CREAM_HI, 0.5)

@icon('Landmine')
def _(d):
    ell(d, (14, 46, 50, 54), (36, 42, 28), None)
    rect(d, (14, 38, 50, 48), STEEL_LO); ell(d, (14, 44, 50, 51), STEEL_LO)
    for x in range(16, 50, 6): poly(d, [(x, 38), (x + 3, 38), (x + 1, 48), (x - 2, 48)], GOLD, None)
    ell(d, (14, 29, 50, 47), STEEL, DARK)
    ell(d, (15, 30, 49, 44), STEEL, None); ell(d, (20, 24, 44, 38), TAN_HI)
    poly(d, [(34, 25), (43, 29), (44, 34), (34, 37)], TAN, None)
    ell(d, (28, 26, 36, 33), RED_LO); ell(d, (29, 27, 35, 32), RED); ell(d, (30, 27.5, 32, 29.5), RED_HI, None)
    rect(d, (31, 15, 33, 25), CREAM); rect(d, (26, 14, 38, 16), TAN)
    for (x, y) in [(18, 40), (46, 40), (32, 42.5)]: dot(d, x, y, DARK, 2)
    sparkle(d, 45, 18, 3, RED_HI); sparkle(d, 17, 22, 2, GOLD_HI)

@icon('FullyCharged')
def _(d):
    ell(d, (13, 13, 51, 51), None, GOLD_LO, 2); ell(d, (10, 10, 54, 54), None, OLIVE_HI, 2)
    bolt = [(37, 7), (18, 34), (29, 34), (24, 56), (46, 26), (34, 26)]
    poly(d, bolt, GOLD_LO)
    poly(d, [(36.5, 9), (21, 33), (31, 33), (27, 52), (43.5, 27), (32, 27)], GOLD, None)
    poly(d, [(36.5, 9), (26, 26), (33, 26), (30, 34), (27, 33.5), (21, 33)], GOLD_HI, None)
    line(d, [(35.5, 12), (24, 30)], CREAM_HI, 0.8)
    sparkle(d, 17, 17, 3); sparkle(d, 49, 46, 4); sparkle(d, 47, 16, 2, GOLD_HI)

def suit_diamond(d, x, y): poly(d, [(x, y - 3.5), (x + 2.5, y), (x, y + 3.5), (x - 2.5, y)], RED, None)
def suit_star(d, x, y): poly(d, star_pts(x, y, 3.8, 1.6), GOLD, None)
def suit_dot(d, x, y): ell(d, (x - 1.8, y - 1.8, x + 1.8, y + 1.8), DARK, None)

@icon('Collector')
def _(d):
    card(d, (32, 56), -24, TAN, mark=suit_dot); card(d, (32, 56), 0, CREAM, mark=suit_diamond); card(d, (32, 56), 24, CREAM_HI, mark=suit_star)
    sparkle(d, 47, 14, 3, GOLD_HI)


def lock(im):
    return im.convert('L').point(lambda v: int(v * 0.72)).convert('RGB')

def save(im, name):
    big = im.resize((G * 4, G * 4), Image.NEAREST)
    return big

bg = make_background()
bg.resize((G * 4, G * 4), Image.NEAREST).save(OUT_DIR + 'AchievementBackground.png')
lock(bg).resize((G * 4, G * 4), Image.NEAREST).save(OUT_DIR + 'AchievementBackground_Locked.png')

sheet = Image.new('RGB', (7 * 160, 3 * 160))
for i, (name, fn) in enumerate(icons.items()):
    im = bg.copy(); d = ImageDraw.Draw(im); fn(d)
    for tag, img in (('', im), ('_Locked', lock(im))):
        img.resize((G * 4, G * 4), Image.NEAREST).save(ICON_DIR + 'Ach_%s%s.png' % (name, tag))
        img.resize((256, 256), Image.NEAREST).save(STEAM_DIR + 'Ach_%s%s.png' % (name, tag))
    sheet.paste(im.resize((160, 160), Image.NEAREST), ((i % 7) * 160, (i // 7) * 160))
sheet.save('Tools/achievement_icons_preview.png')
print(len(icons), 'icons')
