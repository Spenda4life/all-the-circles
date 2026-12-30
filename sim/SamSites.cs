using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The SAM sites that end a match (owner, 2026-12-24, 2026-12-29 and 2026-12-30). They come up one at a time and stay where they
    /// are. The map is rings round the arena's middle, each filling on a clock of its own (<see cref="SimConfig.SamFirst"/>): the
    /// outermost at once and fast, the inner ones later and slowly, and the ground round the middle once nowhere else fits one. In its ring a site comes up at random where
    /// it shares little of its reach with any other (<see cref="SimConfig.SamOverlap"/>), likelier the farther that is from any; with no such place left the ring is full. A jet within a site's reach and sight is fired at (<see cref="World"/>),
    /// and the more sites have it the faster; one that hides or leaves is hunted (<see cref="Hunted"/>). Where they are
    /// follows from the seed and the clock, so online, in a replay and in the debrief nothing has to be sent, but for the hunting
    /// ones, which ride in the snapshot. They can't be destroyed: they are the match's only clock.
    /// </summary>
    public static class SamSites
    {
        /// <summary>The shooter id on a truck's missile: no jet has it, and it fits the byte a snapshot gives a shooter.</summary>
        public const int ShooterId = 255;
        /// <summary>The team of a truck's missile: nobody's, so it can hurt any jet.</summary>
        public const int Team = -1;

        /// <summary>A match has them: not attack and defend, whose clock is the carrier group.</summary>
        public static bool Used(World w) => w.Airfield == null && w.SamPlan.Length > 0;
        /// <summary>The first is up at this time.</summary>
        public static bool Out(World w, float time) => Used(w) && time >= w.SamPlan[0].Since;

        /// <summary>How many have come up by this time, the hunting ones aside.</summary>
        public static int Up(World w, float time)
        {
            if (!Used(w)) return 0;
            var plan = w.SamPlan;
            // They are in the order they come up, so the count is looked for from the last answer: this is asked dozens of times a tick.
            int n = Math.Min(w.SamUp, plan.Length);
            while (n > 0 && plan[n - 1].Since > time) n--;
            while (n < plan.Length && plan[n].Since <= time) n++;
            return w.SamUp = n;
        }

        /// <summary>The sites by number: those of the rings from 0 in the order they come up, then those that hunt a jet.</summary>
        public const int FirstHunter = SimConfig.SamMost, Most = FirstHunter + SimConfig.SamHunters;

        /// <summary>When a site came up or is due, s. Infinity: there is none.</summary>
        public static float Since(World w, int i)
        {
            if (!Used(w)) return float.PositiveInfinity;
            if (i < FirstHunter) return i < w.SamPlan.Length ? w.SamPlan[i].Since : float.PositiveInfinity;
            i -= FirstHunter;
            return i < w.SamHunters.Count ? w.SamHunters[i].Since : float.PositiveInfinity;
        }

        /// <summary>A site came up within <paramref name="near"/> m of here in the last <paramref name="seconds"/>: the HUD says so for that long.</summary>
        public static bool JustUp(World w, Vector3 position, float seconds, float near = Arena)
        {
            for (int i = 0; i < Most; i++)
                if (w.Time >= Since(w, i) && w.Time < Since(w, i) + seconds && Vector3.Distance(SimMath.Flat(position), At(w, i)) < near) return true;
            return false;
        }

        /// <summary>
        /// A match must end, so nobody may sit in a gap or behind a mountain or fly away for good. From <see cref="HuntTime"/> everywhere,
        /// and before that past the map's edge, a jet that no site has fired at for a while gets one of its own
        /// (<see cref="World"/>), on the highest ground near it that sees it.
        /// </summary>
        public static bool Hunted(World w, Vector3 position, float time) =>
            Out(w, time) && (time >= HuntTime(w) || Math.Max(Math.Abs(position.X), Math.Abs(position.Z)) > Edge);

        /// <summary>When the last site of the rings is up: from then on every jet none fires at is hunted. Never while jets still come back.</summary>
        public static float HuntTime(World w) => w.FreeForAll ? Math.Max(w.SamPlan[^1].Since, SimConfig.RespawnsEnd) : w.SamPlan[^1].Since;

        /// <summary>From the middle to the map's edge, m: past it the ground repeats.</summary>
        public const float Edge = Flight.Terrain.Tile / 2f;

        /// <summary>
        /// The whole match's sites. In whole cells and whole numbers, so every machine draws the same: a cell weighs the fourth power
        /// of its distance to the nearest site, and nothing where the two would share too much of what they reach.
        /// </summary>
        /// <param name="freeForAll">The sites within 15 NM wait until nobody comes back any more: before that the middle stays free to come back to.</param>
        internal static (Vector3 At, float Since)[] Draw(int seed, bool freeForAll = false)
        {
            const float cell = 1000f;
            const int half = (int)(Edge / cell), side = 2 * half + 1, far = 40 * 40; // nothing within 40 km weighs as much as it can
            int rings = SimConfig.SamFrom.Length;
            float apart = Apart(SimConfig.SamOverlap) * SimConfig.SamReach / cell;
            int least = Math.Max(1, (int)MathF.Ceiling(apart * apart));
            var ring = new int[side * side];
            var near = new int[side * side];
            for (int c = 0; c < ring.Length; c++)
            {
                float x = (c % side - half) * cell, z = (c / side - half) * cell;
                while (x * x + z * z < SimConfig.SamFrom[ring[c]] * SimConfig.SamFrom[ring[c]]) ring[c]++;
                near[c] = far;
            }
            var draw = new SimRandom(seed ^ 0x1b873593);
            var due = new float[rings];
            SimConfig.SamFirst.CopyTo(due, 0);
            due[^1] = float.PositiveInfinity; // until all the others are full
            if (freeForAll) due[^2] = SimConfig.RespawnsEnd;
            var plan = new List<(Vector3, float)>();
            while (plan.Count < SimConfig.SamMost)
            {
                int k = 0;
                for (int i = 1; i < rings; i++) if (due[i] < due[k]) k = i;
                float time = due[k];
                if (float.IsPositiveInfinity(time)) break;
                due[k] = time + (freeForAll && k >= rings - 2 ? SimConfig.LastLivesSamEvery : Math.Max(SimConfig.SamEvery[k], 1f));
                ulong Weight(int c) => ring[c] == k && near[c] >= least ? (ulong)near[c] * (ulong)near[c] : 0;
                ulong all = 0;
                for (int c = 0; c < ring.Length; c++) all += Weight(c);
                if (all == 0)
                {
                    due[k] = float.PositiveInfinity;
                    if (k != rings - 1 && Array.TrueForAll(due, float.IsPositiveInfinity)) due[^1] = time;
                    continue;
                }
                ulong pick = ((ulong)draw.NextUInt() << 32 | draw.NextUInt()) % all;
                int at = 0;
                for (ulong w; pick >= (w = Weight(at)); at++) pick -= w;
                int ax = at % side, az = at / side;
                for (int c = 0; c < near.Length; c++)
                {
                    int dx = c % side - ax, dz = c / side - az;
                    near[c] = Math.Min(near[c], dx * dx + dz * dz);
                }
                plan.Add((new Vector3((ax - half) * cell, 0f, (az - half) * cell), time));
            }
            return plan.ToArray();
        }

        /// <summary>How far apart two equal circles share this part of their area, in radii.</summary>
        internal static float Apart(float share)
        {
            float low = 0f, high = 2f;
            for (int i = 0; i < 30; i++)
            {
                float d = (low + high) / 2f, x = d / 2f;
                if (2f * (MathF.Acos(x) - x * MathF.Sqrt(1f - x * x)) / MathF.PI > share) low = d; else high = d;
            }
            return high;
        }

        internal static Vector3 HunterSpot(World w, Vector3 jet)
        {
            const float grid = 500f;
            const int across = 8; // 4 km each way
            Vector3 best = SimMath.Flat(jet);
            float highest = float.NegativeInfinity;
            for (int i = -across; i <= across; i++)
                for (int j = -across; j <= across; j++)
                {
                    var p = new Vector3(jet.X + i * grid, 0f, jet.Z + j * grid);
                    p.Y = w.Surface(p);
                    if (p.Y <= highest || w.Terrain != null && !w.Terrain.Clear(p + new Vector3(0, SimConfig.SamMast, 0), jet)) continue;
                    highest = p.Y;
                    best = p;
                }
            return new Vector3(best.X, 0f, best.Z);
        }

        private static Vector3 At(World w, int i) => i < FirstHunter ? w.SamPlan[i].At : w.SamHunters[i - FirstHunter].At;

        /// <summary>Where a site stands, on the ground (or afloat: on water it is on a landing craft).</summary>
        public static Vector3 Position(World w, int i)
        {
            Vector3 p = At(w, i);
            return new Vector3(p.X, w.Surface(p), p.Z);
        }

        /// <summary>How far a jet here is from the reach of the nearest site, the hunting ones aside (m). Negative: it is in reach. Infinity while there are none.</summary>
        public static float Room(World w, Vector3 position, float time)
        {
            Vector3 flat = SimMath.Flat(position);
            float near = float.PositiveInfinity;
            var plan = w.SamPlan;
            for (int i = Up(w, time) - 1; i >= 0; i--) near = Math.Min(near, Vector3.Distance(flat, plan[i].At));
            return near - SimConfig.SamReach;
        }

        /// <summary>The sites that fire at a jet here, into <paramref name="into"/>: each that reaches and sees it, the hunting ones first, then the newest.</summary>
        public static void Firing(World w, Vector3 position, float time, List<int> into)
        {
            into.Clear();
            Vector3 flat = SimMath.Flat(position);
            for (int h = 0; h < w.SamHunters.Count; h++) Try(FirstHunter + h);
            for (int i = Up(w, time) - 1; i >= 0; i--) Try(i);
            void Try(int i)
            {
                if (into.Count < SimConfig.SamMostFiring && Vector3.Distance(flat, At(w, i)) < SimConfig.SamReach && Sees(w, i, position)) into.Add(i);
            }
        }

        /// <summary>No ground stands between a site's mast and a jet here (owner, 2026-12-29: a site needs line of sight to detect and launch).</summary>
        public static bool Sees(World w, int i, Vector3 position) =>
            w.Terrain == null || w.Terrain.Clear(Position(w, i) + new Vector3(0, SimConfig.SamMast, 0), position);

        /// <summary>The level heading that takes a jet in reach out of it soonest, a turn counted as the distance it costs, or null: it isn't in reach, or there is no way out within the arena.</summary>
        public static Vector3? WayOut(World w, Vector3 flat, Vector3 velocity, float time)
        {
            const float step = 500f, turn = 4000f; // m; a turn straight back costs this much
            if (Room(w, flat, time) > 0f) return null;
            Vector3 ahead = SimMath.SafeNormalize(velocity, SimMath.Forward);
            Vector3? way = null;
            var plan = w.SamPlan;
            int up = Up(w, time);
            float best = 2f * SimConfig.SamReach;
            for (int k = 0; k < 16; k++)
            {
                Vector3 to = SimMath.Yaw(ahead, k * MathF.PI / 8f);
                float cost = turn * 0.5f * (1f - Vector3.Dot(to, ahead));
                for (float d = step; d + cost < best; d += step)
                {
                    Vector3 p = flat + to * d;
                    if (p.Length() > Arena || Reached(p)) continue;
                    best = d + cost;
                    way = to;
                }
            }
            return way;
            bool Reached(Vector3 p)
            {
                for (int i = up - 1; i >= 0; i--) if (Vector3.Distance(p, plan[i].At) - SimConfig.SamReach <= 0f) return true;
                return false;
            }
        }

        /// <summary>
        /// Where bots go to be out of every site's reach: the middle while it has room to fight round it, then the place with the most.
        /// False once nothing but a pocket under <see cref="LeastRoom"/> is left as near the middle as bots stay, or every jet is hunted.
        /// </summary>
        public static bool Haven(World w, float time, out Vector3 haven)
        {
            haven = Vector3.Zero;
            int up = Up(w, time);
            if (up == 0) return true;
            if (time >= HuntTime(w)) return false;
            if (!w.SamHavens.TryGetValue(up, out var found))
            {
                // As it is when the newest comes up, so every copy of the match finds the same one whenever it asks.
                float at = w.SamPlan[up - 1].Since, best = LeastRoom;
                if (Room(w, Vector3.Zero, at) >= RoomToFight) found = Vector3.Zero;
                else
                    for (float x = -Arena; x <= Arena; x += HavenGrid)
                        for (float z = -Arena; z <= Arena; z += HavenGrid)
                        {
                            float room = Arena - MathF.Sqrt(x * x + z * z);
                            if (room > best) room = Math.Min(room, Room(w, new Vector3(x, 0f, z), at));
                            if (room > best) { best = room; found = new Vector3(x, 0f, z); }
                        }
                w.SamHavens[up] = found;
            }
            haven = found ?? Vector3.Zero;
            return found != null;
        }
        /// <summary>How far from the middle bots stay (m): 10 NM.</summary>
        public const float Arena = 18520f;
        private const float LeastRoom = 300f, RoomToFight = 5000f, HavenGrid = 500f; // m
    }
}
