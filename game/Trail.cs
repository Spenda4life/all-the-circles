using System.Collections.Generic;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// A fading smoke ribbon left behind this node, facing the camera. Godot has no built-in 3D trail
    /// renderer, so this samples positions and rebuilds a small strip mesh each frame.
    /// The mesh lives in world space (top-level), so the trail stays where it was laid down.
    /// </summary>
    public partial class Trail : Node3D
    {
        public float Life = 3f;
        public float Width = 4f;
        public float MinVertexDistance = 5f;
        public Color StartColor = Colors.White;
        public Color EndColor = new Color(1, 1, 1, 0);
        /// <summary>Stop adding points; the existing ribbon keeps fading.</summary>
        public bool Emitting = true;

        private struct Point { public Vector3 Pos; public double Time; }

        private readonly List<Point> _points = new List<Point>();
        private double _now; // s it has lived, in the engine's time: a slowed-down replay slows its fading too
        private ImmediateMesh _mesh;
        private static StandardMaterial3D _material;

        public override void _Ready()
        {
            _material ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _mesh = new ImmediateMesh();
            var mi = new MeshInstance3D
            {
                Mesh = _mesh,
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TopLevel = true,
            };
            AddChild(mi);
            mi.GlobalTransform = Transform3D.Identity;
        }

        /// <summary>Ages the smoke by <paramref name="delta"/> s and lays the next of it. Every frame does this; call it to catch up on time that wasn't drawn.</summary>
        public void Advance(double delta)
        {
            _now += delta;
            while (_points.Count > 0 && _now - _points[0].Time > Life) _points.RemoveAt(0);
            if (Laying && (_points.Count == 0 || _points[_points.Count - 1].Pos.DistanceTo(GlobalPosition) >= MinVertexDistance))
                _points.Add(new Point { Pos = GlobalPosition, Time = _now });
        }

        private bool Laying => Emitting && IsVisibleInTree();

        public override void _Process(double delta)
        {
            Advance(delta);
            double now = _now;
            bool emitting = Laying;
            Vector3 head = GlobalPosition;

            _mesh.ClearSurfaces();
            var cam = GetViewport().GetCamera3D();
            int count = _points.Count + (emitting ? 1 : 0); // the head follows the node between samples
            if (cam == null || count < 2) return;

            Vector3 camPos = cam.GlobalPosition;
            _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i < count; i++)
            {
                bool isHead = i == _points.Count;
                Vector3 p = isHead ? head : _points[i].Pos;
                double t0 = isHead ? now : _points[i].Time;
                Vector3 prev = i > 0 ? (i - 1 == _points.Count ? head : _points[i - 1].Pos) : p;
                Vector3 next = i < count - 1 ? (i + 1 == _points.Count ? head : _points[i + 1].Pos) : p;
                Vector3 along = next - prev;
                if (along.LengthSquared() < 1e-6f) along = Vector3.Forward;

                float age = Mathf.Clamp((float)((now - t0) / Life), 0f, 1f);
                Color col = StartColor.Lerp(EndColor, age);
                float w = Mathf.Lerp(Width, Width * 0.2f, age) * 0.5f;
                Vector3 side = along.Cross(camPos - p);
                side = side.LengthSquared() > 1e-6f ? side.Normalized() * w : Vector3.Zero;

                _mesh.SurfaceSetColor(col);
                _mesh.SurfaceAddVertex(p + side);
                _mesh.SurfaceSetColor(col);
                _mesh.SurfaceAddVertex(p - side);
            }
            _mesh.SurfaceEnd();
        }
    }
}
