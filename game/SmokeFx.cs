using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Damage shown on the jet itself (owner's ask, 2026-12-22): a hit jet trails smoke, and every further hit makes it
    /// thicker, longer and darker, from a thin grey wisp to a black plume. It is dark where flare smoke is white, and leaks
    /// from the side of the engine bay so the burner flame stays in view. Drawn from <see cref="Aircraft.Health"/>, which
    /// every snapshot already carries for every jet, so online everyone sees the same smoke. Missiles' motor smoke is laid here
    /// too (<see cref="LayRocket"/>): thick, white and billowing (owner's ask, 2026-12-24).
    /// </summary>
    public sealed class SmokeFx
    {
        private struct Puff
        {
            public Vector3 Pos, Vel, Along; // Along: the way the jet was going when it left this
            public float Age, Life, Size0, Size1, Shade, Alpha, Spin, Drag;
            public float Glow;  // s: how long the motor's fire still colours it
            public bool Cloud;  // a burst, not part of a trail: no thinning along it
        }

        private static int MaxPuffs => Graphics.Simple ? 800 : 12000;
        private static float Sparse => Graphics.Simple ? 2f : 1f; // times as far apart, and a little bigger for it
        private static float Fat => Graphics.Simple ? 2.2f : 1f;
        private const float MaxJump = 400f;              // m in a frame: further is a respawn or a correction, not a path to fill
        private const float NearFade0 = 4f, NearFade1 = 14f; // m from the camera: smoke fades out between these instead of filling the screen
        private const float EndOn = 0.15f;               // least share of a puff's opacity when looking straight along the trail
        private static readonly Vector3 Leak = new Vector3(-1.1f, 0.35f, 4.5f); // on the jet (nose toward -Z): the left of the engine bay

        private readonly MultiMesh _smoke;
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly Dictionary<int, Vector3> _last = new Dictionary<int, Vector3>(); // jet id (missiles: -1 - id) -> where it last laid smoke
        private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
        private float[] _buf = new float[0];

        /// <remarks>Drawn after the engine's heat haze (JetStyle), whose copy of the screen has no smoke in it and would paint it out behind the jet.</remarks>
        public SmokeFx(Node3D root) { _smoke = FlareFx.Layer(root, FlareFx.SmokeTexture(), BaseMaterial3D.BlendModeEnum.Mix, priority: 1); }

        /// <summary>One jet this frame, where it is drawn. Call for each, then <see cref="Age"/> with the same dt, which ages the new puffs too.</summary>
        public void Lay(Aircraft a, Vector3 pos, Quaternion rot, float dt) => Lay(a.Id, a.Alive ? 1f - a.Health / Mathf.Max(a.Def.Health, 1f) : 0f, pos, rot, dt);

        /// <param name="hurt">How damaged the jet is: 0 whole (or down), 1 about to go.</param>
        public void Lay(int id, float hurt, Vector3 pos, Quaternion rot, float dt)
        {
            hurt = Mathf.Clamp(hurt, 0f, 1f);
            if (hurt <= 0f) { _last.Remove(id); return; }
            Vector3 at = pos + rot * Leak;
            if (!_last.TryGetValue(id, out var from)) { _last[id] = at; return; }
            if (dt <= 0f) return;
            float d = from.DistanceTo(at);
            if (d > MaxJump) { _last[id] = at; return; }
            hurt = Mathf.Pow(hurt, 0.7f); // the first hit already shows
            int n = (int)(d / (Mathf.Lerp(2.6f, 1.6f, hurt) * Sparse));
            if (n <= 0) return;
            _last[id] = at;
            Vector3 along = (at - from) / d;
            for (int k = 1; k <= n; k++)
            {
                float r = _rng.RandfRange(0.8f, 1.2f);
                _puffs.Add(new Puff
                {
                    Pos = from.Lerp(at, k / (float)n) + Scatter(0.15f + 0.35f * hurt), Vel = Scatter(0.6f + 1.4f * hurt) + Vector3.Up * 0.8f, Along = along,
                    Age = -dt * k / n, Life = Mathf.Lerp(1.1f, 4.5f, hurt) * r,
                    Size0 = Mathf.Lerp(1f, 2.4f, hurt) * r * Fat, Size1 = Mathf.Lerp(3f, 11f, hurt) * r,
                    Shade = Mathf.Lerp(0.42f, 0.05f, hurt) * r, Alpha = Mathf.Lerp(0.6f, 0.9f, hurt),
                    Spin = _rng.RandfRange(0f, Mathf.Tau),
                });
            }
        }

        /// <summary>One missile this frame: white smoke from <paramref name="at"/>, its nozzle, while the motor burns, and a burst of it as it lights.</summary>
        /// <param name="lit">Seconds since the motor lit.</param>
        /// <param name="nose">The way it points.</param>
        /// <param name="carry">The velocity it was let go with.</param>
        public void LayRocket(int id, bool burning, Vector3 at, float dt, float lit = 99f, Vector3 nose = default, Vector3 carry = default)
        {
            int key = -1 - id;
            if (!burning) { _last.Remove(key); return; }
            if (!_last.TryGetValue(key, out var from))
            {
                _last[key] = at;
                if (lit < 0.1f) Ignition(at, nose, carry, dt);
                return;
            }
            if (dt <= 0f) return;
            float d = from.DistanceTo(at);
            if (d > MaxJump) { _last[key] = at; return; }
            bool close = lit < 0.8f; // by the jet, where it is seen from metres away, the puffs must not show as a string of beads
            int n = (int)(d / ((close ? 0.9f : 2.2f) * Sparse));
            if (n <= 0) return;
            _last[key] = at;
            Vector3 along = (at - from) / d;
            for (int k = 1; k <= n; k++)
            {
                float r = _rng.RandfRange(0.7f, 1.3f);
                _puffs.Add(new Puff
                {
                    Pos = from.Lerp(at, k / (float)n) + Scatter(0.35f), Vel = Scatter(1.8f), Along = along,
                    Age = -dt * k / n, Life = (Graphics.Simple ? 4.5f : 6.5f) * r, Size0 = (close ? 1.7f : 2.6f) * r * Fat, Size1 = 9f * r,
                    Shade = _rng.RandfRange(0.95f, 1.15f), Alpha = 0.85f, Spin = _rng.RandfRange(0f, Mathf.Tau), Glow = 0.12f,
                });
            }
        }

        /// <summary>The motor lighting: smoke blown back out of the nozzle in a cone, and a ring of it rolling outward, lit from inside.</summary>
        private void Ignition(Vector3 at, Vector3 nose, Vector3 carry, float dt)
        {
            nose = nose.Normalized(); // Rotated refuses one a rounding error off, and a frame of the debrief was lost to it
            Vector3 side = nose.Cross(Mathf.Abs(nose.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
            for (int i = 0; i < 70; i += Graphics.Simple ? 3 : 1)
            {
                bool ring = i >= 46;
                Vector3 out_ = side.Rotated(nose, _rng.RandfRange(0f, Mathf.Tau));
                float r = _rng.RandfRange(0.7f, 1.3f);
                Vector3 blow = ring ? out_ * _rng.RandfRange(14f, 24f) - nose * _rng.RandfRange(0f, 12f) : out_ * _rng.RandfRange(0f, 9f) - nose * _rng.RandfRange(10f, 90f);
                Vector3 vel = carry * 0.85f + blow; // a frame back along it: Age() is about to move it on
                _puffs.Add(new Puff
                {
                    Pos = at + out_ * 0.3f - vel * dt, Age = -dt, Vel = vel,
                    Along = nose, Drag = 3.5f, Cloud = true,
                    Life = (ring ? 1.6f : 2.6f) * r, Size0 = 0.7f * r, Size1 = (ring ? 5f : 7.5f) * r,
                    Shade = _rng.RandfRange(0.92f, 1.12f), Alpha = 0.7f, Spin = _rng.RandfRange(0f, Mathf.Tau), Glow = 0.22f * r,
                });
            }
        }

        private Vector3 Scatter(float r) => new Vector3(_rng.RandfRange(-r, r), _rng.RandfRange(-r, r), _rng.RandfRange(-r, r));

        /// <summary>Drifts and fades the smoke by dt (0 when frozen).</summary>
        public void Age(float dt)
        {
            int live = 0;
            for (int i = 0; i < _puffs.Count; i++)
            {
                var p = _puffs[i];
                p.Age += dt;
                if (p.Age >= p.Life) continue;
                p.Pos += p.Vel * dt;
                if (p.Drag > 0f) p.Vel *= Mathf.Exp(-p.Drag * dt);
                _puffs[live++] = p;
            }
            _puffs.RemoveRange(live, _puffs.Count - live);
            if (live > MaxPuffs) _puffs.RemoveRange(0, live - MaxPuffs); // oldest first
        }

        public void Draw(Camera3D cam)
        {
            if (cam == null) { _smoke.VisibleInstanceCount = 0; return; }

            var face = cam.GlobalTransform.Basis;
            Vector3 eye = cam.GlobalPosition;
            FlareFx.Begin(_smoke, ref _buf, _puffs.Count);
            int n = 0;
            for (int i = 0; i < _puffs.Count; i++)
            {
                var p = _puffs[i];
                float t = p.Age / p.Life;
                Vector3 to = p.Pos - eye;
                float dist = Mathf.Max(to.Length(), 0.01f);
                // Seen end-on the puffs stack up into a wall, right where a jet on your six (or the one you chase) is: thin
                // each by how much they overlap from here, so the trail stays see-through along its length.
                float across = p.Cloud ? 1f : Mathf.Clamp(3f * to.Cross(p.Along).Length() / dist, EndOn, 1f);
                float a = p.Alpha * (1f - t * t) * across * Mathf.SmoothStep(NearFade0, NearFade1, dist);
                if (a < 0.002f) continue; // too faint to see, and right by the camera it would cover the whole screen
                float size = Mathf.Lerp(p.Size0, p.Size1, Mathf.Sqrt(t));
                FlareFx.Put(_buf, n++, (face * new Basis(Vector3.Back, p.Spin + t * 0.6f)).Scaled(Vector3.One * size), p.Pos, Lit(p, a));
            }
            FlareFx.End(_smoke, _buf, n);
        }

        /// <summary>Its colour: still orange from the motor's fire for its first moments.</summary>
        private static Color Lit(in Puff p, float a)
        {
            float hot = p.Glow > 0f ? Mathf.Clamp(1f - p.Age / p.Glow, 0f, 1f) : 0f;
            return new Color(p.Shade * (1f + 1.6f * hot), p.Shade * (1f + 0.35f * hot), p.Shade * (1f - 0.45f * hot), a);
        }

        public void Clear()
        {
            _puffs.Clear();
            _last.Clear();
            _smoke.VisibleInstanceCount = 0;
        }
    }
}
