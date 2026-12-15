using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon aircraft: a flat arrowhead with a low ridge on top, team colour above and a pale belly below so the bank
    /// reads at a glance, a black outline, a flame for the burner and a ribbon behind. Faces -Z (Godot's forward).
    /// </summary>
    public partial class TriangleModel : Node3D, IJetView
    {
        /// <summary>Set before adding to the tree.</summary>
        public Color Tint = Colors.White;
        /// <summary>The ribbon behind: off for the jet the camera rides behind, whose ribbon would run through the view.</summary>
        public bool Ribbon { set { if (_trail != null) _trail.Hidden = !value; } }

        private const float Nose = 9f, Tip = 7f, Span = 7.5f, Notch = 3.5f, Ridge = 1.4f;

        private MeshInstance3D _flame;
        private Trail _trail;
        private float _flicker;

        public override void _Ready()
        {
            Vector3 n = new Vector3(0, 0, -Nose), l = new Vector3(-Span, 0, Tip), r = new Vector3(Span, 0, Tip);
            Vector3 k = new Vector3(0, 0, Notch), t = new Vector3(0, Ridge, 1f);

            // Faceted: every face has its own corners, so the light breaks on the ridge like a paper dart.
            var body = new MeshBuilder();
            Color top = Tint, belly = Tint.Lerp(new Color(1f, 0.97f, 0.9f), 0.7f);
            void Face(Vector3 a, Vector3 b, Vector3 c, Color col, Vector3 outward) =>
                body.Tri(body.Add(a, col), body.Add(b, col), body.Add(c, col), outward);
            Face(n, r, t, top, Vector3.Up);
            Face(r, k, t, top.Darkened(0.15f), Vector3.Up);
            Face(k, l, t, top.Darkened(0.15f), Vector3.Up);
            Face(l, n, t, top, Vector3.Up);
            Face(n, r, k, belly, Vector3.Down);
            Face(n, k, l, belly, Vector3.Down);
            AddChild(new MeshInstance3D
            {
                Mesh = body.Build(),
                MaterialOverride = new StandardMaterial3D
                {
                    VertexColorUseAsAlbedo = true,
                    DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon,
                    SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                    Roughness = 1f,
                },
            });

            // Outline: the same shape with shared corners (smooth normals pointing out at the edges), grown and drawn inside out.
            var hull = new MeshBuilder();
            int hn = hull.Add(n, Colors.Black), hr = hull.Add(r, Colors.Black), hl = hull.Add(l, Colors.Black);
            int hk = hull.Add(k, Colors.Black), ht = hull.Add(t, Colors.Black);
            hull.Tri(hn, hr, ht, Vector3.Up); hull.Tri(hr, hk, ht, Vector3.Up); hull.Tri(hk, hl, ht, Vector3.Up); hull.Tri(hl, hn, ht, Vector3.Up);
            hull.Tri(hn, hr, hk, Vector3.Down); hull.Tri(hn, hk, hl, Vector3.Down);
            AddChild(new MeshInstance3D
            {
                Mesh = hull.Build(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.05f, 0.05f, 0.08f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode = BaseMaterial3D.CullModeEnum.Front,
                    Grow = true,
                    GrowAmount = 0.35f,
                },
            });

            // The burner: a cone out of the notch, pointing back.
            _flame = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 1.1f, Height = 1f, RadialSegments = 8, Rings = 1 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(2.2f, 1.1f, 0.25f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(90f, 0f, 0f), // the cone's tip (+Y) points back (+Z)
                Position = new Vector3(0, 0.35f, Notch),
                Visible = false,
            };
            AddChild(_flame);

            _trail = new Trail
            {
                Life = 4f,
                Width = 2.5f,
                MinVertexDistance = 6f,
                StartColor = new Color(Tint.R, Tint.G, Tint.B, 0.55f),
                EndColor = new Color(Tint.R, Tint.G, Tint.B, 0f),
                Position = new Vector3(0, 0.3f, Notch),
            };
            AddChild(_trail);
        }

        public void Show(FlightBody b, float dt, bool frozen)
        {
            float burner = Mathf.Clamp(b.Power - 1f, 0f, 1f) * (b.Fuel > 0f ? 1f : 0f);
            if (!frozen) _flicker += dt * 25f;
            _flame.Visible = burner > 0.02f;
            float len = (3f + 6f * burner) * (1f + 0.12f * Mathf.Sin(_flicker) + 0.06f * Mathf.Sin(_flicker * 2.3f));
            _flame.Scale = new Vector3(1f, len, 1f);
            _flame.Position = new Vector3(0, 0.35f, Notch + len * 0.5f);
        }
    }
}
