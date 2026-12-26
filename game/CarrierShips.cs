using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The carrier battle group of attack and defend on its way in (<see cref="CarrierGroup"/>): the carrier and her escorts, life
    /// size, each with its wake. Posed from the round's clock alone, so the match, the replays and the debrief show it alike.
    /// </summary>
    public partial class CarrierShips : Node3D
    {
        private readonly Node3D[] _ships = new Node3D[CarrierGroup.Places.Length];
        private static readonly Color Hull = new Color(0.40f, 0.43f, 0.46f), Deck = new Color(0.17f, 0.18f, 0.19f), Upper = new Color(0.55f, 0.58f, 0.60f),
            Dark = new Color(0.08f, 0.09f, 0.10f), Line = new Color(0.85f, 0.85f, 0.80f), Foam = new Color(0.86f, 0.92f, 0.94f);

        public override void _Ready()
        {
            Name = "CarrierShips";
            for (int i = 0; i < _ships.Length; i++) AddChild(_ships[i] = i == 0 ? Carrier() : Escort());
        }

        public void Show(World w, float time)
        {
            Visible = w.Airfield != null;
            if (!Visible) return;
            var way = CarrierGroup.Course(w).G();
            for (int i = 0; i < _ships.Length; i++)
                _ships[i].Transform = new Transform3D(Basis.LookingAt(way, Vector3.Up), CarrierGroup.Position(w, i, time).G());
        }

        private static void Box(Node3D to, float x, float y, float z, float sx, float sy, float sz, Color c, float turn = 0f) =>
            Visuals.Part(Shape.Cube, to, new Vector3(x, y, z), new Vector3(sx, sy, sz), c).RotationDegrees = new Vector3(0f, turn, 0f);

        /// <summary>A hull with its bow drawn in to a point: the ship lies along -Z.</summary>
        private static void Bow(Node3D to, float beam, float from, float length, float bottom, float top, Color c)
        {
            var mesh = new PrismMesh { Size = new Vector3(beam, length, top - bottom) };
            // The prism's point is up (+Y): lay it forward.
            to.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.8f }, Position = new Vector3(0f, (bottom + top) / 2f, from - length / 2f), RotationDegrees = new Vector3(-90f, 0f, 0f) });
        }

        /// <summary>White water: a wave off each bow and a long wake astern.</summary>
        private static void Wake(Node3D to, float beam, float length)
        {
            Box(to, 0f, 0.4f, length * 1.35f, beam * 0.9f, 0.3f, length * 1.7f, Foam.Darkened(0.35f));
            Box(to, 0f, 0.6f, length * 0.75f, beam * 0.7f, 0.3f, length * 0.5f, Foam);
            foreach (float s in new[] { -1f, 1f }) Box(to, s * beam * 0.62f, 0.5f, -length * 0.12f, beam * 0.16f, 0.5f, length * 0.75f, Foam, s * 4f);
        }

        private static Node3D Carrier()
        {
            var ship = new Node3D();
            Box(ship, 0f, 5f, 15f, 40f, 24f, 270f, Hull);
            Bow(ship, 40f, -120f, 45f, -7f, 17f, Hull);
            Box(ship, 0f, 18f, 0f, 58f, 3f, 325f, Deck);              // the flight deck, wider than the hull
            Box(ship, -17f, 18.1f, 28f, 46f, 3f, 225f, Deck, 9f);     // and its angled part, out over the port side
            Box(ship, -19f, 19.8f, 40f, 1.2f, 0.3f, 200f, Line, 9f);  // landing line and catapults
            foreach (float x in new[] { -9f, 11f }) Box(ship, x, 19.7f, -105f, 0.9f, 0.3f, 95f, Line);
            Box(ship, 23f, 27f, 35f, 9f, 16f, 34f, Upper);            // the island
            Box(ship, 23f, 32f, 33f, 9.4f, 2f, 35f, Dark);
            Box(ship, 23f, 42f, 37f, 1.6f, 18f, 1.6f, Upper);
            Box(ship, 23f, 40f, 30f, 10f, 5f, 1f, Upper);
            foreach (float z in new[] { -58f, -38f, -18f, 78f, 98f }) // jets parked along the starboard edge
            {
                Box(ship, 21f, 21f, z, 2.4f, 2.4f, 15f, Upper);
                Box(ship, 21f, 21f, z + 2f, 11f, 0.5f, 5f, Upper);
                foreach (float s in new[] { -1f, 1f }) Box(ship, 21f + s * 1.6f, 23f, z + 6f, 0.3f, 3.2f, 3f, Upper);
            }
            Wake(ship, 44f, 300f);
            return ship;
        }

        private static Node3D Escort()
        {
            var ship = new Node3D();
            Box(ship, 0f, 2f, 12f, 19f, 13f, 115f, Hull);
            Bow(ship, 19f, -45f, 38f, -4f, 9.5f, Hull);
            Box(ship, 0f, 13f, -6f, 16f, 10f, 28f, Upper);            // the bridge
            Box(ship, 0f, 15.5f, -8f, 16.4f, 1.6f, 25f, Dark);
            Box(ship, 0f, 12f, 28f, 14f, 7f, 30f, Upper);
            foreach (float z in new[] { 10f, 26f }) Box(ship, 0f, 20f, z, 7f, 8f, 8f, Hull);
            Box(ship, 0f, 28f, -2f, 1.2f, 22f, 1.2f, Upper);
            Box(ship, 0f, 31f, -2f, 9f, 0.8f, 0.8f, Upper);
            Box(ship, 0f, 10f, -36f, 4.5f, 3.5f, 6f, Upper);          // the gun
            Box(ship, 0f, 11f, -42f, 0.6f, 0.6f, 9f, Dark);
            Wake(ship, 20f, 150f);
            return ship;
        }
    }
}
