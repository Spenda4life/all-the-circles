using System;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// What a jet's full pull costs, flown on the flight model: a level 180 on full burner, entered at 120% of the corner speed
    /// (owner's yardstick for the normal turn, 2026-12-30). The corner is the jet's real one, with all of the wing's lift, so
    /// it stays put while <see cref="FlyByWire.PullShare"/> is tuned.
    /// </summary>
    public readonly struct LevelTurn
    {
        /// <summary>m: about 13,000 ft. The answer changes a lot with height, so it is always asked at this one.</summary>
        public const float Height = 4000f;
        public const float EntryShare = 1.2f;
        private const float Stores = 300f, Longest = 30f; // kg of weapons; s

        /// <summary>m/s.</summary>
        public readonly float Corner, Exit;
        /// <summary>0 if the jet did not get round.</summary>
        public readonly float Seconds;
        public float ExitShare => Exit / Corner;

        private LevelTurn(float corner, float exit, float seconds) { Corner = corner; Exit = exit; Seconds = seconds; }

        public static LevelTurn Fly(Airframe frame, FlyByWire fbw)
        {
            var b = new FlightBody { Frame = frame, Fbw = fbw, StoresMass = Stores };
            float corner = MathF.Sqrt(2f * b.Mass * SimMath.G * fbw.MaxG / Math.Max(Atmosphere.Density(Height) * frame.WingArea * frame.Lift.MaxLift, 0.01f));
            b.Reset(new Vector3(0f, Height, 0f), SimMath.Forward, corner * EntryShare);
            b.Power = 2f;
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -1.3f)); // already banked, about 75°
            Vector3 last = SimMath.Flat(b.Velocity);
            float turned = 0f;
            for (int i = 1; i <= Longest * FlightBody.StepRate; i++)
            {
                b.Input = new PilotInput { Pitch = 1f, Throttle = 1f };
                b.Step();
                // The bank that holds the height, set straight about the flight path: rolling is not what is measured.
                float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - Height) * 0.004f);
                float want = MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
                float roll = Math.Clamp(want - MathF.Atan2(-b.Right.Y, b.Up.Y), -0.01f, 0.01f);
                b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(b.Velocity, b.Forward), -roll) * b.Rotation);
                Vector3 now = SimMath.Flat(b.Velocity);
                turned += SimMath.Angle(last, now);
                last = now;
                if (turned >= MathF.PI) return new LevelTurn(corner, b.Speed, i * FlightBody.StepTime);
            }
            return new LevelTurn(corner, b.Speed, 0f);
        }
    }
}
