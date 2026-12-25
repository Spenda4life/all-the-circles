using System;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// How a bot means to fight one enemy, read from the two airframes as built (issue #52): which jet turns better, which
    /// is faster. A pilot knows the other jet's type, so these come from the design numbers (mass, wing, engine, drag): two jets of one type always read exactly even and fight as they always have.
    /// </summary>
    public readonly struct Matchup
    {
        /// <summary>Our best turn rate over theirs at the same height (above 1: we turn better).</summary>
        public readonly float Turn;
        /// <summary>Our top speed over theirs on full burner (above 1: we are faster).</summary>
        public readonly float Speed;
        /// <summary>Turns worse but is faster: make one pass, then run and come back, never stay in their turning fight.</summary>
        public readonly bool Slash;
        /// <summary>More missiles left than they have: shoot at the first good tone, and a second one with the first still flying.</summary>
        public readonly bool Ripple;

        /// <summary>A faster jet on a wider circle: a rate fighter, which wants a two-circle fight and its speed.</summary>
        public readonly bool Rate;
        /// <summary>A slower jet on a tighter circle: a radius fighter, which wants one circle and spends its speed on angle.</summary>
        public readonly bool Tight;

        public Matchup(float turn, float speed, bool slash, bool ripple, bool rate = false, bool tight = false)
        {
            Rate = rate; Tight = tight; Turn = turn; Speed = speed; Slash = slash; Ripple = ripple;
        }

        public static readonly Matchup Even = new Matchup(1f, 1f, false, false);

        public static Matchup Of(Aircraft me, Aircraft them)
        {
            float turn = SimConfig.BotMatchupRate ? BestRate(me) / BestRate(them) : MathF.Sqrt(TurnLoading(them) / TurnLoading(me));
            float speed = MathF.Sqrt(SpeedFactor(me) / SpeedFactor(them));
            float edge = SimConfig.BotEdge;
            bool slash = turn < 1f - edge && speed > 1f + edge;
            bool ripple = turn < 1f - edge && me.Missiles > them.Missiles;
            if (SimConfig.BotPinRoles && me.Type != them.Type && me.Type != AircraftType.Base && them.Type != AircraftType.Base)
                return new Matchup(turn, speed, false, ripple, me.Type == AircraftType.RateJet, me.Type == AircraftType.RadiusJet);
            float wide = MathF.Sqrt(TurnLoading(me) / TurnLoading(them)) / turn; // our tightest circle over theirs: corner speed over best rate
            return new Matchup(turn, speed, slash, ripple, speed > 1f + edge && wide > 1f + edge && !slash, speed < 1f - edge && wide < 1f - edge);
        }

        /// <summary>
        /// The best turn rate goes as one over the best turn speed, which goes as the square root of this: weight times the
        /// g limit over the lift the wing makes at the flight computer's alpha limit. Weight is the jet without weapons.
        /// </summary>
        public static float TurnLoading(Aircraft a)
        {
            var b = a.Body;
            return b.Frame.EmptyMass * b.Fbw.MaxG / Math.Max(b.Frame.WingArea * b.LiftCoefficient(b.Fbw.MaxAlpha), 0.01f);
        }

        /// <summary>
        /// The best turn rate, up to a constant: g sqrt(n^2 - 1) over the corner speed, which goes as sqrt(<see cref="TurnLoading"/>).
        /// One over the corner speed alone (TurnLoading) reads a higher g limit as a worse turn (harness probe, rate vs radius).
        /// </summary>
        public static float BestRate(Aircraft a)
        {
            float n = a.Body.Fbw.MaxG;
            return MathF.Sqrt(Math.Max(n * n - 1f, 0f)) / MathF.Sqrt(Math.Max(TurnLoading(a), 0.01f));
        }

        /// <summary>
        /// Top speed goes as the square root of this: burner thrust over the drag area at speed (the clean wing's drag and
        /// the transonic rise). Stores left out: they are what it carries, not the jet.
        /// </summary>
        public static float SpeedFactor(Aircraft a)
        {
            var f = a.Body.Frame;
            return f.BurnerThrust / Math.Max(f.WingArea * (f.ZeroLiftDrag + f.WaveDrag), 0.01f);
        }
    }
}
