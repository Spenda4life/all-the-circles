using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The airfield of attack and defend: its buildings, and what happens to them. The runway, taxiway and apron are painted
    /// by the ground's own shader (<see cref="FlightWorld.Show"/>), so they lie on the ground exactly however far off. Everything
    /// that stands is inside the hit shape (<see cref="AirfieldDef.HitRadius"/>, <see cref="AirfieldDef.HitHeight"/>).
    /// Its look is a function of the field's health, so a client and the debrief show the same damage.
    /// </summary>
    public sealed class AirfieldView
    {
        /// <summary>Part of the field: it smokes below this share of health, burns a step lower, and lies in ruins a step lower still.</summary>
        private sealed class Site
        {
            public float From;
            public Vector3 At;      // Godot space, where it burns
            public float Spread;    // m, how far round that
            public Node3D Whole, Wreck;
            public float Lit = float.PositiveInfinity; // when it began to smoke
            public bool Burning, Ruined;
        }
        private const float BurnStep = 0.16f, RuinStep = 0.34f;

        private readonly FlightWorld _scenery;
        private readonly Node3D _root;
        private readonly GroundTarget _field;
        private readonly List<Site> _sites = new List<Site>();
        private readonly BlastFx _blast;
        private readonly MultiMesh _smoke, _fire;
        private float[] _smokeBuf = new float[0], _fireBuf = new float[0];
        private readonly List<(float At, Vector3 Where, float Size)> _due = new List<(float, Vector3, float)>();
        private readonly RandomNumberGenerator _rng = new RandomNumberGenerator { Seed = 11 };
        private float _clock, _share = 1f;
        private bool _shown;

        /// <param name="root">Where it is drawn: a node at the world's origin.</param>
        public AirfieldView(Node3D root, FlightWorld scenery, GroundTarget field)
        {
            _scenery = scenery;
            _field = field;
            _root = new Node3D { Name = "Airfield" };
            root.AddChild(_root);
            _blast = new BlastFx(_root);
            _smoke = FlareFx.Layer(_root, FlareFx.SmokeTexture(), BaseMaterial3D.BlendModeEnum.Mix);
            _fire = FlareFx.Layer(_root, FlareFx.GlowTexture(), BaseMaterial3D.BlendModeEnum.Add, priority: 1); // the flames show through their own smoke

            // In here -Z is the way the runway lies and +X its right.
            var place = new Node3D { Position = field.Position.G(), Rotation = new Vector3(0f, -field.Heading, 0f) };
            _root.AddChild(place);
            Hangar(place, new Vector3(30f, 0f, 0f), 0.94f);
            Tanks(place, 0.80f);
            Hangar(place, new Vector3(30f, 0f, -34f), 0.66f);
            Tower(place, 0.50f);
            Hangar(place, new Vector3(30f, 0f, 34f), 0.36f);
        }

        public void Free()
        {
            if (GodotObject.IsInstanceValid(_root)) _root.QueueFree();
        }

        /// <summary>A round that hit the field: where on the ground or the buildings it struck, from the point the sim counted it at.</summary>
        public Vector3 Struck(Vector3 at, Vector3? from)
        {
            float ground = _field.Position.Y + 1f;
            // The hit shape has air in it: follow the shot down to the ground, inside the field.
            if (from is { } f && at.Y > ground && at.Y < f.Y)
            {
                var way = (at - f).Normalized();
                at += way * Mathf.Min((at.Y - ground) / Mathf.Max(-way.Y, 0.01f), AirfieldDef.HitRadius);
            }
            return new Vector3(at.X, Mathf.Max(at.Y, ground), at.Z);
        }

        /// <summary>A bomb going off, on the field or anywhere round it.</summary>
        public void BombBurst(Vector3 at) { _blast.Burst(at, Vector3.Zero, 3f); for (int i = 0; i < 6; i++) _blast.Dust(at); }

        public void RoundHit(Vector3 at) { _blast.Sparks(at, Vector3.Zero); _blast.Dust(at); }

        /// <summary>Once a frame, after the camera has moved. <paramref name="dt"/> 0 holds it still.</summary>
        public void Update(float share, float dt, Camera3D cam)
        {
            if (!_shown || share > _share + 0.001f) // first seen, or the debrief went back: as it stands, without the bangs
            {
                _blast.Clear();
                _due.Clear();
                foreach (var s in _sites) { s.Lit = share < s.From ? -1000f : float.PositiveInfinity; s.Ruined = Ruin(s, share); }
            }
            else
            {
                if (share <= 0f && _share > 0f)
                {
                    // The end of it: the tanks and the hangars go up one after another.
                    float t = _clock;
                    foreach (var s in _sites) { _due.Add((t, s.At, 3.6f)); t += 0.4f; }
                    _due.Add((_clock + 0.15f, _field.Position.G(), 5f));
                }
                foreach (var s in _sites)
                {
                    if (share < s.From && float.IsPositiveInfinity(s.Lit)) s.Lit = _clock;
                    if (!s.Ruined && Ruin(s, share))
                    {
                        s.Ruined = true;
                        if (share > 0f) _blast.Burst(s.At, Vector3.Zero, 2.4f);
                    }
                }
            }
            _shown = true;
            _share = share;
            _clock += dt;
            for (int i = _due.Count - 1; i >= 0; i--)
                if (_due[i].At <= _clock) { _blast.Burst(_due[i].Where, Vector3.Zero, _due[i].Size); _due.RemoveAt(i); }
            foreach (var s in _sites)
            {
                s.Burning = share < s.From - BurnStep || share <= 0f;
                s.Whole.Visible = !s.Ruined;
                s.Wreck.Visible = s.Ruined;
            }
            _scenery.BurnField(Mathf.Clamp(1.1f * (1f - share), 0f, 1f));
            _blast.Draw(dt, cam);
            DrawFires(cam);
        }

        private static bool Ruin(Site s, float share) => share <= 0f || share < s.From - RuinStep;

        /// <summary>The smoke columns and flames, worked out from the clock alone: nothing to catch up when the debrief jumps.</summary>
        private void DrawFires(Camera3D cam)
        {
            const int Puffs = 70, Flames = 26;
            var face = cam.GlobalTransform.Basis;
            Vector3 eye = cam.GlobalPosition;
            int smoke = 0, fire = 0;
            FlareFx.Begin(_smoke, ref _smokeBuf, _sites.Count * Puffs);
            FlareFx.Begin(_fire, ref _fireBuf, _sites.Count * Flames);
            for (int i = 0; i < _sites.Count; i++)
            {
                var s = _sites[i];
                if (_clock < s.Lit) continue;
                float life = _share <= 0f ? 34f : s.Burning ? 24f : 13f;
                for (int k = 0; k < Puffs; k++)
                {
                    float turn = _clock / life + (k + Rand(i, k, 0) * 0.8f) / Puffs, t = turn - Mathf.Floor(turn), age = t * life;
                    if (_clock - age < s.Lit) continue; // not lit yet when this one would have left
                    float r0 = Rand(i, k, 1), r1 = Rand(i, k, 2), r2 = Rand(i, k, 3);
                    float rise = 11f * age / (1f + age / 40f), size = Mathf.Lerp(s.Burning ? 10f : 6f, s.Burning ? 52f : 30f, Mathf.Sqrt(t)) * (0.75f + 0.5f * r0);
                    var at = s.At + new Vector3((r1 - 0.5f) * s.Spread + 4.5f * age + (r0 - 0.5f) * rise * 0.22f, rise, (r2 - 0.5f) * s.Spread + 1.5f * age + (r1 - 0.5f) * rise * 0.22f);
                    float shade = s.Burning ? 0.07f + 0.14f * t + 0.04f * r2 : 0.4f + 0.12f * r2;
                    float a = (s.Burning ? 0.85f : 0.5f) * Mathf.Min(1f, age / 0.8f) * (1f - t * t) * Mathf.SmoothStep(6f, 30f, eye.DistanceTo(at));
                    FlareFx.Put(_smokeBuf, smoke++, (face * new Basis(Vector3.Back, r2 * Mathf.Tau + age * 0.12f)).Scaled(Vector3.One * size), at, new Color(shade, shade, shade * 1.03f, a));
                }
                if (!s.Burning) continue;
                for (int k = 0; k < Flames; k++)
                {
                    float turn = _clock / 1.1f + (k + Rand(i, k, 4)) / Flames, t = turn - Mathf.Floor(turn);
                    int n = k + 100 * (int)(Mathf.Floor(turn) % 97); // each flame somewhere new
                    var at = s.At + new Vector3((Rand(i, n, 5) - 0.5f) * s.Spread * 1.3f, 14f * t, (Rand(i, n, 6) - 0.5f) * s.Spread * 1.3f);
                    float size = Mathf.Lerp(15f, 5f, t) * (0.7f + 0.7f * Rand(i, n, 7));
                    FlareFx.Put(_fireBuf, fire++, face * Basis.FromScale(new Vector3(size, size * 1.7f, size)), at, new Color(1.15f, 0.42f - 0.2f * t, 0.03f, 0.65f * Mathf.Sin(t * Mathf.Pi)));
                }
            }
            FlareFx.End(_smoke, _smokeBuf, smoke);
            FlareFx.End(_fire, _fireBuf, fire);
        }

        private static float Rand(int site, int k, int salt)
        {
            uint h = (uint)(site * 7919 + k * 104729 + salt * 1299709 + 1);
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15; h *= 0x27d4eb2du; h ^= h >> 13;
            return (h & 0xffff) / 65535f;
        }

        // ------------------------------------------------------------------ the buildings

        private static readonly Color Steel = new Color(0.56f, 0.60f, 0.62f), Dark = new Color(0.09f, 0.10f, 0.11f), Plaster = new Color(0.80f, 0.78f, 0.72f),
            Glass = new Color(0.10f, 0.20f, 0.24f), White = new Color(0.86f, 0.87f, 0.86f), Red = new Color(0.72f, 0.16f, 0.12f), Soot = new Color(0.07f, 0.065f, 0.06f), Ash = new Color(0.17f, 0.155f, 0.14f);

        private Site Add(Node3D place, Vector3 at, float from, float spread)
        {
            var s = new Site { From = from, Spread = spread, Whole = new Node3D { Position = at }, Wreck = new Node3D { Position = at, Visible = false } };
            place.AddChild(s.Whole);
            place.AddChild(s.Wreck);
            s.At = place.Transform * (at + Vector3.Up * 3f);
            _sites.Add(s);
            return s;
        }

        private static StandardMaterial3D Mat(Color c) => new StandardMaterial3D { AlbedoColor = c, Roughness = 0.8f };

        private static MeshInstance3D Part(Node3D parent, Mesh mesh, Vector3 at, Color c, Vector3 turn = default)
        {
            var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = Mat(c), Position = at, Rotation = turn };
            parent.AddChild(m);
            return m;
        }

        private static MeshInstance3D Block(Node3D parent, Vector3 at, Vector3 size, Color c, Vector3 turn = default) => Part(parent, new BoxMesh { Size = size }, at, c, turn);

        private static MeshInstance3D Drum(Node3D parent, Vector3 at, float r, float height, Color c, float top = -1f) =>
            Part(parent, new CylinderMesh { BottomRadius = r, TopRadius = top < 0f ? r : top, Height = height, RadialSegments = 20, Rings = 1 }, at, c);

        /// <summary>Beams and sheets thrown about, burnt.</summary>
        private void Rubble(Node3D parent, float wide, float deep, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var size = new Vector3(_rng.RandfRange(1f, 9f), _rng.RandfRange(0.3f, 1.6f), _rng.RandfRange(0.6f, 4f));
                Block(parent, new Vector3(_rng.RandfRange(-0.5f, 0.5f) * wide, _rng.RandfRange(0.2f, 1.8f), _rng.RandfRange(-0.5f, 0.5f) * deep), size,
                    Soot.Lerp(Ash, _rng.Randf()), new Vector3(_rng.RandfRange(-0.5f, 0.5f), _rng.RandfRange(0f, Mathf.Tau), _rng.RandfRange(-0.6f, 0.6f)));
            }
        }

        /// <summary>An arched hangar, its doors toward the apron and the runway (-X).</summary>
        private void Hangar(Node3D place, Vector3 at, float from)
        {
            const float half = 14.5f, deep = 32f, high = 0.72f; // the arch: half as wide, how deep, how flat
            var s = Add(place, at, from, 20f);
            void Arch(Node3D to, float r, float length, float x, Color c, float squash)
            {
                var a = Part(to, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = length, RadialSegments = 28, Rings = 1 }, new Vector3(x, 0f, 0f), c);
                a.Transform = new Transform3D(new Basis(new Vector3(0f, squash, 0f), new Vector3(-1f, 0f, 0f), new Vector3(0f, 0f, 1f)), new Vector3(x, 0f, 0f));
            }
            Arch(s.Whole, half, deep, 0f, Steel, high);
            for (int i = -2; i <= 2; i++) Arch(s.Whole, half + 0.35f, 0.7f, i * 7.6f, Steel.Darkened(0.25f), high); // ribs
            Arch(s.Whole, half - 1f, 0.5f, -deep / 2f - 0.2f, White, high); // the front, and the open door in it
            Block(s.Whole, new Vector3(-deep / 2f - 0.5f, 3.3f, 0f), new Vector3(0.4f, 6.6f, 17f), Dark);
            Block(s.Whole, new Vector3(-deep / 2f - 0.7f, 3.3f, 10.2f), new Vector3(0.4f, 6.8f, 4f), Steel.Darkened(0.35f));
            Block(s.Whole, new Vector3(-deep / 2f - 0.7f, 3.3f, -10.2f), new Vector3(0.4f, 6.8f, 4f), Steel.Darkened(0.35f));
            // Fallen in: the back wall, a few ribs, and the roof on the floor.
            Arch(s.Wreck, half, 1f, deep / 2f - 1f, Soot, high * 0.75f);
            Arch(s.Wreck, half * 0.95f, 13f, 6f, Ash, 0.22f);
            for (int i = 0; i < 6; i++)
                Block(s.Wreck, new Vector3(-13f + 4.6f * i, 3f, i % 2 == 0 ? -half + 1.5f : half - 1.5f), new Vector3(0.6f, 7f - i * 0.5f, 0.6f), Soot, new Vector3(i % 2 == 0 ? 0.45f : -0.5f, 0f, 0.1f * i - 0.2f));
            Rubble(s.Wreck, deep, 2f * half, 26);
        }

        private void Tanks(Node3D place, float from)
        {
            var s = Add(place, new Vector3(-6f, 0f, -49f), from, 14f);
            foreach (var at in new[] { new Vector3(-8f, 0f, 6f), new Vector3(7f, 0f, 6f), new Vector3(-1f, 0f, -8f) })
            {
                Drum(s.Whole, at + Vector3.Up * 4.5f, 6f, 9f, White);
                Drum(s.Whole, at + Vector3.Up * 9.6f, 6f, 1.2f, White.Darkened(0.1f), 0.8f);
                Drum(s.Whole, at + Vector3.Up * 6.6f, 6.06f, 1.1f, Red);
                Drum(s.Wreck, at + Vector3.Up * 1.6f, 6.4f, 3.2f, Soot, 5f);
                Drum(s.Wreck, at + Vector3.Up * 3.25f, 4.6f, 0.2f, Ash);
            }
            Rubble(s.Wreck, 26f, 26f, 16);
        }

        private void Tower(Node3D place, float from)
        {
            var s = Add(place, new Vector3(-26f, 0f, 44f), from, 10f);
            Block(s.Whole, new Vector3(6f, 2.6f, 0f), new Vector3(20f, 5.2f, 13f), Plaster);
            Block(s.Whole, new Vector3(6f, 3.1f, 0f), new Vector3(20.3f, 1.2f, 13.3f), Glass); // a row of windows
            Block(s.Whole, new Vector3(6f, 5.4f, 0f), new Vector3(20.8f, 0.4f, 13.8f), Plaster.Darkened(0.35f));
            Drum(s.Whole, new Vector3(-7f, 6f, 0f), 3f, 12f, Plaster);
            Drum(s.Whole, new Vector3(-7f, 9.5f, 0f), 3.06f, 1.6f, Red);
            Drum(s.Whole, new Vector3(-7f, 13f, 0f), 4f, 2.8f, Glass, 5.2f);
            Drum(s.Whole, new Vector3(-7f, 14.8f, 0f), 5.6f, 0.8f, White);
            Block(s.Whole, new Vector3(-7f, 17.4f, 0f), new Vector3(0.25f, 4.4f, 0.25f), Red);
            Drum(s.Wreck, new Vector3(-7f, 2.5f, 0f), 3.2f, 5f, Ash);
            Drum(s.Wreck, new Vector3(-12f, 1.8f, 7f), 3f, 10f, Soot).Rotation = new Vector3(1.4f, 0.6f, 0f); // the rest of it, lying down
            Block(s.Wreck, new Vector3(8f, 1.3f, -5.6f), new Vector3(17f, 2.6f, 1.2f), Ash);
            Block(s.Wreck, new Vector3(15f, 1.8f, 1f), new Vector3(1.2f, 3.6f, 11f), Soot);
            Rubble(s.Wreck, 24f, 15f, 20);
        }
    }
}
