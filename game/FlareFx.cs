using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Flares as they look at an air show: a white-hot core in an orange glow, each trailing a thick rope of white smoke
    /// that billows and drifts. Held, the button throws a fan of them, so the sky behind the jet fills with curling trails.
    /// All of it is two MultiMeshes of camera-facing quads (no node per puff), with textures drawn in code.
    /// </summary>
    public sealed class FlareFx
    {
        private struct Puff
        {
            public Vector3 Pos, Vel;
            public float Age, Life, Size0, Size1, Shade, Spin;
        }

        private static int MaxPuffs => Graphics.Simple ? 800 : 16000;
        private const int Stride = 16; // floats per instance in a MultiMesh buffer: a 3x4 transform, row by row, then the colour
        private static float Spacing => Graphics.Simple ? 8f : 1.4f; // m between puffs along a flare's path: close enough to read as a rope
        private static float PuffLife => Graphics.Simple ? 2.5f : 7f; // s the smoke hangs
        private const int MaxPerStep = 150;     // puffs one flare may lay in a frame (the first frames, when it is fast)

        private readonly MultiMesh _smoke, _glow, _core;
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly Dictionary<int, Vector3> _last = new Dictionary<int, Vector3>(); // flare id -> where it last laid smoke
        private readonly HashSet<int> _alive = new HashSet<int>();
        private readonly List<int> _gone = new List<int>();
        private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();

        public FlareFx(Node3D root)
        {
            _smoke = Layer(root, SmokeTexture(), BaseMaterial3D.BlendModeEnum.Mix);
            _glow = Layer(root, GlowTexture(), BaseMaterial3D.BlendModeEnum.Add);
            _core = Layer(root, GlowTexture(), BaseMaterial3D.BlendModeEnum.Add);
        }

        /// <summary>A MultiMesh of camera-facing quads. The layer helpers and the smoke puff are shared with <see cref="SmokeFx"/> and <see cref="BlastFx"/>.</summary>
        /// <remarks>For <see cref="Graphics.Simple"/>, of plain solid discs: no picture on them and nothing to see through, so those behind others cost nothing.</remarks>
        internal static MultiMesh Layer(Node3D root, Texture2D tex, BaseMaterial3D.BlendModeEnum blend, int priority = 0)
        {
            var mat = Graphics.Simple ? new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
            } : new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = blend,
                RenderPriority = priority,
                AlbedoTexture = tex,
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                NoDepthTest = false,
            };
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = Graphics.Simple ? Disc() : new QuadMesh { Size = Vector2.One },
                InstanceCount = 0,
                VisibleInstanceCount = 0,
            };
            var mi = new MultiMeshInstance3D
            {
                Multimesh = mm,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                ExtraCullMargin = 100000f, // instances are in world space, all over the sky
            };
            root.AddChild(mi);
            return mm;
        }

        private static ArrayMesh _disc;

        /// <summary>A seven-sided disc, 1 m across.</summary>
        private static ArrayMesh Disc()
        {
            if (_disc != null) return _disc;
            var b = new MeshBuilder();
            const int n = 7;
            for (int i = 0; i < n; i++) b.Add(new Vector3(Mathf.Cos(i * Mathf.Tau / n), Mathf.Sin(i * Mathf.Tau / n), 0f) * 0.5f, Colors.White);
            for (int i = 2; i < n; i++) b.Tri(0, i - 1, i, Vector3.Back);
            return _disc = b.Build();
        }

        /// <summary>Each frame: the flares where they are now (between ticks by <paramref name="alpha"/>), and dt to age the smoke (0 when frozen).</summary>
        public void Sync(List<Flare> flares, float alpha, float dt, Camera3D cam)
        {
            var def = WeaponDefs.Flare;

            // Age and drift the smoke: it slows, spreads and fades.
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                p.Age += dt;
                if (p.Age >= p.Life) { _puffs.RemoveAt(i); continue; }
                p.Pos += p.Vel * dt;
                p.Vel *= 1f - Mathf.Min(1f, 0.6f * dt);
                _puffs[i] = p;
            }

            // Lay new smoke along each flare's path since last frame, and drop what has burnt out.
            _alive.Clear();
            for (int i = 0; i < flares.Count; i++)
            {
                var f = flares[i];
                _alive.Add(f.Id);
                Vector3 at = f.PrevPosition.G().Lerp(f.Position.G(), alpha);
                float burn = f.Glow(def);
                if (!_last.TryGetValue(f.Id, out var from)) { _last[f.Id] = at; continue; }
                if (dt <= 0f) continue;
                float d = from.DistanceTo(at);
                int n = Mathf.Min(MaxPerStep, (int)(d / Spacing));
                if (n <= 0) continue;
                for (int k = 1; k <= n; k++) AddPuff(from.Lerp(at, k / (float)n), burn, f.Id);
                _last[f.Id] = at;
            }
            _gone.Clear();
            foreach (var id in _last.Keys) if (!_alive.Contains(id)) _gone.Add(id);
            foreach (var id in _gone) _last.Remove(id);
            if (_puffs.Count > MaxPuffs) _puffs.RemoveRange(0, _puffs.Count - MaxPuffs); // oldest first

            if (cam == null) { _smoke.VisibleInstanceCount = _glow.VisibleInstanceCount = _core.VisibleInstanceCount = 0; return; }
            var face = cam.GlobalTransform.Basis; // every quad faces the camera
            Vector3 camPos = cam.GlobalPosition;

            Begin(_smoke, ref _smokeBuf, _puffs.Count);
            for (int i = 0; i < _puffs.Count; i++)
            {
                var p = _puffs[i];
                float t = p.Age / p.Life;
                float size = Mathf.Lerp(p.Size0, p.Size1, Mathf.Sqrt(t));
                float a = Mathf.Clamp(t / 0.04f, 0f, 1f) * (1f - t * t) * 0.85f;
                var basis = face * new Basis(Vector3.Back, p.Spin + t * 0.6f);
                Put(_smokeBuf, i, basis.Scaled(Vector3.One * size), p.Pos, new Color(p.Shade, p.Shade, p.Shade * 0.98f, a));
            }
            End(_smoke, _smokeBuf, _puffs.Count);

            int heads = flares.Count;
            Begin(_glow, ref _glowBuf, heads);
            Begin(_core, ref _coreBuf, heads);
            for (int i = 0; i < heads; i++)
            {
                var f = flares[i];
                Vector3 at = f.PrevPosition.G().Lerp(f.Position.G(), alpha);
                float burn = f.Glow(def);
                float flicker = 0.85f + 0.15f * _rng.Randf();
                // Far away the glow keeps a minimum size on screen, so a burst still reads from a mile off.
                float far = Mathf.Max(1f, camPos.DistanceTo(at) / 600f);
                float g = (7f + 9f * burn) * flicker * far, c = (2f + 3f * burn) * flicker * far;
                Put(_glowBuf, i, face.Scaled(Vector3.One * g), at, new Color(1f, 0.55f, 0.18f, Graphics.Simple ? 0f : 0.55f + 0.45f * burn)); // simple: the core alone, a plain bright dot
                Put(_coreBuf, i, face.Scaled(Vector3.One * c), at, Graphics.Simple ? new Color(1f, 0.62f, 0.12f) : new Color(1f, 0.95f, 0.8f, 0.6f + 0.4f * burn));
            }
            End(_glow, _glowBuf, heads);
            End(_core, _coreBuf, heads);
        }

        private float[] _smokeBuf = new float[0], _glowBuf = new float[0], _coreBuf = new float[0];

        /// <summary>Grows a layer (in powers of two) to hold <paramref name="count"/>; growing clears it, so it is refilled whole each frame anyway.</summary>
        internal static void Begin(MultiMesh mm, ref float[] buf, int count)
        {
            if (mm.InstanceCount >= count) return;
            int cap = 256;
            while (cap < count) cap *= 2;
            mm.InstanceCount = cap;
            buf = new float[cap * Stride];
        }

        internal static void End(MultiMesh mm, float[] buf, int count)
        {
            if (count > 0) mm.Buffer = buf;
            mm.VisibleInstanceCount = count;
        }

        internal static void Put(float[] buf, int i, Basis b, Vector3 o, Color c)
        {
            if (Graphics.Simple) b = b.Scaled(Vector3.One * 0.6f * Mathf.Clamp(c.A, 0f, 1f)); // a solid disc fades by shrinking, and is smaller, or it would hide more than the smoke it stands for
            int k = i * Stride;
            buf[k + 0] = b.Column0.X; buf[k + 1] = b.Column1.X; buf[k + 2] = b.Column2.X; buf[k + 3] = o.X;
            buf[k + 4] = b.Column0.Y; buf[k + 5] = b.Column1.Y; buf[k + 6] = b.Column2.Y; buf[k + 7] = o.Y;
            buf[k + 8] = b.Column0.Z; buf[k + 9] = b.Column1.Z; buf[k + 10] = b.Column2.Z; buf[k + 11] = o.Z;
            buf[k + 12] = c.R; buf[k + 13] = c.G; buf[k + 14] = c.B; buf[k + 15] = c.A;
        }

        private void AddPuff(Vector3 at, float burn, int id)
        {
            // A little sideways kick each, so the rope wanders and curls instead of ruling a straight line.
            var kick = new Vector3(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-0.6f, 1f), _rng.RandfRange(-1f, 1f)) * 2.2f;
            var jitter = new Vector3(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f)) * 0.8f;
            float big = 0.6f + 0.4f * burn; // a flare near burn-out leaves thinner smoke
            _puffs.Add(new Puff
            {
                Pos = at + jitter, Vel = kick,
                Life = PuffLife * _rng.RandfRange(0.75f, 1.15f),
                Size0 = (Graphics.Simple ? 2f : 4.5f) * big, Size1 = _rng.RandfRange(11f, 17f) * (Graphics.Simple ? 0.7f : 1f) * big,
                Shade = _rng.RandfRange(0.82f, 1f), Spin = _rng.RandfRange(0f, Mathf.Tau),
            });
        }

        public void Clear()
        {
            _puffs.Clear();
            _last.Clear();
            _smoke.VisibleInstanceCount = _glow.VisibleInstanceCount = _core.VisibleInstanceCount = 0;
        }

        // ------------------------------------------------------------------ textures, drawn once

        private static Texture2D _smokeTex, _glowTex;

        /// <summary>
        /// A soft puff: a feathered round edge, with a little cloudy noise in it, so a rope of overlapping puffs reads as
        /// billowing smoke rather than a row of discs.
        /// </summary>
        internal static Texture2D SmokeTexture()
        {
            if (_smokeTex != null) return _smokeTex;
            const int n = 64;
            var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.09f, FractalOctaves = 3, Seed = 7 };
            var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                    float cloud = 0.5f + 0.5f * noise.GetNoise2D(x, y);              // 0..1
                    float d = Mathf.Sqrt(u * u + v * v) * 2f * (0.85f + 0.3f * cloud); // a ragged edge
                    float a = Mathf.Clamp(1f - d, 0f, 1f);
                    a = a * a * (3f - 2f * a) * (0.75f + 0.25f * cloud);
                    a *= Mathf.Clamp((1f - 2f * Mathf.Sqrt(u * u + v * v)) * 6f, 0f, 1f);  // nothing left at the quad's edge, or a puff up close shows its square
                    float shade = 0.86f + 0.14f * cloud - 0.06f * v;                   // lumps catch the light, the top a touch brighter
                    img.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            return _smokeTex = ImageTexture.CreateFromImage(img);
        }

        /// <summary>A radial glow: hot in the middle, falling off fast.</summary>
        internal static Texture2D GlowTexture()
        {
            if (_glowTex != null) return _glowTex;
            const int n = 64;
            var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                    float d = Mathf.Sqrt(u * u + v * v) * 2f;
                    float a = Mathf.Clamp(1f - d, 0f, 1f);
                    a = a * a * (0.4f + 0.6f * a);
                    img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            return _glowTex = ImageTexture.CreateFromImage(img);
        }
    }
}
