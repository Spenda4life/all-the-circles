namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A trial (owner, 2026-12-31): the game's own jets a step or two toward the real F-16C and F/A-18C, most of the feel kept.
    /// Only with the environment variable JET_STEP=1 or 2; without it the jets are untouched. The step is weight on the same wing
    /// and engine, which also brings the power for the weight toward real, and less g for the rate jet. The radius jet, the
    /// furthest from its real one, takes the bigger share, which also widens the gap in held turn (docs/closer-to-real.md).
    /// </summary>
    public static class RealSteps
    {
        public static readonly int Step = System.Environment.GetEnvironmentVariable("JET_STEP") switch { "1" => 1, "2" => 2, _ => 0 };

        public static Airframe RateFrame(int step) => Heavier(JetAero.RateJet(), step switch { 1 => 1.1f, 2 => 1.2f, _ => 1f });
        public static Airframe RadiusFrame(int step) => Heavier(JetAero.RadiusJet(), step switch { 1 => 1.15f, 2 => 1.3f, _ => 1f });
        public static FlyByWire RateComputer(int step)
        {
            var c = JetAero.RateJetComputer();
            if (step == 1) c.MaxG = 9.5f;
            if (step == 2) c.MaxG = 9f;
            return c; // the override stays at half as much again
        }

        /// <summary>Weight only: the inertias stay, so the nose and the roll answer as they did.</summary>
        private static Airframe Heavier(Airframe f, float k) { f.EmptyMass *= k; return f; }
    }
}
