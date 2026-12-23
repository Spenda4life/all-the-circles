"""Turns the two jets' STL files into what the game loads, and into the mid-air hull that matches them.

    pip install numpy scipy trimesh networkx shapely manifold3d mapbox_earcut rtree
    python tools/JetModels/build.py "F16STLV2.stl" "F-18 - no gear.stl"

Writes game/models/f16.jet and f18f.jet (format: see write_jet; read by game/flight/JetMesh.cs) and
sim/flight/JetHullModels.cs. Everything is put in JetModel's axes on the way: metres, +X right, +Y up, nose toward -Z.
The STLs have no materials, so faces get a paint class here and colours in JetMesh.cs.
"""
import struct, sys
from pathlib import Path
import numpy as np, trimesh, manifold3d as mf
from shapely.geometry import MultiPoint, Polygon, box, Point
from shapely.ops import nearest_points

ROOT = Path(__file__).resolve().parents[2]
PAINT, DARK, RADOME, METAL, INLET, FIN, RUDDER, GLASS, FRAME, SEAT, DARKMETAL = range(11)


class Part:
    """A mesh that moves as one. name "" is the fixed airframe; the others turn about axis through pivot."""
    def __init__(self, name, tris, cls, pivot=(0, 0, 0), axis=(1, 0, 0)):
        self.name, self.tris, self.cls, self.pivot, self.axis = name, tris, cls, np.array(pivot, float), np.array(axis, float) / np.linalg.norm(axis)


def smooth_normals(tris, crease=38):
    """Corner normals: each face averaged with its neighbours round the vertex that turn less than the crease."""
    _, idx = np.unique(np.round(tris.reshape(-1, 3), 4), axis=0, return_inverse=True)
    idx = idx.reshape(-1, 3)
    e1, e2 = tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]
    area = np.cross(e1, e2)
    fn = area / np.maximum(np.linalg.norm(area, axis=1, keepdims=True), 1e-12)
    ang = np.zeros((len(tris), 3))
    for k in range(3):
        a, b = tris[:, (k + 1) % 3] - tris[:, k], tris[:, (k + 2) % 3] - tris[:, k]
        c = (a * b).sum(1) / np.maximum(np.linalg.norm(a, axis=1) * np.linalg.norm(b, axis=1), 1e-12)
        ang[:, k] = np.arccos(np.clip(c, -1, 1))
    corners = [[] for _ in range(idx.max() + 1)]
    for f in range(len(tris)):
        for k in range(3):
            corners[idx[f, k]].append((f, k))
    out, lim = np.zeros((len(tris), 3, 3)), np.cos(np.radians(crease))
    for cs in corners:
        f = np.array([c[0] for c in cs]); k = np.array([c[1] for c in cs])
        n, w = fn[f], ang[f, k] * np.sqrt(np.linalg.norm(area[f], axis=1))
        s = ((n @ n.T > lim) * w) @ n
        l = np.linalg.norm(s, axis=1, keepdims=True)
        out[f, k] = np.where(l > 1e-9, s / np.maximum(l, 1e-9), n)
    return out


def write_jet(path, parts):
    """"JET1", part count, then per part: name, pivot, axis, vertices (int16 position in 0.5 mm, int8 normal, uint8
    class: 10 bytes), triangles (uint16 or, past 65k vertices, uint32 indices), all little-endian."""
    with open(path, "wb") as f:
        f.write(b"JET1" + struct.pack("<i", len(parts)))
        total = 0
        for p in parts:
            t = p.tris - p.pivot
            n = smooth_normals(p.tris)
            rec = np.concatenate([np.round(t.reshape(-1, 3) * 2000), np.round(n.reshape(-1, 3) * 127), np.repeat(p.cls, 3)[:, None]], 1).astype(int)
            v, i = np.unique(rec, axis=0, return_inverse=True)
            i = i.reshape(-1, 3)
            i = i[(i[:, 0] != i[:, 1]) & (i[:, 1] != i[:, 2]) & (i[:, 0] != i[:, 2])]
            name = p.name.encode()
            f.write(struct.pack("<i", len(name)) + name + struct.pack("<6f", *p.pivot, *p.axis) + struct.pack("<ii", len(v), len(i)))
            f.write(np.rec.fromarrays([v[:, 0], v[:, 1], v[:, 2], v[:, 3], v[:, 4], v[:, 5], v[:, 6]], dtype="<i2,<i2,<i2,i1,i1,i1,u1").tobytes())
            f.write(i.astype("<u2" if len(v) < 65536 else "<u4").tobytes())
            total += len(i)
        print(path.name, total, "triangles", f.tell() // 1024, "KB")


def mirrored(p):
    return np.array(p) * [-1, 1, 1]


# ---------------------------------------------------------------------------------------------- F-16

def f16(path):
    m = max(trimesh.load(path).split(only_watertight=False), key=lambda c: len(c.faces))  # one closed skin; split mends a tear at the nose
    s = 15.06 / 194.55  # nose to fin tip as the real one: the span comes out at 10.1 m
    v = np.stack([-m.vertices[:, 0], m.vertices[:, 2], m.vertices[:, 1]], 1) * s
    v[:, 2] += -7.55 - v[:, 2].min()
    fz = lambda F: -F * s + (-7.55 + 104.94 * s)  # the file's own "metres from the origin toward the nose" to z
    man = mf.Manifold(mf.Mesh(v.astype(np.float32), m.faces.astype(np.uint32)))
    assert man.status() == mf.Error.NoError and man.volume() > 0, (man.status(), man.volume())

    def prism(poly, lo, hi, plane):
        """A polygon swept along an axis: plane "top" (x, z) through y, "side" (z, y) through x."""
        e = trimesh.creation.extrude_polygon(Polygon(poly), hi - lo)
        w = e.vertices.copy(); w[:, 2] += lo
        w = w[:, [0, 2, 1]] if plane == "top" else w[:, [2, 1, 0]]
        t = trimesh.Trimesh(w, e.faces, process=True); t.fix_normals()
        return mf.Manifold(mf.Mesh(t.vertices.astype(np.float32), t.faces.astype(np.uint32)))

    def take(man, cutter):
        a, b = man.split(cutter)
        return a, b
    def tris(man):
        g = man.simplify(0.0012).to_mesh()
        return np.asarray(g.vert_properties[:, :3], float)[np.asarray(g.tri_verts)]

    parts = []
    sill = [(74, 5.9), (66, 6.62), (60, 7.12), (56, 7.42), (52.5, 7.82), (50, 8.32), (48, 8.72), (46, 9.12), (44, 9.52), (41, 10.12)]
    glass, man = take(man, prism([(fz(F), Z * s) for F, Z in sill] + [(fz(41), 20 * s), (fz(74), 20 * s)], -6 * s, 6 * s, "side"))
    bow, glass = take(glass, prism([(fz(46.6), 0), (fz(45.4), 0), (fz(45.4), 20 * s), (fz(46.6), 20 * s)], -1, 1, "side"))

    for side in (1, -1):
        M = (lambda p: p) if side > 0 else mirrored
        # Stabilator: everything outboard of the shelf it hangs on.
        root = 15.35 * s
        st, man = take(man, prism([(root * side, fz(-50)), (45 * s * side, fz(-50)), (45 * s * side, fz(-90)), (root * side, fz(-90))], -5 * s, 4 * s, "top"))
        t = tris(st)
        parts.append(Part("stabR" if side > 0 else "stabL", t, np.full(len(t), PAINT), M([root, -0.02, fz(-68)])))
        # Flaperon: the back fifth of the wing, from the body to three quarters out.
        a, b = np.array([20.0 * s, fz(-24.5)]), np.array([47 * s, fz(-29.3)])
        fl, man = take(man, prism([(a[0] * side, a[1]), (b[0] * side, b[1]), (b[0] * side, fz(-40)), (a[0] * side, fz(-40))], -3 * s, 3 * s, "top"))
        t = tris(fl)
        parts.append(Part("aileronR" if side > 0 else "aileronL", t, np.full(len(t), DARK), M([a[0], 0, a[1]]), (np.array([b[0], -0.03, b[1]]) - [a[0], 0, a[1]]) * [1, side, side]))
    r0, r1 = np.array([0, 17.6 * s, fz(-67)]), np.array([0, 41 * s, fz(-83)])
    ru, man = take(man, prism([(r0[2], r0[1]), (r1[2], r1[1]), (fz(-95), r1[1]), (fz(-95), r0[1])], -2 * s, 2 * s, "side"))
    t = tris(ru)
    parts.append(Part("rudder", t, np.full(len(t), RUDDER), r0, r1 - r0))

    t = tris(man)
    c = t.mean(1); n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    F, Z, X = (c[:, 2] - fz(0)) / -s, c[:, 1] / s, np.abs(c[:, 0]) / s
    cls = np.full(len(t), PAINT)
    cls[F > 92] = RADOME
    cls[(X < 2) & (Z > 12) & (F < -28) & ~((F < -66) & (Z < 17.2))] = FIN
    cut = np.interp(F, [a for a, _ in sill][::-1], [b for _, b in sill][::-1])
    cls[(np.abs(Z - cut) < 0.06) & (F > 41) & (F < 74) & (n[:, 1] > 0.8) & (X < 5.2)] = INLET  # the cut under the glass: the cockpit's deck
    # Inside the intake and the nozzle: faces that look at the duct's centre line.
    inward = (n[:, 0] * c[:, 0] + n[:, 1] * (c[:, 1] - -6.5 * s)) < 0
    cls[(F > 10) & (F < 49.7) & (Z < -2) & (Z > -12) & (X < 8.6) & inward & (n[:, 2] > -0.6)] = INLET
    noz = (F < -70) & (X < 9) & (Z < 9.5)
    r = np.hypot(c[:, 0], c[:, 1] - 1.0 * s) / s
    nin = (n[:, 0] * c[:, 0] + n[:, 1] * (c[:, 1] - 1.0 * s)) < 0
    cls[noz & (F < -76) & (r < 8.2)] = METAL
    cls[noz & nin & (r < 7.5)] = DARKMETAL
    parts.insert(0, Part("", t, cls))
    g, b = tris(glass), tris(bow)
    keep = lambda t: t[~((np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])[:, 1] < 0) & (np.abs(t.mean(1)[:, 1] / s - np.interp((t.mean(1)[:, 2] - fz(0)) / -s, [a for a, _ in sill][::-1], [b for _, b in sill][::-1])) < 0.25))]
    gn = np.cross(g[:, 1] - g[:, 0], g[:, 2] - g[:, 0]); gn /= np.linalg.norm(gn, axis=1, keepdims=True)
    g = keep(g[np.abs(gn[:, 2]) < 0.985])
    parts += [Part("glass", g, np.full(len(g), GLASS)), Part("frame", b, np.full(len(b), FRAME))]
    return parts


# ---------------------------------------------------------------------------------------------- F/A-18F

def f18(path):
    m = trimesh.load(path)
    s, z0 = 0.1, 0.1 * 117.0705 - 9.15  # nose at -9.15 m; 18.3 m long, 13.0 m over the wingtip rails
    comps = [c for c in m.split(only_watertight=False, adjacency=None)]
    parts, fixed, cls = {}, [], []
    # The control surfaces are parts of their own in the file; which is which, by where they are (file units, right side).
    def side_of(b): return "R" if b[1, 1] <= 0 else "L"
    movers = {"stab": [], "aileron": [], "rudder": []}
    for c in comps:
        b = c.bounds
        lo, hi = b; ay = sorted(abs(b[:, 1])); t = c.triangles
        w = np.stack([-t[..., 1], t[..., 2], -t[..., 0]], -1) * s; w[..., 2] += z0
        def is_(x0, x1, y0, y1): return abs(lo[0] - x0) < .6 and abs(hi[0] - x1) < .6 and abs(ay[0] - y0) < .6 and abs(ay[1] - y1) < .6
        k = PAINT
        if is_(-64.5, -27.2, 10, 35.8) or is_(-65.8, -53.4, 10, 33.2): movers["stab"].append((side_of(b), w, PAINT)); continue
        if is_(-17, -8.5, 43.6, 63.7): movers["aileron"].append((side_of(b), w, PAINT)); continue
        if is_(-42.1, -31.5, 9.3, 16.4) and hi[2] > 20: movers["rudder"].append((side_of(b), w, RUDDER)); continue
        if (is_(40.4, 58.9, 4.5, 4.5) or is_(59.3, 72.5, 4.5, 4.5) or is_(72.6, 83.7, 3.8, 3.8)) and hi[2] > 10.9:
            parts.setdefault("glass", []).append(w); continue
        inside = lo[0] > 40 and hi[0] < 84 and ay[1] < 5.2 and lo[2] > -0.1 and len(c.faces) < 1000
        if inside: k = SEAT
        elif hi[0] < -36 and lo[2] > -5 and hi[2] < 7 and ay[1] < 9.8: k = DARKMETAL if lo[0] > -51 else METAL
        fixed.append(w); cls.append(np.full(len(w), k))
    t = np.concatenate(fixed); k = np.concatenate(cls)
    c = t.mean(1) ; n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    X, Y, Z = (z0 - c[:, 2]) / s, np.abs(c[:, 0]) / s, c[:, 1] / s
    k[(k == PAINT) & (X > 104)] = RADOME
    k[(k == PAINT) & (X < -13) & (X > -44) & (Z > 7.6) & (Y > 8.5)] = FIN
    # Intake ducts: inside the box, looking at its middle.
    cy, cz = 10.2, -4.2
    inward = (n[:, 0] * np.sign(c[:, 0]) * (Y - cy) + n[:, 1] * (Z - cz)) < 0
    k[(k == PAINT) & (X < 24) & (X > -10) & (Y > 5.5) & (Y < 15) & (Z < 1.5) & (Z > -8.6) & inward] = INLET
    out = [Part("", t, k)]
    for name, items in movers.items():
        for side in ("R", "L"):
            ts = [w for sd, w, _ in items if sd == side]; assert ts, (name, side)
            w = np.concatenate(ts); sg = 1 if side == "R" else -1
            kk = np.full(len(w), next(q for sd, _, q in items if sd == side))
            P = lambda X, Y, Z: np.array([Y * s * sg, Z * s, z0 - X * s])
            if name == "stab": pv, ax = P(-42, 10, 1.1), (1, 0, 0)
            elif name == "aileron": pv = P(-8.9, 43.6, 2.1); ax = (P(-9.6, 63.7, 1.7) - pv) * sg
            else: pv = P(-31.9, 9.6, 6); ax = P(-35.6, 16.2, 23.5) - pv
            out.append(Part(name + side, w, kk, pv, ax))
    g = np.concatenate(parts["glass"]); out.append(Part("glass", g, np.full(len(g), GLASS)))
    return out


# ---------------------------------------------------------------------------------------------- mid-air hull

SKIN, INSET = 0.25, 0.23

def eroded(poly):
    """The outline moved INSET in, or as far as leaves something of it. Each corner moves at most INSET, so the skin
    still holds a sharp one."""
    lo, hi = 0.0, INSET
    e = poly.buffer(-hi, join_style=2)
    if e.is_empty or e.area < 1e-6:
        for _ in range(12):
            mid = (lo + hi) / 2
            if poly.buffer(-mid, join_style=2).area > 1e-5: lo = mid
            else: hi = mid
        e = poly.buffer(-lo * 0.98, join_style=2)
    if e.geom_type != "Polygon": e = e.convex_hull
    v = np.array(poly.simplify(0.01).exterior.coords)[:-1]
    ring = e.convex_hull
    near = np.array([nearest_points(ring, Point(p))[0].coords[0] for p in v])
    far = np.linalg.norm(near - v, axis=1, keepdims=True)
    moved = v + (near - v) * np.minimum(1, INSET / np.maximum(far, 1e-9))
    h = MultiPoint(moved).convex_hull
    if h.geom_type != "Polygon": return np.array(h.coords)
    return np.array(h.simplify(0.01).exterior.coords)[:-1]

def hull(parts, bands, wing, stab, fins):
    """Convex cores, a skin inside the drawn surface: the body cut along z and across x, the thin surfaces as flat strips."""
    solid = [p for p in parts]
    tri = np.concatenate([p.tris for p in solid])
    out = []
    def strips(t, axis, dirn, n):
        """Flat strips across a thin surface: at each cut its front and back edge."""
        d = np.array(dirn, float); d /= np.linalg.norm(d)
        mesh = trimesh.Trimesh(t.reshape(-1, 3), np.arange(len(t) * 3).reshape(-1, 3), process=False)
        h = t.reshape(-1, 3) @ d; cuts = np.linspace(h.min() + 0.01, h.max() - 0.01, n + 1); prev = None
        for q in cuts:
            seg = trimesh.intersections.mesh_plane(mesh, d, d * q).reshape(-1, 3)
            if len(seg) == 0: continue
            f, b = seg[seg[:, 2].argmin()], seg[seg[:, 2].argmax()]
            mid = seg[np.abs(seg[:, 2] - (f[2] + b[2]) / 2) < 0.25 * (b[2] - f[2])]
            pts = np.array([f, b] + ([(mid.min(0) + mid.max(0)) / 2] if len(mid) else []))
            if prev is not None: out.append(np.concatenate([prev, pts]))
            prev = pts
    c = tri.mean(1)
    names = np.concatenate([[p.name] * len(p.tris) for p in solid]); k = np.concatenate([p.cls for p in solid])
    isfin = np.isin(k, [FIN, RUDDER]); isstab = np.char.startswith(names.astype(str), "stab"); x = c[:, 0]
    iswing = ~isfin & ~isstab & (c[:, 2] < stab[1]) & (np.abs(x) > wing[0] - 0.6) & (c[:, 1] > wing[2])
    for side in (1, -1):
        def clip(sel, lim):
            """Those triangles, cut at |x| = lim."""
            t = tri[sel & (np.abs(tri[:, :, 0] * side).max(1) > lim) & (x * side > 0)]
            mm = trimesh.Trimesh(t.reshape(-1, 3), np.arange(len(t) * 3).reshape(-1, 3), process=False)
            return trimesh.intersections.slice_mesh_plane(mm, [side, 0, 0], [lim * side, 0, 0]).triangles
        strips(clip(iswing, wing[0]), 0, (side, 0, 0), wing[1])
        strips(clip(isstab, stab[0]), 0, (side, 0, 0), 4)
        if fins == 2: strips(tri[isfin & (x * side > 0)], 0, (0.3 * side, 1, 0), 5)
    if fins == 1: strips(tri[isfin], 0, (0, 1, 0), 5)
    body = tri[~isfin & ~isstab]
    mesh = trimesh.Trimesh(body.reshape(-1, 3), np.arange(len(body) * 3).reshape(-1, 3), process=False)
    zmin, zmax = body[..., 2].min(), body[..., 2].max()
    zs = [zmin + 0.004] + [zmin + d for d in (0.06, 0.2, 0.45, 0.8, 1.2)] + list(np.arange(zmin + 1.6, zmax - 0.15, 0.42)) + [zmax - 0.004]
    prev = [None] * len(bands)
    for z in zs:
        seg = trimesh.intersections.mesh_plane(mesh, [0, 0, 1], [0, 0, z])[:, :, :2]
        for i, (x0, x1) in enumerate(bands):
            a, b = seg[:, 0], seg[:, 1]; pts = []
            inside = lambda p: (p[:, 0] >= x0 - 1e-6) & (p[:, 0] <= x1 + 1e-6)
            pts += [a[inside(a)], b[inside(b)]]
            for e in (x0, x1):
                cr = (a[:, 0] - e) * (b[:, 0] - e) < 0
                u = ((e - a[cr, 0]) / (b[cr, 0] - a[cr, 0]))[:, None]
                pts.append(a[cr] + u * (b[cr] - a[cr]))
            pts = np.concatenate(pts); cur = None
            if len(pts) > 2:
                h = MultiPoint(pts).convex_hull
                if h.geom_type != "Polygon" or h.area < 1e-4: h = h.buffer(0.004)
                e = eroded(h.convex_hull); cur = np.column_stack([e, np.full(len(e), z)])
            if cur is not None and prev[i] is not None: out.append(np.concatenate([prev[i], cur]))
            prev[i] = cur
    return out


def write_hulls(path, hulls):
    lines = ["// Generated by tools/JetModels/build.py from the jets' model files. Do not edit by hand.", "namespace AllTheCircles.Sim.Flight", "{",
             "    /// <summary>The convex cores of the two jets drawn from model files, for <see cref=\"JetHull\"/>: one part a line, x y z triples in centimetres, JetModel's axes (nose toward −Z).</summary>",
             "    internal static class JetHullModels", "    {"]
    for name, parts in hulls.items():
        lines.append(f"        public const string {name} = @\"")
        lines += [" ".join(str(int(round(q * 100))) for q in p.ravel()) for p in parts]
        lines.append("\";")
        print(name, len(parts), "hull parts", sum(len(p) for p in parts), "points")
    path.write_text("\n".join(lines + ["    }", "}", ""]), newline="\n")


if __name__ == "__main__":
    a, b = f16(sys.argv[1]), f18(sys.argv[2])
    write_jet(ROOT / "game/models/f16.jet", a)
    write_jet(ROOT / "game/models/f18f.jet", b)
    if "--dump" in sys.argv:
        import pickle; pickle.dump((a, b), open("/tmp/w/parts.pkl", "wb"))
    sym = lambda edges: [(-edges[0], edges[0])] + [(p, q) for p, q in zip(edges, edges[1:])] + [(-q, -p) for p, q in zip(edges, edges[1:])]
    write_hulls(ROOT / "sim/flight/JetHullModels.cs", {
        "F16": hull(a, sym([0.45, 0.8, 1.15, 1.5]), (1.45, 5, -0.6), (1.19, 3.6), 1),
        "F18F": hull(b, sym([0.5, 0.95, 1.4, 1.9]), (1.85, 5, -0.12), (1.0, 4.4), 2),
    })
