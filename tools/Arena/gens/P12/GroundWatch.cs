using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    /// <summary>
    /// The jet's own ground watch, as real ones have (Auto GCAS): flown on as asked for a moment, is there still a way out that
    /// clears the ground, straight up or pulling up to a side? While there is, it leaves the stick alone. When the last way
    /// closes it flies the best of them until one is open again.
    /// </summary>
    public sealed class GroundWatch
    {
        private static readonly float[] Lean = { 0f, -40f, 40f, -68f, 68f }; // deg from straight up the lift is held
        private float _next; private int _way; private float _until = -1f;
        public bool Pulling { get; private set; }
        public void Reset() { _next = 0f; _way = 0; _until = -1f; Pulling = false; }

        /// <summary>True: fly <paramref name="desired"/> as changed, on the burner, at full pull.</summary>
        public bool Check(World w, Aircraft me, ref Vector3 desired, float maxG)
        {
            var c = Cfg.Now;
            if (c.GroundLead <= 0f) return Pulling = false;
            if (w.Time >= _next)
            {
                _next = w.Time + 0.1f;
                float sink = Math.Max(0f, -me.Velocity.Y), height = me.Position.Y - Eyes.Ground(w, me.Position);
                if (height > 1200f + sink * 12f) Pulling = false;
                else
                {
                    float best = float.MinValue; int way = _way; bool open = false;
                    var start = new Ghost(me, true) { RollBy = c.GroundRollBy };
                    float need = c.GroundMiss * (Pulling ? 1.3f : 1f) + c.GroundRoll * Math.Max(0f, -me.Up.Y); // on its back it must roll first, which the ghost does too fast
                    for (int k = 0; k < Lean.Length; k++)
                    {
                        float miss = Out(w, start, desired, maxG, Lean[k] * SimMath.Deg2Rad, c, Pulling ? 0.1f : c.GroundLead);
                        if (miss > need) { open = true; break; }
                        if (k == _way && Pulling) miss += c.GroundHold; // no changing its mind for little: each change starts the roll again
                        if (miss > best) { best = miss; way = k; }
                    }
                    if (!open) { _way = way; _until = w.Time + 0.3f; }
                    Pulling = !open || w.Time < _until;
                }
            }
            if (!Pulling) return false;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            desired = SimMath.SafeNormalize(f + Lift(f, Lean[_way] * SimMath.Deg2Rad) * 1.5f, f);
            return true;
        }

        private static Vector3 Lift(Vector3 f, float lean)
        {
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), SimMath.Right);
            return Vector3.Cross(f, right) * MathF.Cos(lean) + right * MathF.Sin(lean);
        }

        /// <summary>The least height over the ground of flying on for a moment and then this way out, over the next ten seconds.</summary>
        private static float Out(World w, Ghost g, Vector3 desired, float maxG, float lean, Cfg c, float lead)
        {
            const float dt = 0.25f;
            float least = float.MaxValue;
            int on = Math.Max(1, (int)MathF.Round(lead / dt));
            for (int i = 0; i < 40; i++)
            {
                if (i < on) g.Toward(desired, Math.Min(maxG, g.Jet.MaxG), true, dt);
                // Climbing well enough it eases to a straight climb: a loop is not a way out.
                else if (g.F.Y > 0.45f) { g.Over = false; g.Toward(SimMath.SafeNormalize(SimMath.SafeNormalize(SimMath.Flat(g.F), g.F) + new Vector3(0f, 0.45f, 0f), g.F), g.Jet.MaxG, true, dt); }
                else { g.Over = c.GroundOver; g.Pull(Lift(g.F, lean), c.GroundOver ? g.Jet.OverG : g.Jet.MaxG, true, dt); }
                least = Math.Min(least, g.P.Y - Eyes.Ground(w, g.P));
                if (least < c.GroundMiss * 0.2f && i > on + 12) break;
            }
            return least;
        }
    }
}
