using System;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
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

        // MATCH_TODAY=1: judge each jet by the game's own numbers, whatever TRIAL made of it. Its edges are trained on those, and a small step over one
        // (BotSlashEdge) turns on hit-and-run and a head-on missile: a jump in how it fights that is no part of what the change is worth.
        private static readonly AllTheCircles.Sim.Flight.FlightBody[] Own = Environment.GetEnvironmentVariable("MATCH_TODAY") == "1" ? new[]
        {
            new AllTheCircles.Sim.Flight.FlightBody { Frame = AllTheCircles.Sim.Flight.JetAero.RateJet(), Fbw = AllTheCircles.Sim.Flight.JetAero.RateJetComputer() }, new AllTheCircles.Sim.Flight.FlightBody { Frame = AllTheCircles.Sim.Flight.JetAero.RadiusJet(), Fbw = AllTheCircles.Sim.Flight.JetAero.RadiusJetComputer() },
        } : null;
        // MATCH_TODAY=0.9.3: the same where the jets' own numbers in JetAero changed (a jet branch merged in): turn loading, g limit and speed factor as release 0.9.3 had them, rate jet then radius jet.
        private static readonly (float Turn, float MaxG, float Speed)[] Held = Environment.GetEnvironmentVariable("MATCH_TODAY") == "0.9.3" ? new[] { (2810.8857f, 9.5f, 171922.47f), (1242.7305f, 6.5f, 93802.586f) } : null;
        private static (float Turn, float MaxG, float Speed)? Hold(Aircraft a) => Held == null ? null : Held[a.Def.Type == AircraftType.RadiusJet ? 1 : 0];
        private static AllTheCircles.Sim.Flight.FlightBody Read(Aircraft a) => Own == null ? a.Body : Own[a.Def.Type == AircraftType.RadiusJet ? 1 : 0];

        public static readonly Matchup Even = new Matchup(1f, 1f, false, false);

        public static Matchup Of(Aircraft me, Aircraft them)
        {
            float turn = Cfg.Now.BotMatchupRate ? BestRate(me) / BestRate(them) : MathF.Sqrt(TurnLoading(them) / TurnLoading(me));
            float speed = MathF.Sqrt(SpeedFactor(me) / SpeedFactor(them));
            float edge = Cfg.Now.BotEdge;
            bool ripple = turn < 1f - edge && me.Missiles > them.Missiles && Cfg.Now.StoresSecret <= 0f;
            float wide = MathF.Sqrt(TurnLoading(me) / TurnLoading(them)) / turn; // our tightest circle over theirs: corner speed over best rate
            // The rate jet turns a little worse than the radius jet at the merge and better for good: only a clearly worse turn is one to leave.
            bool slash = turn < 1f - Cfg.Now.BotSlashEdge && speed > 1f + edge;
            return new Matchup(turn, speed, slash, ripple, speed > 1f + edge && wide > 1f + edge && !slash, speed < 1f - edge && wide < 1f - edge);
        }

        /// <summary>
        /// The best turn rate goes as one over the best turn speed, which goes as the square root of this: weight times the
        /// g limit over the lift the wing makes at the deepest pull worth holding. Weight is the jet without weapons.
        /// </summary>
        public static float TurnLoading(Aircraft a)
        {
            if (Hold(a) is { } h) return h.Turn;
            var b = Read(a);
            return b.Frame.EmptyMass * b.Fbw.MaxG / Math.Max(b.Frame.WingArea * b.LiftCoefficient(b.WorkAlpha), 0.01f);
        }

        /// <summary>
        /// The best turn rate, up to a constant: g sqrt(n^2 - 1) over the corner speed, which goes as sqrt(<see cref="TurnLoading"/>).
        /// One over the corner speed alone (TurnLoading) reads a higher g limit as a worse turn (harness probe, rate vs radius).
        /// </summary>
        public static float BestRate(Aircraft a)
        {
            float n = Hold(a)?.MaxG ?? Read(a).Fbw.MaxG;
            return MathF.Sqrt(Math.Max(n * n - 1f, 0f)) / MathF.Sqrt(Math.Max(TurnLoading(a), 0.01f));
        }

        /// <summary>
        /// Top speed goes as the square root of this: burner thrust over the drag area at speed (the clean wing's drag and
        /// the transonic rise). Stores left out: they are what it carries, not the jet.
        /// </summary>
        public static float SpeedFactor(Aircraft a)
        {
            if (Hold(a) is { } h) return h.Speed;
            var f = Read(a).Frame;
            return f.BurnerThrust / Math.Max(f.WingArea * (f.CD0 + f.WaveDrag), 0.01f);
        }
    }
}
