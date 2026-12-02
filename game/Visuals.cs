using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    public enum Shape { Cube, Sphere, Cylinder }

    /// <summary>
    /// Placeholder art built from primitive meshes in code, so there are no assets to author yet.
    /// Models face -Z (Godot's forward); see <see cref="Conv"/>.
    /// </summary>
    public static class Visuals
    {
        /// <summary>Planes are drawn larger than life so they read at combat ranges.</summary>
        public const float ModelScale = 2.5f;

        public static readonly Color BlueTeam = new Color(0.30f, 0.55f, 1.00f);
        public static readonly Color RedTeam = new Color(1.00f, 0.32f, 0.25f);
        public static readonly Color Sky = new Color(0.55f, 0.70f, 0.88f);

        // Unit-sized meshes shared by every part; parts are sized by node scale.
        private static readonly BoxMesh CubeMesh = new BoxMesh();
        private static readonly SphereMesh SphereMesh = new SphereMesh { RadialSegments = 16, Rings = 8 };
        private static readonly CylinderMesh CylinderMesh = new CylinderMesh { RadialSegments = 16 };
        private static readonly Dictionary<Color, StandardMaterial3D> LitMaterials = new Dictionary<Color, StandardMaterial3D>();
        private static readonly Dictionary<Color, StandardMaterial3D> GlowMaterials = new Dictionary<Color, StandardMaterial3D>();

        public static Color TeamColor(int team) => team == 0 ? BlueTeam : RedTeam;

        private static Mesh MeshFor(Shape s) => s == Shape.Cube ? CubeMesh : s == Shape.Sphere ? (Mesh)SphereMesh : CylinderMesh;

        private static StandardMaterial3D Material(Color c, bool unshaded)
        {
            var cache = unshaded ? GlowMaterials : LitMaterials;
            if (!cache.TryGetValue(c, out var m))
            {
                m = new StandardMaterial3D { AlbedoColor = c };
                if (unshaded) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                cache[c] = m;
            }
            return m;
        }

        /// <summary>
        /// One primitive part. Cube is 1 m, sphere is 1 m across, cylinder is 1 m across and 2 m tall,
        /// before <paramref name="scale"/>. <paramref name="eulerDegrees"/> is Godot rotation (YXZ order).
        /// </summary>
        public static MeshInstance3D Part(Shape shape, Node3D parent, Vector3 pos, Vector3 scale, Color color,
            Vector3 eulerDegrees = default, bool unshaded = false)
        {
            var mi = new MeshInstance3D
            {
                Mesh = MeshFor(shape),
                MaterialOverride = Material(color, unshaded),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = pos,
                RotationDegrees = eulerDegrees,
                Scale = scale,
            };
            parent.AddChild(mi);
            return mi;
        }

        // ------------------------------------------------------------------ environment

        public static void BuildEnvironment(Node3D root)
        {
            // Ground: an 80 km plane with a 1 km grid so speed and altitude read at a glance.
            var groundMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.42f, 0.52f, 0.36f),
                AlbedoTexture = GridTexture(),
                Uv1Scale = new Vector3(80f, 80f, 1f),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            };
            root.AddChild(new MeshInstance3D
            {
                Name = "Ground",
                Mesh = new PlaneMesh { Size = new Vector2(80000f, 80000f) },
                MaterialOverride = groundMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

            // Arena boundary ring markers.
            var ring = new Node3D { Name = "ArenaBoundary" };
            root.AddChild(ring);
            for (int i = 0; i < 72; i++)
            {
                float ang = i * Mathf.Pi * 2f / 72f;
                var pos = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * SimConfig.ArenaRadius;
                Part(Shape.Cylinder, ring, pos + Vector3.Up * 1500f, new Vector3(150f, 1500f, 150f), new Color(1f, 0.6f, 0.1f));
            }

            root.AddChild(new DirectionalLight3D
            {
                Name = "Sun",
                LightEnergy = 1.1f,
                RotationDegrees = new Vector3(-50f, 30f, 0f),
                ShadowEnabled = false,
            });

            var env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.55f, 0.6f, 0.65f),
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogLightColor = Sky,
                FogDensity = 1f,
                FogDepthBegin = 8000f,
                FogDepthEnd = 60000f,
                FogDepthCurve = 1f,
            };
            root.AddChild(new WorldEnvironment { Environment = env });
        }

        private static Texture2D GridTexture()
        {
            const int size = 256;
            var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool line = x < 3 || y < 3;
                bool sub = x % 64 < 1 || y % 64 < 1;
                float v = line ? 0.55f : sub ? 0.85f : 1f;
                img.SetPixel(x, y, new Color(v, v, v));
            }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        // ------------------------------------------------------------------ aircraft

        /// <summary>Builds a simple, distinct silhouette per aircraft type. Local -Z is the nose.</summary>
        public static Node3D BuildAircraft(Aircraft a)
        {
            var root = new Node3D { Name = $"{World.TeamName(a.Team)} {a.Name} {a.Id}" };
            var body = new Node3D { Name = "Model", Scale = Vector3.One * ModelScale };
            root.AddChild(body);

            Color c = TeamColor(a.Team);
            Color dark = new Color(c.R * 0.55f, c.G * 0.55f, c.B * 0.55f);
            Color canopy = new Color(0.15f, 0.2f, 0.25f);

            switch (a.Type)
            {
                case AircraftType.Interceptor:
                    Part(Shape.Cube, body, Vector3.Zero, new Vector3(2.0f, 1.8f, 22f), c);
                    Part(Shape.Cube, body, new Vector3(0, 0, 3f), new Vector3(13f, 0.3f, 5f), c);
                    Part(Shape.Cube, body, new Vector3(1.2f, 1.8f, 9f), new Vector3(0.3f, 3f, 3f), dark, new Vector3(0, 0, -10f));
                    Part(Shape.Cube, body, new Vector3(-1.2f, 1.8f, 9f), new Vector3(0.3f, 3f, 3f), dark, new Vector3(0, 0, 10f));
                    Part(Shape.Cube, body, new Vector3(0, 0, 9.5f), new Vector3(7f, 0.25f, 2.5f), c);
                    break;
                case AircraftType.Dogfighter:
                    Part(Shape.Cube, body, Vector3.Zero, new Vector3(1.4f, 1.6f, 15f), c);
                    Part(Shape.Cube, body, new Vector3(0, 0, 1f), new Vector3(10f, 0.25f, 4.5f), c);
                    Part(Shape.Cube, body, new Vector3(0, 1.8f, 6f), new Vector3(0.3f, 3.2f, 2.5f), dark);
                    Part(Shape.Cube, body, new Vector3(0, 0, 6.5f), new Vector3(5.5f, 0.2f, 2f), c);
                    break;
                case AircraftType.MissileTruck:
                    Part(Shape.Cube, body, Vector3.Zero, new Vector3(2.6f, 2.2f, 19f), c);
                    Part(Shape.Cube, body, new Vector3(0, 0, 2f), new Vector3(13f, 0.35f, 6f), c);
                    Part(Shape.Cube, body, new Vector3(1.3f, 2f, 7.5f), new Vector3(0.3f, 3.2f, 3f), dark);
                    Part(Shape.Cube, body, new Vector3(-1.3f, 2f, 7.5f), new Vector3(0.3f, 3.2f, 3f), dark);
                    Part(Shape.Cube, body, new Vector3(0, 0, 8f), new Vector3(7f, 0.25f, 2.5f), c);
                    // Missile rails under the wings.
                    for (int i = -2; i <= 2; i++)
                        if (i != 0) Part(Shape.Cube, body, new Vector3(i * 2.4f, -0.6f, 1f), new Vector3(0.35f, 0.35f, 4f), Colors.White);
                    break;
                case AircraftType.Awacs:
                    Part(Shape.Cube, body, Vector3.Zero, new Vector3(3.5f, 3.5f, 30f), c);
                    Part(Shape.Cube, body, new Vector3(0, 0.5f, 0), new Vector3(36f, 0.4f, 4.5f), c);
                    Part(Shape.Cube, body, new Vector3(0, 3f, 13f), new Vector3(0.4f, 5f, 3.5f), dark);
                    Part(Shape.Cube, body, new Vector3(0, 0.5f, 13.5f), new Vector3(12f, 0.3f, 2.5f), c);
                    var dome = new Spin { DegreesPerSecond = 60f, Position = new Vector3(0, 4.5f, 3f) };
                    body.AddChild(dome);
                    Part(Shape.Cylinder, dome, Vector3.Zero, new Vector3(10f, 0.6f, 10f), Colors.White);
                    Part(Shape.Cube, body, new Vector3(0, 3f, 3f), new Vector3(0.5f, 2f, 1.5f), dark);
                    break;
                case AircraftType.Stealth:
                    Color sc = c.Lerp(new Color(0.2f, 0.22f, 0.25f), 0.6f);
                    Part(Shape.Cube, body, Vector3.Zero, new Vector3(3f, 1.1f, 18f), sc);
                    Part(Shape.Cube, body, new Vector3(3.5f, 0, 2.5f), new Vector3(9f, 0.25f, 5f), sc, new Vector3(0, 30f, 0));
                    Part(Shape.Cube, body, new Vector3(-3.5f, 0, 2.5f), new Vector3(9f, 0.25f, 5f), sc, new Vector3(0, -30f, 0));
                    Part(Shape.Cube, body, new Vector3(1.2f, 1.3f, 7.5f), new Vector3(0.25f, 2.6f, 2.5f), sc, new Vector3(0, 0, -30f));
                    Part(Shape.Cube, body, new Vector3(-1.2f, 1.3f, 7.5f), new Vector3(0.25f, 2.6f, 2.5f), sc, new Vector3(0, 0, 30f));
                    break;
            }
            float noseZ = a.Type == AircraftType.Awacs ? 13f : 5f;
            Part(Shape.Sphere, body, new Vector3(0, 0.9f, -noseZ), new Vector3(1f, 0.8f, 2.6f), canopy);

            root.AddChild(new Trail
            {
                Name = "Trail",
                Position = new Vector3(0, 0, 12f * ModelScale),
                Life = 3f,
                Width = 4f,
                StartColor = new Color(1f, 1f, 1f, 0.35f),
                EndColor = new Color(1f, 1f, 1f, 0f),
            });
            return root;
        }

        public static Node3D BuildMissile(Missile m)
        {
            var root = new Node3D { Name = $"Missile {m.Id}" };
            var body = Part(Shape.Cube, root, Vector3.Zero, new Vector3(0.8f, 0.8f, 8f),
                m.Kind == MissileKind.Radar ? Colors.White : new Color(1f, 0.85f, 0.6f));
            body.Name = "Body";
            root.AddChild(new Trail
            {
                Name = "Trail",
                Life = m.Kind == MissileKind.Radar ? 8f : 5f,
                Width = 6f,
                StartColor = new Color(0.95f, 0.95f, 0.95f, 0.8f),
                EndColor = new Color(0.9f, 0.9f, 0.9f, 0f),
            });
            return root;
        }
    }

    public partial class Spin : Node3D
    {
        public float DegreesPerSecond = 90f;
        public override void _Process(double delta) => RotateObjectLocal(Vector3.Up, Mathf.DegToRad(DegreesPerSecond * (float)delta));
    }

    /// <summary>Short-lived effects: explosions, flares, chaff. Pooled for bullets.</summary>
    public sealed class FxSystem
    {
        private struct Fx
        {
            public Node3D Node;
            public float Age, Life, StartScale, EndScale;
            public Vector3 Velocity;
        }

        private readonly List<Fx> _fx = new List<Fx>();
        private readonly List<Node3D> _bulletPool = new List<Node3D>();
        private readonly Node3D _root;
        private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();

        public FxSystem(Node3D root) { _root = root; }

        public void Explosion(Vector3 pos, float size)
        {
            Spawn(pos, Vector3.Zero, size * 0.2f, size, 1.4f, new Color(1f, 0.55f, 0.15f));
            Spawn(pos, Vector3.Zero, size * 0.1f, size * 0.6f, 0.6f, new Color(1f, 0.95f, 0.6f));
        }

        public void Flare(Vector3 pos, Vector3 vel)
        {
            for (int i = 0; i < 2; i++)
                Spawn(pos, vel * 0.6f + InsideUnitSphere() * 30f + Vector3.Down * 20f, 6f, 2f, 2.5f, new Color(1f, 0.9f, 0.5f));
        }

        public void Chaff(Vector3 pos, Vector3 vel) => Spawn(pos, vel * 0.3f, 8f, 30f, 2.5f, new Color(0.75f, 0.75f, 0.8f));

        public void Spark(Vector3 pos) => Spawn(pos, Vector3.Zero, 4f, 10f, 0.25f, new Color(1f, 1f, 0.6f));

        private Vector3 InsideUnitSphere()
        {
            while (true)
            {
                var v = new Vector3(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f));
                if (v.LengthSquared() <= 1f) return v;
            }
        }

        private void Spawn(Vector3 pos, Vector3 vel, float s0, float s1, float life, Color color)
        {
            var node = Visuals.Part(Shape.Sphere, _root, pos, Vector3.One * s0, color, default, unshaded: true);
            _fx.Add(new Fx { Node = node, Life = life, StartScale = s0, EndScale = s1, Velocity = vel });
        }

        public void Update(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                f.Age += dt;
                if (f.Age >= f.Life)
                {
                    f.Node.QueueFree();
                    _fx.RemoveAt(i);
                    continue;
                }
                float t = f.Age / f.Life;
                float s = Mathf.Lerp(f.StartScale, f.EndScale, Mathf.Sqrt(t)) * (t > 0.7f ? Mathf.InverseLerp(1f, 0.7f, t) : 1f);
                f.Node.Scale = Vector3.One * Mathf.Max(0.01f, s);
                f.Node.Position += f.Velocity * dt;
                _fx[i] = f;
            }
        }

        /// <summary>Draw bullets as stretched tracers from a pool.</summary>
        public void SyncBullets(List<Bullet> bullets)
        {
            while (_bulletPool.Count < bullets.Count)
                _bulletPool.Add(Visuals.Part(Shape.Cube, _root, Vector3.Zero, new Vector3(0.6f, 0.6f, 25f), new Color(1f, 0.9f, 0.3f), default, unshaded: true));

            for (int i = 0; i < _bulletPool.Count; i++)
            {
                var node = _bulletPool[i];
                bool on = i < bullets.Count;
                node.Visible = on;
                if (!on) continue;
                var b = bullets[i];
                node.Position = b.Position.G();
                if (b.Velocity.LengthSquared() > 1f) node.Quaternion = Conv.Look(b.Velocity.G());
            }
        }

        public void Clear()
        {
            foreach (var f in _fx) if (GodotObject.IsInstanceValid(f.Node)) f.Node.QueueFree();
            _fx.Clear();
            foreach (var n in _bulletPool) n.Visible = false;
        }
    }
}
