"""Packs a height grid and its river into sim/flight/map.bin, the map the game ships (Terrain.Load reads it).

    python tools/map/pack.py heights.npy river.npy

heights: 2048 x 2048 metres, row 0 the north edge, column 0 the west edge.
river: one row per point from source to lake: east km, north km (from the picture's middle, which is the corner between its
four middle samples), water level m, width m, rapids 0..1.
Needs numpy.
"""
import pathlib, struct, sys, zlib
import numpy as np

SIZE, UNIT = 2048, 8  # units per metre
h = np.load(sys.argv[1]).astype(np.float64)
river = np.load(sys.argv[2]).astype("<f4")
assert h.shape == (SIZE, SIZE) and river.shape[1] == 5
river[:, 0] -= 0.025  # the game measures from sample 1024, half a cell from the picture's middle
river[:, 1] += 0.025
# The game's rows go north, and its first sample is the map's middle.
grid = np.roll(h[(-np.arange(SIZE)) % SIZE], -SIZE // 2, axis=(0, 1))
q = np.rint(grid * UNIT).astype(np.int64)
assert abs(q).max() < 32768
# What each sample differs from the plane through its three neighbours: small numbers, which pack well.
p = np.pad(q, ((1, 0), (1, 0)))
d = (p[1:, 1:] - p[1:, :-1] - p[:-1, 1:] + p[:-1, :-1]).astype("<i2").tobytes()
planes = d[0::2] + d[1::2]
packer = zlib.compressobj(9, zlib.DEFLATED, -15)
body = packer.compress(struct.pack("<i", len(river)) + river.tobytes() + planes) + packer.flush()
out = pathlib.Path(__file__).resolve().parents[2] / "sim/flight/map.bin"
out.write_bytes(body)
print(out, len(body), "bytes")
