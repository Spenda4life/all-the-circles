using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Threading.Tasks;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The ground: a height grid that repeats every <see cref="Tile"/> metres in both directions, so the world never ends.
    /// The game draws exactly these heights (bilinear between samples), so what you see is what you hit. Below 0 is water: the
    /// lakes, and the sea round the island map. The one river (<see cref="River"/>) runs over ground above 0.
    /// </summary>
    public sealed class Terrain
    {
        public const int Size = 2048;    // samples per side
        public const float Cell = 50f;   // metres between samples
        public const float Tile = Size * Cell;

        private static readonly Lazy<Terrain> _shared = new Lazy<Terrain>(() => new Terrain());
        /// <summary>The ground everyone flies over, read once per run on first use.</summary>
        public static Terrain Shared => _shared.Value;

        public readonly float[] Heights;
        /// <summary>The river, from its source to the lake, on the map as it lies (not moved by <see cref="At"/>); empty on the island map.</summary>
        public readonly IReadOnlyList<RiverPoint> River;
        /// <summary>The highest ground in each block and the eight round it, so <see cref="Clear"/> skips the open air over them.</summary>
        private readonly float[] _tops;
        private const int Block = 16, Blocks = Size / Block;
        private const float Skip = (Block - 1) * Cell; // m: no further than the blocks next door
        /// <summary>The sample that lies at the sim's x = 0, z = 0 (<see cref="At"/>).</summary>
        public readonly int OriginI, OriginJ;
        public float Min { get; private set; }
        public float Max { get; private set; }

        private static readonly Lazy<Terrain> _island = new Lazy<Terrain>(() => new Terrain(true));
        /// <summary>
        /// Attack and defend's own map (owner, 2026-12-25 and 29): a small island chain with the airbase on the middle one, at
        /// the map's middle, and nothing but sea round it.
        /// </summary>
        public static Terrain Island => _island.Value;
        private const int IslandSeed = 11;

        /// <summary>
        /// The map (owner, 2026-12-31): a large lake, two high peaks, one river that cuts a gorge between them on its way down to
        /// the lake, and rolling hills. It was shaped offline by an erosion model and ships as a file that every copy reads, so
        /// every machine has the same ground. tools/map/pack.py writes the file.
        /// </summary>
        public Terrain() : this(false) { }

        private Terrain(bool island)
        {
            Heights = new float[Size * Size];
            River = Array.Empty<RiverPoint>();
            if (island)
                Parallel.For(0, Size, j => { for (int i = 0; i < Size; i++) Heights[j * Size + i] = GenerateIsland(i / (float)Size, j / (float)Size); });
            else
                River = Load(Heights);
            Min = float.MaxValue;
            Max = float.MinValue;
            foreach (float h in Heights) { Min = Math.Min(Min, h); Max = Math.Max(Max, h); }
            _tops = Tops(Heights);
        }

        /// <summary>Reads map.bin: the river's points, then each height (1/8 m) as its step from the plane through the samples west, south and south-west of it, low bytes first.</summary>
        private static RiverPoint[] Load(float[] heights)
        {
            using var packed = typeof(Terrain).Assembly.GetManifestResourceStream("map.bin") ?? throw new InvalidDataException("the map is missing from this build");
            using var reader = new BinaryReader(new DeflateStream(packed, CompressionMode.Decompress));
            var river = new RiverPoint[reader.ReadInt32()];
            for (int k = 0; k < river.Length; k++)
                river[k] = new RiverPoint(new Vector2(reader.ReadSingle(), reader.ReadSingle()) * 1000f, reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            byte[] low = reader.ReadBytes(Size * Size), high = reader.ReadBytes(Size * Size);
            if (high.Length != Size * Size) throw new InvalidDataException("the map is cut short");
            var south = new int[Size + 1]; // the row before, with a 0 to its west
            for (int j = 0, k = 0; j < Size; j++)
            {
                int west = 0, southWest = 0;
                for (int i = 1; i <= Size; i++, k++)
                {
                    int h = (short)(low[k] | high[k] << 8) + west + south[i] - southWest;
                    southWest = south[i];
                    south[i] = west = h;
                    heights[k] = h / 8f;
                }
            }
            return river;
        }

        private static float[] Tops(float[] heights)
        {
            var own = new float[Blocks * Blocks];
            Array.Fill(own, float.MinValue);
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int b = j / Block * Blocks + i / Block;
                    own[b] = Math.Max(own[b], heights[j * Size + i]);
                }
            var tops = new float[Blocks * Blocks];
            for (int j = 0; j < Blocks; j++)
                for (int i = 0; i < Blocks; i++)
                {
                    float top = 0f; // the water
                    for (int y = -1; y <= 1; y++)
                        for (int x = -1; x <= 1; x++) top = Math.Max(top, own[(j + y & Blocks - 1) * Blocks + (i + x & Blocks - 1)]);
                    tops[j * Blocks + i] = top;
                }
            return tops;
        }

        private Terrain(Terrain map, int i, int j)
        {
            Heights = map.Heights;
            River = map.River;
            _tops = map._tops;
            Min = map.Min;
            Max = map.Max;
            OriginI = i;
            OriginJ = j;
        }

        /// <summary>The same map with a match's middle at the sim's origin: the heights are shared, only where they are read from moves.</summary>
        public Terrain At(StartSpot spot) => new Terrain(this, Wrap(spot.East), Wrap(spot.North));

        private static int Wrap(int i) => i & (Size - 1); // Size is a power of two

        public float Sample(int i, int j)
        {
            return Heights[Wrap(j + OriginJ) * Size + Wrap(i + OriginI)];
        }

        /// <summary>Ground height at sim x, z (metres), bilinear between samples. Water is not included.</summary>
        public float Height(float x, float z)
        {
            float fx = x / Cell, fz = z / Cell;
            float west = MathF.Floor(fx), south = MathF.Floor(fz), u = fx - west, v = fz - south;
            int i = (int)west + OriginI, j = (int)south + OriginJ;
            int i0 = Wrap(i), i1 = Wrap(i + 1), j0 = Wrap(j) * Size, j1 = Wrap(j + 1) * Size;
            var h = Heights;
            float a = h[j0 + i0], b = h[j0 + i1], c = h[j1 + i0], d = h[j1 + i1];
            return (a + (b - a) * u) * (1f - v) + (c + (d - c) * u) * v;
        }

        /// <summary>What a jet would hit: the ground, a lake or the sea. In the river it is the bed, 3 m under the water.</summary>
        public float Surface(float x, float z) => Math.Max(Height(x, z), 0f);

        /// <summary>The height of the river's water at sim x, z, or null off the river. It looks along the whole river: not for every tick.</summary>
        public float? RiverAt(float x, float z)
        {
            var p = new Vector2(x, z) + new Vector2(OriginI, OriginJ) * Cell;
            float nearest = 0f;
            float? level = null;
            for (int k = 1; k < River.Count; k++)
            {
                var (a, b) = (River[k - 1], River[k]);
                Vector2 to = p - a.Position, way = b.Position - a.Position;
                to -= new Vector2(MathF.Round(to.X / Tile), MathF.Round(to.Y / Tile)) * Tile; // the copy of the river nearest to p
                float t = SimMath.Clamp01(Vector2.Dot(to, way) / way.LengthSquared());
                float inside = SimMath.Lerp(a.Width, b.Width, t) / 2f - (to - way * t).Length();
                if (inside <= nearest) continue;
                nearest = inside;
                level = SimMath.Lerp(a.Level, b.Level, t);
            }
            return level;
        }

        private const float Steepest = 11f; // m up per m along: no slope of either map is steeper, the gorge's walls included (LineOfSightTests)

        /// <summary>
        /// Whether no ground or water rises above the straight line between two points. Over the highest ground near by it steps a
        /// block at a time, and lower down as far as the steepest slope would need to reach the line, so a look across the map
        /// costs a few dozen samples.
        /// </summary>
        public bool Clear(Vector3 from, Vector3 to)
        {
            if (Math.Min(from.Y, to.Y) > Max) return true;
            float east = to.X - from.X, north = to.Z - from.Z, up = to.Y - from.Y, along = MathF.Sqrt(east * east + north * north);
            if (along < 1f) return true;
            float closing = Steepest + MathF.Abs(up / along);
            for (float s = Cell / 2f; s < along;)
            {
                float t = s / along, x = from.X + east * t, z = from.Z + north * t, y = from.Y + up * t;
                int i = Wrap((int)MathF.Floor(x / Cell) + OriginI) / Block, j = Wrap((int)MathF.Floor(z / Cell) + OriginJ) / Block;
                if (y + Math.Min(up / along, 0f) * Skip > _tops[j * Blocks + i]) { s += Skip; continue; }
                float clear = y - Surface(x, z);
                if (clear < 0f) return false;
                s += Math.Max(clear / closing, Cell / 2f);
            }
            return true;
        }

        // ------------------------------------------------------------------ the island map

        public const float PlainHeight = 22f; // m: the airbase's level ground
        /// <summary>All of the island chain is inside this (m from the middle): beyond it ships have deep water.</summary>
        public const float IslandReach = 5500f;
        private const float SeaDepth = 200f;

        /// <summary>One of the chain: its middle along the chain and to the right of it, its half-axes the same way, and its hills (m). The base's is first, and flat.</summary>
        private static readonly (float Along, float Right, float Long, float Wide, float Hills)[] Isles =
        {
            (0f, 0f, 1500f, 1000f, 0f), (2900f, 350f, 750f, 500f, 110f), (4500f, 900f, 420f, 300f, 55f), (-2750f, -450f, 650f, 450f, 90f), (-4200f, -1150f, 380f, 280f, 45f),
        };

        /// <summary>The island map's height at a point of the tile, its middle at (0, 0). The chain lies the way the runway does.</summary>
        private float GenerateIsland(float x, float y)
        {
            float east = (x < 0.5f ? x : x - 1f) * Tile, north = (y < 0.5f ? y : y - 1f) * Tile, high = -SeaDepth;
            if (east * east + north * north > IslandReach * IslandReach) return high;
            float sin = MathF.Sin(AirfieldDef.RunwayLies), cos = MathF.Cos(AirfieldDef.RunwayLies);
            float along = east * sin + north * cos, right = east * cos - north * sin;
            float shore = 0.25f * Fbm(x, y, 110, 4, 0.5f, 11);
            foreach (var isle in Isles)
            {
                float a = (along - isle.Along) / isle.Long, r = (right - isle.Right) / isle.Wide;
                float inland = 1f - MathF.Sqrt(a * a + r * r); // 1 at its middle, 0 at its half-axes
                if (inland < -0.6f) continue;
                float h = -SeaDepth + SmoothStep(-0.4f, 0.12f, inland + shore) * (SeaDepth + 8f);
                if (isle.Hills > 0f) h += SmoothStep(0.05f, 0.7f, inland + shore) * isle.Hills * (0.4f + Ridged(x, y, 90, 5, 51));
                else h = SimMath.Lerp(h, PlainHeight, SmoothStep(0.08f, 0.35f, inland));
                high = Math.Max(high, h);
            }
            return high;
        }

        private float Fbm(float x, float y, int cells, int octaves, float gain, int salt)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int p = cells << o;
                sum += amp * Perlin(x * p, y * p, p, IslandSeed * 131 + salt + o * 7);
                norm += amp;
                amp *= gain;
            }
            return sum / norm * 1.6f;
        }

        /// <summary>Sharp crests: 1 - |noise|, squared, with each octave weighted by the one before (fewer crests on slopes).</summary>
        private float Ridged(float x, float y, int cells, int octaves, int salt)
        {
            float sum = 0f, amp = 0.5f, weight = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int p = cells << o;
                float r = 1f - MathF.Abs(Perlin(x * p, y * p, p, IslandSeed * 131 + salt + o * 7));
                r *= r;
                r *= weight;
                weight = SimMath.Clamp01(r * 1.6f);
                sum += r * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static float SmoothStep(float a, float b, float v)
        {
            float t = SimMath.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Gradient noise on a lattice that repeats every <paramref name="period"/> cells. Roughly -1..1.</summary>
        private static float Perlin(float x, float y, int period, int seed)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float g00 = Grad(x0, y0, period, seed, fx, fy), g10 = Grad(x0 + 1, y0, period, seed, fx - 1f, fy);
            float g01 = Grad(x0, y0 + 1, period, seed, fx, fy - 1f), g11 = Grad(x0 + 1, y0 + 1, period, seed, fx - 1f, fy - 1f);
            float a = g00 + (g10 - g00) * u, b = g01 + (g11 - g01) * u;
            return (a + (b - a) * v) * 1.414f;
        }

        private static readonly float[] GradX = new float[16], GradY = new float[16];

        static Terrain()
        {
            for (int k = 0; k < 16; k++) { GradX[k] = MathF.Cos(k * MathF.PI / 8f + 0.2f); GradY[k] = MathF.Sin(k * MathF.PI / 8f + 0.2f); }
        }

        private static float Grad(int ix, int iy, int period, int seed, float dx, float dy)
        {
            ix = ((ix % period) + period) % period;
            iy = ((iy % period) + period) % period;
            uint h = (uint)ix * 0x8da6b343u ^ (uint)iy * 0xd8163841u ^ (uint)seed * 0xcb1ab31fu;
            h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
            int k = (int)(h >> 28);
            return GradX[k] * dx + GradY[k] * dy;
        }
    }

    /// <summary>A point on the river's middle line.</summary>
    /// <param name="Position">East and north on the map (m from its middle).</param>
    /// <param name="Level">The height of the water (m).</param>
    /// <param name="Width">From bank to bank (m).</param>
    /// <param name="Rapids">How much white water, 0 (a calm pool) to 1.</param>
    public readonly record struct RiverPoint(Vector2 Position, float Level, float Width, float Rapids);
}
