using System;
using System.Numerics;
using AllTheCircles.Game;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>When the cockpit voice says "altitude" and "pull up": in time to live, and not for merely being low.</summary>
    public class GroundWarningTests
    {
        /// <summary>Leaves the stick alone until told to get out: then wings level and a full pull.</summary>
        private sealed class Hand : IPilot
        {
            public float Out = float.PositiveInfinity;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput { HoldTurn = true };
                if (w.Time < Out) return;
                Vector3 f = Vector3.Normalize(me.Velocity), up = SimMath.Up - f * f.Y;
                float off = up.Length() < 0.3f ? 0f : MathF.Atan2(Vector3.Dot(up, me.Right), Vector3.Dot(up, me.Up));
                input.Roll = Math.Clamp(off * 2f, -1f, 1f);
                input.Pitch = MathF.Abs(off) < 1.4f ? 1f : 0f;
                input.Throttle = 1f;
            }
        }

        private static (float Altitude, float PullUp, Aircraft Me) Fly(AircraftType jet, float height, float speed, float dive, float bank, float react, float seconds)
        {
            var w = new World(1);
            T.Park(w, 1);
            float d = dive * SimMath.Deg2Rad;
            var fwd = new Vector3(0, -MathF.Sin(d), MathF.Cos(d));
            var hand = new Hand();
            var me = w.Spawn(jet, 0, new Vector3(0, height, 0), fwd, speed, hand);
            me.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(fwd, -bank * SimMath.Deg2Rad) * me.Rotation);
            var voice = new GroundWarning();
            float altitude = -1f, pullUp = -1f;
            T.Run(w, seconds, () =>
            {
                if (!me.Alive) return;
                var call = voice.Tick(w, me);
                if (call == GroundWarning.Call.Altitude && altitude < 0f) altitude = w.Time;
                if (call == GroundWarning.Call.PullUp && pullUp < 0f) { pullUp = w.Time; hand.Out = w.Time + react; }
            });
            return (altitude, pullUp, me);
        }

        [Test]
        public void PullUpComesInTimeToLive(
            [Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType jet,
            [Values(150f, 220f, 300f)] float speed, [Values(25f, 40f, 60f)] float dive, [Values(0f, 70f, 130f)] float bank)
        {
            var (altitude, pullUp, me) = Fly(jet, 2500f, speed, dive, bank, 0.8f, 60f);
            Assert.That(pullUp, Is.GreaterThan(0f), "no warning");
            Assert.That(altitude, Is.InRange(0f, pullUp - 0.5f), "the heads-up comes first");
            Assert.That(me.Alive, Is.True, "obeyed 0.8 s late, and still into the ground");
        }

        [Test]
        public void LowAndLevelIsQuiet([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType jet)
        {
            var (altitude, pullUp, me) = Fly(jet, 60f, 250f, 0f, 0f, 0f, 20f);
            Assert.That(me.Alive, Is.True);
            Assert.That(altitude, Is.EqualTo(-1f));
            Assert.That(pullUp, Is.EqualTo(-1f), "200 ft over the sea is where these jets fight");
        }
    }
}
