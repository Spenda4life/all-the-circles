using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The player's projected path (cartoon theme): where the turn being flown takes the jet over the next few seconds,
    /// from its path's own curvature, and, faint and orange, where cashing in energy (the hardest turn, held) would take it
    /// instead. Rate against radius at the moment of choosing: the ghost is the tighter circle, and the dashes run at the
    /// jet's speed. Only the player's: everyone else's made the sky unreadable.
    /// </summary>
    public partial class ProjectedPath : Node3D
    {
        public static float Seconds = 5f;
        private const float MinRate = 2f * Mathf.Pi / 180f; // rad/s: slower than this is flown as straight on

        private ImmediateMesh _mesh;
        private Vector3 _curve;
        private float _scroll;

        public override void _Ready()
        {
            _mesh = new ImmediateMesh();
            var mi = new MeshInstance3D
            {
                Mesh = _mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TopLevel = true,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    NoDepthTest = true, // drawn over the clouds and hills: it is a plan, not a thing in the world
                },
            };
            AddChild(mi);
            mi.GlobalTransform = Transform3D.Identity;
        }

        public void Clear() { _mesh?.ClearSurfaces(); _curve = Vector3.Zero; }

        /// <param name="pos">The jet as drawn.</param>
        /// <param name="spending">The cash-in is held: the path is the hard turn already, so no ghost.</param>
        public void Draw(Aircraft me, Vector3 pos, Camera3D cam, float dt, bool frozen, bool spending)
        {
            _mesh.ClearSurfaces();
            if (me == null || !me.Alive || cam == null) return;
            Vector3 v = me.Velocity.G();
            float speed = v.Length();
            if (speed < 20f) return;
            Vector3 along = v / speed;
            Vector3 across = me.Acceleration.G();
            across -= along * along.Dot(across);
            if (!frozen) _curve = _curve.Lerp(across, 1f - Mathf.Exp(-8f * dt)); // the acceleration is a difference of two ticks
            if (!frozen) _scroll += speed * dt;
            float pull = _curve.Length();
            float rate = pull / speed;
            Vector3 camPos = cam.GlobalPosition;

            _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            Color now = spending ? new Color(1f, 0.69f, 0.31f, 0.95f) : new Color(1f, 1f, 1f, 0.9f);
            if (rate < MinRate) Path(pos, along, Vector3.Zero, 0f, speed * Seconds, now, camPos, 1.2f);
            else Path(pos, along, _curve / pull, speed * speed / pull, speed * Seconds, now, camPos, 1.2f);

            if (!spending)
            {
                // The hardest turn now, in the plane of the turn being flown (or of the lift, flying straight).
                Vector3 inward = rate >= MinRate ? _curve / pull : me.Up.G();
                inward = (inward - along * along.Dot(inward)).Normalized();
                float hard = me.Body.LimitG() * SimMath.G;
                Path(pos, along, inward, speed * speed / hard, speed * Seconds, new Color(1f, 0.62f, 0.22f, 0.45f), camPos, 0.8f);
            }
            _mesh.SurfaceEnd();
        }

        /// <summary>Dashes along an arc of <paramref name="radius"/> (0: a straight line) for <paramref name="length"/> metres.</summary>
        private void Path(Vector3 start, Vector3 along, Vector3 inward, float radius, float length, Color col, Vector3 camPos, float weight)
        {
            if (radius > 0f) length = Mathf.Min(length, Mathf.Tau * radius * 0.97f); // never round onto itself
            Vector3 At(float s) => radius <= 0f ? start + along * s
                : start + radius * (inward * (1f - Mathf.Cos(s / radius)) + along * Mathf.Sin(s / radius));
            float period = Mathf.Max(40f, length / 14f), fill = 0.55f;
            for (float s0 = -Mathf.PosMod(_scroll, period); s0 < length; s0 += period)
            {
                float a = Mathf.Max(s0, 6f), b = Mathf.Min(s0 + period * fill, length);
                if (b <= a) continue;
                const int steps = 3;
                Vector3 prev = At(a);
                for (int i = 1; i <= steps; i++)
                {
                    Vector3 next = At(Mathf.Lerp(a, b, i / (float)steps));
                    Vector3 mid = (prev + next) * 0.5f;
                    float width = Mathf.Clamp(mid.DistanceTo(camPos) * 0.003f, 0.3f, 40f) * weight;
                    Vector3 side = (next - prev).Cross(camPos - mid);
                    if (side.LengthSquared() > 1e-8f)
                    {
                        side = side.Normalized() * width;
                        Color c = col;
                        c.A *= 1f - 0.6f * (a / Mathf.Max(length, 1f)); // fades along the way
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(prev + side);
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(prev - side);
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(next + side);
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(next + side);
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(prev - side);
                        _mesh.SurfaceSetColor(c); _mesh.SurfaceAddVertex(next - side);
                    }
                    prev = next;
                }
            }
        }
    }
}
