using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The mobile SAM sites as seen from the air (<see cref="SamSites"/>): an eight-wheeled truck with its launch tubes
    /// raised, on a landing craft where its way is over water. Placed from the match clock alone, so the match, the final
    /// kill's replay and the debrief show them alike. Drawn at twice life size: a true truck is a speck from a jet.
    /// </summary>
    public partial class SamTrucks : Node3D
    {
        private const float Size = 2f;
        private const float Seen = 15000f; // m
        private readonly Node3D[] _trucks = new Node3D[SamSites.Most];
        private readonly Node3D[] _craft = new Node3D[SamSites.Most];

        public override void _Ready()
        {
            Name = "SamTrucks";
        }

        public void Show(World w, float time)
        {
            Visible = SamSites.Out(w, time);
            if (!Visible) return;
            var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
            for (int i = 0; i < _trucks.Length; i++)
            {
                // The map fills with them: only those near enough to be more than a speck are built and drawn.
                bool shown = time >= SamSites.Since(w, i) && SamSites.Position(w, i).G().DistanceTo(eye) < Seen;
                if (_trucks[i] != null) _trucks[i].Visible = shown;
                if (!shown) continue;
                if (_trucks[i] == null) AddChild(_trucks[i] = Build(out _craft[i]));
                var at = SamSites.Position(w, i);
                var inward = SimMath.SafeNormalize(-SimMath.Flat(at), SimMath.Forward);
                float ground = w.Terrain?.Height(at.X, at.Z) ?? 0f;
                bool afloat = ground < 0f;
                // The slope under it, from the ground a truck's length ahead and to the side.
                var side = new System.Numerics.Vector3(inward.Z, 0f, -inward.X);
                float reach = 6f * Size;
                Vector3 ahead = (inward * reach + new System.Numerics.Vector3(0, w.Surface(at + inward * reach) - at.Y, 0)).G();
                Vector3 across = (side * reach + new System.Numerics.Vector3(0, w.Surface(at + side * reach) - at.Y, 0)).G();
                Vector3 up = ahead.Cross(across).Normalized();
                if (up.Y < 0f) up = -up;
                _trucks[i].Transform = new Transform3D(Basis.LookingAt(ahead, up).Scaled(Vector3.One * Size), at.G());
                _craft[i].Visible = afloat;
            }
        }

        private static Node3D Build(out Node3D craft)
        {
            var olive = new Color(0.27f, 0.3f, 0.19f);
            var dark = new Color(0.09f, 0.1f, 0.09f);
            var tube = new Color(0.36f, 0.38f, 0.27f);
            var root = new Node3D();
            void Box(Node3D to, float x, float y, float z, float sx, float sy, float sz, Color c) =>
                Visuals.Part(Shape.Cube, to, new Vector3(x, y, z), new Vector3(sx, sy, sz), c);
            Box(root, 0f, 1.35f, 0f, 2.9f, 0.6f, 11f, olive);          // chassis
            Box(root, 0f, 2.4f, -4.4f, 2.9f, 1.6f, 2.2f, olive);       // cab
            Box(root, 0f, 2.65f, -5.53f, 2.6f, 0.7f, 0.06f, dark);     // windscreen
            Box(root, 0f, 2.2f, -2.3f, 2.7f, 1.2f, 1.5f, olive);       // power pack
            foreach (float z in new[] { -4.1f, -2.3f, 2.1f, 3.9f })
                foreach (float x in new[] { -1.35f, 1.35f }) Visuals.Part(Shape.Sphere, root, new Vector3(x, 0.7f, z), new Vector3(0.6f, 1.4f, 1.4f), dark);
            // Four tubes on the rear deck, raised toward the middle of the arena.
            var launcher = new Node3D { Position = new Vector3(0f, 1.7f, 4.6f), RotationDegrees = new Vector3(55f, 0f, 0f) };
            root.AddChild(launcher);
            foreach (float x in new[] { -0.65f, 0.65f })
                foreach (float y in new[] { 0.6f, 1.8f })
                {
                    Box(launcher, x, y, -3.6f, 1.1f, 1.1f, 7.6f, tube);
                    Box(launcher, x, y, -7.42f, 0.9f, 0.9f, 0.08f, new Color(0.75f, 0.3f, 0.15f)); // the cap
                }
            // Over water: a flat landing craft under the wheels.
            craft = new Node3D { Visible = false };
            root.AddChild(craft);
            var grey = new Color(0.42f, 0.45f, 0.47f);
            Box(craft, 0f, -0.35f, 0.5f, 6f, 0.9f, 17f, grey);
            foreach (float x in new[] { -2.8f, 2.8f }) Box(craft, x, 0.7f, 0.5f, 0.4f, 1.4f, 17f, grey);
            Box(craft, 0f, 0.7f, 8.8f, 6f, 1.6f, 0.4f, grey);
            return root;
        }
    }
}
