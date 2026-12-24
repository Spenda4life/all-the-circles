using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// One jet's part in a team plan: how it approaches, and when it commits to the fight.
    /// Bots fly it through the same autopilot and stick as everything else; a plan never changes the physics.
    /// </summary>
    public sealed class Role
    {
        public float Altitude = 4000f; // m over the highest ground ahead, on the way in
        public float Lateral;                      // m to the right of the team's line to the enemy (left if negative)
        public float Trail;                        // m to stay behind the team's front jet
        public float Speed = SimConfig.CruiseSpeed;
        public bool Burner;                        // allowed to burn to make the approach speed
        public bool Hold;                          // orbit at home until an enemy is known inside CommitRange
        public bool Bait;                          // when an enemy closes, turn back toward the team until they can join in
        public float CommitRange = SimConfig.MergeRange; // m: fight a known enemy this close
        public float Behind;                       // m: aim this far behind the enemy instead of at them (a flank)
        public bool CommitFromBehind;              // only commit once in their rear half, or very close
        public bool Silent;                        // with SimConfig.RadarWarning: radar off until fighting or near (SimConfig.SilentUntil)
    }

    /// <summary>A team's plan: a role for each jet. Plans are what the strategy matrix pits against each other.</summary>
    public sealed class TeamPlan
    {
        public string Name;
        /// <summary>The role for slot i of a team of n.</summary>
        public Func<int, int, Role> RoleFor;

        public override string ToString() => Name;

        /// <summary>Gives every bot on a team its role from this plan. Jets flown by people are left alone.</summary>
        public void Assign(World w, int team)
        {
            var mates = new List<Aircraft>();
            foreach (var a in w.Aircraft) if (a.Team == team) mates.Add(a);
            for (int i = 0; i < mates.Count; i++)
                if (mates[i].Pilot is BotBrain bot)
                    bot.Role = RoleFor(i, mates.Count);
        }
    }

    /// <summary>
    /// The team plans. Each is a real choice a squad could make before the merge, with a cost:
    /// height costs time, low costs sight and energy, the burner costs heat and threat, splitting costs mutual support.
    /// </summary>
    public static class Plans
    {
        /// <summary>Line abreast, 1 km apart, centred on the team's line.</summary>
        private static float Abreast(int i, int n, float spacing = 1000f) => (i - (n - 1) * 0.5f) * spacing;

        /// <summary>Climb to 8 km and go in together, cold. Height is energy to spend at the merge.</summary>
        public static readonly TeamPlan High = new TeamPlan
        {
            Name = "High",
            RoleFor = (i, n) => new Role { Altitude = 8000f, Lateral = Abreast(i, n) },
        };

        /// <summary>Stay under the ground radar and below enemy radar's reach, pop up late.</summary>
        public static readonly TeamPlan Low = new TeamPlan
        {
            Name = "Low",
            RoleFor = (i, n) => new Role { Altitude = 600f, Lateral = Abreast(i, n), Silent = true },
        };

        /// <summary>Burner all the way in and commit early. Fast to the fight, hot.</summary>
        public static readonly TeamPlan Rush = new TeamPlan
        {
            Name = "Rush",
            RoleFor = (i, n) => new Role { Altitude = 4000f, Lateral = Abreast(i, n), Speed = 360f, Burner = true, CommitRange = 12000f },
        };

        /// <summary>Split wide and come in from both sides, so whoever they turn toward, the other half is on their flank.</summary>
        public static readonly TeamPlan Bracket = new TeamPlan
        {
            Name = "Bracket",
            RoleFor = (i, n) => new Role { Altitude = 4500f, Lateral = (i % 2 == 0 ? -1f : 1f) * (6000f + 800f * (i / 2)) },
        };

        /// <summary>One jet goes in ahead and drags the enemy back onto the rest, who wait high and cold behind it.</summary>
        public static readonly TeamPlan Bait = new TeamPlan
        {
            Name = "Bait",
            RoleFor = (i, n) => i == 0
                ? new Role { Altitude = 4000f, Bait = true }
                : new Role { Altitude = 7000f, Lateral = Abreast(i - 1, n - 1, 1500f), Trail = 7000f },
        };

        /// <summary>Half high, half low on the same line: the low half is hidden, the high half has the energy.</summary>
        public static readonly TeamPlan Stack = new TeamPlan
        {
            Name = "Stack",
            RoleFor = (i, n) => i % 2 == 0
                ? new Role { Altitude = 8000f, Lateral = Abreast(i / 2, (n + 1) / 2) }
                : new Role { Altitude = 600f, Lateral = Abreast(i / 2, n / 2), Silent = true },
        };

        /// <summary>Low and fast round one side, under their radar, and come up behind them.</summary>
        public static readonly TeamPlan Flank = new TeamPlan
        {
            Name = "Flank",
            RoleFor = (i, n) => new Role { Altitude = 600f, Lateral = 9000f + 1000f * i, Speed = 330f, Behind = 6000f, CommitFromBehind = true, Silent = true },
        };

        /// <summary>Half go in high and straight to hold their eyes; the other half flank low and hit them from behind.</summary>
        public static readonly TeamPlan Pincer = new TeamPlan
        {
            Name = "Pincer",
            RoleFor = (i, n) => i % 2 == 0
                ? new Role { Altitude = 7000f, Lateral = Abreast(i / 2, (n + 1) / 2), Speed = 200f }
                : new Role { Altitude = 600f, Lateral = 9000f + 1000f * (i / 2), Speed = 330f, Behind = 6000f, CommitFromBehind = true, Silent = true },
        };

        /// <summary>Orbit at home at 6 km and let them come; fight anything the team sees inside 15 km.</summary>
        public static readonly TeamPlan Cap = new TeamPlan
        {
            Name = "Cap",
            RoleFor = (i, n) => new Role { Altitude = 6000f, Lateral = Abreast(i, n, 3000f), Hold = true, CommitRange = 15000f },
        };

        public static readonly IReadOnlyList<TeamPlan> All = new[] { High, Low, Rush, Bracket, Bait, Stack, Flank, Pincer, Cap };
    }
}
