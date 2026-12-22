"""A small pen-and-ink drawing kit in the manner of The Longing: flat muted color, uneven black outlines, hatched shade.

Everything is drawn from points in final pixels on an enlarged canvas and scaled down once at the end.
"""
from __future__ import annotations

import math
import random
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

INK = (9, 7, 7)
SCALE = 8


def rgb(value: str) -> tuple[int, int, int]:
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t: float) -> tuple[int, int, int]:
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def spline(points, closed=False, step=0.6):
    """Catmull-Rom through the points. A point given as (x, y, 0) is a sharp corner."""
    n = len(points)
    if n < 3:
        (x0, y0), (x1, y1) = points[0][:2], points[-1][:2]
        count = max(2, int(math.hypot(x1 - x0, y1 - y0) / step))
        return [(x0 + (x1 - x0) * i / count, y0 + (y1 - y0) * i / count) for i in range(count + 1)]
    out = []
    for i in range(n if closed else n - 1):
        def at(k):
            return points[k % n] if closed else points[max(0, min(n - 1, k))]
        p0, p1, p2, p3 = at(i - 1), at(i), at(i + 1), at(i + 2)
        sharp1, sharp2 = len(p1) > 2, len(p2) > 2
        m1 = (0, 0) if sharp1 else ((p2[0] - p0[0]) / 2, (p2[1] - p0[1]) / 2)
        m2 = (0, 0) if sharp2 else ((p3[0] - p1[0]) / 2, (p3[1] - p1[1]) / 2)
        if sharp1:
            m1 = ((p2[0] - p1[0]) * (1 if sharp2 else 0.8), (p2[1] - p1[1]) * (1 if sharp2 else 0.8))
        if sharp2:
            m2 = ((p2[0] - p1[0]) * (1 if sharp1 else 0.8), (p2[1] - p1[1]) * (1 if sharp1 else 0.8))
        count = max(2, int(math.hypot(p2[0] - p1[0], p2[1] - p1[1]) / step))
        for k in range(count):
            t = k / count
            a, b = 2 * t ** 3 - 3 * t ** 2 + 1, t ** 3 - 2 * t ** 2 + t
            c, d = -2 * t ** 3 + 3 * t ** 2, t ** 3 - t ** 2
            out.append((a * p1[0] + b * m1[0] + c * p2[0] + d * m2[0], a * p1[1] + b * m1[1] + c * p2[1] + d * m2[1]))
    out.append(tuple(points[0 if closed else -1][:2]))
    return out


def corners(points):
    """Marks every point as a sharp corner."""
    return [(p[0], p[1], 0) for p in points]


def ellipse(cx, cy, rx, ry, angle=0.0, n=12):
    a = math.radians(angle)
    ring = [(rx * math.cos(2 * math.pi * i / n), ry * math.sin(2 * math.pi * i / n)) for i in range(n)]
    return [(cx + x * math.cos(a) - y * math.sin(a), cy + x * math.sin(a) + y * math.cos(a)) for x, y in ring]


class Drawing:
    def __init__(self, width, height, seed=1, line=2.0, wobble=0.35):
        self.size = (width, height)
        self.image = Image.new("RGBA", (width * SCALE, height * SCALE), (0, 0, 0, 0))
        self.random = random.Random(seed)
        self.line = line
        self.wobble = wobble

    # ---- basics -----------------------------------------------------------------------------------------------------

    def _wave(self, amount, period):
        """Smooth noise along a stroke."""
        phases = [(self.random.uniform(0, 6.28), self.random.uniform(0.6, 1.5) / period, w) for w in (0.55, 0.3, 0.15)]
        return lambda s: amount * sum(w * math.sin(p + 6.28 * f * s) for p, f, w in phases)

    def _path(self, points, closed, wobble):
        path = spline(points, closed)
        if not wobble:
            return path
        # Closed outlines fade the wobble out near the seam so both ends meet.
        period = 5 + self.line * 3
        dx, dy = self._wave(wobble, period), self._wave(wobble, period)
        total = len(path) - 1
        out = []
        for i, (x, y) in enumerate(path):
            edge = min(1.0, min(i, total - i) / 8) if closed else 1.0
            out.append((x + dx(i * 0.6) * edge, y + dy(i * 0.6) * edge))
        return out

    def _paste(self, mask, color, alpha=1.0):
        if alpha < 1:
            mask = mask.point(lambda v: int(v * alpha))
        layer = Image.new("RGBA", self.image.size, (*color, 255))
        layer.putalpha(mask)
        self.image.alpha_composite(layer)

    def _blank(self):
        return Image.new("L", self.image.size, 0)

    def _polygon(self, path):
        mask = self._blank()
        ImageDraw.Draw(mask).polygon([(x * SCALE, y * SCALE) for x, y, *_ in path], fill=255)
        return mask

    def _trace(self, draw, path, width, taper):
        """A pen stroke: discs along the path with uneven pressure."""
        press = self._wave(0.28, 8 + self.line * 4)
        total = max(1, len(path) - 1)
        previous = None
        for i, (x, y) in enumerate(path):
            w = width * (1 + press(i * 0.6))
            if taper:
                head, tail = (taper, taper) if isinstance(taper, (int, float)) else taper
                t = i / total
                if head:
                    w *= min(1.0, 0.15 + t / head)
                if tail:
                    w *= min(1.0, 0.15 + (1 - t) / tail)
            r = max(0.12, w / 2) * SCALE
            px, py = x * SCALE, y * SCALE
            draw.ellipse((px - r, py - r, px + r, py + r), fill=255)
            if previous:
                draw.line((*previous, px, py), fill=255, width=max(1, int(r * 2)))
            previous = (px, py)

    # ---- strokes and shapes ---------------------------------------------------------------------------------------------

    def stroke(self, points, width=None, color=INK, taper=0.0, closed=False, clip=None, alpha=1.0, wobble=None):
        mask = self._blank()
        path = self._path(points, closed, self.wobble if wobble is None else wobble)
        self._trace(ImageDraw.Draw(mask), path, width or self.line, taper)
        if clip is not None:
            mask = ImageChops.multiply(mask, clip)
        self._paste(mask, color, alpha)

    def strokes(self, lines, width=None, color=INK, taper=0.3, clip=None, alpha=1.0):
        """Many strokes in one pass."""
        mask = self._blank()
        draw = ImageDraw.Draw(mask)
        for points in lines:
            self._trace(draw, self._path(points, False, self.wobble * 0.6), width or self.line * 0.6, taper)
        if clip is not None:
            mask = ImageChops.multiply(mask, clip)
        self._paste(mask, color, alpha)

    def shape(self, points, fill=None, outline=None, closed=True, ink=INK, clip=None, alpha=1.0):
        """Fills and outlines a closed form. Returns its mask, so shade and hatching can stay inside. outline=0: none."""
        path = self._path(points, True, self.wobble)
        mask = self._polygon(path)
        if clip is not None:
            mask = ImageChops.multiply(mask, clip)
        if fill is not None:
            self._paste(mask, fill, alpha)
        width = self.line if outline is None else outline
        if width:
            edge = self._blank()
            self._trace(ImageDraw.Draw(edge), path, width, 0)
            if clip is not None:
                edge = ImageChops.multiply(edge, clip)
            self._paste(edge, ink)
        return mask

    def tone(self, mask, points, color, alpha=1.0):
        """A flat patch of shade or light inside a form."""
        self._paste(ImageChops.multiply(mask, self._polygon(self._path(points, True, self.wobble))), color, alpha)

    def hatch(self, mask, box, angle, gap, length, width=None, color=INK, curve=0.0, where=None, alpha=1.0, jitter=0.35):
        """Rows of short pen ticks inside a form. `where(x, y)` returns how likely a tick is drawn there."""
        x0, y0, x1, y1 = box
        a = math.radians(angle)
        dx, dy = math.cos(a), math.sin(a)
        lines = []
        reach = math.hypot(x1 - x0, y1 - y0) / 2
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        v = -reach
        while v < reach:
            u = -reach + self.random.uniform(0, length)
            while u < reach:
                x = cx + u * dx - v * dy + self.random.uniform(-1, 1) * gap * jitter
                y = cy + u * dy + v * dx + self.random.uniform(-1, 1) * gap * jitter
                size = length * self.random.uniform(0.6, 1.25)
                if x0 <= x <= x1 and y0 <= y <= y1 and self.random.random() < (where(x, y) if where else 1):
                    bend = curve * size
                    mid = (x + dx * size / 2 - dy * bend, y + dy * size / 2 + dx * bend)
                    lines.append([(x, y), mid, (x + dx * size, y + dy * size)])
                u += length * self.random.uniform(1.1, 1.7)
            v += gap
        self.strokes(lines, width or self.line * 0.45, color, 0.45, mask, alpha)

    def dots(self, mask, box, count, size, color=INK, where=None, alpha=1.0):
        x0, y0, x1, y1 = box
        spots = self._blank()
        draw = ImageDraw.Draw(spots)
        for _ in range(count):
            x, y = self.random.uniform(x0, x1), self.random.uniform(y0, y1)
            if where and self.random.random() > where(x, y):
                continue
            r = size * self.random.uniform(0.5, 1.1) / 2 * SCALE
            draw.ellipse((x * SCALE - r, y * SCALE - r * 0.8, x * SCALE + r, y * SCALE + r * 0.8), fill=255)
        self._paste(ImageChops.multiply(spots, mask) if mask is not None else spots, color, alpha)

    def fur(self, points, length, gap, color=INK, width=None, lean=0.0, closed=True, skip=None):
        """Short hairs standing away from an outline that runs clockwise."""
        path = spline(points, closed)
        lines = []
        distance = 0.0
        for (x0, y0), (x1, y1) in zip(path, path[1:]):
            distance += math.hypot(x1 - x0, y1 - y0)
            if distance < gap:
                continue
            distance = self.random.uniform(-0.3, 0.3) * gap
            size = math.hypot(x1 - x0, y1 - y0) or 1
            tx, ty = (x1 - x0) / size, (y1 - y0) / size
            nx, ny = ty, -tx
            if skip and skip(x0, y0):
                continue
            reach = length * self.random.uniform(0.6, 1.3)
            lines.append([(x0 - nx, y0 - ny), (x0 + nx * reach + tx * lean * reach, y0 + ny * reach + ty * lean * reach)])
        self.strokes(lines, width or self.line * 0.6, color, (0, 0.8))

    def plank(self, quad, fill, dark, grain=1.0, outline=None):
        """A board from four corners; the grain runs from the first edge (0-1) direction."""
        a, b, c, d = quad
        mask = self.shape(corners(quad), fill, outline)
        length = math.hypot(b[0] - a[0], b[1] - a[1])
        depth = math.hypot(d[0] - a[0], d[1] - a[1])

        def at(u, v):
            top = (a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u)
            low = (d[0] + (c[0] - d[0]) * u, d[1] + (c[1] - d[1]) * u)
            return top[0] + (low[0] - top[0]) * v, top[1] + (low[1] - top[1]) * v

        self.tone(mask, corners([at(0, 0.72), at(1, 0.72), at(1, 1), at(0, 1)]), dark)
        lines = []
        for _ in range(int(length * depth / 60 * grain)):
            u, v = self.random.uniform(0, 0.95), self.random.uniform(0.12, 0.9)
            size = self.random.uniform(8, 30) / max(length, 1)
            sway = self.random.uniform(-1.2, 1.2) / max(depth, 1)
            lines.append([at(u, v), at(min(1, u + size / 2), v + sway), at(min(1, u + size), v)])
        self.strokes(lines, self.line * 0.42, INK, 0.4, mask)
        return mask

    # ---- finishing -------------------------------------------------------------------------------------------------------

    def glow(self, cx, cy, radius, color, strength):
        """Soft light laid over the drawing."""
        size = int(radius * 2 * SCALE)
        fade = Image.radial_gradient("L").resize((size, size)).point(lambda v: int(max(0, 255 - v * 1.41) * strength))
        mask = self._blank()
        mask.paste(fade, (int((cx - radius) * SCALE), int((cy - radius) * SCALE)))
        self._paste(mask, color)

    def finish(self) -> Image.Image:
        return self.image.resize(self.size, Image.LANCZOS)

    def save(self, path: Path):
        path.parent.mkdir(parents=True, exist_ok=True)
        self.finish().save(path, optimize=True)
