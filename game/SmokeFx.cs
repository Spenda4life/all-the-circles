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
            public float Age, Life, Size0, Size1, Shade, Alpha, Spin;
        }

        private const int MaxPuffs = 12000;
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
            int n = (int)(d / Mathf.Lerp(2.6f, 1.6f, hurt));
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
                    Size0 = Mathf.Lerp(1f, 2.4f, hurt) * r, Size1 = Mathf.Lerp(3f, 11f, hurt) * r,
                    Shade = Mathf.Lerp(0.42f, 0.05f, hurt) * r, Alpha = Mathf.Lerp(0.6f, 0.9f, hurt),
                    Spin = _rng.RandfRange(0f, Mathf.Tau),
                });
            }
        }

        /// <summary>One missile this frame: white smoke from <paramref name="at"/>, its nozzle, while the motor burns.</summary>
        public void LayRocket(int id, bool burning, Vector3 at, float dt)
        {
            int key = -1 - id;
            if (!burning) { _last.Remove(key); return; }
            if (!_last.TryGetValue(key, out var from)) { _last[key] = at; return; }
            if (dt <= 0f) return;
            float d = from.DistanceTo(at);
            if (d > MaxJump) { _last[key] = at; return; }
            int n = (int)(d / 2.2f);
            if (n <= 0) return;
            _last[key] = at;
            Vector3 along = (at - from) / d;
            for (int k = 1; k <= n; k++)
            {
                float r = _rng.RandfRange(0.7f, 1.3f);
                _puffs.Add(new Puff
                {
                    Pos = from.Lerp(at, k / (float)n) + Scatter(0.35f), Vel = Scatter(1.8f), Along = along,
                    Age = -dt * k / n, Life = 6.5f * r, Size0 = 1.5f * r, Size1 = 9f * r,
                    Shade = _rng.RandfRange(0.95f, 1.15f), Alpha = 0.85f, Spin = _rng.RandfRange(0f, Mathf.Tau),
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
            for (int i = 0; i < _puffs.Count; i++)
            {
                var p = _puffs[i];
                float t = p.Age / p.Life;
                Vector3 to = p.Pos - eye;
                float dist = Mathf.Max(to.Length(), 0.01f);
                // Seen end-on the puffs stack up into a wall, right where a jet on your six (or the one you chase) is: thin
                // each by how much they overlap from here, so the trail stays see-through along its length.
                float across = Mathf.Clamp(3f * to.Cross(p.Along).Length() / dist, EndOn, 1f);
                float a = p.Alpha * (1f - t * t) * across * Mathf.SmoothStep(NearFade0, NearFade1, dist);
                float size = Mathf.Lerp(p.Size0, p.Size1, Mathf.Sqrt(t));
                FlareFx.Put(_buf, i, (face * new Basis(Vector3.Back, p.Spin + t * 0.6f)).Scaled(Vector3.One * size), p.Pos, new Color(p.Shade, p.Shade, p.Shade, a));
            }
            FlareFx.End(_smoke, _buf, _puffs.Count);
        }

        public void Clear()
        {
            _puffs.Clear();
            _last.Clear();
            _smoke.VisibleInstanceCount = 0;
        }
    }
}
