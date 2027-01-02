using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// A jet at true size with the nose toward -Z. The rate jet (<see cref="JetLook.F16Model"/>, 15 m long, 10 m span) and
    /// the radius jet (<see cref="JetLook.SuperHornetModel"/>, 18.3 m, 13 m) come from model files (<see cref="JetMesh"/>).
    /// The looks built in code are kept, though no jet in a match has used them since 2026-12-23 (the flight test still flies the F-16): <see cref="JetLook.F16"/>,
    /// <see cref="JetLook.Mirage2000"/> and <see cref="JetLook.SuperHornet"/>.
    /// The control surfaces move with the flight computer's commands, the nozzles glow with power, and the burner, wingtip
    /// vortices, wing vapour and the vapour cone near Mach 1 come and go with the flight state.
    /// </summary>
    public partial class JetModel : Node3D
    {
        private Node3D _aileronL, _aileronR, _stabL, _stabR;
        private Quaternion _aileronAxisL, _aileronAxisR;
        private readonly List<(Node3D pivot, Quaternion axis)> _rudders = new List<(Node3D, Quaternion)>();
        private readonly List<Node3D> _flames = new List<Node3D>();
        private ShaderMaterial _flameMat, _coneMat;
        private WingVapour _vapour;
        private MeshInstance3D _cone;
        private StandardMaterial3D _nozzleGlow;
        private OmniLight3D _burnerLight;
        private VortexTrail _tipL, _tipR;
        private float _flicker;
        private int _frames;

        /// <summary>Set before adding to the tree: the fins and rudders are painted this colour (team markings). Clear = grey.</summary>
        public Color Tint = new Color(0, 0, 0, 0);
        /// <summary>Set before adding to the tree: which jet to draw.</summary>
        public JetLook Look = JetLook.F16;

        // Wing planform of the built look (right side), for the wing vapour.
        private Vector3 _wingRootLE, _wingTipLE;
        private float _wingRootChord, _wingTipChord;

        private static readonly Color Paint = new Color(0.47f, 0.5f, 0.54f), PaintDark = new Color(0.33f, 0.35f, 0.38f),
            Radome = new Color(0.3f, 0.31f, 0.33f), Metal = new Color(0.2f, 0.19f, 0.18f), Inlet = new Color(0.08f, 0.08f, 0.09f);
        private static readonly Color HornetPaint = new Color(0.52f, 0.55f, 0.58f), HornetDark = new Color(0.38f, 0.41f, 0.44f);

        private Material _paint, _glass;
        private readonly List<Node3D> _fxBurner = new List<Node3D>();
        private ShaderMaterial _diamondMat, _hazeMat;

        // Where the missiles hang, the last to be fired first: the wingtips, then a pylon under each wing.
        private readonly List<Vector3> _stations = new List<Vector3>();
        private readonly List<MeshInstance3D> _carried = new List<MeshInstance3D>();

        /// <summary>The place on the jet of missile <paramref name="i"/>, counted from 0 up: also where one was fired from that left this many.</summary>
        public Vector3 Station(int i) => _stations.Count == 0 ? new Vector3(0f, -1f, 0f) : _stations[Mathf.Clamp(i, 0, _stations.Count - 1)];

        /// <summary>How many it still carries (the ones past its last place aren't drawn).</summary>
        public int Missiles { set { for (int i = 0; i < _carried.Count; i++) _carried[i].Visible = i < value; } }

        /// <summary>A pylon under the wing, its top at <paramref name="at"/>, and the missile on it.</summary>
        private void AddPylon(Vector3 at)
        {
            const float height = 0.34f;
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.09f, height, 1.5f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = PaintDark, Roughness = 0.5f }, Position = at + Vector3.Down * height / 2f });
            _stations.Add(at + new Vector3(0f, -height - Visuals.MissileRadius, -0.35f));
        }

        public override void _Ready()
        {
            _paint = !JetStyle.Detail
                ? new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.5f, Metallic = Graphics.Simple ? 0f : 0.15f, MetallicSpecular = Graphics.Simple ? 0.2f : 0.55f }
                : JetStyle.Skin(Look, Tint);
            float size;
            if (Look == JetLook.SuperHornet) { BuildSuperHornet(); size = 1.2f; }
            else if (Look == JetLook.Mirage2000) { BuildMirage(); size = 1f; }
            else if (Look == JetLook.F16Model || Look == JetLook.SuperHornetModel) { BuildFromFile(); size = Look == JetLook.SuperHornetModel ? 1.2f : 1f; }
            else { BuildF16(); size = 1f; }
            foreach (var at in _stations)
            {
                var m = Visuals.CarriedMissile();
                m.Position = at;
                AddChild(m);
                _carried.Add(m);
            }
            BuildVapour(size);
            _sweepMat = new ShaderMaterial { Shader = new Shader { Code = SweepShader } };
            foreach (var n in FindChildren("*", "MeshInstance3D", true, false))
                if (n is MeshInstance3D { MaterialOverride: { } m } mi && (m == _paint || m == _glass)) _skin.Add(mi);
            SetSweepOverlay(true); // on for the first frames so its shader is ready before it's needed
        }

        // ------------------------------------------------------------------ from model files

        private const string F16File = "res://game/models/f16.jet", HornetFile = "res://game/models/f18f.jet";

        private void BuildFromFile()
        {
            bool f18 = Look == JetLook.SuperHornetModel;
            Color paint = f18 ? new Color(0.43f, 0.455f, 0.48f) : Paint, dark = new Color(0.05f, 0.05f, 0.055f);
            Color team = Tint.A > 0f ? Tint : paint;
            Color Colour(JetMesh.Paint p) => p switch
            {
                JetMesh.Paint.Dark => PaintDark, JetMesh.Paint.Radome => f18 ? paint * 0.85f : Radome, JetMesh.Paint.Metal => Metal,
                JetMesh.Paint.Inlet => Inlet, JetMesh.Paint.Fin => team, JetMesh.Paint.Rudder => team.Darkened(0.25f),
                JetMesh.Paint.Frame => dark, JetMesh.Paint.Seat => new Color(0.24f, 0.24f, 0.25f), JetMesh.Paint.DarkMetal => dark, _ => paint,
            };
            var glass = _glass = JetStyle.Glass(f18 ? new Color(0.08f, 0.1f, 0.12f) : new Color(0.32f, 0.26f, 0.12f));
            foreach (var part in JetMesh.Load(f18 ? HornetFile : F16File))
            {
                var pivot = new Node3D { Position = part.Pivot, Name = part.Name.Length > 0 ? part.Name : "airframe" };
                AddChild(pivot);
                bool see = part.Name == "glass";
                pivot.AddChild(new MeshInstance3D
                {
                    Mesh = part.Build(Colour), MaterialOverride = see ? glass : _paint,
                    CastShadow = see ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
                });
                var hinge = new Quaternion(Vector3.Right, part.Axis);
                switch (part.Name)
                {
                    case "aileronL": _aileronL = pivot; _aileronAxisL = hinge; break;
                    case "aileronR": _aileronR = pivot; _aileronAxisR = hinge; break;
                    case "stabL": _stabL = pivot; break;
                    case "stabR": _stabR = pivot; break;
                    case "rudder": case "rudderL": case "rudderR": _rudders.Add((pivot, new Quaternion(Vector3.Up, part.Axis))); break;
                }
            }
            // What the files don't have: pilots, tip missiles and lights, and the fire.
            if (f18)
            {
                _wingRootLE = new Vector3(1.85f, 0.4f, 0.05f); _wingTipLE = new Vector3(6.3f, 0.15f, 2.6f); _wingRootChord = 4.2f; _wingTipChord = 1.6f;
                JetStyle.Pilot(this, new Vector3(0f, 1.05f, -3.92f), false);
                JetStyle.Pilot(this, new Vector3(0f, 1.17f, -2.55f), false);
                foreach (int side in new[] { -1, 1 })
                {
                    TipStores(side, new Vector3(6.62f * side, 0.2f, 2.65f), 2.8f);
                    AddExhaust(new Vector3(0.448f * side, 0.09f, 7.4f), 0.36f, new Vector3(0.448f * side, 0.09f, 8.25f), 0.36f);
                }
                foreach (int side in new[] { -1, 1 }) AddPylon(new Vector3(4.3f * side, 0.2f, 2.5f));
            }
            else
            {
                _wingRootLE = new Vector3(1.47f, 0f, -0.67f); _wingTipLE = new Vector3(4.8f, -0.03f, 2.0f); _wingRootChord = 4f; _wingTipChord = 1.35f;
                JetStyle.Pilot(this, new Vector3(0f, 0.86f, -3.6f), true);
                foreach (int side in new[] { -1, 1 }) TipStores(side, new Vector3(5.12f * side, 0.08f, 2.27f), 2.8f);
                foreach (int side in new[] { -1, 1 }) AddPylon(new Vector3(3.3f * side, 0f, 1.6f));
                AddExhaust(new Vector3(0f, 0.04f, 6.3f), 0.42f, new Vector3(0f, 0.04f, 7.1f), 0.43f);
            }
        }

        // ------------------------------------------------------------------ F-16

        private void BuildF16()
        {
            // Fuselage: a pointed radome, then the body widening into the strakes and tapering to one nozzle.
            var body = new MeshBuilder();
            body.Loft(64, 28, t =>
            {
                float z = -7.55f + 14.9f * t;
                float nose = Mathf.Clamp(t / 0.32f, 0f, 1f);
                float noseShape = Mathf.Pow(Mathf.Sin(nose * Mathf.Pi / 2f), 0.7f);
                float rx = 0.62f * noseShape + Smooth(0.25f, 0.42f, t) * 0.26f - Smooth(0.78f, 1f, t) * 0.36f;
                float ry = 0.62f * noseShape + Smooth(0.3f, 0.45f, t) * 0.05f - Smooth(0.8f, 1f, t) * 0.15f;
                float cy = -0.1f * (1f - nose);
                Color c = t < 0.1f ? Radome : t > 0.96f ? Metal : Paint;
                return (z, rx, ry, cy, c);
            });
            AddMesh(body);

            // The chin intake under the cockpit, fairing into the belly.
            var intake = new MeshBuilder();
            intake.Loft(28, 18, t =>
            {
                float open = Smooth(0f, 0.04f, t), fair = Smooth(0.5f, 1f, t);
                return (-3.1f + 6f * t, (0.6f - 0.25f * fair) * open + 0.02f, (0.42f - 0.3f * fair) * open + 0.02f, -0.62f + 0.35f * fair, t < 0.04f ? Inlet : Paint);
            });
            AddMesh(intake);

            // Dorsal spine from behind the canopy to the fin.
            AddSpine(-2.5f, 8f, 0.48f, 0.4f, 0.3f, Paint);
            AddCanopy(new Vector3(0f, 0.62f, -4.15f), new Vector3(0.44f, 0.5f, 1.85f), new Color(0.32f, 0.26f, 0.12f)); // gold tint

            // Wings: 40° leading edge, unswept trailing edge, flaperons on the back 22%. The strakes run forward to the cockpit.
            Vector3 rootLE = new Vector3(0.8f, -0.05f, -1.07f), tipLE = new Vector3(4.7f, -0.05f, 2.2f);
            foreach (int side in new[] { -1, 1 })
            {
                AddWing(side, rootLE, 4.37f, tipLE, 1.1f, 0.09f, 0.035f, 0.78f, Paint, PaintDark);
                var strake = new MeshBuilder();
                strake.Surface(M(new Vector3(0.62f, -0.02f, -4.4f), side), 6.6f, M(new Vector3(1.3f, -0.04f, -0.6f), side), 2.6f, Vector3.Up, 0.03f, 0.04f, 0f, 1f, Paint);
                AddMesh(strake);

                // All-moving stabilators with 10° anhedral, pivoting at 40% of the root chord.
                AddStab(side, new Vector3(0.7f, -0.1f, 4.55f), 2.55f, new Vector3(2.85f, -0.48f, 6.4f), 0.95f, 0.05f, 0.025f, Paint);

                // Ventral fins under the tail, canted out.
                var ventral = new MeshBuilder();
                ventral.Surface(M(new Vector3(0.45f, -0.45f, 3.2f), side), 1.7f, M(new Vector3(0.72f, -1.15f, 4.2f), side), 0.9f,
                    new Vector3(0.96f * side, 0.28f, 0f), 0.03f, 0.015f, 0f, 1f, PaintDark);
                AddMesh(ventral);

                AddTip(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.1f, 3f);
            }

            // One big fin, 47° leading edge, rudder on the back 28%.
            AddFin(new Vector3(0f, 0.55f, 2.4f), 4.1f, new Vector3(0f, 3.55f, 5.6f), 1.25f, Vector3.Right, 0.08f, 0.035f, 0.72f);

            AddNozzle(new Vector3(0f, 0f, 7.35f), 0.5f, 1.1f);
        }

        // ------------------------------------------------------------------ Super Hornet

        private void BuildSuperHornet()
        {
            // Proportions from the F/A-18F (18.3 m long, 13.6 m span): nose to z = -9.15, wing root leading edge 44% back,
            // a near-straight trailing edge, twin canted fins over the back of the wing, big stabilators by the nozzles.
            var body = new MeshBuilder();
            body.Loft(72, 28, t =>
            {
                float z = -9.15f + 17.5f * t;
                float nose = Mathf.Clamp(t / 0.3f, 0f, 1f);
                float noseShape = Mathf.Pow(Mathf.Sin(nose * Mathf.Pi / 2f), 0.65f);
                float rx = 0.56f * noseShape + Smooth(0.26f, 0.42f, t) * 0.36f - Smooth(0.62f, 1f, t) * 0.5f;
                float ry = 0.62f * noseShape + Smooth(0.25f, 0.4f, t) * 0.3f - Smooth(0.6f, 1f, t) * 0.55f;
                float cy = -0.18f * (1f - noseShape) + 0.02f - Smooth(0.25f, 0.4f, t) * 0.08f;
                Color c = t < 0.1f ? Radome : HornetPaint;
                return (z, rx, ry, cy, c);
            });
            AddMesh(body);

            foreach (int side in new[] { -1, 1 })
            {
                // Engine nacelles side by side under the wing, out to two nozzles close together.
                var nacelle = new MeshBuilder();
                nacelle.Loft(36, 20, t =>
                {
                    float grow = Smooth(0f, 0.12f, t), taper = Smooth(0.62f, 1f, t);
                    return (-2.2f + 10.9f * t, 0.3f + 0.36f * grow - 0.2f * taper, 0.3f + 0.42f * grow - 0.22f * taper, -0.12f + 0.06f * taper, t > 0.96f ? Metal : HornetPaint);
                }, 0.72f * side);
                AddMesh(nacelle);

                // D-shaped intakes under the LEX, set off the fuselage, fairing back into the nacelles.
                var intake = new MeshBuilder();
                intake.Loft(24, 16, t =>
                {
                    float open = Smooth(0f, 0.05f, t), fair = Smooth(0.45f, 1f, t);
                    return (-2.4f + 4.2f * t, (0.36f - 0.1f * fair) * open + 0.02f, (0.48f - 0.12f * fair) * open + 0.02f, -0.34f + 0.12f * fair, t < 0.05f ? Inlet : HornetPaint);
                }, 1.18f * side);
                AddMesh(intake);

                // The leading-edge extension: from beside the windscreen, a slow curve out, then fast to the wing.
                var lex = new MeshBuilder();
                lex.Surface(M(new Vector3(0.5f, 0.24f, -5.7f), side), 6.3f, M(new Vector3(1.05f, 0.2f, -3.3f), side), 4.4f, Vector3.Up, 0.03f, 0.05f, 0f, 1f, HornetPaint);
                lex.Surface(M(new Vector3(1.05f, 0.2f, -3.3f), side), 4.4f, M(new Vector3(1.7f, 0.14f, -1.6f), side), 3.0f, Vector3.Up, 0.05f, 0.06f, 0f, 1f, HornetPaint);
                lex.Surface(M(new Vector3(1.7f, 0.14f, -1.6f), side), 3.0f, M(new Vector3(2.3f, 0.06f, -0.6f), side), 2.4f, Vector3.Up, 0.06f, 0.07f, 0f, 1f, HornetPaint);
                AddMesh(lex);

                // Wings: 28 deg leading edge, 4.9 m root chord, 1.75 m tip; trailing edge nearly straight; flaps on the back 25%.
                Vector3 rootLE = new Vector3(1.25f, 0.02f, -1.15f), tipLE = new Vector3(6.4f, 0.02f, 1.59f);
                AddWing(side, rootLE, 4.9f, tipLE, 1.75f, 0.14f, 0.05f, 0.75f, HornetPaint, HornetDark);
                AddTip(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.75f, 3f);

                // Stabilators beside the nozzles: 43 deg leading edge, slight anhedral.
                AddStab(side, new Vector3(1.15f, -0.12f, 5.6f), 3.0f, new Vector3(3.75f, -0.28f, 8.0f), 1.0f, 0.07f, 0.03f, HornetPaint);

                // Twin fins canted out 20 deg on top of the nacelles, from over the wing's trailing edge to the stabilators.
                var cant = new Vector3(Mathf.Sin(Mathf.DegToRad(20f)) * side, Mathf.Cos(Mathf.DegToRad(20f)), 0f);
                Vector3 finRoot = new Vector3(1.0f * side, 0.55f, 1.7f);
                AddFin(finRoot, 3.9f, finRoot + cant * 2.65f + new Vector3(0f, 0f, 2.1f), 1.5f, new Vector3(cant.Y * side, -cant.X * side, 0f), 0.08f, 0.035f, 0.7f);

                AddNozzle(new Vector3(0.6f * side, -0.08f, 8.75f), 0.44f, 0.9f);
            }

            // Spine from the back of the canopy, wide and flat, over the engines to between the fins.
            AddSpine(-2.4f, 8.8f, 0.55f, 0.66f, 0.38f, HornetPaint);
            AddCanopy(new Vector3(0f, 0.6f, -5.6f), new Vector3(0.46f, 0.5f, 1.8f), new Color(0.08f, 0.1f, 0.12f));
        }

        // ------------------------------------------------------------------ Mirage 2000 (the rate jet)

        private void BuildMirage()
        {
            // Mirage 2000: 14.4 m long, 9.1 m span. A tailless 58 deg delta, half-cone intakes with shock cones, one tall
            // fin, a long nose with a pitot probe. Nose at z = -7.2.
            var body = new MeshBuilder();
            body.Loft(64, 28, t =>
            {
                float z = -7.2f + 14.1f * t;
                float nose = Mathf.Clamp(t / 0.33f, 0f, 1f);
                float noseShape = Mathf.Pow(Mathf.Sin(nose * Mathf.Pi / 2f), 0.7f);
                float rx = 0.56f * noseShape + Smooth(0.3f, 0.45f, t) * 0.1f - Smooth(0.7f, 1f, t) * 0.12f;
                float ry = 0.62f * noseShape + Smooth(0.3f, 0.45f, t) * 0.08f - Smooth(0.75f, 1f, t) * 0.2f;
                float cy = -0.12f * (1f - noseShape);
                Color c = t < 0.11f ? Radome : t > 0.97f ? Metal : Paint;
                return (z, rx, ry, cy, c);
            });
            AddMesh(body);
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.02f, Height = 1.1f, RadialSegments = 8 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = Metal, Metallic = 0.8f, Roughness = 0.3f },
                Position = new Vector3(0f, 0f, -7.7f), RotationDegrees = new Vector3(-90f, 0f, 0f),
            });

            foreach (int side in new[] { -1, 1 })
            {
                // Half-cone intakes either side of the cockpit, fairing into the wing roots.
                var intake = new MeshBuilder();
                intake.Loft(28, 18, t =>
                {
                    float open = Smooth(0f, 0.04f, t), fair = Smooth(0.55f, 1f, t);
                    return (-2.3f + 5.0f * t, (0.42f - 0.2f * fair) * open + 0.02f, (0.55f - 0.25f * fair) * open + 0.02f, -0.05f - 0.05f * fair, t < 0.04f ? Inlet : Paint);
                }, 0.72f * side);
                AddMesh(intake);
                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.26f, Height = 0.7f, RadialSegments = 16 },
                    MaterialOverride = _paint,
                    Position = new Vector3(0.62f * side, -0.05f, -2.45f), RotationDegrees = new Vector3(-90f, 0f, 0f),
                });

                // Small fixed strakes on the intakes just ahead of the wing.
                var strake = new MeshBuilder();
                strake.Surface(M(new Vector3(1.05f, 0.25f, -1.9f), side), 1.1f, M(new Vector3(1.55f, 0.27f, -1.25f), side), 0.35f, Vector3.Up, 0.02f, 0.01f, 0f, 1f, Paint);
                AddMesh(strake);

                // The delta: 58 deg leading edge, 7.4 m root chord, elevons on the back 18%.
                Vector3 rootLE = new Vector3(0.7f, -0.22f, -1.4f), tipLE = new Vector3(4.45f, -0.22f, 4.6f);
                AddWing(side, rootLE, 7.6f, tipLE, 1.0f, 0.24f, 0.035f, 0.82f, Paint, PaintDark);
                AddTip(side, tipLE + new Vector3(0.1f, 0f, 0f), 1.0f, 2.6f);
            }

            // One tall swept fin, rudder on the back 30%.
            AddFin(new Vector3(0f, 0.5f, 1.4f), 4.6f, new Vector3(0f, 3.25f, 5.0f), 1.0f, Vector3.Right, 0.09f, 0.03f, 0.7f);
            AddSpine(-2.2f, 7.4f, 0.42f, 0.36f, 0.3f, Paint);
            AddNozzle(new Vector3(0f, 0f, 6.95f), 0.5f, 1.0f);
            AddCanopy(new Vector3(0f, 0.6f, -3.0f), new Vector3(0.42f, 0.48f, 1.4f), new Color(0.3f, 0.25f, 0.12f));
        }

        // ------------------------------------------------------------------ parts

        private void AddSpine(float z0, float length, float y, float rx, float ry, Color col)
        {
            var spine = new MeshBuilder();
            spine.Loft(24, 16, t =>
            {
                float s = Mathf.Sin(Mathf.Clamp(t, 0f, 1f) * Mathf.Pi);
                return (z0 + length * t, rx * Mathf.Pow(s, 0.5f) + 0.01f, ry * Mathf.Pow(s, 0.6f) + 0.01f, y, col);
            });
            AddMesh(spine);
        }

        private void AddCanopy(Vector3 at, Vector3 scale, Color tint)
        {
            if (JetStyle.Detail)
            {
                if (Look == JetLook.SuperHornet) JetStyle.Canopy(this, -5.6f, -1.5f, 0.5f, 1.2f, 0.48f, tint, new[] { 0.17f, 0.56f }, new[] { -4.35f, -3.0f }); // two-seat F
                else if (Look == JetLook.Mirage2000) JetStyle.Canopy(this, -4.4f, -1.7f, 0.42f, 1.04f, 0.42f, tint, new[] { 0.2f }, new[] { -3.35f });
                else JetStyle.Canopy(this, -6.0f, -2.1f, 0.4f, 1.12f, 0.44f, tint, new[] { 0.66f }, new[] { -4.45f });
                return;
            }
            AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = tint, Metallic = 0.6f, Roughness = 0.06f,
                ClearcoatEnabled = true, Clearcoat = 1f, ClearcoatRoughness = 0.02f,
            },
            Position = at,
            Scale = scale,
        });
        }

        /// <summary>One wing (right side coordinates, mirrored by <paramref name="side"/>), its trailing edge hinged from <paramref name="hinge"/> of the chord.</summary>
        private void AddWing(int side, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, float rootT, float tipT, float hinge, Color paint, Color dark)
        {
            _wingRootLE = rootLE; _wingTipLE = tipLE; _wingRootChord = rootChord; _wingTipChord = tipChord;
            var wing = new MeshBuilder();
            wing.Surface(M(rootLE, side), rootChord, M(tipLE, side), tipChord, Vector3.Up, rootT, tipT, 0f, hinge, paint);
            AddMesh(wing);

            Vector3 hingeRoot = M(rootLE, side) + Vector3.Back * rootChord * hinge, hingeTip = M(tipLE, side) + Vector3.Back * tipChord * hinge;
            var flap = new MeshBuilder();
            flap.Surface(M(rootLE, side) - hingeRoot, rootChord, M(tipLE, side) - hingeRoot, tipChord, Vector3.Up, rootT, tipT, hinge, 1f, dark);
            var pivot = AddHinged(flap, hingeRoot);
            var axis = new Quaternion(Vector3.Right, ((hingeTip - hingeRoot) * side).Normalized()); // rotate +X onto the hinge
            if (side < 0) { _aileronL = pivot; _aileronAxisL = axis; } else { _aileronR = pivot; _aileronAxisR = axis; }
        }

        /// <summary>An all-moving stabilator pivoting at 40% of its root chord.</summary>
        private void AddStab(int side, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, float rootT, float tipT, Color paint)
        {
            Vector3 pivot = M(rootLE, side) + Vector3.Back * rootChord * 0.4f;
            var stab = new MeshBuilder();
            stab.Surface(M(rootLE, side) - pivot, rootChord, M(tipLE, side) - pivot, tipChord, Vector3.Up, rootT, tipT, 0f, 1f, paint);
            var sp = AddHinged(stab, pivot);
            if (side < 0) _stabL = sp; else _stabR = sp;
        }

        /// <summary>A fin in the team colour with its rudder hinged at <paramref name="hinge"/> of the chord.</summary>
        private void AddFin(Vector3 root, float rootChord, Vector3 tip, float tipChord, Vector3 thick, float rootT, float tipT, float hinge)
        {
            Color finPaint = Tint.A > 0f ? Tint : Look == JetLook.SuperHornet ? HornetPaint : Paint;
            Color rudPaint = Tint.A > 0f ? Tint.Darkened(0.25f) : Look == JetLook.SuperHornet ? HornetDark : PaintDark;
            var fin = new MeshBuilder();
            fin.Surface(root, rootChord, tip, tipChord, thick, rootT, tipT, 0f, hinge, finPaint);
            AddMesh(fin);
            Vector3 rHinge = root + Vector3.Back * rootChord * hinge, rTip = tip + Vector3.Back * tipChord * hinge;
            var rud = new MeshBuilder();
            rud.Surface(root - rHinge, rootChord, tip - rHinge, tipChord, thick, rootT, tipT, hinge, 1f, rudPaint);
            _rudders.Add((AddHinged(rud, rHinge), new Quaternion(Vector3.Up, (rTip - rHinge).Normalized())));
        }

        /// <summary>Wingtip launch rail, navigation light and the vortex trail.</summary>
        private void AddTip(int side, Vector3 tipLE, float tipChord, float railLength)
        {
            var rail = M(tipLE, side) + new Vector3(0.04f * side, 0f, tipChord * 0.5f);
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = railLength, RadialSegments = 10 },
                MaterialOverride = _paint,
                Position = rail,
                RotationDegrees = new Vector3(90f, 0f, 0f),
            });
            TipStores(side, rail, railLength);
        }

        /// <summary>What a wingtip rail carries: the navigation light at its nose, the missile under it, the vortex behind it.</summary>
        private void TipStores(int side, Vector3 rail, float railLength)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = side < 0 ? new Color(3f, 0.3f, 0.2f) : new Color(0.3f, 3f, 0.6f),
                },
                Position = rail + new Vector3(0.04f * side, 0.05f, -railLength * 0.5f),
            });
            if (JetStyle.Detail || Graphics.Simple) _stations.Add(rail + new Vector3(0.02f * side, -0.07f - Visuals.MissileRadius, 0.1f));
            var trail = new VortexTrail { Position = rail + Vector3.Back * railLength * 0.5f };
            AddChild(trail);
            if (side < 0) _tipL = trail; else _tipR = trail;
        }

        /// <summary>A nozzle, its hot inside and its afterburner flame.</summary>
        private void AddNozzle(Vector3 at, float radius, float length)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius * 1.18f, Height = length, RadialSegments = 28, CapTop = false, CapBottom = false },
                MaterialOverride = JetStyle.Nozzle(Metal),
                Position = at,
                RotationDegrees = new Vector3(90f, 0f, 0f),
            });
            AddExhaust(at + Vector3.Forward * 0.15f, radius * 0.96f, at + Vector3.Back * length * 0.45f, radius);
        }

        /// <summary>The glow inside a nozzle and the afterburner flame from its <paramref name="mouth"/>.</summary>
        private void AddExhaust(Vector3 glow, float glowRadius, Vector3 mouth, float radius)
        {
            _nozzleGlow ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 0.12f, 0.03f) };
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = glowRadius, BottomRadius = glowRadius, Height = 0.02f, RadialSegments = 24 },
                MaterialOverride = _nozzleGlow,
                Position = glow,
                RotationDegrees = new Vector3(90f, 0f, 0f),
            });

            _flameMat ??= new ShaderMaterial { Shader = new Shader { Code = JetStyle.Fx ? JetStyle.FxFlameShader : Graphics.Simple ? FlameShader.Replace("blend_mix", "blend_add") : FlameShader } };
            if (JetStyle.Fx)
            {
                var fx = new Node3D { Position = mouth, Visible = false };
                AddChild(fx);
                fx.AddChild(JetStyle.Diamonds(radius, out var dm));
                fx.AddChild(JetStyle.Haze(radius, out var hm));
                _diamondMat ??= dm; _hazeMat ??= hm;
                foreach (var mi in fx.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)mi).MaterialOverride = mi.GetParent() == fx ? _hazeMat : _diamondMat;
                _fxBurner.Add(fx);
            }
            var flame = new Node3D { Position = mouth, Visible = false };
            AddChild(flame);
            flame.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = radius * 0.92f, Height = 1f, RadialSegments = 20, Rings = 8, CapTop = false, CapBottom = false },
                MaterialOverride = _flameMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(90f, 0f, 0f), Position = new Vector3(0, 0, 0.5f),
            });
            _flames.Add(flame);
            if (_burnerLight == null)
            {
                _burnerLight = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.25f), OmniRange = 18f, LightEnergy = 0f, Position = new Vector3(0f, mouth.Y, mouth.Z + 1.2f), Visible = !Graphics.Simple };
                AddChild(_burnerLight);
            }
        }

        private static float Smooth(float a, float b, float t)
        {
            float x = Mathf.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        private static Vector3 M(Vector3 v, int side) => new Vector3(v.X * side, v.Y, v.Z);

        private void AddMesh(MeshBuilder b) => AddChild(new MeshInstance3D
        {
            Mesh = b.Build(),
            MaterialOverride = _paint,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        private Node3D AddHinged(MeshBuilder b, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = b.Build(), MaterialOverride = _paint });
            return pivot;
        }

        // ------------------------------------------------------------------ effects

        private const string FlameShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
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

        private void BuildVapour(float size)
        {
            string file = Look == JetLook.SuperHornetModel ? HornetFile : Look == JetLook.F16Model ? F16File : null;
            _vapour = WingVapour.Create(file, _wingRootLE, _wingRootChord, _wingTipLE, _wingTipChord);
            AddChild(_vapour);

            // The vapour cone: a shell around the middle of the jet near Mach 1.
            _coneMat = new ShaderMaterial { Shader = new Shader { Code = ConeShader } };
            _coneMat.SetShaderParameter("noise", new NoiseTexture2D
            {
                Width = 128, Height = 128, Seamless = true,
                Noise = new FastNoiseLite { Frequency = 0.05f, FractalOctaves = 3 },
            });
            AddChild(_cone = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1.2f * size, BottomRadius = 4.6f * size, Height = 6f * size, RadialSegments = 40, Rings = 6, CapTop = false, CapBottom = false },
                MaterialOverride = _coneMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                Position = new Vector3(0f, 0f, _wingRootLE.Z + 2.1f),
            });
        }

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

        // ------------------------------------------------------------------ the ground radar's sweep

        private const float SweepSpeed = 22f, SweepFrom = 11f, SweepTo = -26f; // m/s, m ahead of the jet's middle: past the tail until the glow has died
        private readonly List<MeshInstance3D> _skin = new List<MeshInstance3D>();
        private ShaderMaterial _sweepMat;
        private float _sweepAt = SweepTo;
        private bool _sweepOn;

        /// <summary>The ground radar has just seen this jet: a green line runs over it from nose to tail, and the skin glows behind it.</summary>
        public void Sweep() => _sweepAt = SweepFrom;

        private void SetSweepOverlay(bool on)
        {
            if (_sweepOn == on) return;
            _sweepOn = on;
            foreach (var mi in _skin) mi.MaterialOverlay = on ? _sweepMat : null;
        }

        private void ShowSweep(float dt)
        {
            _sweepAt = Mathf.Max(_sweepAt - SweepSpeed * dt, SweepTo);
            SetSweepOverlay(_sweepAt > SweepTo || _frames < 4);
            if (!_sweepOn) return;
            var at = GlobalTransform;
            _sweepMat.SetShaderParameter("middle", at.Origin);
            _sweepMat.SetShaderParameter("ahead", -at.Basis.Z / at.Basis.Z.LengthSquared()); // by the square: a debrief draws jets enlarged
            _sweepMat.SetShaderParameter("line", _sweepAt);
        }

        private const string SweepShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 middle;
uniform vec3 ahead;
uniform float line;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    float passed = dot(world - middle, ahead) - line; // m since the line went by
    float glow = passed < 0.0 ? 0.0 : exp(-passed / 4.0);
    float edge = exp(-passed * passed / 0.12);
    float rim = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.0);
    ALBEDO = mix(vec3(0.1, 1.0, 0.3), vec3(0.75, 1.0, 0.8), edge);
    ALPHA = clamp(glow * (0.6 + 0.4 * rim) + edge, 0.0, 1.0);
}
";

        public void ClearTrails() { _tipL?.Clear(); _tipR?.Clear(); }

        private float _shudder;
        private static readonly FastNoiseLite Shudder = new FastNoiseLite { Frequency = 1f };

        /// <summary>
        /// The build-up to the stall, for every jet in view (<see cref="StallFeel"/>): the drawn jet shudders on its flight path, and
        /// the vapour comes on in steps that can be read: a flickering plume over the wings from the buffet's onset to the limit,
        /// then the cloud off the wings from just short of the limit, thickest at the stall.
        /// </summary>
        private (float wing, float stall) BuffetLook(FlightBody b, float damp, float air, float dt, bool frozen)
        {
            if (!frozen) _shudder += dt * 24f;
            float light = StallFeel.Light(b), deep = StallFeel.Deep(b);
            float size = (0.007f * light + 0.028f * deep) * StallFeel.Shake; // rad
            float N(float row) => Shudder.GetNoise2D(_shudder, row);
            Rotation = new Vector3(N(10f), N(20f) * 0.5f, N(30f) * 1.6f) * size;

            float alpha = Mathf.Abs(b.Alpha), limit = b.Fbw.MaxAlpha;
            float sheet = Mathf.Clamp((alpha - b.Frame.LeadingEdgeStart) / Mathf.Max(limit - b.Frame.LeadingEdgeStart, 0.01f), 0f, 1f);
            float puff = 1f - 0.45f * Mathf.Clamp(0.5f + N(40f), 0f, 1f); // it tears off in gusts, not as a steady film
            float wing = Mathf.Max(Mathf.Clamp((b.G - 4.5f) / 3f, 0f, 1f), Mathf.Pow(sheet, 1.5f) * air * puff) * damp;
            // The cloud is the flow leaving the wing: from what has separated just short of the limit (3.5°) to where the wing lets go.
            float from = 1f - b.Frame.Lift.SteadyAttached(limit - 0.06f);
            float cloud = Mathf.Clamp((b.Separated - from) / Mathf.Max(1f - b.Frame.Lift.SteadyAttached(b.Frame.BreakAngle) - from, 0.01f), 0f, 1f);
            return (wing, Mathf.Pow(cloud, 1.3f) * (0.4f + 0.6f * puff) * air * Mathf.Max(damp, 0.6f));
        }

        /// <summary>Show the flight state: surfaces, power, vapour. Called every drawn frame.</summary>
        public void Show(FlightBody b, float dt, bool frozen)
        {
            Quaternion Hinge(Quaternion axis, float angle) => axis * new Quaternion(Vector3.Right, angle) * axis.Inverse();
            // Trailing edge down is positive about each hinge (see FlightBody for the signs of the commands).
            _aileronR.Quaternion = Hinge(_aileronAxisR, -b.Aileron);
            _aileronL.Quaternion = Hinge(_aileronAxisL, b.Aileron);
            if (_stabR != null)
            {
                _stabR.Quaternion = new Quaternion(Vector3.Right, -b.Elevator - 0.35f * b.Aileron);
                _stabL.Quaternion = new Quaternion(Vector3.Right, -b.Elevator + 0.35f * b.Aileron);
            }
            foreach (var (pivot, axis) in _rudders) pivot.Quaternion = axis * new Quaternion(Vector3.Up, -b.Rudder) * axis.Inverse();

            float burner = Mathf.Clamp(b.Power - 1f, 0f, 1f);
            float dry = Mathf.Clamp(b.Power, 0f, 1f);
            if (!frozen) _flicker += dt * 30f;
            float wobble = 1f + 0.06f * Mathf.Sin(_flicker * 1.7f) + 0.04f * Mathf.Sin(_flicker * 3.1f);
            _frames++;
            foreach (var flame in _flames)
            {
                flame.Visible = burner > 0.02f || _frames < 4; // drawn for the first frames so its shader is ready before it's needed
                flame.Scale = new Vector3(0.9f + 0.15f * burner, 0.9f + 0.15f * burner, (2.5f + 6.5f * burner) * wobble);
            }
            _flameMat.SetShaderParameter("heat", Mathf.Clamp(burner * 1.4f, 0f, 1f));
            if (_paint is ShaderMaterial sm)
            {
                // Freed here, not by the garbage collector: one left at exit logs "Pages in use exist at exit".
                using Variant inv = new Projection(GlobalTransform.AffineInverse());
                sm.SetShaderParameter("jet_inv", inv);
            }
            ShowSweep(frozen ? 0f : dt);
            foreach (var fx in _fxBurner) fx.Visible = dry > 0.05f || _frames < 4;
            _diamondMat?.SetShaderParameter("heat", Mathf.Clamp(burner * 1.3f, 0f, 1f) * wobble);
            _hazeMat?.SetShaderParameter("amount", burner > 0.02f ? 0f : 0.4f + dry); // the screen copy would hide the flame
            _flameMat.SetShaderParameter("flicker", _flicker);
            _burnerLight.LightEnergy = burner * 2.5f * wobble;
            _nozzleGlow.AlbedoColor = new Color(0.06f, 0.05f, 0.05f).Lerp(new Color(2.2f, 0.9f, 0.3f), burner).Lerp(new Color(0.35f, 0.12f, 0.05f), (1f - burner) * dry * 0.5f);

            // Vapour: more when pulling hard, at lower altitude (damper air), and at low speed for a given g.
            float damp = Mathf.Clamp(1.3f - b.Position.Y / 6000f, 0.25f, 1f);
            // Over the wing it also follows the angle of attack: from where the wing starts losing its suction (the drag
            // rise) to the stall it thickens, whatever the g, as long as the air is moving fast enough to show it.
            float q = 0.5f * Atmosphere.Density(b.Position.Y) * b.Speed * b.Speed;
            float air = Mathf.Clamp(q / 2500f, 0f, 1f);
            float bleed = Mathf.Clamp((Mathf.Abs(b.Alpha) - b.Frame.LeadingEdgeStart) / Mathf.Max(b.Frame.Lift.CriticalAngle - b.Frame.LeadingEdgeStart, 0.01f), 0f, 1f) * air;
            float wing = Mathf.Max(Mathf.Clamp((b.G - 4.5f) / 3f, 0f, 1f), bleed) * damp, stall = Mathf.Max(b.PastLimit, b.Separated) * air * Mathf.Max(damp, 0.6f);
            if (StallFeel.New) (wing, stall) = BuffetLook(b, damp, air, dt, frozen);
            else Rotation = Vector3.Zero;
            _vapour.Set(wing, stall, dt, frozen);
            float m = b.Mach;
            float cone = Mathf.Clamp(1f - Mathf.Abs(m - 0.99f) / 0.05f, 0f, 1f) * damp;
            _cone.Visible = cone > 0f || _frames < 4; // as the flame
            _coneMat.SetShaderParameter("amount", cone);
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
        private double _now; // s, in the engine's time, as Trail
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
            double now = _now += delta;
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
