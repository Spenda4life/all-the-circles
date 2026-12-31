using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>Where on the map a match is flown: the middle of its arena, and the way team 0 faces at the start.</summary>
    public readonly struct StartSpot
    {
        public readonly string Name;
        /// <summary>The arena's middle on the map, in whole cells of the height grid (east, north).</summary>
        public readonly int East, North;
        /// <summary>Team 0's heading at the start (radians, 0 north, clockwise). Team 1 faces it.</summary>
        public readonly float Heading;

        public StartSpot(string name, int eastKm, int northKm, float headingDegrees)
        {
            Name = name;
            East = eastKm * 1000 / (int)Flight.Terrain.Cell;
            North = northKm * 1000 / (int)Flight.Terrain.Cell;
            Heading = headingDegrees * SimMath.Deg2Rad;
        }

        private StartSpot(StartSpot s, float heading) { this = s; Heading = heading; }

        /// <summary>The same place with the teams' ends swapped.</summary>
        public StartSpot Swapped() => new StartSpot(this, Heading + System.MathF.PI);
    }

    /// <summary>
    /// The seven places a match can start (owner, 2026-12-22: the map stays the map, the start is random). At each, both
    /// teams start with a clear run ahead, and what they meet over is different (TerrainTests).
    /// </summary>
    public static class StartSpots
    {
        public static readonly IReadOnlyList<StartSpot> All = new[]
        {
            new StartSpot("River gorge", -4, -1, 0f),
            new StartSpot("North peak", -10, 11, 120f),
            new StartSpot("South peak", -10, -16, 75f),
            new StartSpot("River mouth", 4, 5, 165f),
            new StartSpot("Lake shore", 19, -15, 75f),
            new StartSpot("East hills", 46, -9, 60f),
            new StartSpot("North hills", -41, 35, 105f),
        };

        /// <summary>The place and ends of the match with this seed: the host and every client draw the same ones.</summary>
        public static StartSpot Of(int seed)
        {
            var pick = new SimRandom(seed ^ 0x3c6ef372);
            var s = All[(int)(pick.NextUInt() % (uint)All.Count)];
            return pick.Chance(0.5f) ? s.Swapped() : s;
        }
    }
}
