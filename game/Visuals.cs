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

        /// <summary>
        /// A short-range heat seeker, a touch thicker than life so it reads from the cockpit: white body, dark seeker head,
        /// steering fins forward, bigger ones at the tail, and a flame ("Flame") for while the motor burns. Smoke: <see cref="SmokeFx"/>.
        /// </summary>
        public static Node3D BuildMissile(int id)
        {
            const float r = MissileRadius, half = 1.5f;
            var root = new Node3D { Name = $"Missile {id}" };
            root.AddChild(CarriedMissile());
            var flame = new Node3D { Name = "Flame", Position = new Vector3(0, 0, half + 0.1f) };
            root.AddChild(flame);
            Tube(flame, 0.05f, r * 2.2f, 3.6f, 1.8f, _fire ??= new ShaderMaterial { Shader = new Shader { Code = FireShader } });
            Tube(flame, 0.01f, r * 1.1f, 1.8f, 0.9f, Glow(new Color(2f, 1.8f, 1.5f)));
            flame.AddChild(new MeshInstance3D
            {
                Name = "Halo", Mesh = HaloMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = _halo ??= new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = FlareFx.GlowTexture(), AlbedoColor = new Color(1f, 0.7f, 0.35f),
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true,
                },
            });
            flame.AddChild(new MeshInstance3D
            {
                Name = "Core", Mesh = HaloMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = _core ??= new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = FlareFx.GlowTexture(), AlbedoColor = new Color(1.7f, 1.45f, 1.1f),
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, RenderPriority = 2, // over its own smoke
                },
            });
            flame.AddChild(new OmniLight3D { Name = "Light", LightColor = new Color(1f, 0.68f, 0.38f), OmniRange = 28f, Position = new Vector3(0, 0, 0.6f), Visible = false });
            return root;
        }

        public const float MissileRadius = 0.11f; // m
        private static ArrayMesh _missileMesh;

        /// <summary>The missile without its fire, as it hangs on a jet: one mesh, shared by all of them.</summary>
        public static MeshInstance3D CarriedMissile() => new MeshInstance3D { Mesh = _missileMesh ??= MissileMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

        private static ArrayMesh MissileMesh()
        {
            const float r = MissileRadius, half = 1.5f;
            var white = new Color(0.9f, 0.91f, 0.92f);
            var dark = new Color(0.1f, 0.11f, 0.13f);
            var parts = new Node3D();
            Tube(parts, r, r, 2f * half - 0.3f, 0.15f, Material(white, false));
            Tube(parts, r * 0.98f, r * 0.55f, 0.3f, -half + 0.15f, Material(dark, false));       // seeker head
            Part(Shape.Sphere, parts, new Vector3(0, 0, -half), Vector3.One * r * 1.1f, new Color(0.35f, 0.2f, 0.12f)); // its glass
            Tube(parts, r * 1.03f, r * 1.03f, 0.12f, -0.55f, Material(new Color(0.8f, 0.55f, 0.1f), false)); // the warhead's band
            Tube(parts, r * 0.85f, r * 0.6f, 0.1f, half + 0.05f, Material(dark, false));          // nozzle
            for (int i = 0; i < 4; i++)
            {
                Fin(parts, i * Mathf.Pi / 2f + Mathf.Pi / 4f, r, -0.95f, 0.32f, 0.26f, dark);
                Fin(parts, i * Mathf.Pi / 2f + Mathf.Pi / 4f, r, half - 0.3f, 0.55f, 0.36f, white);
            }
            // One surface a colour.
            var byColour = new Dictionary<Material, SurfaceTool>();
            foreach (var n in parts.GetChildren())
            {
                var part = (MeshInstance3D)n;
                if (!byColour.TryGetValue(part.MaterialOverride, out var st)) (byColour[part.MaterialOverride] = st = new SurfaceTool()).Begin(Mesh.PrimitiveType.Triangles);
                st.AppendFrom(part.Mesh, 0, part.Transform);
            }
            parts.Free();
            var mesh = new ArrayMesh();
            foreach (var (mat, st) in byColour) { st.SetMaterial(mat); st.Commit(mesh); }
            return mesh;
        }

        /// <summary>A 1,000 lb bomb, a touch thicker than life like the missile: olive, a yellow band at the nose, a boxed tail.</summary>
        public static Node3D BuildBomb(int id)
        {
            const float r = 0.26f, half = 1.5f;
            var olive = new Color(0.27f, 0.3f, 0.2f);
            var root = new Node3D { Name = $"Bomb {id}" };
            Tube(root, r, r, 1.5f, -0.1f, Material(olive, false));
            Tube(root, r, r * 0.25f, 0.7f, -half + 0.3f, Material(olive, false));
            Tube(root, r * 1.03f, r * 1.03f, 0.12f, -0.72f, Material(new Color(0.85f, 0.7f, 0.1f), false));
            Tube(root, r * 0.45f, r, 0.8f, half - 0.45f, Material(olive, false));
            for (int i = 0; i < 4; i++) Fin(root, i * Mathf.Pi / 2f + Mathf.Pi / 4f, r * 0.45f, half - 0.25f, 0.55f, 0.36f, olive);
            var brake = new Node3D { Name = "Brake", Visible = false };
            root.AddChild(brake);
            Tube(brake, r * 2.6f, r * 0.7f, 0.7f, half + 0.35f, Material(new Color(0.42f, 0.44f, 0.34f), false));
            return root;
        }

        /// <summary>The bomb's tail, open once it brakes.</summary>
        public static void ShowBrake(Node3D bomb, float age) => bomb.GetNode<Node3D>("Brake").Visible = age >= WeaponDefs.Bomb.RetardTime;

        /// <summary>
        /// The flame each frame: on with the motor, flickering, its glow never too small to see from <paramref name="eye"/>. As
        /// it lights (<paramref name="lit"/> s ago) it flashes, burns longer and fatter, and lights up the jet beside it.
        /// </summary>
        public static void ShowFlame(Node3D missile, bool burning, Vector3 eye, float lit)
        {
            var flame = missile.GetNode<Node3D>("Flame");
            flame.Visible = burning;
            if (!burning) return;
            float flash = Mathf.Exp(-lit / 0.09f), boost = Mathf.Exp(-lit / 0.35f);
            flame.Scale = new Vector3(1f + 1.5f * boost, 1f + 1.5f * boost, (float)GD.RandRange(0.8, 1.15) * (1f + 1.2f * boost));
            flame.GetNode<Node3D>("Halo").Scale = Vector3.One * (3f + 3f * boost + 11f * flash) * Mathf.Max(1f, eye.DistanceTo(missile.Position) / 150f);
            var core = flame.GetNode<Node3D>("Core"); // the white heart of the flash
            core.Visible = lit < 0.6f;
            core.Scale = Vector3.One * (1.2f * boost + 5f * flash);
            var light = flame.GetNode<OmniLight3D>("Light");
            light.Visible = lit < 1f && !Graphics.Simple;
            light.LightEnergy = (3f * boost + 14f * flash) * (float)GD.RandRange(0.8, 1.1);
        }

        private static readonly QuadMesh HaloMesh = new QuadMesh();
        private static StandardMaterial3D _halo, _core;
        private static ShaderMaterial _fire;

        // White-hot at the nozzle, orange toward the tip, soft at its edges.
        private const string FireShader = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
void fragment() {
    float t = UV.y * 2.0;                 // 0 at the nozzle, 1 at the tip
    float rim = pow(abs(dot(NORMAL, VIEW)), 1.6);
    vec3 col = mix(vec3(3.0, 2.3, 1.5), vec3(2.0, 0.6, 0.12), smoothstep(0.0, 0.6, t));
    ALBEDO = col * rim * (1.0 - smoothstep(0.35, 1.0, t));
}
";

        private static StandardMaterial3D Glow(Color c) => new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = c,
        };

        /// <summary>A tube or cone along Z round <paramref name="z"/>, from one radius at its back to another at its front.</summary>
        private static void Tube(Node3D parent, float back, float front, float length, float z, Material mat) => parent.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = front, BottomRadius = back, Height = length, RadialSegments = 12, Rings = 1 },
            MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0, z), Rotation = new Vector3(-Mathf.Pi / 2f, 0, 0), // its top toward the nose
        });

        /// <summary>A swept fin standing <paramref name="span"/> m off the body, its root <paramref name="chord"/> m long round <paramref name="z"/>.</summary>
        private static void Fin(Node3D parent, float roll, float r, float z, float chord, float span, Color c)
        {
            var out_ = Vector3.Up.Rotated(Vector3.Back, roll);
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { LeftToRight = 0.9f, Size = new Vector3(chord, span, 0.02f) }, // its tip at the back
                MaterialOverride = Material(c, false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(new Basis(Vector3.Back, out_, Vector3.Back.Cross(out_)), out_ * (r + span / 2f - 0.01f) + Vector3.Back * z),
            });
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

        private SmokeFx _smoke;

        /// <summary>Smoke from hit jets and missile motors.</summary>
        public SmokeFx Smoke => _smoke ??= new SmokeFx(_root);

        public void Clear()
        {
            foreach (var f in _fx) if (GodotObject.IsInstanceValid(f.Node)) f.Node.QueueFree();
            _fx.Clear();
            foreach (var n in _bulletPool) n.Visible = false;
            _flares?.Clear();
            _smoke?.Clear();
        }
    }
}
