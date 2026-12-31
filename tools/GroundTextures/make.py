#!/usr/bin/env python3
"""Makes the ground's five detail textures in game/textures/: python3 tools/GroundTextures/make.py [OUT]. Needs numpy, scipy, Pillow.

Each repeats without a seam. They are drawn as from the air: rock, tree tops, open ground and scree at the size a jet sees
them. Red and green are the slope (0.5 = flat; x right, y down the picture), blue the height, alpha a tone that varies from
one stone or tree to the next. Foam is laid out differently (see foam()). The shader picks the colours (game/flight/GroundShader.cs)."""
import os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

N = 1024
rng = np.random.default_rng(7)
Y, X = np.meshgrid(np.arange(N) / N, np.arange(N) / N, indexing="ij")


def noise(lo, hi, power=1.0, ax=1.0, ay=1.0):
    """Smooth noise with lo to hi waves across the picture, mean 0, spread 1. ax, ay stretch it: 4 is a quarter of the waves that way."""
    f = np.fft.fftfreq(N, 1 / N)
    r = np.hypot(f[None, :] * ax, f[:, None] * ay)
    a = np.where((r >= lo) & (r <= hi), 1 / np.maximum(r, 1) ** power, 0)
    h = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * a).real
    return h / h.std()


def cells(count, sx=1, sy=1, warp=0.0, k=2):
    """Distances to the nearest k of count scattered points, in mean spacings, and which point is nearest."""
    pts = rng.random((count, 2)) * [sx, sy]
    q = np.stack([(X + warp * noise(2, 40, 1.6)) % 1 * sx, (Y + warp * noise(2, 40, 1.6)) % 1 * sy], -1).reshape(-1, 2)
    q = np.minimum(q, np.nextafter([sx, sy], 0))
    d, i = cKDTree(pts, boxsize=[sx, sy]).query(q, k=k, workers=-1)
    return (d / np.sqrt(sx * sy / count)).reshape(N, N, k), i.reshape(N, N, k), pts


def unit(h, clip=0.5):
    lo, hi = np.percentile(h, [clip, 100 - clip])
    return np.clip((h - lo) / (hi - lo), 0, 1)


def save(name, height, steep, tone):
    h = height * steep  # in texels, so a slope of 1 is 45 degrees
    gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    l = np.sqrt(gx * gx + gy * gy + 1)
    im = np.stack([0.5 - 0.5 * gx / l, 0.5 - 0.5 * gy / l, unit(height), unit(tone)], -1)
    Image.fromarray((im * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"))


def rock():
    # Beds of different hardness, tilted and bent a little, cut by upright joints into blocks and buttresses.
    bend = 0.018 * noise(1, 5, 1.5) + 0.004 * noise(8, 60, 1.4)
    beds = np.zeros(N * 4)
    for at in rng.random(26): beds[int(at * N * 4):] += rng.normal(0, 1)
    beds -= np.linspace(0, beds[-1], N * 4)  # joins top to bottom
    beds = gaussian_filter(beds, 5, mode="wrap")
    layer = np.interp(((Y + bend) % 1) * N * 4, np.arange(N * 4), beds, period=N * 4)
    d, i, p = cells(170, sx=2.6, sy=1, warp=0.012)
    joint = np.clip((d[..., 1] - d[..., 0]) / 0.22, 0, 1) ** 0.6
    block = rng.normal(0, 1, len(p))[i[..., 0]]
    d2, i2, p2 = cells(1500, sx=1.7, sy=1, warp=0.008)
    joint2 = np.clip((d2[..., 1] - d2[..., 0]) / 0.25, 0, 1) ** 0.7
    block2 = rng.normal(0, 1, len(p2))[i2[..., 0]]
    ribs = 1 - np.abs(noise(3, 40, 1.3, ax=1, ay=4))
    rough = noise(20, 500, 1.15)
    h = 0.9 * unit(layer) + 0.55 * joint + 0.22 * block + 0.25 * joint2 + 0.13 * block2 + 0.3 * ribs + 0.1 * rough
    streak = noise(6, 200, 1.0, ax=1, ay=9)  # rain has run down it
    save("rock", h, 20, 0.9 * unit(layer) + 0.25 * block + 0.12 * block2 + 0.22 * streak + 0.08 * rough)


def crowns(count, shape, lean=0.0):
    """Tree tops: the highest of every tree near a texel."""
    pts = rng.random((count, 2))
    size = rng.uniform(0.75, 1.35, count)
    r = np.sqrt(1 / count)
    d, i = cKDTree(pts, boxsize=[1, 1]).query(np.stack([X, Y], -1).reshape(-1, 2), k=5, workers=-1)
    top = size[i] * np.clip(1 - (d / (r * 0.95 * size[i])) ** shape, 0, 1)
    best = top.argmax(1)
    pick = np.arange(N * N)
    return top[pick, best].reshape(N, N), i[pick, best].reshape(N, N), size


def forest():
    h, i, size = crowns(1500, 1.25)
    lumps = noise(60, 400, 0.8)
    clear = np.clip(unit(noise(2, 9, 1.2)) * 3.2, 0, 1)
    h = h * (0.55 + 0.45 * clear) + 0.07 * lumps * (h > 0.1)
    save("forest", gaussian_filter(h, 0.8, mode="wrap"), 13, rng.normal(0, 1, len(size))[i] + 0.7 * noise(2, 12, 1.2))


def open_ground():
    h, i, size = crowns(5200, 2)
    thick = np.clip(noise(2, 30, 1.0) - 0.75, 0, 1)
    shrub = h * np.where(rng.random(len(size))[i] < 0.75, 1, 0) * np.clip(thick * 2.2, 0, 1)
    tufts = noise(80, 500, 0.5)
    rolls = noise(3, 60, 1.4)
    save("open", 0.9 * shrub + 0.05 * tufts + 0.12 * rolls, 7, 0.9 * noise(2, 60, 1.1) + 0.35 * noise(60, 400, 0.6) - 2.2 * shrub)


def scree():
    h = np.zeros((N, N)); tone = np.zeros((N, N))
    for count, tall in ((90, 1.0), (700, 0.55), (5000, 0.3)):
        d, i, p = cells(count, warp=0.006)
        big = rng.random(len(p))[i[..., 0]] ** 2
        stone = np.clip((d[..., 1] - d[..., 0]) * 1.5, 0, 1) ** 0.6 * big * tall
        tone = np.where(stone > h, rng.normal(0, 1, len(p))[i[..., 0]], tone)
        h = np.maximum(h, stone)
    save("scree", h + 0.05 * noise(20, 400, 1), 14, tone + 0.8 * noise(2, 50, 1.2))


def foam():
    # White water, the current running down the picture. Red: broken crests, torn at every size. Green: strings and bubbles between them.
    torn = noise(3, 500, 1.0, ax=1, ay=1.0) + 0.7 * noise(5, 400, 0.9, ax=1, ay=3)
    d, _, _ = cells(2600, sx=1.5, sy=1, warp=0.03)
    d2, _, _ = cells(16000, sx=1.2, sy=1, warp=0.008)
    lace = np.exp(-(d[..., 1] - d[..., 0]) / 0.13) + 0.6 * np.exp(-(d2[..., 1] - d2[..., 0]) / 0.16)
    lace = lace * (0.7 + 0.5 * unit(noise(4, 60, 1.0))) + 0.25 * noise(40, 500, 0.6)
    crest = np.stack([unit(torn), unit(lace), np.zeros((N, N))], -1)
    Image.fromarray((crest * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(OUT, "foam.png"))


OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/textures")
os.makedirs(OUT, exist_ok=True)
for make in (rock, forest, open_ground, scree, foam): make()
