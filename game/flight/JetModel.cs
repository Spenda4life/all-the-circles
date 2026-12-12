using System.Collections.Generic;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The jet, built from code at true size (15 m long, 11.5 m span), nose toward -Z. The control surfaces move with the
    /// flight computer's commands, the nozzle glows with power, and the burner, wingtip vortices, wing vapour and the
    /// vapour cone near Mach 1 come and go with the flight state.
    /// </summary>
    public partial class JetModel : Node3D
    {
        private Node3D _aileronL, _aileronR, _stabL, _stabR, _rudder, _flame;
        private Quaternion _aileronAxisL, _aileronAxisR, _stabAxis, _rudderAxis;
        private ShaderMaterial _flameMat, _vapourMat, _coneMat, _stallMat;
        private StandardMaterial3D _nozzleGlow;
        private OmniLight3D _burnerLight;
        private VortexTrail _tipL, _tipR;
        private float _flicker;
        private int _frames;

        /// <summary>Set before adding to the tree: the fin and rudder are painted this colour (team markings). Clear = grey.</summary>
        public Color Tint = new Color(0, 0, 0, 0);

        private static readonly Color Paint = new Color(0.47f, 0.5f, 0.54f), PaintDark = new Color(0.33f, 0.35f, 0.38f),
            Radome = new Color(0.3f, 0.31f, 0.33f), Metal = new Color(0.2f, 0.19f, 0.18f);

        public override void _Ready()
        {
            var paint = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.5f, Metallic = 0.15f, MetallicSpecular = 0.55f };

            // Fuselage: a lofted, slightly boxy body.
            var body = new MeshBuilder();
            body.Loft(64, 28, t =>
            {
                float z = -7.6f + 15f * t;
                float nose = Mathf.Clamp(t / 0.3f, 0f, 1f);
                float noseShape = Mathf.Pow(Mathf.Sin(nose * Mathf.Pi / 2f), 0.75f);
                float rx = 0.86f * noseShape + Smooth(0.27f, 0.42f, t) * 0.32f - Smooth(0.8f, 1f, t) * 0.56f;
                float ry = 0.7f * noseShape + Smooth(0.25f, 0.4f, t) * 0.08f - Smooth(0.82f, 1f, t) * 0.2f;
                float cy = -0.18f * (1f - nose) + 0.04f;
                Color c = t < 0.09f ? Radome : t > 0.95f ? Metal : Paint;
                return (z, rx, ry, cy, c);
            });
            AddMesh(body, paint, true);

            // Intakes along the lower sides, and a spine behind the canopy.
            foreach (int side in new[] { -1, 1 })
            {
                var intake = new MeshBuilder();
                intake.Loft(24, 16, t =>
                {
                    float open = Smooth(0f, 0.12f, t), close = 1f - Smooth(0.7f, 1f, t);
                    return (-2.6f + 7.2f * t, 0.42f * open * close + 0.02f, 0.5f * Mathf.Max(open, 0.6f) * close + 0.02f, -0.3f, t < 0.03f ? Metal : Paint);
                }, 1.02f * side);
                AddMesh(intake, paint, true);
            }
            var spine = new MeshBuilder();
            spine.Loft(24, 16, t =>
            {
                float s = Mathf.Sin(Mathf.Clamp(t, 0f, 1f) * Mathf.Pi);
                return (-2.2f + 9f * t, 0.42f * Mathf.Pow(s, 0.5f) + 0.01f, 0.32f * Mathf.Pow(s, 0.6f) + 0.01f, 0.62f, Paint);
            });
            AddMesh(spine, paint, true);

            // Canopy.
            var glass = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.08f, 0.1f, 0.12f), Metallic = 0.6f, Roughness = 0.06f,
                ClearcoatEnabled = true, Clearcoat = 1f, ClearcoatRoughness = 0.02f,
            };
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 },
                MaterialOverride = glass,
                Position = new Vector3(0f, 0.6f, -3.1f),
                Scale = new Vector3(0.48f, 0.5f, 1.75f),
            });

            // Wings: a 38° swept leading edge, straight trailing edge. Flaperons on the back 20%.
            Vector3 rootLE = new Vector3(0.9f, -0.12f, -1.3f), tipLE = new Vector3(5.75f, -0.12f, 2.5f);
            const float rootChord = 5.1f, tipChord = 1.35f;
            foreach (int side in new[] { -1, 1 })
            {
                var wing = new MeshBuilder();
                wing.Surface(M(rootLE, side), rootChord, M(tipLE, side), tipChord, Vector3.Up, 0.2f, 0.07f, 0f, 0.8f, Paint);
                AddMesh(wing, paint, true);

                Vector3 hingeRoot = M(rootLE, side) + Vector3.Back * rootChord * 0.8f, hingeTip = M(tipLE, side) + Vector3.Back * tipChord * 0.8f;
                var flap = new MeshBuilder();
                flap.Surface(M(rootLE, side) - hingeRoot, rootChord, M(tipLE, side) - hingeRoot, tipChord, Vector3.Up, 0.2f, 0.07f, 0.8f, 1f, PaintDark);
                var pivot = AddHinged(flap, paint, hingeRoot);
                var axis = new Quaternion(Vector3.Right, ((hingeTip - hingeRoot) * side).Normalized()); // rotate +X onto the hinge
                if (side < 0) { _aileronL = pivot; _aileronAxisL = axis; } else { _aileronR = pivot; _aileronAxisR = axis; }

                // Stabilators: all-moving, pivoting at 40% of the root chord.
                var stabPivot = new Vector3(0.7f * side, -0.05f, 5.95f);
                var stab = new MeshBuilder();
                stab.Surface(M(new Vector3(0.7f, -0.05f, 4.9f), side) - stabPivot, 2.6f, M(new Vector3(3.05f, -0.05f, 6.45f), side) - stabPivot, 1.0f,
                    Vector3.Up, 0.12f, 0.05f, 0f, 1f, Paint);
                var sp = AddHinged(stab, paint, stabPivot);
                if (side < 0) _stabL = sp; else _stabR = sp;
                _stabAxis = Quaternion.Identity;

                // Wingtip: navigation light and the vortex trail.
                var tip = M(tipLE, side) + Vector3.Back * tipChord * 0.5f;
                AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f },
                    MaterialOverride = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        AlbedoColor = side < 0 ? new Color(3f, 0.3f, 0.2f) : new Color(0.3f, 3f, 0.6f),
                    },
                    Position = tip + new Vector3(0.04f * side, 0f, -0.4f),
                });
                var trail = new VortexTrail { Position = tip + Vector3.Back * 0.6f };
                AddChild(trail);
                if (side < 0) _tipL = trail; else _tipR = trail;
            }

            // Fin and rudder.
            Vector3 finRoot = new Vector3(0f, 0.55f, 2.4f), finTip = new Vector3(0f, 3.55f, 5.3f);
            var fin = new MeshBuilder();
            Color finPaint = Tint.A > 0f ? Tint : Paint;
            fin.Surface(finRoot, 4.4f, finTip, 1.45f, Vector3.Right, 0.2f, 0.07f, 0f, 0.72f, finPaint);
            AddMesh(fin, paint, true);
            Vector3 rHinge = finRoot + Vector3.Back * 4.4f * 0.72f, rTip = finTip + Vector3.Back * 1.45f * 0.72f;
            var rud = new MeshBuilder();
            rud.Surface(finRoot - rHinge, 4.4f, finTip - rHinge, 1.45f, Vector3.Right, 0.2f, 0.07f, 0.72f, 1f, Tint.A > 0f ? Tint.Darkened(0.25f) : PaintDark);
            _rudder = AddHinged(rud, paint, rHinge);
            _rudderAxis = new Quaternion(Vector3.Up, (rTip - rHinge).Normalized());

            // Nozzle and its hot inside.
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.6f, Height = 1.1f, RadialSegments = 28, CapTop = false, CapBottom = false },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = Metal, Metallic = 0.8f, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
                Position = new Vector3(0f, 0.04f, 7.75f),
                RotationDegrees = new Vector3(90f, 0f, 0f),
            });
            _nozzleGlow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 0.12f, 0.03f) };
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.48f, BottomRadius = 0.48f, Height = 0.02f, RadialSegments = 24 },
                MaterialOverride = _nozzleGlow,
                Position = new Vector3(0f, 0.04f, 7.6f),
                RotationDegrees = new Vector3(90f, 0f, 0f),
            });

            BuildFlame();
            BuildVapour();
        }

        private static float Smooth(float a, float b, float t)
        {
            float x = Mathf.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        private static Vector3 M(Vector3 v, int side) => new Vector3(v.X * side, v.Y, v.Z);

        private void AddMesh(MeshBuilder b, Material m, bool shadow) => AddChild(new MeshInstance3D
        {
            Mesh = b.Build(),
            MaterialOverride = m,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });

        private Node3D AddHinged(MeshBuilder b, Material m, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = b.Build(), MaterialOverride = m });
            return pivot;
        }

        // ------------------------------------------------------------------ effects

        private void BuildFlame()
        {
            _flame = new Node3D { Position = new Vector3(0f, 0.04f, 8.25f), Visible = false };
            AddChild(_flame);
            _flameMat = new ShaderMaterial { Shader = new Shader { Code = FlameShader } };
            var cone = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.46f, Height = 1f, RadialSegments = 20, Rings = 8, CapTop = false, CapBottom = false };
            _flame.AddChild(new MeshInstance3D
            {
                Mesh = cone, MaterialOverride = _flameMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(90f, 0f, 0f), Position = new Vector3(0, 0, 0.5f),
            });
            _burnerLight = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.25f), OmniRange = 18f, LightEnergy = 0f, Position = new Vector3(0f, 0.04f, 9f) };
            AddChild(_burnerLight);
        }

        private const string FlameShader = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform float heat = 1.0;
uniform float flicker = 0.0;
void fragment() {
    float t = 1.0 - UV.y;                 // 0 at the nozzle, 1 at the tip
    float rim = pow(abs(dot(NORMAL, VIEW)), 1.4);
    float diamonds = 0.7 + 0.3 * cos(t * 34.0 - flicker * 2.0);
    vec3 core = mix(vec3(0.75, 0.8, 1.6), vec3(2.4, 1.1, 0.35), smoothstep(0.0, 0.35, t));
    vec3 col = mix(core, vec3(1.2, 0.35, 0.08), smoothstep(0.35, 1.0, t));
    float a = (1.0 - smoothstep(0.55, 1.0, t)) * rim * diamonds * heat;
    ALBEDO = col * a * 1.6;
}
";

        private void BuildVapour()
        {
            // A sheet over each wing that clouds up when pulling hard in damp air.
            _vapourMat = new ShaderMaterial { Shader = new Shader { Code = VapourShader } };
            _vapourMat.SetShaderParameter("noise", new NoiseTexture2D
            {
                Width = 128, Height = 128, Seamless = true,
                Noise = new FastNoiseLite { Frequency = 0.05f, FractalOctaves = 3 },
            });
            foreach (int side in new[] { -1, 1 })
            {
                var sheet = new MeshBuilder();
                Vector3 r = new Vector3(0.9f * side, 0.12f, -0.9f), t = new Vector3(5.2f * side, 0.06f, 2.6f);
                sheet.Sheet(r, r + Vector3.Back * 4.2f, t + Vector3.Back * 1.1f, t);
                AddChild(new MeshInstance3D { Mesh = sheet.Build(), MaterialOverride = _vapourMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }

            // Past the limit, into the stall: a thick cloud standing up off each wing and rolling back, as a jet makes
            // at a very high angle of attack. Big on purpose: it says from far off that this jet is dumping its energy.
            _stallMat = new ShaderMaterial { Shader = _vapourMat.Shader };
            _stallMat.SetShaderParameter("noise", _vapourMat.GetShaderParameter("noise"));
            foreach (int side in new[] { -1, 1 })
            {
                var cloud = new MeshBuilder();
                cloud.Sheet(new Vector3(0.9f * side, 0.5f, -1.4f), new Vector3(0.9f * side, 2.2f, 5.5f),
                            new Vector3(6f * side, 1.2f, 3.4f), new Vector3(6f * side, 0.3f, -0.6f));
                cloud.Sheet(new Vector3(2.8f * side, 0.1f, -0.9f), new Vector3(2.8f * side, 0.2f, 4.6f),
                            new Vector3(3.2f * side, 3.2f, 5.8f), new Vector3(3.2f * side, 1.9f, -0.2f));
                AddChild(new MeshInstance3D { Mesh = cloud.Build(), MaterialOverride = _stallMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }

            // The vapour cone: a shell around the middle of the jet near Mach 1.
            _coneMat = new ShaderMaterial { Shader = new Shader { Code = ConeShader } };
            _coneMat.SetShaderParameter("noise", _vapourMat.GetShaderParameter("noise"));
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1.2f, BottomRadius = 4.6f, Height = 6f, RadialSegments = 40, Rings = 6, CapTop = false, CapBottom = false },
                MaterialOverride = _coneMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                Position = new Vector3(0f, 0f, 0.8f),
            });
        }

        private const string VapourShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D noise : repeat_enable, filter_linear;
uniform float amount = 0.0;
void fragment() {
    float n = texture(noise, UV * vec2(1.0, 0.7) + vec2(0.0, TIME * 2.5)).r;
    float edge = smoothstep(0.0, 0.25, UV.x) * smoothstep(1.0, 0.6, UV.x) * smoothstep(0.0, 0.15, UV.y) * smoothstep(1.0, 0.8, UV.y);
    ALBEDO = vec3(0.95, 0.97, 1.0);
    ALPHA = clamp((n - 0.35) * 2.0, 0.0, 1.0) * edge * amount * 0.75;
}
";

        private const string ConeShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D noise : repeat_enable, filter_linear;
uniform float amount = 0.0;
void fragment() {
    float n = texture(noise, vec2(UV.x * 3.0, UV.y * 0.6 + TIME * 3.0)).r;
    float along = smoothstep(0.0, 0.5, UV.y) * smoothstep(1.0, 0.75, UV.y);
    float face = pow(abs(dot(NORMAL, VIEW)), 2.0); // fade where the shell is seen edge-on, so it has no outline
    ALBEDO = vec3(0.96, 0.98, 1.0);
    ALPHA = clamp((n - 0.35) * 2.0, 0.0, 1.0) * along * face * amount * 0.35;
}
";

        public void ClearTrails() { _tipL?.Clear(); _tipR?.Clear(); }

        /// <summary>Show the flight state: surfaces, power, vapour. Called every drawn frame.</summary>
        public void Show(FlightBody b, float dt, bool frozen)
        {
            Quaternion Hinge(Quaternion axis, float angle) => axis * new Quaternion(Vector3.Right, angle) * axis.Inverse();
            // Trailing edge down is positive about each hinge (see FlightBody for the signs of the commands).
            _aileronR.Quaternion = Hinge(_aileronAxisR, -b.Aileron);
            _aileronL.Quaternion = Hinge(_aileronAxisL, b.Aileron);
            _stabR.Quaternion = new Quaternion(Vector3.Right, -b.Elevator - 0.35f * b.Aileron);
            _stabL.Quaternion = new Quaternion(Vector3.Right, -b.Elevator + 0.35f * b.Aileron);
            _rudder.Quaternion = _rudderAxis * new Quaternion(Vector3.Up, -b.Rudder) * _rudderAxis.Inverse();

            float burner = Mathf.Clamp(b.Power - 1f, 0f, 1f) * (b.Fuel > 0f ? 1f : 0f);
            float dry = Mathf.Clamp(b.Power, 0f, 1f) * (b.Fuel > 0f ? 1f : 0f);
            if (!frozen) _flicker += dt * 30f;
            float wobble = 1f + 0.06f * Mathf.Sin(_flicker * 1.7f) + 0.04f * Mathf.Sin(_flicker * 3.1f);
            _frames++;
            _flame.Visible = burner > 0.02f || _frames < 4; // drawn for the first frames so its shader is ready before it's needed
            _flame.Scale = new Vector3(0.9f + 0.15f * burner, 0.9f + 0.15f * burner, (2.5f + 6.5f * burner) * wobble);
            _flameMat.SetShaderParameter("heat", Mathf.Clamp(burner * 1.4f, 0f, 1f));
            _flameMat.SetShaderParameter("flicker", _flicker);
            _burnerLight.LightEnergy = burner * 2.5f * wobble;
            _nozzleGlow.AlbedoColor = new Color(0.06f, 0.05f, 0.05f).Lerp(new Color(2.2f, 0.9f, 0.3f), burner).Lerp(new Color(0.35f, 0.12f, 0.05f), (1f - burner) * dry * 0.5f);

            // Vapour: more when pulling hard, at lower altitude (damper air), and at low speed for a given g.
            float damp = Mathf.Clamp(1.3f - b.Position.Y / 6000f, 0.25f, 1f);
            // Over the wing it also follows the angle of attack: from where the wing starts losing its suction (the drag
            // rise) to the stall it thickens, whatever the g, as long as the air is moving fast enough to show it.
            float q = 0.5f * Atmosphere.Density(b.Position.Y) * b.Speed * b.Speed;
            float air = Mathf.Clamp(q / 2500f, 0f, 1f);
            float bleed = Mathf.Clamp((Mathf.Abs(b.Alpha) - b.Frame.SuctionLossStart) / Mathf.Max(b.Frame.StallAngle - b.Frame.SuctionLossStart, 0.01f), 0f, 1f) * air;
            _vapourMat.SetShaderParameter("amount", Mathf.Max(Mathf.Clamp((b.G - 4.5f) / 3f, 0f, 1f), bleed) * damp);
            _stallMat.SetShaderParameter("amount", Mathf.Max(b.PastLimit, b.Stall) * air * Mathf.Max(damp, 0.6f));
            float m = b.Mach;
            _coneMat.SetShaderParameter("amount", Mathf.Clamp(1f - Mathf.Abs(m - 0.99f) / 0.05f, 0f, 1f) * damp);
            float vortex = Mathf.Clamp((b.G - 3f) / 3f, 0f, 1f) * damp;
            _tipL.Strength = _tipR.Strength = vortex;
        }
    }

    /// <summary>A white thread from a wingtip under g. Each point keeps the strength it was laid with and fades out.</summary>
    public partial class VortexTrail : Node3D
    {
        public float Strength;
        private const float Life = 0.9f;
        private struct P { public Vector3 Pos; public double Time; public float A; }
        private readonly List<P> _pts = new List<P>();
        private ImmediateMesh _mesh;
        private static StandardMaterial3D _mat;

        public override void _Ready()
        {
            _mat ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _mesh = new ImmediateMesh();
            var mi = new MeshInstance3D { Mesh = _mesh, MaterialOverride = _mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true };
            AddChild(mi);
            mi.GlobalTransform = Transform3D.Identity;
        }

        public void Clear() => _pts.Clear();

        public override void _Process(double delta)
        {
            double now = Time.GetTicksMsec() / 1000.0;
            while (_pts.Count > 0 && now - _pts[0].Time > Life) _pts.RemoveAt(0);
            Vector3 head = GlobalPosition;
            if (Strength > 0.01f || (_pts.Count > 0 && _pts[^1].A > 0.01f))
                if (_pts.Count == 0 || _pts[^1].Pos.DistanceTo(head) > 3f)
                    _pts.Add(new P { Pos = head, Time = now, A = Strength });
            _mesh.ClearSurfaces();
            var cam = GetViewport().GetCamera3D();
            if (cam == null || _pts.Count < 2) return;
            _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i < _pts.Count; i++)
            {
                var p = _pts[i];
                Vector3 along = _pts[Mathf.Min(i + 1, _pts.Count - 1)].Pos - _pts[Mathf.Max(i - 1, 0)].Pos;
                Vector3 side = along.Cross(cam.GlobalPosition - p.Pos);
                float age = (float)((now - p.Time) / Life);
                side = side.LengthSquared() > 1e-6f ? side.Normalized() * (0.05f + age * 0.22f) : Vector3.Zero;
                float near = Mathf.Clamp((cam.GlobalPosition.DistanceTo(p.Pos) - 6f) / 20f, 0f, 1f);
                var c = new Color(1f, 1f, 1f, p.A * 0.28f * (1f - age) * (1f - age) * near * Mathf.Clamp(i / 3f, 0f, 1f));
                _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(p.Pos + side);
                _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(p.Pos - side);
            }
            _mesh.SurfaceEnd();
        }
    }

    /// <summary>Small mesh builder that orients every triangle outward and smooths normals within each part.</summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _i = new List<int>();

        public int Add(Vector3 p, Color c, Vector2 uv = default)
        {
            _v.Add(p); _n.Add(Vector3.Zero); _c.Add(c); _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>A triangle facing <paramref name="outward"/>. Godot's front faces are clockwise seen from the front.</summary>
        public void Tri(int a, int b, int c, Vector3 outward)
        {
            Vector3 n = (_v[b] - _v[a]).Cross(_v[c] - _v[a]);
            if (n.Dot(outward) > 0f) { (b, c) = (c, b); n = -n; }
            // n now points inward (counter-clockwise normal of a clockwise front face); the shading normal is the opposite.
            _n[a] -= n; _n[b] -= n; _n[c] -= n;
            _i.Add(a); _i.Add(b); _i.Add(c);
        }

        public void Quad(int a, int b, int c, int d, Vector3 outward) { Tri(a, b, c, outward); Tri(a, c, d, outward); }

        /// <summary>A body of revolution-ish: rings of super-ellipses along Z.</summary>
        public void Loft(int along, int around, System.Func<float, (float z, float rx, float ry, float cy, Color c)> section, float cx = 0f)
        {
            int start = _v.Count;
            var centres = new Vector3[along + 1];
            for (int i = 0; i <= along; i++)
            {
                float t = i / (float)along;
                var (z, rx, ry, cy, col) = section(t);
                centres[i] = new Vector3(cx, cy, z);
                for (int j = 0; j < around; j++)
                {
                    float a = j * Mathf.Tau / around;
                    float ca = Mathf.Cos(a), sy = Mathf.Sin(a);
                    float px = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.8f), py = Mathf.Sign(sy) * Mathf.Pow(Mathf.Abs(sy), 0.8f);
                    Add(new Vector3(cx + px * rx, cy + py * ry, z), col);
                }
            }
            for (int i = 0; i < along; i++)
            for (int j = 0; j < around; j++)
            {
                int a = start + i * around + j, b = start + i * around + (j + 1) % around;
                int c = b + around, d = a + around;
                Vector3 mid = (_v[a] + _v[c]) * 0.5f;
                Quad(a, b, c, d, mid - new Vector3(cx, (centres[i].Y + centres[i + 1].Y) * 0.5f, mid.Z));
            }
            // Close the back end.
            int last = start + along * around;
            int hub = Add(centres[along], _c[last]);
            for (int j = 0; j < around; j++) Tri(last + j, last + (j + 1) % around, hub, Vector3.Back);
        }

        /// <summary>
        /// A lifting surface between two chord lines, with a symmetric airfoil section. <paramref name="thick"/> is the
        /// direction of thickness. Only the part between chord fractions <paramref name="c0"/> and <paramref name="c1"/> is built.
        /// </summary>
        public void Surface(Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, Vector3 thick, float rootT, float tipT, float c0, float c1, Color col)
        {
            const int chordSteps = 14, spanSteps = 6;
            Vector3 chordDir = Vector3.Back;
            float Half(float c, float t) => 5f * t * (0.2969f * Mathf.Sqrt(c) - 0.126f * c - 0.3516f * c * c + 0.2843f * c * c * c - 0.1036f * c * c * c * c) / 0.1f * 0.5f;
            int start = _v.Count, ring = chordSteps * 2 + 1;
            for (int s = 0; s <= spanSteps; s++)
            {
                float f = s / (float)spanSteps;
                Vector3 le = rootLE.Lerp(tipLE, f);
                float chord = Mathf.Lerp(rootChord, tipChord, f), t = Mathf.Lerp(rootT, tipT, f);
                for (int k = 0; k < ring; k++)
                {
                    // Around the section: top from c1 to c0, then bottom from c0 to c1 (cosine spacing).
                    int q = k <= chordSteps ? chordSteps - k : k - chordSteps;
                    float c = c0 + (c1 - c0) * (0.5f - 0.5f * Mathf.Cos(Mathf.Pi * q / chordSteps));
                    float sgn = k <= chordSteps ? 1f : -1f;
                    Add(le + chordDir * c * chord + thick * sgn * Half(c, t), col);
                }
            }
            Vector3 span = (tipLE - rootLE).Normalized();
            for (int s = 0; s < spanSteps; s++)
            for (int k = 0; k < ring - 1; k++)
            {
                int a = start + s * ring + k, b = a + 1, c = b + ring, d = a + ring;
                Quad(a, b, c, d, k < chordSteps ? thick : -thick);
            }
            // Tip cap, and the cut faces at c0 and c1.
            int tip = start + spanSteps * ring;
            for (int k = 0; k < chordSteps; k++)
                Quad(tip + k, tip + k + 1, tip + ring - 2 - k, tip + ring - 1 - k, span);
            int root = start;
            for (int k = 0; k < chordSteps; k++)
                Quad(root + k, root + k + 1, root + ring - 2 - k, root + ring - 1 - k, -span);
            for (int s = 0; s < spanSteps; s++)
            {
                int a = start + s * ring, b = start + s * ring + ring - 1;
                Quad(a, a + ring, b + ring, b, chordDir);
            }
        }

        /// <summary>A flat quad with UVs 0..1, double-sided by its material.</summary>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i0 = Add(a, Colors.White, new Vector2(0, 0)), i1 = Add(b, Colors.White, new Vector2(0, 1));
            int i2 = Add(c, Colors.White, new Vector2(1, 1)), i3 = Add(d, Colors.White, new Vector2(1, 0));
            Quad(i0, i1, i2, i3, Vector3.Up);
        }

        public ArrayMesh Build()
        {
            var normals = new Vector3[_n.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = _n[i].LengthSquared() > 0f ? _n[i].Normalized() : Vector3.Up;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
