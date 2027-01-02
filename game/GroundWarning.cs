using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Game
{
    /// <summary>
    /// When the cockpit voice speaks up about the ground. Not by height, since these jets fight low on purpose: it flies the
    /// jet on along its present path, at its present pull, and only when that ends in the ground asks how long the pilot can
    /// still wait before rolling wings level and pulling no longer gets out. Engine-free: tools/SimTests runs it too.
    /// </summary>
    public sealed class GroundWarning
    {
        public enum Call { None, Altitude, PullUp }

        /// <summary>s the pilot has left before the last pull-up that clears: time to hear the words and get the stick moving, and for the heads-up before them.</summary>
        public const float PullUpLead = 1.2f, AltitudeLead = 3f;
        private const float Ahead = 9f;      // s the present path is flown on
        private const float Clear = 12f;     // m over the ground that counts as getting out
        private const float RollBy = 0.45f;  // share of the jet's roll rate a pilot gets wings level at
        private const float Step = 0.1f, Every = 0.05f;
        private const float Steady = 0.1f;   // s the danger must last before a word: the nose sweeping past the ground says nothing
        private const float Quiet = 6f;      // s out of danger before the heads-up may come again

        private float _last = -1f, _pull, _low, _safe = Quiet;
        private bool _told;

        public Call Now { get; private set; }

        public void Reset()
        {
            _last = -1f; _pull = _low = 0f; _safe = Quiet; _told = false;
            Now = Call.None;
        }

        /// <summary>Every frame. <see cref="Call.Altitude"/> comes once per descent, <see cref="Call.PullUp"/> for as long as it is true.</summary>
        public Call Tick(World w, Aircraft me)
        {
            float dt = w.Time - _last;
            if (dt < 0f || dt > 1f) { Reset(); _last = w.Time; return Now; } // another moment of a recording, or the first look
            if (dt < Every) return Now;
            _last = w.Time;
            var danger = Danger(w, me);
            _pull = danger == Call.PullUp ? _pull + dt : 0f;
            _low = danger != Call.None ? _low + dt : 0f;
            _safe = danger == Call.None ? _safe + dt : 0f;
            if (_safe >= Quiet) _told = false;
            if (_pull >= Steady) { _told = true; Now = Call.PullUp; }
            else if (_low >= Steady && !_told) { _told = true; Now = Call.Altitude; }
            else Now = Call.None;
            return Now;
        }

        /// <summary>What the jet's path calls for at this moment, before any of the above keeps it quiet.</summary>
        public static Call Danger(World w, Aircraft me)
        {
            float height = me.Position.Y - w.Surface(me.Position), sink = Math.Max(-me.Velocity.Y, 0f);
            if (height > 1500f + sink * Ahead) return Call.None; // far too high for any of this
            var g = new Ghost(me, true) { RollBy = RollBy, Load = me.Body.G }; // a recording gives the g but not the acceleration
            float pull = me.Body.G;
            bool burner = me.Body.Burner;
            Ghost soon = g, later = g;
            bool hits = false;
            int first = (int)MathF.Round(PullUpLead / Step), second = (int)MathF.Round(AltitudeLead / Step), steps = (int)MathF.Round(Ahead / Step);
            for (int i = 1; i <= steps && !hits; i++)
            {
                g.Fly(pull, burner, Step);
                hits = g.P.Y <= w.Surface(g.P) + SimConfig.CrashClearance;
                if (i <= first) soon = g;
                if (i <= second) later = g;
            }
            if (!hits) return Call.None;
            return !GetsOut(w, soon) ? Call.PullUp : !GetsOut(w, later) ? Call.Altitude : Call.None;
        }

        /// <summary>Wings level and a full pull from here: does it clear the ground?</summary>
        private static bool GetsOut(World w, Ghost g)
        {
            for (float t = 0f; t < 10f; t += Step)
            {
                if (g.P.Y - w.Surface(g.P) < Clear) return false;
                if (g.F.Y > 0.35f) return true; // climbing away
                g.Pull(SimMath.Up, g.Jet.MaxG, true, Step);
            }
            return true;
        }
    }
}
