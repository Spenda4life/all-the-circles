using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The final kill close up: a flash, a fireball that breaks up and cools into dark smoke, and burning pieces thrown out
    /// of it. The match's own explosion is two plain balls, made to be seen for a moment from far off; in slow motion from
    /// 50 m it is the whole picture. The airfield's hits and its end use it too (<see cref="AirfieldView"/>). Drawn as <see cref="FlareFx"/> draws: layers of camera-facing quads.
    /// </summary>
    public sealed class BlastFx
    {
        private struct Bit { public Vector3 Pos, Vel; public float Age, Life, Size0, Size1, Spin, Drag, Fall, Hot; public bool Ember, Cold; }

        private readonly MultiMesh _smoke, _fire;
        private float[] _smokeBuf = new float[0], _fireBuf = new float[0];
        private readonly List<Bit> _bits = new List<Bit>();
        private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
        private Vector3 _flashAt;
        private float _flashAge = 1f, _flashSize = 1f;
        private const float FlashLife = 0.12f;

        public BlastFx(Node3D root)
        {
            _smoke = FlareFx.Layer(root, FlareFx.SmokeTexture(), BaseMaterial3D.BlendModeEnum.Mix);
            _fire = FlareFx.Layer(root, FlareFx.GlowTexture(), BaseMaterial3D.BlendModeEnum.Add);
        }

        private Vector3 Way()
        {
            var v = new Vector3(_rng.Randfn(), _rng.Randfn(), _rng.Randfn());
            return v.LengthSquared() > 1e-6f ? v.Normalized() : Vector3.Up;
        }

        /// <param name="drift">The jet's velocity: the wreck carries on along it.</param>
        /// <param name="size">How many times a jet's explosion it is.</param>
        public void Burst(Vector3 at, Vector3 drift, float size = 1f)
        {
            _flashAt = at;
            _flashAge = 0f;
            _flashSize = size;
            float last = Mathf.Sqrt(size); // a bigger one hangs longer
            for (int i = 0; i < 70; i += Graphics.Simple ? 3 : 1)
                _bits.Add(new Bit
                {
                    Pos = at + Way() * 2f * size, Vel = drift * _rng.RandfRange(0.1f, 0.5f) + Way() * _rng.RandfRange(5f, 55f) * size, Drag = 4f / last,
                    Life = _rng.RandfRange(0.7f, 1.6f) * last, Size0 = _rng.RandfRange(3f, 6f) * size, Size1 = _rng.RandfRange(9f, 17f) * size, Spin = _rng.RandfRange(0f, Mathf.Tau), Hot = 0.6f * last,
                });
            for (int i = 0; i < 45; i += Graphics.Simple ? 2 : 1)
                _bits.Add(new Bit
                {
                    Pos = at, Vel = drift * _rng.RandfRange(0.4f, 0.9f) + Way() * _rng.RandfRange(25f, 110f) * last, Drag = 0.6f, Fall = SimMath.G,
                    Life = _rng.RandfRange(0.5f, 1.4f) * last, Size0 = _rng.RandfRange(0.7f, 1.8f) * last, Size1 = 0.3f, Ember = true,
                });
        }

        /// <summary>Earth and grit thrown up where a round struck the ground.</summary>
        public void Dust(Vector3 at)
        {
            for (int i = 0; i < 4; i++)
                _bits.Add(new Bit { Pos = at, Vel = new Vector3(_rng.RandfRange(-5f, 5f), _rng.RandfRange(6f, 22f), _rng.RandfRange(-5f, 5f)), Drag = 1.6f, Fall = 6f, Life = _rng.RandfRange(0.7f, 1.4f), Size0 = 2f, Size1 = _rng.RandfRange(6f, 10f), Spin = _rng.RandfRange(0f, Mathf.Tau), Cold = true });
        }

        /// <summary>A round striking a jet that flies at <paramref name="drift"/>: a handful of sparks off it.</summary>
        public void Sparks(Vector3 at, Vector3 drift)
        {
            for (int i = 0; i < 10; i++)
                _bits.Add(new Bit { Pos = at, Vel = drift * 0.9f + Way() * _rng.RandfRange(5f, 40f), Drag = 1f, Life = _rng.RandfRange(0.1f, 0.3f), Size0 = _rng.RandfRange(0.8f, 1.8f), Size1 = 0.2f, Ember = true });
        }

        public void Draw(float dt, Camera3D cam)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                b.Vel = b.Vel * Mathf.Exp(-b.Drag * dt) + Vector3.Down * (b.Fall * dt);
                b.Pos += b.Vel * dt;
                _bits[i] = b;
            }
            _flashAge += dt;

            var face = cam.GlobalTransform.Basis;
            int smoke = 0, fire = 0;
            FlareFx.Begin(_smoke, ref _smokeBuf, _bits.Count);
            FlareFx.Begin(_fire, ref _fireBuf, _bits.Count + 1);
            foreach (var b in _bits)
            {
                float t = b.Age / b.Life, size = Mathf.Lerp(b.Size0, b.Size1, Mathf.Sqrt(t));
                float heat = b.Cold ? 0f : Mathf.Clamp(1f - b.Age / (b.Ember ? b.Life : b.Hot), 0f, 1f);
                var turned = face * new Basis(Vector3.Back, b.Spin + t);
                if (!b.Ember)
                {
                    // Lit from inside at first, soot after.
                    float soot = 0.2f + 0.14f * t;
                    var c = b.Cold ? new Color(0.5f, 0.45f, 0.36f) : new Color(soot, soot, soot).Lerp(new Color(1f, 0.5f, 0.12f), heat * heat);
                    FlareFx.Put(_smokeBuf, smoke++, turned.Scaled(Vector3.One * size), b.Pos, new Color(c, 0.65f * (1f - t * t)));
                }
                if (heat > 0f) FlareFx.Put(_fireBuf, fire++, turned.Scaled(Vector3.One * size * (b.Ember ? 1.4f : 1f)), b.Pos, new Color(1f, 0.35f + 0.4f * heat, 0.1f + 0.2f * heat, heat * (b.Ember ? 1f : 0.55f)));
            }
            if (_flashAge < FlashLife)
            {
                float t = _flashAge / FlashLife;
                FlareFx.Put(_fireBuf, fire++, face.Scaled(Vector3.One * Mathf.Lerp(25f, 60f, t) * _flashSize), _flashAt, new Color(1f, 0.92f, 0.75f, 1f - t));
            }
            FlareFx.End(_smoke, _smokeBuf, smoke);
            FlareFx.End(_fire, _fireBuf, fire);
        }

        public void Clear()
        {
            _bits.Clear();
            _flashAge = FlashLife;
            FlareFx.End(_smoke, _smokeBuf, 0);
            FlareFx.End(_fire, _fireBuf, 0);
        }
    }
}
