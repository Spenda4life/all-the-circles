using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The first pass between two jets (#145), one definition for the balance harness and any bot that needs it: the first
    /// time the 3-D range stops closing after it has started closing, at any range, or the first shot by either jet,
    /// whichever comes first. What counts as a shot is the caller's (gun fire, a missile launch, a lead inside <see cref="SimConfig.BotNearShot"/>
    /// within 1,100 m either way). The 30 s cap, when neither has happened, is <see cref="Cap"/>.
    /// </summary>
    public sealed class FirstPass
    {
        /// <summary>Seconds after the start at which a fight with no pass and no shot counts as passed anyway.</summary>
        public const float Cap = 30f;

        /// <summary>The range has been closing (by more than a metre a second) since the start.</summary>
        public bool Closing { get; private set; }
        public bool Done { get; private set; }
        /// <summary>Passed by range (the range stopped closing), not by a shot or the cap.</summary>
        public bool ByRange { get; private set; }

        /// <summary>One tick: true once the first pass has happened (it stays true).</summary>
        public bool Update(Aircraft a, Aircraft b, bool shot, float sinceStart)
        {
            if (Done) return true;
            if (shot) { Done = true; return true; }
            Vector3 to = b.Position - a.Position;
            float closing = Vector3.Dot(a.Velocity - b.Velocity, to / System.Math.Max(to.Length(), 1f));
            if (closing > 1f) Closing = true;
            else if (Closing && closing <= 0f) { Done = ByRange = true; return true; }
            if (sinceStart >= Cap) Done = true;
            return Done;
        }
    }
}
