"""Draw every picture the mod ships into mod/CustomAssets/.

The pictures are line drawings described in code: muted flat color, an uneven black outline, and hatched shade, with the
palette measured from the game's own furniture, books, stones, and spiders. Needs only Pillow.

    python tools/draw_assets.py                 # everything
    python tools/draw_assets.py shop/ hat_crown # only names containing one of these
"""
from __future__ import annotations

import argparse
import math
from pathlib import Path

from PIL import ImageChops, ImageDraw

from inkpen import INK, SCALE, Drawing, corners, ellipse, mix, rgb, spline

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "mod" / "CustomAssets"

WOOD, WOOD_DARK, WOOD_LIGHT = rgb("4d332b"), rgb("38241f"), rgb("654539")
HANDLE, HANDLE_DARK = rgb("5a3c2c"), rgb("402a20")
CLOTH, CLOTH_DARK, CLOTH_LIGHT = rgb("5a2529"), rgb("41191d"), rgb("703238")
SPIDER, SPIDER_LIGHT, SPIDER_HAIR = rgb("1a1819"), rgb("343133"), rgb("555053")
EYE, EYE_LIGHT = rgb("e6b40c"), rgb("f7dd62")
SILK = rgb("b9b0a5")
ROCK, ROCK_DARK, ROCK_LIGHT = rgb("5e3c37"), rgb("422825"), rgb("775049")
COAL, COAL_LIGHT = rgb("17161a"), rgb("44434b")
BRASS, BRASS_DARK, BRASS_LIGHT = rgb("8d6d1f"), rgb("5e4714"), rgb("c09a42")
IRON, IRON_DARK, IRON_LIGHT = rgb("4a4a50"), rgb("313136"), rgb("7d7d84")
CLAY, CLAY_DARK, CLAY_LIGHT = rgb("935d43"), rgb("6d422f"), rgb("ad765a")
MOSS, MOSS_DARK, MOSS_LIGHT = rgb("1f4a29"), rgb("123019"), rgb("34693b")
PAPER, PAPER_DARK = rgb("9a9a78"), rgb("6d6d54")
BONE, BONE_DARK = rgb("b09a84"), rgb("85705f")
CROWN, CROWN_LIGHT = rgb("ee930c"), rgb("fbd394")
PETAL, PETAL_DARK = rgb("6b6ba6"), rgb("4c4c80")
CAP, CAP_DARK, CAP_LIGHT = rgb("664587"), rgb("472e60"), rgb("8567a6")

DRAWINGS = {}


def drawing(name, *args):
    def register(draw):
        DRAWINGS[name] = lambda: draw(*args)
        return draw
    return register


# ---- spiders ----------------------------------------------------------------------------------------------------------


def spider_eye(d, x, y, r, mood, look=(0.0, 0.25)):
    if mood == "blink":
        d.stroke([(x - r * 0.72, y), (x, y + r * 0.5), (x + r * 0.72, y)], r * 0.34, EYE, wobble=0)
        return
    ball = d.shape(ellipse(x, y, r, r * 1.04), EYE, max(0.5, r * 0.22))
    d.tone(ball, ellipse(x - r * 0.25, y - r * 0.3, r * 0.6, r * 0.55), EYE_LIGHT)
    px, py = x + r * look[0], y + r * look[1]
    d.shape(ellipse(px, py, r * 0.36, r * 0.42), INK, 0)


def spider_leg(d, points, width, shine=True):
    """A thin jointed leg with a pale edge, thicker at the hip."""
    hip, knee, shin, foot = points
    d.stroke([hip, knee], width * 1.35, INK, (0, 0.6))
    d.stroke([(*knee, 0), shin, foot], width, INK, (0, 0.75))
    if shine:
        d.stroke([(hip[0] * 0.7 + knee[0] * 0.3, hip[1] * 0.7 + knee[1] * 0.3 - width * 0.25), (knee[0], knee[1] - width * 0.1)],
                 width * 0.35, SPIDER_HAIR, 0.4)
    hairs = []
    for a, b in ((hip, knee), (knee, shin), (shin, foot)):
        for t in (0.3, 0.6, 0.9):
            x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            side = 1 if d.random.random() < 0.5 else -1
            hairs.append([(x, y), (x + side * width * 0.95, y - width * 0.55)])
    d.strokes(hairs, width * 0.28, INK, (0, 0.8))


def front_spider(d, cx, ground, s, mood="open", pose="sit"):
    """The peddler, seen from the front: an old, round cave spider with two lamps for eyes."""
    def p(x, y):
        return cx + x * s, ground - y * s

    # Four legs a side, back pair first. hip, knee, shin, foot.
    legs = [
        [(8, 22), (25, 46), (33, 22), (35, 2)],
        [(9, 19), (32, 36), (43, 16), (47, 0)],
        [(8, 15), (25, 27), (31, 12), (31, -2)],
        [(5, 12), (13, 20), (18, 8), (16, -3)],
    ]
    for index, leg in enumerate(legs):
        for side in (-1, 1):
            use = leg
            if pose == "wave" and side == 1 and index == 1:
                use = [(9, 19), (30, 32), (38, 48), (34, 63)]
            if pose == "wave" and side == -1 and index == 1:
                use = [(9, 19), (31, 33), (43, 45), (42, 58)]
            if pose == "hop":
                use = [leg[0], (leg[1][0] * 0.95, leg[1][1] + 5), (leg[2][0] * 0.82, leg[2][1] + 1), (leg[3][0] * 0.68, leg[3][1] - 1)]
            if index < 3:
                spider_leg(d, [p(x * side, y) for x, y in use], 2.7 * s)
    abdomen = [p(0, 51), p(12, 48), p(19, 37), p(18, 25), p(10, 16), p(-10, 16), p(-18, 25), p(-19, 37), p(-12, 48)]
    d.fur(abdomen, 2.6 * s, 1.5 * s, width=0.75 * s)
    body = d.shape(abdomen, SPIDER, 1.4 * s)
    d.tone(body, [p(-3, 49), p(8, 45), p(12, 37), p(2, 35), p(-9, 38), p(-11, 44)], SPIDER_LIGHT)
    x0, y0 = p(-20, 52)
    x1, y1 = p(20, 14)
    middle = p(-2, 40)
    d.hatch(body, (x0, y0, x1, y1), 80, 1.7 * s, 4.2 * s, 0.5 * s, SPIDER_HAIR, 0.15,
            lambda x, y: max(0.0, 0.95 - math.hypot(x - middle[0], (y - middle[1]) * 1.2) / (17 * s)))
    d.hatch(body, (x0, y0, x1, y1), 70, 1.6 * s, 3.6 * s, 0.6 * s, INK, 0.2,
            lambda x, y: min(0.9, math.hypot(x - middle[0], y - middle[1]) / (22 * s)))
    # Head, lower and in front.
    head = [p(0, 28), p(8, 26), p(11.5, 18), p(8, 10), p(0, 7), p(-8, 10), p(-11.5, 18), p(-8, 26)]
    d.fur(head, 1.9 * s, 1.4 * s, width=0.7 * s)
    face = d.shape(head, SPIDER, 1.4 * s)
    d.tone(face, [p(-5, 26.5), p(5, 26.5), p(7, 23), p(0, 21.5), p(-7, 23)], SPIDER_LIGHT)
    d.hatch(face, (*p(-11, 28), *p(11, 20)), 84, 1.5 * s, 2.6 * s, 0.45 * s, SPIDER_HAIR, 0.1)
    look = (0.1, 0.28) if pose != "wave" else (0.0, 0.05)
    spider_eye(d, *p(-4.7, 18), 3.9 * s, mood, look)
    spider_eye(d, *p(4.9, 18.2), 4.1 * s, mood, look)
    # Fangs under the face.
    for side in (-1, 1):
        d.stroke([p(side * 3.2, 10), p(side * 3.6, 6), p(side * 1.6, 3.4)], 2.1 * s, INK, (0, 0.8))
        d.stroke([p(side * 3.0, 9.4), p(side * 3.2, 6.6)], 0.5 * s, SPIDER_HAIR, 0.4)
    for side in (-1, 1):
        leg = legs[3] if pose != "hop" else [(5, 12), (13, 22), (14, 11), (10, 3)]
        spider_leg(d, [p(x * side, y) for x, y in leg], 2.5 * s, False)


def side_spider(d, cx, ground, s, blind=False, coat=SPIDER, shine=SPIDER_LIGHT):
    """A small spider walking left, like the ones the game draws in its nets."""
    def p(x, y):
        return cx + x * s, ground - y * s

    far = [[(-6, 12), (-17, 24), (-21, 10), (-22, 2)], [(0, 12), (-7, 25), (-9, 11), (-10, 2)],
           [(6, 12), (15, 27), (20, 12), (20, 2)], [(8, 12), (23, 22), (29, 10), (30, 2)]]
    near = [[(-8, 11), (-13, 17), (-16, 7), (-15, 0)], [(-3, 10), (-3, 16), (-5, 7), (-5, 0)],
            [(3, 10), (9, 19), (12, 8), (11, 0)], [(8, 11), (20, 19), (24, 9), (24, 0)]]
    for leg in far:
        spider_leg(d, [p(*q) for q in leg], 2.3 * s)
    abdomen = [p(-6, 22), p(3, 28), p(14, 26), p(20, 17), p(16, 9), p(5, 6), p(-5, 10)]
    d.fur(abdomen, 2.2 * s, 1.6 * s, width=0.8 * s, lean=0.4)
    body = d.shape(abdomen, coat, 1.4 * s)
    d.tone(body, [p(-2, 23), p(5, 26), p(12, 23), p(8, 18), p(0, 18)], shine)
    d.hatch(body, (*p(-8, 29), *p(21, 5)), 60, 1.8 * s, 4 * s, 0.55 * s, SPIDER_HAIR, 0.2,
            lambda x, y: max(0, 0.9 - math.hypot(x - p(5, 21)[0], y - p(5, 21)[1]) / (13 * s)))
    for leg in near[:2]:
        spider_leg(d, [p(*q) for q in leg], 2.4 * s, False)
    head = [p(-4, 18), p(-11, 19), p(-16, 14), p(-14, 7), p(-7, 6), p(-3, 11)]
    d.fur(head, 1.6 * s, 1.7 * s, width=0.7 * s)
    face = d.shape(head, coat, 1.4 * s)
    d.tone(face, [p(-6, 17), p(-11, 18), p(-13, 15), p(-7, 14)], shine)
    if not blind:
        spider_eye(d, *p(-13.8, 13), 2.7 * s, "open", (-0.2, 0.1))
        spider_eye(d, *p(-8.0, 12.8), 3.5 * s, "open", (-0.25, 0.1))
    d.stroke([p(-14, 7), p(-16, 4), p(-14.5, 2.5)], 1.5 * s, INK, (0, 0.7))
    for leg in near[2:]:
        spider_leg(d, [p(*q) for q in leg], 2.4 * s)


for _pose, _mood in (("idle", "open"), ("blink", "blink"), ("wave", "open"), ("hop", "open")):
    def _keeper(pose=_pose, mood=_mood):
        d = Drawing(130, 100, 21, 1.6, 0.2)
        front_spider(d, 65, 94, 1.18, mood, pose)
        return d

    def _portrait(pose=_pose, mood=_mood):
        d = Drawing(320, 260, 22, 3.4, 0.45)
        front_spider(d, 160, 246, 3.2, mood, pose)
        return d
    DRAWINGS[f"shop/spider_{_pose}.png"] = _keeper
    DRAWINGS[f"shop/portrait_{_pose}.png"] = _portrait


PALE, PALE_LIGHT, PALE_DARK = rgb("8d7560"), rgb("ab937a"), rgb("5f4c40")


@drawing("shop/visitor.png")
def visitor():
    """A stranger on a thread: a pale cellar spider, all legs, hanging head down."""
    d = Drawing(260, 260, 23, 3.0, 0.4)

    def leg(points, side):
        path = [(130 + side * x, y) for x, y in points]
        d.stroke(path[:2], 6.4, INK, 0.2)
        d.stroke([(*path[1], 0), *path[2:]], 5.4, INK, (0, 0.6))
        d.stroke(path[:2], 2.6, PALE, 0.2)
        d.stroke([(*path[1], 0), *path[2:]], 2.0, PALE, (0, 0.7))
        d.stroke(ellipse(*path[1], 2.0, 2.0), 3.4, INK, closed=True)

    for side in (-1, 1):
        leg([(7, 138), (62, 66), (92, 74), (112, 122)], side)
        leg([(8, 146), (86, 122), (110, 150), (116, 202)], side)
        leg([(8, 154), (66, 170), (78, 208), (70, 250)], side)
    # One long pair holds the thread.
    leg([(6, 136), (30, 60), (16, 32), (1, 8)], -1)
    leg([(6, 136), (34, 70), (20, 46), (1, 26)], 1)
    d.stroke([(130, 0), (130, 72)], 2.4, SILK, 0, wobble=0)
    abdomen = [(130, 66), (145, 76), (150, 100), (143, 126), (130, 134), (117, 126), (110, 100), (115, 76)]
    body = d.shape(abdomen, PALE, 3.2)
    d.tone(body, [(136, 64), (156, 76), (156, 124), (134, 138), (142, 104)], PALE_DARK)
    d.tone(body, [(120, 80), (127, 74), (126, 104), (118, 108)], PALE_LIGHT)
    for y in (86, 100, 114):
        d.stroke([(122, y - 4), (130, y + 2), (138, y - 4)], 2.6, INK, 0.5)
    d.hatch(body, (110, 66, 152, 134), 70, 5, 8, 1.4, INK, 0.1, lambda x, y: 0.75 if x > 136 else 0.15)
    head = d.shape([(130, 130), (144, 138), (145, 154), (136, 166), (124, 166), (115, 154), (116, 138)], PALE, 3.2)
    d.tone(head, [(137, 130), (150, 138), (148, 160), (134, 170), (140, 150)], PALE_DARK)
    # Eight little eyes instead of two lamps.
    for x, y, r in ((122.5, 156, 4.2), (137.5, 156, 4.2), (130, 149, 2.8), (118.5, 147, 2.4), (141.5, 147, 2.4), (126, 142, 1.9), (134, 142, 1.9), (130, 160.5, 1.9)):
        d.shape(ellipse(x, y, r, r), EYE, 1.4)
        if r > 4:
            d.shape(ellipse(x, y + 1, 1.5, 1.7), INK, 0)
    for side in (-1, 1):
        d.stroke([(130 + side * 5, 165), (130 + side * 7, 173), (130 + side * 3, 179)], 4.2, INK, (0, 0.7))
    return d


# ---- the stall ----------------------------------------------------------------------------------------------------------


def web(d, cx, cy, ends, rings, alpha=0.45, width=0.7, start=0.12):
    """An orb web: spokes to the given ends, sagging threads between neighbors."""
    d.strokes([[(cx, cy), e] for e in ends], width, SILK, 0, alpha=alpha)
    threads = []
    for ring in range(1, rings + 1):
        t = start + (1 - start) * ring / (rings + 0.6)
        for a, b in zip(ends, ends[1:]):
            if d.random.random() < 0.07:
                continue
            k = t + d.random.uniform(-0.012, 0.012)
            ax, ay = cx + (a[0] - cx) * k, cy + (a[1] - cy) * k
            bx, by = cx + (b[0] - cx) * k, cy + (b[1] - cy) * k
            mx, my = (ax + bx) / 2, (ay + by) / 2
            threads.append([(ax, ay), (mx + (cx - mx) * 0.10, my + (cy - my) * 0.10), (bx, by)])
    d.strokes(threads, width * 0.75, SILK, 0, alpha=alpha * 0.85)


def cocoon(d, x, top, y, w, h):
    """Something wrapped in silk, hanging from the beam."""
    d.stroke([(x, top), (x + 0.5, y)], 0.8, SILK, alpha=0.7, wobble=0.2)
    mask = d.shape([(x, y, 0), (x + w * 0.42, y + h * 0.3), (x + w * 0.5, y + h * 0.62), (x + w * 0.2, y + h * 0.95), (x, y + h),
                    (x - w * 0.24, y + h * 0.94), (x - w * 0.5, y + h * 0.6), (x - w * 0.38, y + h * 0.28)], rgb("7f756d"), 1.5)
    d.tone(mask, [(x + w * 0.1, y), (x + w * 0.6, y + h * 0.3), (x + w * 0.6, y + h), (x, y + h * 1.05), (x + w * 0.22, y + h * 0.6)], rgb("5b524d"))
    bands = []
    for i in range(6):
        t = 0.14 + i * 0.145
        bands.append([(x - w * 0.6, y + h * (t - 0.05)), (x, y + h * (t + 0.05)), (x + w * 0.6, y + h * (t - 0.09))])
        bands.append([(x - w * 0.6, y + h * (t + 0.10)), (x + w * 0.1, y + h * (t + 0.04)), (x + w * 0.6, y + h * (t + 0.06))])
    d.strokes(bands, 0.8, INK, 0, mask)
    d.strokes([[(a[0], a[1] + 1.2), (b[0], b[1] + 1.2)] for a, b, _ in bands[::2]], 0.6, SILK, 0, mask, 0.8)


def coal_lump(d, cx, cy, r, seed_shift=0.0, outline=None):
    pts = []
    for i in range(7):
        a = 2 * math.pi * i / 7 + seed_shift
        k = r * d.random.uniform(0.82, 1.1)
        pts.append((cx + math.cos(a) * k, cy + math.sin(a) * k * 0.86, 0))
    mask = d.shape(pts, COAL, outline)
    d.tone(mask, corners([(cx - r * 0.75, cy - r * 0.35), (cx - r * 0.15, cy - r * 0.8), (cx + r * 0.15, cy - r * 0.25), (cx - r * 0.4, cy + r * 0.1)]), COAL_LIGHT)
    d.tone(mask, corners([(cx + r * 0.3, cy - r * 0.6), (cx + r * 0.65, cy - r * 0.2), (cx + r * 0.35, cy - r * 0.05)]), mix(COAL, COAL_LIGHT, 0.6))
    d.strokes([[(cx - r * 0.55, cy - r * 0.45), (cx - r * 0.2, cy - r * 0.62)]], max(0.6, r * 0.09), rgb("8a8893"), 0.4, mask)
    return mask


@drawing("shop/shop_stall.png")
def stall():
    d = Drawing(320, 360, 5, 2.1, 0.5)
    # Shadow on the floor.
    d.shape(ellipse(160, 343, 150, 8), INK, 0, alpha=0.35)

    # Back edge of the counter and the dark inside.
    d.shape(corners([(38, 236), (282, 236), (284, 345), (36, 345)]), rgb("1c1210"), 0)

    web(d, 158, 158, [(42, 150), (42, 96), (74, 84), (120, 84), (170, 84), (222, 84), (276, 92), (278, 150), (277, 206), (236, 236),
                      (190, 236), (134, 236), (84, 236), (43, 212), (42, 150)], 8, 0.42, 0.8)

    # Crooked posts.
    d.plank([(22, 344), (27, 62), (45, 62), (42, 344)], WOOD, WOOD_DARK, 0.6)
    d.plank([(279, 344), (276, 60), (294, 60), (299, 344)], WOOD, WOOD_DARK, 0.6)
    # Braces.
    d.plank([(43, 128), (76, 84), (84, 88), (43, 141)], WOOD, WOOD_DARK)
    d.plank([(278, 126), (246, 83), (238, 87), (278, 139)], WOOD, WOOD_DARK)
    # Beam.
    d.plank([(8, 62), (312, 57), (313, 77), (9, 82)], WOOD_LIGHT, WOOD, 0.6)

    cocoon(d, 98, 80, 112, 21, 40)
    cocoon(d, 76, 80, 96, 14, 26)
    cocoon(d, 214, 80, 100, 17, 32)

    # A dusty old cloth thrown over the beam.
    hem = [(4, 90, 0), (14, 97), (24, 92, 0), (38, 101), (52, 93, 0), (70, 104), (88, 95, 0), (104, 103), (112, 94, 0), (117, 108, 0), (124, 95, 0),
           (142, 103), (160, 94, 0), (178, 105), (196, 95, 0), (214, 102), (228, 92, 0), (232, 101, 0), (239, 92, 0), (256, 101), (272, 91, 0), (290, 99), (304, 91, 0), (316, 86, 0)]
    top = [(301, 38, 0), (262, 33), (222, 37), (180, 31), (138, 36), (96, 31), (56, 36), (20, 40, 0)]
    cloth = d.shape(hem + top, CLOTH, 2.2)
    for x0, x1 in ((30, 45), (78, 94), (128, 140), (168, 188), (218, 230), (264, 280)):
        d.tone(cloth, [(x0 + 4, 32), (x1 - 2, 32), (x1, 70), (x1 + 4, 110), (x0 - 4, 110), (x0 + 1, 70)], CLOTH_DARK)
    for x in (58, 110, 204, 246, 296):
        d.tone(cloth, [(x, 34), (x + 5, 35), (x + 7, 72), (x + 3, 74)], CLOTH_LIGHT, 0.8)
    d.strokes([[(x, 36 + d.random.uniform(0, 5)), (x + (x - 160) * 0.02, 64), (x + (x - 160) * 0.05, 88 + d.random.uniform(-6, 5))]
               for x in (32, 47, 66, 79, 95, 112, 128, 141, 155, 170, 189, 206, 218, 231, 250, 265, 281)], 1.1, INK, 0.5, cloth)
    d.hatch(cloth, (4, 74, 316, 106), 84, 4.2, 9, 0.8, INK, 0.05, lambda x, y: 0.55)
    d.hatch(cloth, (16, 30, 304, 52), 80, 5, 7, 0.8, INK, 0.1, lambda x, y: 0.35)
    patch = d.shape(corners([(146, 58), (166, 56), (168, 76), (148, 78)]), rgb("5d4a3c"), 1.4)
    d.hatch(patch, (144, 54, 170, 80), 45, 3.4, 6, 0.6)
    d.strokes([[(x, y), (x + dx, y + dy)] for x, y, dx, dy in ((150, 55, 0, 5), (158, 54, 0, 5), (164, 53, 0, 5), (150, 75, 1, 5), (158, 74, 1, 5),
                                                              (144, 63, 5, 0), (145, 71, 5, 0), (165, 62, 5, 0), (166, 70, 5, 0))], 0.9, SILK, 0)
    # The beam pokes out at both ends, cobwebs in the corners.
    web(d, 45, 84, [(46, 128), (60, 122), (74, 108), (82, 94)], 5, 0.5, 0.7, 0.2)
    web(d, 276, 82, [(275, 122), (262, 116), (250, 104), (243, 92)], 5, 0.5, 0.7, 0.2)

    # Lantern on a hook.
    d.stroke([(254, 80), (254, 118)], 1.3, INK)
    d.stroke(ellipse(254, 122, 4.5, 4.5), 1.4, INK, closed=True)
    lantern(d, 254, 127, 0.36)

    # Counter: thick worn board, then upright planks.
    x = 26
    d.random.seed(77)
    for width, drop in ((34, 0), (39, 2), (30, -1), (41, 1), (36, 0), (33, 2), (28, -1), (29, 1)):
        d.plank([(x, 344 + drop), (x + 1, 256), (x + width, 256), (x + width - 1, 344 + drop)], WOOD, WOOD_DARK, 0.5)
        d.dots(None, (x + 8, 266, x + width - 8, 270), 2, 2.4)
        x += width
    d.hatch(d._polygon(corners([(26, 256), (296, 256), (296, 270), (26, 270)])), (26, 256, 296, 272), 86, 2.6, 9, 0.9, INK, 0.05)
    # Carved web on the front.
    ring = [(160 + 25 * math.cos(math.radians(a)), 302 + 24 * math.sin(math.radians(a))) for a in range(0, 361, 45)]
    d.strokes([[(160, 302), e] for e in ring[:-1]], 1.7, INK, (0, 0.35))
    d.strokes([[(160 + (a[0] - 160) * k, 302 + (a[1] - 302) * k), (160 + ((a[0] + b[0]) / 2 - 160) * k * 0.86, 302 + ((a[1] + b[1]) / 2 - 302) * k * 0.86),
                (160 + (b[0] - 160) * k, 302 + (b[1] - 302) * k)] for k in (0.36, 0.64, 0.92) for a, b in zip(ring, ring[1:])], 1.3, INK, 0)
    d.strokes([[(161.2, 303.4), (e[0] + 1.2, e[1] + 1.4)] for e in ring[:-1]], 0.6, WOOD_LIGHT, 0.4)

    d.plank([(12, 236), (308, 234), (314, 248), (6, 250)], WOOD_LIGHT, WOOD_LIGHT, 0.8)
    d.plank([(6, 250), (314, 248), (313, 260), (7, 262)], WOOD, WOOD_DARK, 0.7)

    wares(d)
    return d


def wares(d):
    """What lies on the counter. The middle stays free for the spider."""
    # Two books and a clay jar with mushrooms.
    book_pile(d, 47, 241)
    jar = d.shape([(87, 215, 0), (103, 215, 0), (101, 221), (107, 230), (102, 241, 0), (88, 241, 0), (83, 230), (89, 221)], CLAY, 1.7)
    d.tone(jar, [(97, 214), (108, 214), (110, 242), (95, 242), (101, 230)], CLAY_DARK)
    d.hatch(jar, (94, 222, 109, 242), 20, 2.2, 5, 0.7)
    for x, y, r in ((91, 204, 5.4), (100, 208, 4.4)):
        d.stroke([(x, y), (x + 1, 215)], 2.6, INK, wobble=0)
        d.stroke([(x, y), (x + 1, 214)], 1.3, BONE, wobble=0)
        cap = d.shape([(x - r, y + 1, 0), (x - r * 0.7, y - r * 0.9), (x, y - r * 1.5), (x + r * 0.7, y - r * 0.8), (x + r, y + 1, 0)], CAP, 1.4)
        d.tone(cap, [(x - r * 0.7, y - 1), (x - r * 0.3, y - r * 1.2), (x + 0.4, y - r), (x - r * 0.2, y - 1)], CAP_LIGHT)
    # Hourglass.
    hourglass(d, 226, 241, 0.44)
    # A little coal.
    for x, y, r in ((268, 236, 6.4), (281, 237, 5.4), (274, 228, 5.6)):
        coal_lump(d, x, y, r, x, 1.4)


def book_pile(d, x, y):
    for dy, w, color in ((0, 31, rgb("5c3436")), (-9, 27, rgb("47525a"))):
        left, base = x - w / 2 + (2 if dy else 0), y + dy
        side = d.shape(corners([(left, base - 8), (left + w, base - 8), (left + w, base), (left, base)]), PAPER, 1.6)
        d.hatch(side, (left, base - 8, left + w, base), 0, 1.7, 9, 0.5)
        d.shape(corners([(left - 1, base - 8), (left + 8, base - 8), (left + 7, base), (left - 1, base)]), color, 1.5)
        d.shape(corners([(left - 1, base - 9), (left + 5, base - 13), (left + w + 3, base - 13), (left + w, base - 8)]), mix(color, (255, 255, 255), 0.08), 1.6)
        d.stroke([(left + 6, base), (left + w + 1, base)], 1.7, color, wobble=0.1)


def hourglass(d, cx, ground, s):
    def p(x, y):
        return cx + x * s, ground - y * s
    glass = d.shape([(*p(-20, 76), 0), (*p(20, 76), 0), p(17, 56), (*p(3, 42), 0), p(17, 27), (*p(20, 9), 0), (*p(-20, 9), 0), p(-17, 27), (*p(-3, 42), 0), p(-17, 56)], rgb("8d8074"), None)
    d.tone(glass, [p(-18, 60), p(18, 61), p(14, 53), p(2, 43), p(-2, 43), p(-14, 53)], rgb("b29a5e"))
    d.tone(glass, [p(-19, 10), p(-13, 17), p(0, 25), p(13, 17), p(19, 10)], rgb("b29a5e"))
    d.stroke([p(0, 43), p(0, 22)], 1.2 * s + 0.3, rgb("b29a5e"), wobble=0)
    d.strokes([[p(-14, 72), p(-13, 60)], [p(-14, 12), p(-12, 25)]], 2.6 * s, rgb("cbbfae"), 0.4, glass)
    for y0, y1 in ((76, 86), (0, 9)):
        plate = d.shape(corners([p(-25, y1), p(25, y1), p(25, y0), p(-25, y0)]), BRASS)
        d.tone(plate, corners([p(4, y1), p(26, y1), p(26, y0), p(0, y0)]), BRASS_DARK)
    return glass


def lantern(d, cx, top, s):
    """Hangs from (cx, top)."""
    def p(x, y):
        return cx + x * s, top + y * s
    lid = d.shape([(*p(-10, 2), 0), (*p(10, 2), 0), p(16, 12), (*p(27, 22), 0), (*p(-27, 22), 0), p(-16, 12)], BRASS)
    d.tone(lid, corners([p(3, 0), p(12, 0), p(30, 23), p(8, 23)]), BRASS_DARK)
    glass = d.shape(corners([p(-22, 23), p(22, 23), p(25, 72), p(-25, 72)]), rgb("a8691c"))
    d.tone(glass, [p(-14, 72), p(-18, 50), p(-10, 32), p(0, 27), p(10, 32), p(18, 50), p(14, 72)], rgb("d99a2f"))
    d.tone(glass, [p(-8, 68), p(-8, 54), p(0, 36), p(8, 54), p(7, 68)], rgb("fbe08a"))
    d.shape(corners([p(-7, 62), p(7, 62), p(7, 73), p(-7, 73)]), BONE, d.line * 0.6)
    d.stroke([p(0, 62), p(0, 55)], 2 * s + 0.4, INK, wobble=0)
    for x0, x1 in ((-22, -25), (22, 25)):
        d.stroke([p(x0, 22), p(x1, 73)], d.line * 1.5, INK, wobble=0.1)
    d.strokes([[p(-9, 23), p(-10, 72)], [p(9, 23), p(10, 72)]], d.line * 0.55, INK, 0)
    foot = d.shape(corners([p(-29, 72), p(29, 72), p(25, 83), p(-25, 83)]), BRASS)
    d.tone(foot, corners([p(4, 71), p(30, 71), p(27, 84), p(0, 84)]), BRASS_DARK)
    d.strokes([[p(-20, 76), p(-6, 76)], [p(-12, 12), p(-4, 6)]], d.line * 0.5, BRASS_LIGHT, 0.4)


@drawing("shop/coal_vein_infinite.png")
def seam():
    d = Drawing(160, 140, 9, 2.0, 0.7)
    d.shape(ellipse(80, 131, 76, 5), INK, 0, alpha=0.32)
    # An outcrop of the gallery's own red rock, leaning against the wall.
    rock = d.shape([(4, 131, 0), (7, 113), (15, 103, 0), (13, 86), (24, 70, 0), (33, 66), (37, 48, 0), (50, 37), (57, 22, 0), (71, 19), (80, 27, 0),
                    (93, 26), (101, 41, 0), (114, 45), (119, 61, 0), (133, 70), (135, 88, 0), (149, 99), (156, 131, 0), (112, 134), (60, 133)], ROCK, 2.4)
    d.tone(rock, [(82, 24), (100, 30), (120, 52), (137, 76), (160, 110), (158, 138), (108, 138), (120, 112), (112, 88), (100, 70), (94, 46)], ROCK_DARK)
    d.tone(rock, corners([(38, 49), (57, 23), (70, 21), (62, 38), (45, 58), (38, 74), (26, 80), (25, 71), (34, 66)]), ROCK_LIGHT)
    d.tone(rock, corners([(8, 114), (16, 103), (27, 99), (24, 112), (12, 126)]), ROCK_LIGHT)
    d.tone(rock, corners([(102, 43), (113, 46), (118, 60), (110, 62)]), ROCK)
    # Two veins of coal running down through it.
    broad = [(56, 30, 0), (68, 27), (79, 36, 0), (84, 50), (97, 58, 0), (104, 74), (119, 82, 0), (124, 97), (136, 106, 0), (133, 118), (118, 122, 0),
             (106, 112), (92, 113, 0), (86, 99), (70, 95, 0), (68, 80), (55, 72, 0), (58, 54), (50, 46, 0)]
    thin = [(29, 78, 0), (38, 76), (44, 86, 0), (42, 97), (56, 106, 0), (60, 118), (49, 125, 0), (38, 117), (30, 106, 0), (33, 92)]
    veins = [d.shape(vein, COAL, 1.8, clip=rock) for vein in (broad, thin)]
    # Facets: broken faces catching the light, never two alike.
    d.random.seed(31)
    for cx, cy, r in ((65, 40, 9), (74, 50, 8), (64, 60, 9), (78, 66, 10), (90, 68, 8), (74, 82, 9), (90, 84, 10), (103, 86, 9), (97, 101, 10),
                      (112, 98, 9), (121, 109, 9), (109, 111, 6), (38, 86, 7), (38, 101, 8), (48, 112, 9)):
        vein = veins[1] if cx < 52 and cy > 75 else veins[0]
        turn = d.random.uniform(-0.6, 0.6)
        ring = [(cx + r * d.random.uniform(0.75, 1.15) * math.cos(turn + i * 1.2566), cy + r * d.random.uniform(0.7, 1.0) * math.sin(turn + i * 1.2566)) for i in range(5)]
        peak = (cx + d.random.uniform(-0.3, 0.2) * r, cy + d.random.uniform(-0.35, 0.1) * r)
        d.tone(vein, corners([ring[2], ring[3], peak]), COAL_LIGHT)
        d.tone(vein, corners([ring[3], ring[4], peak]), mix(COAL, COAL_LIGHT, 0.5))
        d.strokes([[ring[i], ring[(i + 1) % 5]] for i in range(5)] + [[peak, ring[i]] for i in (0, 2, 3)], 1.1, INK, 0.2, vein)
        d.strokes([[(ring[3][0] * 0.8 + peak[0] * 0.2, ring[3][1] * 0.8 + peak[1] * 0.2), (ring[2][0] * 0.6 + ring[3][0] * 0.4, ring[2][1] * 0.6 + ring[3][1] * 0.4)]],
                  0.8, rgb("86848e"), 0.4, vein)
    # Cracks and pen work.
    d.strokes([[(50, 46), (43, 52), (41, 60)], [(97, 58), (104, 52), (103, 44)], [(119, 82), (127, 78), (129, 71)], [(136, 106), (145, 110), (149, 120)],
               [(70, 95), (67, 108), (74, 118), (72, 128)], [(30, 106), (21, 111), (18, 122)], [(29, 78), (21, 80), (17, 88)], [(92, 113), (96, 122), (90, 130)]],
              1.6, INK, (0, 0.6), rock)
    ground = ImageChops.subtract(ImageChops.subtract(rock, veins[0]), veins[1])
    d.hatch(ground, (84, 20, 158, 136), 62, 3.3, 9, 1.0, INK, 0.18, lambda x, y: 0.8)
    d.hatch(ground, (4, 84, 90, 134), 72, 4.2, 8, 0.9, INK, 0.18, lambda x, y: 0.5)
    d.hatch(ground, (14, 20, 80, 84), 122, 4.8, 7, 0.9, INK, 0.2, lambda x, y: 0.42)
    for x, y, r in ((19, 129, 6.2), (32, 132, 4.2), (127, 130, 6.6), (141, 132, 4.2)):
        coal_lump(d, x, y, r, x, 1.5)
    return d


# ---- relics ----------------------------------------------------------------------------------------------------------------


@drawing("items/item_lantern.png")
def item_lantern():
    d = Drawing(128, 128, 3, 4.0, 0.5)
    d.stroke([(52, 32), (44, 16), (64, 7), (84, 16), (76, 32)], 4.4, INK)
    d.stroke([(52, 31), (45, 17), (64, 8.5), (83, 17), (76, 31)], 1.3, BRASS_LIGHT, 0.1)
    lantern(d, 64, 27, 1.12)
    return d


@drawing("items/item_chisel.png")
def item_chisel():
    d = Drawing(128, 128, 4, 4.0, 0.5)
    # Drawn along the diagonal: (u along the tool, v across it).
    def p(u, v):
        return 12 + u * 0.766 + v * 0.643, 108 - u * 0.643 + v * 0.766
    blade = d.shape(corners([p(0, -12), p(5, 12), p(48, 8), p(62, 5), p(62, -5), p(48, -8)]), IRON)
    d.tone(blade, corners([p(-2, -14), p(64, -8), p(64, -1), p(46, -2), p(4, -3)]), IRON_LIGHT)
    d.tone(blade, corners([p(0, -13), p(6, 13), p(13, 12), p(9, -12)]), rgb("a3a3aa"))
    d.hatch(blade, (10, 50, 80, 124), 52, 3.6, 7, 1.1, INK, 0, lambda x, y: 0.45)
    ring = d.shape(corners([p(61, -9), p(61, 9), p(70, 10), p(70, -10)]), BRASS)
    d.tone(ring, corners([p(60, 2), p(60, 12), p(72, 12), p(72, 2)]), BRASS_DARK)
    grip = d.shape([(*p(70, -9), 0), p(90, -12), p(112, -9), p(124, -12), (*p(133, -8), 0), (*p(133, 8), 0), p(124, 12), p(112, 9), p(90, 12), (*p(70, 9), 0)], HANDLE)
    d.tone(grip, [p(69, 3), p(90, 4), p(112, 2), p(134, 3), p(134, 14), p(68, 14)], HANDLE_DARK)
    d.strokes([[p(75, -5), p(90, -7), p(108, -4)], [p(80, 1), p(98, -1), p(120, 1)], [p(92, 6), p(108, 5), p(126, 6)], [p(114, -5), p(128, -6)]], 1.5, INK, 0.4, grip)
    d.strokes([[p(74, -7), p(90, -9), p(106, -7)]], 1.8, WOOD_LIGHT, 0.4, grip)
    return d


@drawing("items/item_moss_sack.png")
def item_sack():
    d = Drawing(128, 128, 6, 4.0, 0.7)
    moss_mound(d, 64, 46, 40, 34)
    sack = d.shape([(30, 46, 0), (46, 51), (64, 53), (84, 50), (98, 45, 0), (93, 58), (106, 74), (115, 98), (106, 117), (84, 121), (44, 121), (21, 117), (13, 98),
                    (22, 74), (36, 58)], rgb("6a5142"))
    d.tone(sack, [(98, 44), (92, 58), (100, 76), (98, 100), (84, 122), (120, 124), (122, 70)], rgb("4a372d"))
    d.tone(sack, [(30, 72), (40, 66), (42, 84), (34, 104), (24, 104)], rgb("7d6352"))
    d.hatch(sack, (70, 60, 118, 122), 66, 4.4, 10, 1.4, INK, 0.12, lambda x, y: min(1, (x - 60) / 45))
    d.hatch(sack, (12, 84, 74, 122), 100, 6, 7, 1.2, INK, 0.1, lambda x, y: 0.35)
    d.strokes([[(38, 60), (44, 70), (42, 82)], [(56, 62), (58, 74)], [(74, 62), (72, 78), (76, 88)], [(88, 60), (90, 72)]], 2.2, INK, (0, 0.6), sack)
    # Cord.
    d.stroke([(36, 58), (50, 62), (66, 63), (82, 61), (93, 57)], 6.0, INK)
    d.stroke([(37, 58), (50, 61.5), (66, 62.5), (82, 60.5), (92, 57)], 2.6, BONE, 0.05)
    d.stroke([(64, 63), (57, 74), (59, 86)], 4.2, INK, (0, 0.2))
    d.stroke([(66, 63), (74, 72), (74, 80)], 4.2, INK, (0, 0.2))
    d.stroke([(64, 63), (57, 74), (59, 85)], 1.7, BONE, (0, 0.2))
    d.stroke([(66, 63), (74, 72), (74, 79)], 1.7, BONE, (0, 0.2))
    patch = d.shape(corners([(34, 90), (50, 88), (52, 105), (36, 107)]), rgb("594538"), 2.4)
    d.hatch(patch, (32, 86, 54, 108), 40, 5, 8, 1.1)
    # A little moss spilling over the rim.
    spill = d.shape([(84, 42), (97, 42), (101, 52), (97, 66, 0), (93, 58), (89, 70, 0), (86, 56)], MOSS, 3)
    d.hatch(spill, (82, 40, 104, 72), 86, 4, 7, 1.3, MOSS_DARK)
    return d


def moss_mound(d, cx, base, rx, height, line=None):
    pts = [(cx - rx, base, 0)]
    count = 9
    for i in range(1, count):
        a = math.pi * i / count
        bump = 1.0 if i % 2 else 0.86
        pts.append((cx - rx * math.cos(a) * bump * 1.04, base - height * math.sin(a) ** 0.8 * bump))
    pts.append((cx + rx, base, 0))
    mask = d.shape(pts, MOSS, line)
    d.tone(mask, [(cx, base + 4), (cx + rx * 0.25, base - height * 0.55), (cx + rx * 0.8, base - height * 0.6), (cx + rx * 1.1, base + 4)], MOSS_DARK)
    box = (cx - rx, base - height, cx + rx, base)
    d.hatch(mask, box, 74, d.line * 0.95, d.line * 1.9, d.line * 0.4, MOSS_LIGHT, 0.25, lambda x, y: 0.8 - (x - cx + rx) / (2.6 * rx))
    d.hatch(mask, box, 70, d.line * 1.15, d.line * 2.0, d.line * 0.42, INK, 0.25, lambda x, y: 0.2 + (x - cx + rx) / (3.2 * rx))
    return mask


@drawing("items/item_conch.png")
def item_conch():
    d = Drawing(128, 128, 8, 4.0, 0.5)
    shell = rgb("9a7a6c")
    dark, light = rgb("6e534a"), rgb("bb9c8b")
    # The spire, whorl by whorl, from its tip on the left.
    for cx, cy, rx, ry in ((14, 84, 8, 6), (23, 79, 11, 10), (35, 73, 14, 15), (50, 67, 18, 21)):
        whorl = d.shape(ellipse(cx, cy, rx, ry, -24), shell)
        d.tone(whorl, ellipse(cx + rx * 0.3, cy + ry * 0.75, rx * 1.1, ry * 0.7, -24), dark)
        d.tone(whorl, ellipse(cx - rx * 0.2, cy - ry * 0.62, rx * 0.6, ry * 0.25, -24), light)
        d.hatch(whorl, (cx - rx, cy, cx + rx + 3, cy + ry + 4), 64, 3.6, 6, 1.2, INK, 0.15, lambda x, y: 0.75)
    body = d.shape([(48, 46), (66, 30), (90, 25), (112, 34, 0), (117, 27, 0), (121, 46), (116, 70), (101, 92), (84, 107), (76, 116, 0), (68, 104), (54, 92), (45, 70)], shell)
    d.tone(body, [(48, 78), (62, 92), (76, 118), (92, 104), (74, 92), (62, 72), (56, 56), (44, 60)], dark)
    d.tone(body, [(62, 38), (80, 29), (96, 29), (84, 36), (68, 46), (60, 54)], light)
    mouth = d.shape([(106, 40), (110, 56), (102, 78), (88, 96), (78, 104, 0), (76, 88), (78, 66), (90, 48)], rgb("3a2220"), 3.4)
    d.tone(mouth, [(108, 38), (113, 58), (102, 82), (84, 102), (94, 80), (100, 60)], rgb("7a4f48"))
    d.hatch(mouth, (74, 38, 112, 106), 60, 4.2, 9, 1.3, INK, 0.1, lambda x, y: 0.7)
    d.hatch(body, (44, 28, 76, 112), 58, 4.6, 9, 1.4, INK, 0.2, lambda x, y: 0.55 if y > 60 else 0.18)
    d.strokes([[(58, 44), (54, 58), (57, 74)], [(70, 34), (63, 50), (64, 68)]], 2.0, INK, 0.4, body)
    return d


@drawing("items/item_fertilizer.png")
def item_fertilizer():
    d = Drawing(128, 128, 10, 4.0, 0.6)
    muck = d.shape([(26, 58, 0), (32, 46), (44, 42), (50, 33), (64, 30), (76, 36), (86, 42), (98, 48), (103, 58, 0), (64, 66)], rgb("33241b"))
    d.tone(muck, [(36, 50), (48, 42), (56, 36), (66, 34), (60, 44), (46, 52)], rgb("4d382a"))
    d.hatch(muck, (28, 32, 104, 62), 30, 5, 7, 1.6, INK, 0.3, lambda x, y: 0.6)
    # Something already likes it.
    for x, y, r, lean in ((60, 21, 11, -2), (82, 31, 7.5, 2)):
        d.stroke([(x, y), (x + lean, y + 20)], 6.4, INK, wobble=0.1)
        d.stroke([(x, y), (x + lean, y + 19)], 2.8, BONE, wobble=0.1)
        cap = d.shape([(x - r, y + 3, 0), (x - r * 0.8, y - r * 0.6), (x, y - r * 1.35), (x + r * 0.8, y - r * 0.6), (x + r, y + 3, 0)], rgb("1f5a3a"), 3.2)
        d.tone(cap, [(x - r * 0.7, y), (x - r * 0.4, y - r * 0.9), (x, y - r), (x - r * 0.1, y)], rgb("37805a"))
    pot = d.shape([(22, 56, 0), (106, 56, 0), (104, 69, 0), (98, 70, 0), (95, 96), (88, 119, 0), (40, 119, 0), (33, 96), (30, 70, 0), (24, 69, 0)], CLAY)
    d.tone(pot, [(72, 55), (110, 55), (106, 72), (100, 100), (90, 121), (66, 121), (76, 96)], CLAY_DARK)
    d.tone(pot, [(36, 76), (44, 74), (45, 94), (48, 110), (42, 110)], CLAY_LIGHT)
    d.stroke([(30, 70), (64, 73), (98, 70)], 3.0, INK)
    d.hatch(pot, (62, 74, 100, 120), 24, 4.6, 9, 1.4, INK, 0.12, lambda x, y: min(1, (x - 58) / 30))
    d.hatch(pot, (26, 58, 104, 68), 80, 6, 5, 1.3, INK, 0, lambda x, y: 0.4)
    # Flies.
    for x, y in ((24, 30), (104, 18), (38, 14)):
        d.shape(ellipse(x, y, 2.6, 2.0, 20), INK, 0)
        d.strokes([[(x, y), (x - 4, y - 5)], [(x, y), (x + 5, y - 4)]], 1.6, INK, 0.2)
    d.strokes([[(30, 34), (35, 39), (33, 44)], [(98, 22), (93, 26), (95, 33)]], 1.1, INK, 0.5)
    return d


@drawing("items/item_snooze_button.png")
def item_snooze():
    d = Drawing(128, 128, 11, 4.0, 0.6)
    stone, dark, light = rgb("5d5452"), rgb("3e3735"), rgb("776c69")
    base = d.shape([(8, 78, 0), (24, 62, 0), (104, 62, 0), (121, 78, 0), (119, 108, 0), (64, 112), (10, 108, 0)], stone)
    d.tone(base, corners([(6, 79), (123, 79), (122, 114), (6, 114)]), dark)
    d.tone(base, corners([(12, 77), (26, 64), (60, 64), (48, 77)]), light)
    d.stroke([(8, 78), (64, 80), (121, 78)], 3.0, INK)
    # Runes like those around the picture frame.
    runes = []
    for i, x in enumerate(range(20, 116, 11)):
        runes.append([(x, 87), (x, 101)])
        runes.append([(x, 88), (x + 5, 91 + i % 3 * 3)] if i % 2 else [(x - 1, 94), (x + 5, 88)])
        if i % 3 == 0:
            runes.append([(x, 100), (x + 5, 96)])
    d.strokes(runes, 2.2, INK, 0.2)
    d.strokes([[(a[0] + 1.6, a[1] + 1), (b[0] + 1.6, b[1] + 1)] for a, b in runes[::2]], 0.9, light, 0.3)
    d.hatch(base, (84, 64, 122, 110), 70, 4.6, 8, 1.3, INK, 0.1, lambda x, y: 0.5)
    # The button itself.
    d.shape(ellipse(64, 66, 37, 12), BRASS_DARK)
    red, red_dark = rgb("7b2b2c"), rgb("561b1e")
    button = d.shape([(32, 63), (33, 46), (46, 33), (64, 29), (82, 33), (95, 46), (96, 63), (82, 71), (64, 73), (46, 71)], red)
    d.tone(button, [(72, 28), (98, 40), (100, 66), (76, 76), (58, 74), (80, 62), (84, 46)], red_dark)
    d.tone(button, [(42, 46), (50, 38), (62, 35), (56, 41), (47, 50), (43, 56)], rgb("a8504c"))
    d.hatch(button, (66, 30, 98, 74), 58, 4.2, 9, 1.4, INK, 0.2, lambda x, y: min(1, (x - 62) / 28))
    # Zs drifting off.
    for x, y, r in ((86, 21, 6), (101, 10, 4.4)):
        for width, color in ((5.4, INK), (2.0, BONE)):
            d.stroke(corners([(x - r, y - r), (x + r, y - r), (x - r, y + r), (x + r, y + r)]), width, color, wobble=0.1)
    return d


@drawing("items/item_espresso.png")
def item_espresso():
    d = Drawing(128, 128, 12, 4.0, 0.5)
    cup, dark, light = rgb("8f8474"), rgb("665d51"), rgb("b0a591")
    saucer = d.shape(ellipse(60, 104, 52, 13), cup)
    d.tone(saucer, [(30, 112), (60, 108), (114, 100), (112, 118), (60, 124), (20, 118)], dark)
    d.stroke(ellipse(60, 101, 32, 6), 1.8, INK, closed=True)
    d.stroke([(94, 62), (112, 58), (116, 74), (104, 88), (88, 90)], 10.5, INK)
    d.stroke([(94, 62), (111, 59), (114, 74), (103, 86), (88, 89)], 4.4, dark)
    bowl = d.shape([(20, 54, 0), (100, 54, 0), (97, 76), (86, 95), (76, 101, 0), (44, 101, 0), (34, 95), (23, 76)], cup)
    d.tone(bowl, [(74, 52), (104, 52), (100, 80), (84, 104), (58, 104), (74, 88), (80, 70)], dark)
    d.tone(bowl, [(28, 64), (36, 66), (38, 80), (46, 94), (38, 92), (29, 78)], light)
    d.hatch(bowl, (56, 60, 100, 102), 28, 4.6, 9, 1.4, INK, 0.12, lambda x, y: min(1, (x - 54) / 34))
    rim = d.shape(ellipse(60, 54, 40, 11), light)
    coffee = d.shape(ellipse(60, 55.5, 34, 7.6), rgb("24150f"), 2.6, clip=rim)
    d.tone(coffee, [(34, 56), (48, 51), (66, 51), (52, 56)], rgb("5b3823"))
    # Steam in pen strokes.
    for x, s in ((44, 1), (62, 1.2), (79, 0.9)):
        d.stroke([(x, 42), (x - 6 * s, 34), (x + 5 * s, 24), (x - 3 * s, 14), (x + 2 * s, 7)], 3.4, INK, 0.5)
        d.stroke([(x, 41), (x - 6 * s, 34), (x + 5 * s, 24), (x - 3 * s, 14), (x + 2 * s, 8)], 1.3, light, 0.5)
    # A chip in the rim.
    d.strokes([[(30, 60), (34, 67), (31, 73)]], 1.8, INK, (0, 0.6))
    return d


# ---- hats: 96x80, facing left, resting on the skull along a line that falls to the right ------------------------------------


def on_head(x, y):
    """Hat space to picture space: x -40..40 along the brim, y upward, turned with the Shade's skull."""
    a = math.radians(10)
    return 48 + x * math.cos(a) + y * math.sin(a), 65 + x * math.sin(a) - y * math.cos(a)


def hat(points):
    return [(*on_head(p[0], p[1]), 0) if len(p) > 2 else on_head(*p) for p in points]


@drawing("hats/hat_crown.png")
def hat_crown():
    d = Drawing(96, 80, 13, 2.4, 0.3)
    # The far side first.
    d.shape(hat([(-22, 8, 0), (-14, 21, 0), (-6, 10, 0), (3, 24, 0), (11, 10, 0), (20, 20, 0), (26, 7, 0)]), rgb("a86508"), 1.8)
    band = [(-29, 3, 0), (-15, -1), (0, -2.5), (15, -1), (29, 3, 0)]
    crown = d.shape(hat(band + [(34, 27, 0), (19, 12, 0), (12, 33, 0), (1, 12, 0), (-13, 35, 0), (-17, 13, 0), (-34, 28, 0)]), CROWN)
    d.tone(crown, hat([(-4, -4, 0), (0, 13, 0), (12, 33, 0), (19, 12, 0), (34, 27, 0), (30, 0, 0)]), CROWN_LIGHT)
    d.tone(crown, hat([(-10, 14), (-14, 30), (-16, 16), (-19, 5), (-14, 4)]), CROWN_LIGHT)
    d.stroke(hat([(-30, 8), (-15, 4), (0, 2.5), (15, 4), (30, 8)]), 1.4, INK)
    d.hatch(crown, (54, 40, 90, 80), 12, 2.8, 4.5, 0.9, INK, 0, lambda x, y: 0.55 if x > 66 else 0.1)
    for x, y in ((-34, 29), (-13, 36), (12, 34), (34, 28)):
        knob = d.shape(ellipse(*on_head(x, y), 3.4, 3.4), CROWN, 2.0)
        d.tone(knob, ellipse(on_head(x, y)[0] + 1.4, on_head(x, y)[1] - 0.6, 1.7, 2.2), CROWN_LIGHT)
    return d


@drawing("hats/hat_helmet.png")
def hat_helmet():
    d = Drawing(96, 80, 14, 2.4, 0.35)
    dome = d.shape(hat([(-28, 3, 0), (-27, 16), (-17, 28), (0, 33), (17, 28), (27, 15), (29, 3, 0), (0, -3)]), IRON)
    d.tone(dome, hat([(6, 34), (20, 28), (31, 10), (30, 0), (10, -2), (18, 12)]), IRON_DARK)
    d.tone(dome, hat([(-22, 16), (-13, 26), (-4, 29), (-10, 21), (-17, 12)]), IRON_LIGHT)
    d.stroke(hat([(-1, 33), (3, 20), (2, 2)]), 1.6, INK)
    d.hatch(dome, (52, 30, 84, 76), 66, 2.9, 5.5, 0.9, INK, 0.15, lambda x, y: min(0.95, (x - 46) / 26))
    d.dots(dome, (24, 34, 78, 74), 16, 1.6)
    brim = d.shape(hat([(-37, -2), (-20, 0), (0, -1.5), (20, 0), (38, -2), (36, 5), (18, 7), (0, 5), (-18, 7), (-36, 4)]), IRON)
    d.tone(brim, hat([(-2, -4), (40, -4), (38, 8), (6, 6)]), IRON_DARK)
    for x in (-26, -9, 10, 27):
        d.shape(ellipse(*on_head(x, 3), 1.3, 1.3), IRON_LIGHT, 0.9)
    # A candle stub in a tin clip.
    d.shape(hat([(-25, 9, 0), (-11, 11, 0), (-11, 15, 0), (-25, 13, 0)]), BRASS, 1.8)
    candle = d.shape(hat([(-23, 13, 0), (-23.5, 27), (-20, 29), (-16, 27.5), (-13.5, 28, 0), (-13, 15, 0)]), rgb("b9a988"), 2.0)
    d.tone(candle, hat([(-17, 12), (-17, 30), (-11, 30), (-11, 12)]), rgb("8a7b62"))
    d.strokes([hat([(-21, 28), (-21, 20)]), hat([(-16, 27), (-16.5, 22)])], 1.0, INK, 0.4, candle)
    d.stroke(hat([(-18.5, 28), (-18.5, 32)]), 1.3, INK, wobble=0)
    flame = d.shape(hat([(-18.5, 30.5), (-21.5, 34), (-18.8, 42, 0), (-15.6, 34.5)]), CROWN, 1.6)
    d.tone(flame, hat([(-18.5, 31), (-20, 34), (-18.6, 38), (-17, 34)]), rgb("fbe08a"))
    return d


@drawing("hats/hat_mushroom.png")
def hat_mushroom():
    d = Drawing(96, 80, 15, 2.4, 0.4)
    # Gills underneath.
    under = d.shape(hat([(-40, 5), (-22, 10), (0, 11), (22, 10), (41, 4), (30, -4), (24, 2), (0, 4), (-23, 2), (-31, -4)]), rgb("a99a86"))
    d.strokes([hat([(x, 10), (x * 0.86, 0)]) for x in range(-36, 38, 5)], 1.1, INK, 0.1, under)
    cap = d.shape(hat([(-41, 4), (-37, 14), (-24, 25), (-11, 36), (3, 41), (15, 34), (26, 23), (38, 14), (42, 3), (24, 8), (0, 10), (-24, 8)]), CAP)
    d.tone(cap, hat([(6, 42), (18, 34), (40, 16), (45, 0), (20, 6), (0, 9), (18, 18)]), CAP_DARK)
    d.tone(cap, hat([(-32, 14), (-20, 25), (-8, 35), (-2, 36), (-10, 26), (-22, 15)]), CAP_LIGHT)
    for x, y, rx, ry in ((-17, 17, 4.6, 2.8), (2, 27, 5.0, 3.4), (-3, 14.5, 2.6, 1.7), (20, 16, 4.0, 2.6), (32, 9, 2.4, 1.5)):
        spot = d.shape(ellipse(*on_head(x, y), rx, ry, 10), rgb("a690ba"), 1.4)
        d.tone(spot, ellipse(on_head(x, y)[0] + 1.5, on_head(x, y)[1] + 1.2, rx, ry), rgb("8a72a2"))
    d.hatch(cap, (46, 22, 94, 76), 58, 3.0, 6, 0.95, INK, 0.2, lambda x, y: min(0.85, (x - 46) / 36))
    return d


def miffy(front):
    d = Drawing(96, 80, 16, 2.4, 0.3)
    wool, dark, light = rgb("cdbda2"), rgb("a08f7c"), rgb("e2d5bb")
    # Plain round ears, close together and straight up.
    for x, lean in ((8.5, 2), (-8.5, -2)):
        ear = d.shape(hat([(x - 5.5, 22), (x - 7.5 + lean * 0.5, 43), (x - 4 + lean, 55), (x + 3 + lean, 56), (x + 7.5 + lean * 0.7, 43), (x + 5.5, 22)]), wool)
        d.tone(ear, hat([(x + 2, 20), (x + 3.5 + lean * 0.6, 43), (x + lean + 2, 57), (x + 12 + lean, 46), (x + 10, 20)]), dark)
        d.hatch(ear, (20, 4, 80, 57), 80, 3.4, 4, 0.8, INK, 0, lambda px, py: 0.18)
    dome = d.shape(hat([(-28, 4, 0), (-28, 17), (-17, 29), (0, 33), (17, 29), (28, 16), (29, 4, 0), (0, 1)]), wool)
    d.tone(dome, hat([(12, 34), (26, 26), (33, 8), (26, 0), (17, 2), (21, 16)]), dark)
    d.tone(dome, hat([(-24, 17), (-14, 27), (-2, 30), (-9, 25), (-19, 13)]), light)
    d.hatch(dome, (66, 30, 86, 74), 62, 3.2, 5, 0.9, INK, 0.1, lambda px, py: 0.6)
    band = d.shape(hat([(-30, -3), (0, -6), (31, -3), (31, 4), (0, 2), (-30, 4)]), light)
    d.tone(band, hat([(8, -8), (34, -5), (33, 6), (12, 3)]), wool)
    d.strokes([hat([(x, 4), (x, -5)]) for x in range(-26, 30, 5)], 1.1, INK, 0.1, band)
    if front:
        # Her face is two dots and a cross. Nothing else belongs on it.
        for x in (-18, 5):
            d.shape(ellipse(*on_head(x, 17.5), 2.5, 3.1), INK, 0)
        d.strokes([hat([(-10.7, 14), (-2.3, 7.6)]), hat([(-10.7, 7.6), (-2.3, 14)])], 2.3, INK, 0)
    return d


DRAWINGS["hats/hat_miffy.png"] = lambda: miffy(True)
DRAWINGS["hats/hat_miffy_back.png"] = lambda: miffy(False)


@drawing("hats/hat_tophat.png")
def hat_tophat():
    d = Drawing(96, 80, 17, 2.4, 0.4)
    felt, light = rgb("222023"), rgb("454148")
    tube = d.shape(hat([(-21, 4, 0), (-20, 20), (-24, 42, 0), (0, 45), (25, 41, 0), (20, 20), (22, 4, 0), (0, 0)]), felt)
    d.tone(tube, hat([(-17, 6), (-15, 22), (-19, 40), (-9, 41), (-7, 22), (-9, 5)]), light)
    d.hatch(tube, (22, 14, 82, 68), 80, 2.6, 8, 0.9, INK, 0.05, lambda x, y: 0.7)
    d.hatch(tube, (28, 14, 48, 66), 80, 3.2, 7, 0.8, rgb("6a656d"), 0.05, lambda x, y: 0.4)
    ribbon = d.shape(hat([(-21, 3), (0, 0), (22, 3), (21, 11), (0, 9), (-20.5, 11)]), CLOTH, 2.0)
    d.tone(ribbon, hat([(4, -2), (24, 0), (23, 13), (8, 11)]), CLOTH_DARK)
    brim = d.shape(hat([(-38, 1), (-30, 5), (-20, 3), (0, 0), (20, 3), (31, 5), (39, 1), (26, -4), (0, -6), (-26, -4)]), felt)
    d.tone(brim, hat([(-35, 1), (-20, 1), (0, -2), (6, -4), (-20, -2)]), light)
    # Moths have been at it.
    d.shape(ellipse(*on_head(10, 29), 2.4, 1.8, 30), INK, 0)
    d.shape(ellipse(*on_head(14, 22), 1.3, 1.1), INK, 0)
    return d


def hat_spider(blind):
    d = Drawing(96, 80, 18, 1.8, 0.25)
    # Lighter than her sisters: she sits on a head as black as herself.
    side_spider(d, 47, 66, 1.22, blind, rgb("302c2e"), rgb("524c50"))
    return d


DRAWINGS["hats/hat_spider.png"] = lambda: hat_spider(False)
DRAWINGS["hats/hat_spider_back.png"] = lambda: hat_spider(True)


def flower(d, x, y, r, turn=0.0, line=1.6):
    for i in range(7):
        a = turn + 2 * math.pi * i / 7
        cx, cy = x + math.cos(a) * r * 0.62, y + math.sin(a) * r * 0.62
        petal = d.shape(ellipse(cx, cy, r * 0.46, r * 0.27, math.degrees(a), 8), PETAL, line)
        d.tone(petal, ellipse(x + math.cos(a) * r * 0.3, y + math.sin(a) * r * 0.3, r * 0.3, r * 0.2, math.degrees(a)), PETAL_DARK)
    d.shape(ellipse(x, y, r * 0.26, r * 0.26), rgb("6d6b6b"), line)


@drawing("hats/hat_flower.png")
def hat_flower():
    d = Drawing(96, 80, 19, 2.0, 0.35)
    # A ring of moss and roots.
    wreath = d.shape(hat([(-33, 1), (-24, 7), (-10, 7), (0, 6), (12, 7), (24, 7), (34, 0), (31, -5), (18, 0), (0, -2), (-18, 0), (-30, -5)]), MOSS)
    d.tone(wreath, hat([(-30, -6), (0, -3), (32, -7), (34, 0), (0, 2), (-32, 0)]), MOSS_DARK)
    d.hatch(wreath, (12, 50, 86, 78), 60, 2.4, 4.5, 0.9, INK, 0.2, lambda x, y: 0.5)
    d.hatch(wreath, (12, 48, 86, 74), 70, 2.6, 4, 0.8, MOSS_LIGHT, 0.2, lambda x, y: 0.5)
    tufts = []
    for x in range(-30, 33, 4):
        y = 4 - abs(x) * 0.12
        tufts.append(hat([(x, y - 5), (x + d.random.uniform(-2, 2), y - 10 - d.random.uniform(0, 3))]))
        tufts.append(hat([(x, y - 6), (x + d.random.uniform(-3, 3), y - 2 - d.random.uniform(0, 3))]))
    d.strokes(tufts, 1.6, MOSS_DARK, (0, 0.8))
    for x, y, r, turn in ((-25, 7, 8, 0.4), (24, 7, 8.4, 0.9), (13, 11, 6, 0.1), (-12, 11, 6.4, 0.7), (0, 14, 11.5, 0.2)):
        flower(d, *on_head(x, y), r, turn)
    return d


@drawing("hats/hat_nightcap.png")
def hat_nightcap():
    d = Drawing(96, 80, 20, 2.4, 0.45)
    cloth, stripe = rgb("545a68"), rgb("8f8878")
    cap = d.shape(hat([(-27, 4, 0), (-24, 20), (-11, 33), (6, 38), (22, 34), (34, 24), (42, 13), (41, 3, 0), (35, 4, 0), (32, 9), (28, 10), (27, 4, 0), (0, 0)]), cloth)
    for band in ([(-27, 12), (0, 9), (28, 12), (27, 17), (0, 15), (-26, 17)], [(-23, 24), (-4, 21), (16, 23), (28, 17), (31, 22), (16, 29), (-4, 27), (-19, 29)],
                 [(10, 40), (8, 34), (22, 29), (33, 17), (39, 18), (27, 36)], [(30, 10), (42, 12), (43, 6), (31, 5)]):
        d.tone(cap, hat(band), stripe)
    d.tone(cap, hat([(14, 40), (30, 30), (45, 6), (38, -8), (32, 8), (24, 20), (18, 8), (10, 0), (28, -2), (28, 12), (14, 30)]), INK, 0.28)
    d.strokes([hat([(28, 11), (23, 20), (12, 26)]), hat([(-14, 28), (-6, 24), (2, 26)]), hat([(30, 12), (26, 24), (18, 32)])], 1.6, INK, 0.5, cap)
    d.hatch(cap, (50, 26, 94, 76), 60, 3.2, 6, 0.95, INK, 0.2, lambda x, y: 0.6)
    band = d.shape(hat([(-31, -2), (-16, -3), (0, -5), (16, -3), (30, -2), (31, 6), (16, 5), (0, 3.5), (-16, 5), (-31, 6)]), rgb("a39a87"))
    d.tone(band, hat([(4, -7), (34, -4), (33, 8), (8, 5)]), rgb("7c7466"))
    d.hatch(band, (14, 52, 82, 80), 88, 3.0, 4, 1.0, INK, 0.2, lambda x, y: 0.6)
    # Tassel.
    x, y = on_head(38, 2)
    d.shape(ellipse(x, y, 3.6, 3.4), rgb("a39a87"), 1.8)
    d.strokes([[(x + k * 0.7, y + 2), (x + k * 1.4, y + 7.5)] for k in (-2, -1, 0, 1, 2)], 2.4, INK, (0, 0.4))
    d.strokes([[(x + k * 0.7, y + 2), (x + k * 1.4, y + 6.5)] for k in (-2, -1, 0, 1, 2)], 1.0, rgb("a39a87"), (0, 0.3))
    return d


# ---- companions ---------------------------------------------------------------------------------------------------------------


@drawing("pets/pet_rock.png")
def pet_rock():
    d = Drawing(64, 64, 23, 2.1, 0.4)
    stone, dark, light = rgb("5d5654"), rgb("3f3a39"), rgb("7a7270")
    rock = d.shape([(8, 62, 0), (6, 50), (12, 38, 0), (22, 30), (36, 28, 0), (48, 34), (55, 45, 0), (59, 54), (56, 62, 0), (32, 63)], stone, 2.3)
    d.tone(rock, corners([(38, 27), (50, 34), (62, 56), (58, 65), (34, 65), (46, 56), (42, 42)]), dark)
    d.tone(rock, corners([(13, 39), (23, 31), (34, 30), (28, 35), (17, 41)]), light)
    d.strokes([[(37, 29), (42, 42), (38, 48)], [(47, 57), (43, 51), (46, 46)]], 1.3, INK, (0, 0.5), rock)
    d.hatch(rock, (36, 30, 60, 63), 62, 2.9, 5.5, 0.9, INK, 0.15, lambda x, y: 0.75)
    d.hatch(rock, (8, 52, 40, 63), 70, 3.4, 4, 0.8, INK, 0.15, lambda x, y: 0.45)
    # Somebody has given it a face with a piece of chalk.
    chalk = rgb("cfc8bb")
    for x, y in ((17, 46), (28, 45)):
        d.stroke(ellipse(x, y, 3.6, 3.8), 1.2, chalk, closed=True, alpha=0.9)
        d.shape(ellipse(x - 0.9, y + 0.8, 1.0, 1.1), chalk, 0)
    d.stroke([(17, 55), (22, 56), (27, 54.5)], 1.2, chalk, 0.2, alpha=0.9)
    return d


@drawing("pets/pet_spider.png")
def pet_spider():
    d = Drawing(64, 64, 24, 1.7, 0.25)
    side_spider(d, 31, 61, 1.0)
    return d


# ---- ink drawings for parchment squares ----------------------------------------------------------------------------------------


def ink_sheet(seed):
    return Drawing(128, 128, seed, 5.6, 0.9)


def scribble(d, points, width=None, closed=False):
    """A line gone over twice, as on the game's own interaction squares."""
    d.stroke(points, width or d.line, closed=closed)
    d.stroke(points, (width or d.line) * 0.55, closed=closed, wobble=2.0, taper=0 if closed else 0.15)


def blob(d, points, fill=None):
    """An outline that hides what lies behind it. Returns the form."""
    mask = d._polygon(spline(points, True))
    d.image.paste((0, 0, 0, 0), (0, 0), mask)
    if fill is not None:
        d._paste(mask, fill)
    scribble(d, points, closed=True)
    return mask


@drawing("icons/ink_bundle.png")
def ink_bundle():
    d = ink_sheet(40)
    sack = blob(d, [(48, 48, 0), (80, 48, 0), (94, 64), (112, 88), (104, 112), (64, 119), (24, 112), (16, 88), (34, 64)])
    blob(d, [(50, 46, 0), (36, 24), (30, 14, 0), (48, 18), (60, 10, 0), (74, 17), (94, 11, 0), (92, 26), (78, 46, 0)])
    scribble(d, [(44, 48), (64, 53), (84, 47)], 7.5)
    d.strokes([[(56, 58), (46, 76), (42, 98)], [(68, 58), (70, 80), (66, 100)], [(78, 57), (90, 72), (96, 86)], [(54, 22), (58, 40)], [(78, 22), (70, 40)]], 3.4)
    d.hatch(sack, (68, 66, 114, 120), 60, 7, 15, 2.8, INK, 0.1, lambda x, y: min(1, (x - 60) / 36))
    return d


@drawing("icons/ink_coal.png")
def ink_coal():
    d = ink_sheet(41)
    # One big lump leaning on two small ones, each with a single face in the light.
    for pts, lit in ((corners([(76, 92), (84, 74), (104, 70), (122, 84), (118, 106), (96, 114), (80, 108)]), corners([(86, 82), (103, 75), (108, 88), (92, 95)])),
                     (corners([(12, 78), (20, 44), (46, 18), (78, 22), (98, 50), (92, 84), (62, 104), (28, 102)]), corners([(27, 56), (47, 27), (62, 46), (44, 72)])),
                     (corners([(6, 104), (14, 90), (30, 90), (38, 104), (30, 118), (12, 116)]), None)):
        blob(d, pts, INK)
        if lit:
            face = d._polygon(lit)
            d.image.paste((0, 0, 0, 0), (0, 0), face)
            x0, y0, x1, y1 = (v / d.image.width * 128 for v in face.getbbox())
            d.hatch(face, (x0, y0, x1, y1), 58, 5.5, 10, 2.4)
    clear = d._blank()
    pen = ImageDraw.Draw(clear)
    for line in ([(68, 50), (84, 48)], [(68, 52), (64, 74), (74, 90)], [(48, 80), (60, 77)]):
        d._trace(pen, d._path(line, False, 0.6), 3.4, 0.35)
    d.image.paste((0, 0, 0, 0), (0, 0), clear)
    d.strokes([[(40, 119), (76, 121), (120, 117)]], 3.2, INK, 0.3)
    return d


@drawing("icons/ink_moss.png")
def ink_moss():
    d = ink_sheet(42)
    mound = blob(d, [(8, 104, 0), (18, 84), (30, 78), (38, 64), (54, 64), (66, 54), (82, 62), (94, 72), (106, 80), (120, 104, 0), (64, 109)])
    d.hatch(mound, (8, 52, 122, 110), 74, 8, 12, 3.0, INK, 0.25, lambda x, y: 0.35 + x / 180)
    tufts = []
    for x, y in ((16, 86), (28, 76), (37, 66), (48, 62), (58, 57), (70, 55), (82, 61), (93, 70), (104, 78), (113, 90)):
        tufts.append([(x, y + 4), (x + (x - 64) * 0.08, y - 12)])
        tufts.append([(x + 5, y + 5), (x + 6 + (x - 64) * 0.10, y - 6)])
    d.strokes(tufts, 4.0, INK, (0, 0.7))
    # Spore stalks.
    for x, y, top in ((44, 62, 32), (67, 54, 18), (88, 64, 36)):
        d.stroke([(x, y), (x + 2, (y + top) / 2), (x - 1, top)], 3.6)
        d.shape(ellipse(x - 1, top - 4, 6, 5), INK, 0)
    d.strokes([[(2, 110), (40, 112), (70, 110)], [(84, 112), (126, 109)]], 3.2, INK, 0.3)
    return d


@drawing("icons/ink_wood.png")
def ink_wood():
    d = ink_sheet(43)
    for dx, dy in ((14, -34), (0, 0)):
        log = blob(d, [(14 + dx, 90 + dy, 0), (88 + dx, 58 + dy, 0), (100 + dx, 66 + dy), (102 + dx, 78 + dy), (96 + dx, 86 + dy, 0), (28 + dx, 118 + dy, 0), (16 + dx, 110 + dy)])
        d.hatch(log, (20 + dx, 60 + dy, 104 + dx, 120 + dy), -23, 6.5, 20, 3.0, INK, 0.05, lambda x, y: 0.45)
        scribble(d, ellipse(22 + dx, 103 + dy, 10, 14, -20), closed=True)
        d.stroke(ellipse(22 + dx, 103 + dy, 4, 6, -20), 3.0, closed=True)
    d.stroke([(66, 34), (62, 18), (70, 10)], 5.0, INK, (0, 0.4))
    return d


@drawing("icons/ink_flint.png")
def ink_flint():
    d = ink_sheet(44)
    for pts, fold in (([(8, 88), (22, 62), (48, 56), (66, 76), (56, 104), (26, 110)], [[(22, 62), (36, 80), (26, 110)], [(36, 80), (66, 76)]]),
                      ([(66, 58), (76, 34), (100, 26), (120, 44), (114, 74), (86, 80)], [[(76, 34), (92, 52), (86, 80)], [(92, 52), (120, 44)]])):
        stone = blob(d, corners(pts))
        d.strokes(fold, 3.8)
        cx = sum(q[0] for q in pts) / 6
        d.hatch(stone, (cx - 6, 20, cx + 34, 114), 62, 6, 13, 2.8, INK, 0.1, lambda x, y: 0.8)
    d.strokes([[(58, 46), (52, 28)], [(48, 50), (34, 36)], [(66, 44), (68, 20)], [(42, 24), (38, 14)], [(56, 16), (55, 8)], [(28, 48), (18, 44)]], 5.0, INK, 0.5)
    return d


@drawing("icons/ink_crystal.png")
def ink_crystal():
    d = ink_sheet(45)
    for pts, ridge in (([(20, 112), (10, 70), (22, 50), (38, 66), (44, 112)], [[(22, 50), (28, 76), (30, 112)]]),
                       ([(88, 112), (92, 76), (108, 58), (120, 74), (112, 112)], [[(108, 58), (104, 82), (100, 112)]]),
                       ([(40, 116), (36, 40), (60, 8), (88, 36), (90, 116)], [[(60, 8), (58, 46), (62, 116)], [(36, 40), (58, 46), (88, 36)]])):
        gem = blob(d, corners(pts))
        d.strokes(ridge, 3.8, INK, 0.1)
        right = ridge[0][1][0]
        d.hatch(gem, (right, 36, right + 34, 118), 66, 6.5, 14, 3.0, INK, 0, lambda x, y: 0.85)
    d.strokes([[(8, 118), (60, 121), (122, 117)]], 4.0, INK, 0.2)
    d.strokes([[(18, 32), (28, 38)], [(26, 14), (34, 24)], [(104, 38), (112, 30)], [(94, 22), (98, 10)]], 4.2, INK, 0.5)
    return d


@drawing("icons/ink_key.png")
def ink_key():
    d = ink_sheet(46)
    scribble(d, [(56, 58), (82, 84), (112, 114)], 10)
    d.stroke([(94, 97), (107, 84)], 9)
    d.stroke([(105, 109), (119, 96)], 9)
    d.stroke([(107, 84), (112, 89)], 7)
    ring = blob(d, [(14, 38), (22, 18), (42, 11), (60, 20), (68, 40), (58, 58), (38, 64), (20, 56)])
    hole = [(30, 38), (35, 29), (43, 27), (50, 33), (51, 42), (43, 48), (34, 46)]
    d.hatch(ring, (10, 8, 70, 66), 58, 6, 12, 3.2, INK, 0.1, lambda x, y: 0.4 + (x - 10) / 80)
    blob(d, hole)
    d.strokes([[(62, 60), (84, 82), (102, 100)]], 2.0, rgb("9b7868"), 0.3)
    return d


@drawing("icons/ink_map.png")
def ink_map():
    d = ink_sheet(47)
    folds = [corners([(8, 30), (44, 16), (46, 98), (12, 112)]), corners([(44, 16), (82, 30), (84, 112), (46, 98)]), corners([(82, 30), (118, 14), (120, 96), (84, 112)])]
    for index, fold in enumerate(folds):
        page = blob(d, fold)
        if index == 1:
            d.hatch(page, (44, 16, 86, 112), 70, 7, 16, 2.4, INK, 0, lambda x, y: 0.55 if x > 66 else 0.1)
    # Tunnels, a chamber, and the spot.
    d.strokes([[(16, 92), (24, 74), (36, 80), (44, 66)], [(48, 66), (58, 52), (66, 60), (80, 54)], [(24, 74), (22, 54), (34, 44)], [(86, 56), (94, 70), (108, 66)]], 4.2, INK, 0)
    d.stroke(ellipse(34, 40, 6, 5), 3.6, closed=True)
    d.strokes([[(95, 36), (111, 52)], [(111, 33), (96, 54)]], 6.4, INK, 0.2)
    d.strokes([[(92, 86), (108, 80)], [(94, 94), (106, 90)]], 3.0, INK, 0.3)
    return d


@drawing("icons/ink_places.png")
def ink_places():
    d = ink_sheet(50)
    # A crooked signpost between two paths.
    blob(d, corners([(58, 18), (70, 16), (72, 116), (58, 117)]))
    left = blob(d, corners([(98, 26), (100, 48), (30, 52), (12, 40), (28, 26)]))
    right = blob(d, corners([(34, 62), (98, 58), (116, 70), (100, 84), (36, 84)]))
    d.hatch(left, (28, 26, 100, 52), 70, 7, 12, 2.6, INK, 0.1, lambda x, y: 0.6 if x > 74 else 0.1)
    d.hatch(right, (34, 58, 116, 84), 70, 7, 12, 2.6, INK, 0.1, lambda x, y: 0.6 if x < 56 else 0.1)
    d.strokes([[(36, 39), (66, 37)], [(64, 71), (94, 70)]], 4.2, INK, 0.2)
    d.strokes([[(26, 118), (44, 113), (62, 118)], [(68, 118), (88, 112), (106, 118)]], 5.0, INK, 0.3)
    return d


@drawing("icons/ink_recall.png")
def ink_recall():
    d = ink_sheet(48)
    # The Shade's eyes, shut, and the place it is thinking of.
    cloud = blob(d, [(30, 58), (16, 46), (20, 26), (38, 20), (52, 8), (74, 10), (86, 20), (106, 22), (114, 40), (102, 56), (84, 60), (56, 63)])
    blob(d, corners([(48, 56), (48, 36), (64, 20), (80, 36), (80, 56)]))
    d.shape(corners([(56, 56), (56, 40), (64, 32), (72, 40), (72, 56)]), INK, 0)
    d.hatch(cloud, (84, 24, 114, 60), 60, 6.5, 10, 2.6, INK, 0.1, lambda x, y: 0.7)
    d.shape(ellipse(66, 74, 5, 4), None)
    d.shape(ellipse(60, 85, 3, 2.6), INK, 1)
    head = blob(d, [(30, 124, 0), (26, 108), (38, 95), (60, 91), (82, 96), (93, 110), (90, 124, 0)], INK)
    clear = d._blank()
    pen = ImageDraw.Draw(clear)
    for line in ([(33, 111), (40, 116), (47, 112)], [(57, 112), (66, 117), (75, 112)]):
        d._trace(pen, d._path(line, False, 0.4), 4.2, 0.25)
    d.image.paste((0, 0, 0, 0), (0, 0), ImageChops.multiply(clear, head))
    d.strokes([[(90, 104), (102, 100)], [(93, 112), (106, 111)], [(92, 120), (104, 122)]], 3.4, INK, (0, 0.7))
    return d


def worlds(color):
    d = ink_sheet(49)
    knots = [(64, 66, 17), (24, 34, 11), (106, 36, 12), (28, 104, 12), (102, 102, 10)]
    threads = [((52, 56), (34, 42)), ((77, 56), (96, 44)), ((53, 79), (38, 95)), ((75, 78), (94, 94))]
    d.strokes([[a, ((a[0] + b[0]) / 2 + 2, (a[1] + b[1]) / 2 - 3), b] for a, b in threads], 4.2, color, 0)
    rim = [(35, 26), (64, 14), (95, 27)], [(113, 48), (120, 70), (110, 92)], [(92, 110), (66, 119), (42, 110)], [(18, 93), (8, 70), (16, 46)]
    d.strokes(list(rim), 3.4, color, 0.25)
    for x, y, r in knots:
        world = d.shape(ellipse(x, y, r, r * 0.96), None, 5.0, ink=color)
        d.hatch(world, (x - r * 0.1, y - r, x + r, y + r), 62, 5, r * 0.8, 2.6, color, 0.2)
    return d


DRAWINGS["icons/ink_worlds.png"] = lambda: worlds(INK)
DRAWINGS["icons/worlds_dim.png"] = lambda: worlds(rgb("745c4f"))


@drawing("icons/asterisk.png")
def asterisk():
    # The game's font has no asterisk. White, because the text around it gives it its color.
    d = Drawing(64, 64, seed=49)
    for angle in (90, 32, 148):
        x, y = math.cos(math.radians(angle)) * 25, math.sin(math.radians(angle)) * 25
        d.stroke([(32 - x, 32 - y), (32 + x * 0.1, 32 + y * 0.1), (32 + x, 32 + y)], 9.5, rgb("ffffff"), 0.25)
    return d


@drawing("icons/favor_whisper.png")
def favor_whisper():
    d = ink_sheet(50)
    # The spider lets herself down beside a listening ear.
    ear = blob(d, [(66, 112, 0), (60, 92), (50, 74), (50, 46), (68, 26), (92, 24), (110, 40), (112, 62), (102, 80), (94, 96), (88, 114), (76, 120)])
    d.stroke([(64, 68), (62, 50), (74, 38), (90, 38), (98, 52), (94, 66)], 4.4, INK, 0.15)
    d.stroke([(94, 66), (82, 64), (76, 72), (82, 82), (78, 94)], 4.4, INK, 0.2)
    d.hatch(ear, (84, 30, 114, 118), 62, 6.5, 12, 2.8, INK, 0.1, lambda x, y: 0.65)
    d.stroke([(24, 4), (24, 40)], 2.6)
    for side in (-1, 1):
        for knee, foot in (((12, -10), (17, 2)), ((14, -3), (19, 10)), ((13, 5), (17, 18)), ((8, 11), (10, 23))):
            d.stroke([(24 + side * 5, 50), (24 + side * knee[0], 50 + knee[1], 0), (24 + side * foot[0], 50 + foot[1])], 3.0, INK, (0, 0.5))
    d.shape(ellipse(24, 47, 9.5, 11), INK)
    d.shape(ellipse(24, 60, 6, 5), INK)
    d.strokes([[(38, 78), (44, 82)], [(34, 86), (40, 92)], [(26, 90), (30, 98)]], 4.0, INK, 0.4)
    return d


@drawing("icons/favor_hourglass.png")
def favor_hourglass():
    d = ink_sheet(51)
    a = math.radians(16)

    def p(x, y, *rest):
        return (64 + x * math.cos(a) - y * math.sin(a), 64 + x * math.sin(a) + y * math.cos(a), *rest)
    glass = blob(d, [p(-26, -42, 0), p(26, -42, 0), p(22, -18), p(5, 0, 0), p(22, 18), p(26, 42, 0), p(-26, 42, 0), p(-22, 18), p(-5, 0, 0), p(-22, -18)])
    for y in (-46, 46):
        blob(d, [p(-32, y - 5, 0), p(32, y - 5, 0), p(32, y + 5, 0), p(-32, y + 5, 0)])
    d.tone(glass, [p(-19, -20), p(18, -13), p(4, 2), p(-4, 2)], INK)
    d.tone(glass, [p(-24, 42), p(-10, 27), p(2, 20), p(13, 28), p(25, 42)], INK)
    d.stroke([p(0, 0), p(0, 24)], 2.6)
    d.hatch(glass, (40, 14, 110, 116), 74, 7, 12, 2.4, INK, 0, lambda x, y: 0.3)
    d.strokes([[(22, 108), (12, 100), (8, 88)], [(26, 96), (20, 90), (18, 82)]], 3.4, INK, 0.4)
    d.strokes([[(106, 20), (116, 28), (120, 40)], [(102, 32), (108, 38), (110, 46)]], 3.4, INK, 0.4)
    return d


@drawing("icons/favor_cup.png")
def favor_cup():
    d = ink_sheet(52)
    scribble(d, [(88, 70), (110, 66), (112, 84), (96, 98), (82, 98)])
    cup = blob(d, [(18, 60, 0), (92, 60, 0), (88, 84), (76, 108, 0), (34, 108, 0), (22, 84)])
    blob(d, ellipse(55, 60, 37, 9))
    d.shape(ellipse(55, 61, 28, 4.6), INK, 1)
    d.hatch(cup, (54, 68, 92, 110), 66, 6.5, 13, 3.0, INK, 0.1, lambda x, y: min(1, (x - 48) / 26))
    for x, k in ((40, 1), (58, 1.25), (76, 0.9)):
        d.stroke([(x, 46), (x - 7 * k, 36), (x + 6 * k, 24), (x - 4 * k, 12), (x + 2, 4)], 4.2, INK, 0.45)
    d.strokes([[(10, 116), (56, 120), (108, 114)], [(30, 122), (70, 125)]], 3.6, INK, 0.3)
    return d


@drawing("icons/favor_moss.png")
def favor_moss():
    d = ink_sheet(53)
    # Moss for coal.
    mound = blob(d, [(4, 62, 0), (14, 44), (26, 38), (36, 26), (50, 28), (60, 38), (70, 46), (78, 62, 0), (40, 67)])
    d.hatch(mound, (4, 24, 80, 66), 74, 7, 10, 2.8, INK, 0.25, lambda x, y: 0.6)
    d.strokes([[(x, y + 3), (x + (x - 40) * 0.12, y - 10)] for x, y in ((12, 46), (22, 38), (32, 29), (43, 26), (54, 32), (64, 41), (72, 50))], 4.0, INK, (0, 0.7))
    d.shape(corners([(70, 104), (76, 86), (92, 78), (112, 84), (122, 100), (114, 116), (86, 119)]), INK)
    d.strokes([[(80, 92), (92, 86), (98, 96)], [(100, 104), (112, 100)]], 3.0, rgb("9b7868"), 0.3)
    d.stroke([(84, 34), (102, 40), (106, 62)], 5.0, INK, (0.3, 0))
    d.strokes([[(96, 54), (106, 66)], [(116, 54), (106, 66)]], 5.0, INK, 0.1)
    d.stroke([(58, 110), (40, 104), (34, 84)], 5.0, INK, (0.3, 0))
    d.strokes([[(24, 92), (34, 80)], [(44, 91), (34, 80)]], 5.0, INK, 0.1)
    return d


# ---- books: 70x64 shelf pictures -------------------------------------------------------------------------------------------------


def book(number, cover, spine, tilt, wide, emblem):
    """A leaning book on a dark shelf, broad side to the left and spine to the right. The emblem hints at the story."""
    d = Drawing(70, 64, 60 + number, 1.7, 0.3)
    d.wobble = 0
    d.shape(corners([(1.2, 2), (68, 2), (68, 63), (1.2, 63)]), rgb("2b211e"), 0)
    d.shape(corners([(11, 9), (59, 9), (59, 56), (11, 56)]), rgb("382c28"), 0)
    ImageDraw.Draw(d.image).rectangle([int(v * SCALE) for v in (0.4, 1.4, 68.6, 63.4)], outline=(*INK, 255), width=int(1.7 * SCALE))
    d.wobble = 0.3
    a = math.radians(tilt)

    def p(x, y):
        x, y = x - wide / 2 - 4, y - 24
        return 34 + x * math.cos(a) - y * math.sin(a), 33 + x * math.sin(a) + y * math.cos(a)
    color, side = rgb(cover), rgb(spine)
    top = d.shape(corners([p(0, 0), p(9, -5), p(wide + 10, -2), p(wide, 5)]), PAPER)
    d.strokes([[p(2 + i * 2.2, -1 - i), p(wide + 1 + i * 2.2, 3.6 - i * 1.5)] for i in range(1, 4)], 0.55, INK, 0, top, 0.8)
    front = d.shape(corners([p(0, 0), p(wide, 5), p(wide, 49), p(0, 42)]), color)
    d.hatch(front, (4, 4, 66, 62), 58 + tilt, 2.5, 5, 0.6, INK, 0, lambda x, y: 0.6 if y > 42 or x < 22 else 0.12)
    back = d.shape(corners([p(wide, 5), p(wide + 10, -2), p(wide + 10, 42), p(wide, 49)]), side)
    d.tone(back, corners([p(wide + 6, -2), p(wide + 12, -4), p(wide + 12, 44), p(wide + 6, 48)]), mix(side, (0, 0, 0), 0.28))
    d.strokes([[p(wide, y + 5), p(wide + 10, y - 2)] for y in (6, 9, 32, 35)], 0.9, INK, 0)
    d.strokes([[p(wide + 3, 21), p(wide + 7, 18)], [p(wide + 3, 25), p(wide + 7, 22)]], 0.9, INK, 0.2)
    emblem(d, lambda x, y: p(wide / 2 + x, 23.5 + x * 0.14 + y), mix(color, (255, 236, 200), 0.55), front)
    return d


def emblem_heart(d, at, pale, front):
    d.shape([(*at(0, 8), 0), at(-7, 1), at(-6.4, -5), at(-3, -6), (*at(0, -2.5), 0), at(3, -6), at(6.4, -5), at(7, 1)], pale, 1.0)


def emblem_bucket(d, at, pale, front):
    d.stroke([at(-5, -3), at(0, -11), at(5, -3)], 1.0)
    d.shape(corners([at(-6, -3), at(6, -3), at(4.4, 8), at(-4.4, 8)]), pale, 1.0)
    d.strokes([[at(-5.4, 1), at(5.4, 1)], [at(0, -3), at(0, 8)]], 0.8, INK, 0)


def emblem_crown(d, at, pale, front):
    d.shape(corners([at(-7, 6), at(-8, -5), at(-3.4, 0), at(0, -8), at(3.4, 0), at(8, -5), at(7, 6)]), pale, 1.0)
    d.stroke([at(-7, 3), at(7, 3)], 0.8)


def emblem_mattock(d, at, pale, front):
    d.stroke([at(-1, 10), at(1, -7)], 2.9)
    d.stroke([at(-1, 9), at(1, -6)], 1.2, pale)
    d.stroke([at(-8, -2), at(-1, -8), at(8, -4)], 3.6, INK, 0.25)
    d.stroke([at(-7, -2.6), at(-1, -8), at(7, -4.6)], 1.5, pale, 0.25)


def emblem_spider(d, at, pale, front):
    d.stroke([at(0, -17), at(0, -4)], 0.8, pale)
    d.strokes([[at(0, 0), at(s * kx, ky), at(s * fx, fy)] for s in (-1, 1) for kx, ky, fx, fy in ((5, -6, 7.5, -1), (6, -2, 8.5, 5), (5, 3, 6.5, 9))], 1.1, INK, (0, 0.3))
    d.shape(ellipse(*at(0, -1), 3.6, 4.2), INK, 0.8)
    d.shape(ellipse(*at(0, 4), 2.4, 2.1), INK, 0.8)
    for x in (-1, 1):
        d.shape(ellipse(*at(x, 4.4), 0.75, 0.75), EYE, 0)


def emblem_flame(d, at, pale, front):
    d.shape([(*at(0, 9), 0), at(-6, 5), at(-5, -1), at(-2, -4), (*at(-1, -11), 0), at(4, -4), at(6, 2), at(5, 7)], rgb("c9a227"), 1.0)
    d.shape([(*at(0, 8), 0), at(-2.6, 5), (*at(0, -1), 0), at(2.8, 4)], rgb("efdc8c"), 0)


def emblem_nail(d, at, pale, front):
    d.stroke([at(-7, 8), at(7, -8)], 2.6, INK, (0.05, 0.3))
    d.stroke([at(-6, 7), at(6, -7)], 1.0, pale, (0, 0.3))
    d.stroke([at(-6, 2), at(-1, 7)], 1.6)
    d.stroke([at(7, 8), at(-5, -6)], 2.4)
    d.stroke([at(6.4, 7), at(-4.4, -5.4)], 1.0, pale)
    d.stroke([at(-9, -1), at(-6, -7), at(1, -8)], 2.0, INK, 0.3)


def emblem_corridor(d, at, pale, front):
    for k in (1.0, 0.66, 0.36):
        d.shape([(*at(-7 * k, 9 * k), 0), (*at(-7 * k, -4 * k), 0), at(0, -10 * k), (*at(7 * k, -4 * k), 0), (*at(7 * k, 9 * k), 0)],
                mix(pale, (0, 0, 0), 0.75 - k * 0.75 if k < 1 else 0), 0.9)


def emblem_horse(d, at, pale, front):
    d.shape([(*at(4, 9), 0), at(5, -1), at(3, -6), (*at(3, -11), 0), (*at(-0.5, -7), 0), at(-5, -1), at(-8, 3), at(-6, 6.5), at(-2, 4), (*at(-2, 9), 0)], rgb("a06a38"), 1.0)
    d.shape(ellipse(*at(-0.6, -2.4), 0.9, 0.9), INK, 0)
    d.stroke([at(3.6, -9), at(6, -2), at(5.4, 8)], 1.6, INK, 0.2)


def emblem_mushrooms(d, at, pale, front):
    for x, y, r, color in ((-3.6, -2, 5.2, "8567a6"), (4, 2.5, 4.2, "37805a")):
        d.stroke([at(x, y), at(x, 9)], 2.6)
        d.stroke([at(x, y), at(x, 8.4)], 1.0, pale)
        d.shape([(*at(x - r, y + 1), 0), at(x - r * 0.7, y - r * 0.9), at(x, y - r * 1.5), at(x + r * 0.7, y - r * 0.9), (*at(x + r, y + 1), 0)], rgb(color), 1.0)


for _index, _book in enumerate((
    ("6e3a3c", "7d4a48", -3, 24, emblem_heart), ("4e566e", "5e6680", 5, 22, emblem_bucket), ("5a2529", "6d3034", -4, 24, emblem_crown),
    ("6b5a4e", "7d6a5c", 3, 25, emblem_mattock), ("6f6b74", "827d88", -2, 23, emblem_spider), ("5c5b3a", "6e6c48", 6, 23, emblem_flame),
    ("3f5a68", "50707f", -5, 24, emblem_nail), ("4a3558", "5c446c", 2, 22, emblem_corridor), ("4a3a30", "5b493d", -4, 24, emblem_horse),
    ("2f4436", "3f5847", 4, 25, emblem_mushrooms),
), 1):
    DRAWINGS[f"books/book_cover_{_index:02d}.png"] = lambda i=_index, b=_book: book(i, *b)


# ---- running ---------------------------------------------------------------------------------------------------------------


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*", help="only draw pictures whose path contains one of these")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    for name, draw in DRAWINGS.items():
        if not args.names or any(part in name for part in args.names):
            draw().save(args.output / name)
            print(name)


if __name__ == "__main__":
    main()
