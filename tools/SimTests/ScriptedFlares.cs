using System;
using AllTheCircles.Sim;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Flies a jet as its pilot would, and presses the flare button (with <c>WeaponDefs.Flare.Auto</c> off) until the jet has
    /// released at least one pair per scheduled time, all due in the first 20 s of the match. Flare tests take their flares
    /// from this, not from whatever a seeded bot match happens to release, so a change to how bots fly cannot empty them (#129).
    /// </summary>
    internal sealed class ScriptedFlares : IPilot
    {
        /// <summary>Pairs each wrapped jet releases: half its 12, so the pilot's own presses never leave the script short.</summary>
        public const int Pairs = 6;
        // Pair k is due at Start + k * Every s: 1 s to 6 s. Teams start 30 km apart, so no enemy can reach a jet by then; early,
        // because two wingmen can collide sooner than that (seed 10 of the net-session test lost two at 11 s with pairs to 14.5 s).
        private const float Start = 1f, Every = 1f, Until = 20f;

        private readonly IPilot _inner;
        private float _t;

        public ScriptedFlares(IPilot inner) { _inner = inner; }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            _inner?.Think(w, me, dt, ref input);
            _t += dt; // its own clock: a client's mirror world does not count ticks
            if (_t < Start || _t > Until) return;
            int due = Math.Min(Pairs, 1 + (int)((_t - Start) / Every));
            if (me.StartFlares - me.Flares < 2 * due) input.Flares = true; // held until the pair is out (the dispenser's interval)
        }
    }
}
