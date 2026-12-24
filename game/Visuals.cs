using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    public enum Shape { Cube, Sphere }

    /// <summary>
    /// Simple art for weapons and effects, built from primitive meshes in code. Models face -Z (Godot's forward);
    /// see <see cref="Conv"/>. The jets are <see cref="JetModel"/> and the world is <see cref="FlightWorld"/>.
    /// </summary>
    public static class Visuals
    {
        public static readonly Color BlueTeam = new Color(0.30f, 0.55f, 1.00f);
        public static readonly Color RedTeam = new Color(1.00f, 0.32f, 0.25f);

        // Unit-sized meshes shared by every part; parts are sized by node scale.
        private static readonly BoxMesh CubeMesh = new BoxMesh();
        private static readonly SphereMesh SphereMesh = new SphereMesh { RadialSegments = 16, Rings = 8 };
        private static readonly Dictionary<Color, StandardMaterial3D> LitMaterials = new Dictionary<Color, StandardMaterial3D>();
        private static readonly Dictionary<Color, StandardMaterial3D> GlowMaterials = new Dictionary<Color, StandardMaterial3D>();

        /// <summary>
        /// Blue and red, then six more for a free-for-all, where every jet is its own team: apart from each other and from
        /// the HUD's own green, white and amber.
        /// </summary>
        private static readonly Color[] TeamColors =
        {
            BlueTeam, RedTeam, new Color(1.00f, 0.92f, 0.30f), new Color(0.70f, 0.40f, 1.00f),
            new Color(0.20f, 0.88f, 0.85f), new Color(1.00f, 0.50f, 0.80f), new Color(0.62f, 0.90f, 0.25f), new Color(0.80f, 0.52f, 0.30f),
        };

        public static Color TeamColor(int team) => TeamColors[team >= 0 && team < TeamColors.Length ? team : 1];

        private static Mesh MeshFor(Shape s) => s == Shape.Cube ? CubeMesh : SphereMesh;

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
        /// One primitive part. Cube is 1 m, sphere is 1 m across, before <paramref name="scale"/>.
        /// </summary>
        public static MeshInstance3D Part(Shape shape, Node3D parent, Vector3 pos, Vector3 scale, Color color, bool unshaded = false)
        {
            var mi = new MeshInstance3D
            {
                Mesh = MeshFor(shape),
                MaterialOverride = Material(color, unshaded),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = pos,
                Scale = scale,
            };
            parent.AddChild(mi);
            return mi;
        }

        // ------------------------------------------------------------------ weapons

        public static Node3D BuildMissile(Missile m)
        {
            var root = new Node3D { Name = $"Missile {m.Id}" };
            var body = Part(Shape.Cube, root, Vector3.Zero, new Vector3(0.25f, 0.25f, 3f), Colors.White);
            body.Name = "Body";
            root.AddChild(new Trail
            {
                Name = "Trail",
                Life = 8f,
                Width = 3f,
                StartColor = new Color(0.95f, 0.95f, 0.95f, 0.8f),
                EndColor = new Color(0.9f, 0.9f, 0.9f, 0f),
            });
            return root;
        }
    }

    /// <summary>Short-lived effects: explosions, sparks, flares. Pooled for bullets.</summary>
    public sealed class FxSystem
    {
        private struct Fx
        {
            public Node3D Node;
            public float Age, Life, StartScale, EndScale;
        }

        private readonly List<Fx> _fx = new List<Fx>();
        private readonly List<Node3D> _bulletPool = new List<Node3D>();
        private readonly Node3D _root;

        public FxSystem(Node3D root) { _root = root; }

        public void Explosion(Vector3 pos, float size)
        {
            Spawn(pos, size * 0.2f, size, 1.4f, new Color(1f, 0.55f, 0.15f));
            Spawn(pos, size * 0.1f, size * 0.6f, 0.6f, new Color(1f, 0.95f, 0.6f));
        }

        public void Spark(Vector3 pos) => Spawn(pos, 4f, 10f, 0.25f, new Color(1f, 1f, 0.6f));

        private void Spawn(Vector3 pos, float s0, float s1, float life, Color color)
        {
            var node = Visuals.Part(Shape.Sphere, _root, pos, Vector3.One * s0, color, unshaded: true);
            _fx.Add(new Fx { Node = node, Life = life, StartScale = s0, EndScale = s1 });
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
                _fx[i] = f;
            }
        }

        /// <summary>Draw bullets as stretched tracers, <paramref name="width"/> m thick, from a pool.</summary>
        public void SyncBullets(List<Bullet> bullets, float width = 0.6f)
        {
            while (_bulletPool.Count < bullets.Count)
                _bulletPool.Add(Visuals.Part(Shape.Cube, _root, Vector3.Zero, new Vector3(0.6f, 0.6f, 25f), new Color(1f, 0.9f, 0.3f), unshaded: true));

            for (int i = 0; i < _bulletPool.Count; i++)
            {
                var node = _bulletPool[i];
                bool on = i < bullets.Count;
                node.Visible = on;
                if (!on) continue;
                var b = bullets[i];
                node.Position = b.Position.G();
                if (b.Velocity.LengthSquared() > 1f) node.Quaternion = Conv.Look(b.Velocity.G());
                node.Scale = new Vector3(width, width, 25f);
            }
        }

        private FlareFx _flares;

        /// <summary>Flares: a glowing core and a thick, curling smoke trail each (<see cref="FlareFx"/>).</summary>
        /// <param name="draw">False: only lay and age the smoke (the debrief catching up after a jump).</param>
        public void SyncFlares(List<Flare> flares, float alpha, float dt, bool draw = true)
        {
            _flares ??= new FlareFx(_root);
            _flares.Sync(flares, alpha, dt, draw ? _root.GetViewport()?.GetCamera3D() : null);
        }

        private DamageSmokeFx _damage;

        /// <summary>Smoke from every hit jet, more the more it is hurt (<see cref="DamageSmokeFx"/>).</summary>
        public DamageSmokeFx DamageSmoke => _damage ??= new DamageSmokeFx(_root);

        public void Clear()
        {
            foreach (var f in _fx) if (GodotObject.IsInstanceValid(f.Node)) f.Node.QueueFree();
            _fx.Clear();
            foreach (var n in _bulletPool) n.Visible = false;
            _flares?.Clear();
            _damage?.Clear();
        }
    }
}
