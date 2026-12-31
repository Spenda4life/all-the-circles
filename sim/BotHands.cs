using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>A bot: the world passes what it wants through <see cref="BotHands"/> before the jet gets it.</summary>
    public interface IBotPilot : IPilot
    {
        /// <summary>Harness only: no limits, as every bot flew until 2026-12-31.</summary>
        bool Superhuman => false;
    }

    /// <summary>
    /// A bot's hands on the controller (owner, 2026-12-31: bots are limited to inputs a controller or keyboard can make). The stick is
    /// round, so its corner is 0.71 of each axis; it takes time to cross; a button pressed or let go stays so a moment; and the
    /// throttle has what a player's has: the trigger, or the speed brake. For every bot at every level, whatever brain it has.
    /// </summary>
    public sealed class BotHands
    {
        private Vector2 _stick;
        private float _gunAt = -1f, _overAt = -1f, _brakeAt = -1f, _flaresAt = -1f;
        private bool _gun, _over, _brake, _flares;
        private IPilot _whose;

        public void Reset() { _stick = Vector2.Zero; _gunAt = _overAt = _brakeAt = _flaresAt = -1f; _gun = _over = _brake = _flares = false; }

        /// <summary>The pilot of this jet thinks, and a bot's wishes go through its hands. A pilot new to the seat starts with the stick centred.</summary>
        public static void Think(World w, Aircraft a, IPilot pilot, float dt, ref ControlInput input)
        {
            if (pilot == null) return;
            pilot.Think(w, a, dt, ref input);
            if (a.Hands._whose != pilot) { a.Hands.Reset(); a.Hands._whose = pilot; }
            if (pilot is IBotPilot { Superhuman: false }) a.Hands.Move(w.Time, dt, ref input);
        }

        public void Move(float now, float dt, ref ControlInput input)
        {
            var want = new Vector2(input.Roll, input.Pitch);
            if (want.LengthSquared() > 1f) want = Vector2.Normalize(want);
            Vector2 way = want - _stick;
            float most = SimConfig.BotStickSpeed * dt, far = way.Length();
            _stick = far <= most ? want : _stick + way * (most / far); // straight across, so never outside the round
            input.Roll = _stick.X;
            input.Pitch = _stick.Y;
            input.FireGun = Press(ref _gun, ref _gunAt, input.FireGun, now);
            input.OverPull = Press(ref _over, ref _overAt, input.OverPull, now);
            input.Flares = Press(ref _flares, ref _flaresAt, input.Flares, now);
            // The speed brake is a button too, and off the trigger is cruise power: only the brake idles the engine.
            bool brake = Press(ref _brake, ref _brakeAt, input.Throttle <= PilotInput.SlowDown, now);
            input.Throttle = brake ? PilotInput.SlowDown : System.Math.Max(input.Throttle, 0f);
        }

        private static bool Press(ref bool down, ref float at, bool want, float now)
        {
            if (want != down && now - at >= SimConfig.BotButtonHold) { down = want; at = now; }
            return down;
        }
    }
}
