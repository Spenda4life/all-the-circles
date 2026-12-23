using System;
using System.Collections.Generic;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim.Net
{
    /// <summary>A person in an online match: which jet is theirs and what they took.</summary>
    public struct MatchHuman
    {
        public int PlayerId;
        public int Slot; // the aircraft id
        public string Name;
        public Store Outer, Inner;
        public AircraftType Jet;
    }

    /// <summary>
    /// Everything needed to build the same match on the host and on every client: the seed, the size, who flies which jet,
    /// which plan a team of bots flies, and the host's dev-menu values.
    /// </summary>
    public sealed class MatchStart
    {
        public int MatchId;
        public int Seed;
        /// <summary>Jets a side. Of no meaning in a free-for-all.</summary>
        public int TeamSize = 1;
        /// <summary>Jets in a free-for-all, every one for itself; 0: a team match.</summary>
        public int FreeForAll;
        /// <summary>Jets in the match.</summary>
        public int Jets => FreeForAll > 0 ? FreeForAll : 2 * TeamSize;
        /// <summary>The match's size as people say it: "2v2", "FFA6".</summary>
        public string SizeName => FreeForAll > 0 ? $"FFA{FreeForAll}" : $"{TeamSize}v{TeamSize}";
        /// <summary>How good every bot in the match is, wingmen too: an index in <see cref="BotLevels.All"/>.</summary>
        public int Level = BotLevels.Default;
        /// <summary>Per team: the plan its bots fly (index in <see cref="Plans.All"/>), or -1 when people lead it.</summary>
        public int[] Plan = { -1, -1 };
        public readonly List<MatchHuman> Humans = new List<MatchHuman>();
        public string Tuning = "";

        /// <summary>
        /// Whether a start read from the network could have come from a host: at most <see cref="NetConfig.MaxPlayers"/>
        /// people, each with a seat in the match and none sharing one.
        /// </summary>
        public bool Valid()
        {
            if (TeamSize < 1 || TeamSize > NetConfig.MaxPerTeam || !NetConfig.FreeForAllOk(FreeForAll) || Humans.Count > NetConfig.MaxPlayers) return false;
            for (int i = 0; i < Humans.Count; i++)
            {
                if (Humans[i].Slot < 0 || Humans[i].Slot >= Jets) return false;
                for (int j = 0; j < i; j++)
                    if (Humans[j].Slot == Humans[i].Slot || Humans[j].PlayerId == Humans[i].PlayerId) return false;
            }
            return true;
        }

        public int SlotOf(int playerId)
        {
            foreach (var h in Humans) if (h.PlayerId == playerId) return h.Slot;
            return -1;
        }

        public void Write(ByteWriter w)
        {
            w.U8(MatchId);
            w.I32(Seed);
            w.U8(TeamSize);
            w.U8(FreeForAll);
            w.U8(Level);
            w.I8(Plan[0]);
            w.I8(Plan[1]);
            w.U8(Humans.Count);
            foreach (var h in Humans)
            {
                w.U8(h.PlayerId);
                w.U8(h.Slot);
                w.Str(h.Name);
                w.U8(MatchSetup.Pack(h.Outer, h.Inner, h.Jet));
            }
            // The host's dev-menu values as (index, value): 5 bytes each, so even all of them fit the lobby packet. A byte
            // indexes them while there are fewer than 255 shared values (OnlineTests holds them under that); past that the rest are not sent.
            var pairs = Sim.Tuning.SharedPairs(Tuning);
            pairs.RemoveAll(p => p.Index > 254);
            w.U8(Math.Min(pairs.Count, 255));
            for (int i = 0; i < Math.Min(pairs.Count, 255); i++) { w.U8(pairs[i].Index); w.F32(pairs[i].Value); }
        }

        public static MatchStart Read(ref ByteReader r)
        {
            var s = new MatchStart { MatchId = r.U8(), Seed = r.I32(), TeamSize = Math.Clamp(r.U8(), 1, NetConfig.MaxPerTeam), FreeForAll = r.U8() };
            if (!NetConfig.FreeForAllOk(s.FreeForAll)) { r.Ok = false; return s; }
            s.Level = r.U8();
            if (!BotLevels.Ok(s.Level)) { r.Ok = false; return s; }
            s.Plan[0] = r.I8();
            s.Plan[1] = r.I8();
            int n = r.U8();
            if (n > NetConfig.MaxPlayers) { r.Ok = false; return s; }
            for (int i = 0; i < n && r.Ok; i++)
            {
                var h = new MatchHuman { PlayerId = r.U8(), Slot = r.U8(), Name = r.Str() };
                MatchSetup.Unpack(r.U8(), out h.Outer, out h.Inner, out h.Jet);
                s.Humans.Add(h);
            }
            int nt = r.U8();
            var pairs = new List<(int, float)>(nt);
            for (int i = 0; i < nt && r.Ok; i++) pairs.Add((r.U8(), r.F32()));
            s.Tuning = Sim.Tuning.SharedText(pairs);
            return s;
        }
    }

    public static class MatchSetup
    {
        /// <summary>
        /// Which jet every seat flies: each person's own pick, and for a bot a rate or radius jet drawn from the seed, so the
        /// host and every client draw the same ones.
        /// </summary>
        public static AircraftType[] Jets(MatchStart s)
        {
            var all = new AircraftType[s.Jets];
            var pick = new SimRandom(s.Seed ^ 0x2545f491);
            for (int i = 0; i < all.Length; i++) all[i] = AircraftDefs.TypeOf((int)(pick.NextUInt() % (uint)AircraftDefs.All.Count));
            foreach (var h in s.Humans) if (h.Slot >= 0 && h.Slot < all.Length) all[h.Slot] = h.Jet;
            return all;
        }

        /// <summary>The match's world as built, before anyone is seated: the jets in their places, at the start spot the seed draws.</summary>
        public static World Build(MatchStart s, Terrain terrain)
        {
            var jets = Jets(s);
            var spot = StartSpots.Of(s.Seed);
            terrain = terrain?.At(spot);
            return s.FreeForAll > 0 ? World.CreateFreeForAll(jets, s.Seed, terrain, spot.Heading)
                                    : World.CreateMatch(jets[..s.TeamSize], jets[s.TeamSize..], s.Seed, terrain, spot.Heading);
        }

        /// <summary>Pylons and jet in one byte (2 bits each pylon, the jet above): the lobby packet carries a start with every dev-menu value, so bytes count.</summary>
        public static int Pack(Store outer, Store inner, AircraftType jet) => (int)outer | (int)inner << 2 | (int)jet << 4;

        public static void Unpack(int v, out Store outer, out Store inner, out AircraftType jet)
        {
            outer = StoreOf(v & 3); inner = StoreOf(v >> 2 & 3); jet = AircraftDefs.TypeOf(v >> 4);
        }

        public static Store StoreOf(int v) => v >= 0 && v <= (int)Store.Empty ? (Store)v : Store.Missiles;

        /// <summary>
        /// Builds the match. Called with the same <paramref name="s"/> on the host and every client, it gives the same jets with
        /// the same ids, names, places and loadouts. People's jets get a <see cref="PlayerPilot"/>; the caller swaps in what
        /// actually flies them (on a client nothing does: it never ticks the world).
        /// </summary>
        public static World Create(MatchStart s, Terrain terrain)
        {
            var w = Build(s, terrain);

            int[] n = { 1, 1 };
            foreach (var a in w.Aircraft) a.Name = w.FreeForAll ? $"Bandit {a.Id + 1}" : $"{World.TeamName(a.Team)} {n[a.Team]++}";
            foreach (var h in s.Humans)
            {
                var a = w.Get(h.Slot);
                if (a == null) continue;
                a.IsPlayer = true;
                a.Name = h.Name;
                a.Pilot = new PlayerPilot { HoldCourse = true };
                a.Apply(Loadouts.Of(h.Outer, h.Inner) ?? Loadouts.Game);
            }
            // Match rules while the jet is the only choice: two missiles each, bots too; spent is spent. The gun has a drum only if the tuning sets one.
            foreach (var a in w.Aircraft)
            {
                if (!a.IsPlayer) a.Apply(Loadouts.Game);
                if (a.Pilot is BotBrain bot) bot.Level = BotLevels.All[s.Level];
                a.Rounds = WeaponDefs.Gun.Rounds > 0 ? WeaponDefs.Gun.Rounds : -1;
            }

            if (w.FreeForAll) return w; // no leaders, no plans: every bot hunts for itself
            for (int t = 0; t < 2; t++)
            {
                Aircraft lead = null;
                foreach (var a in w.Aircraft) if (a.Team == t && a.IsPlayer && (lead == null || a.Id < lead.Id)) lead = a;
                if (lead != null)
                {
                    foreach (var a in w.Aircraft) if (a.Team == t && !a.IsPlayer) a.LeaderId = lead.Id;
                }
                else if (s.Plan[t] >= 0 && s.Plan[t] < Plans.All.Count) Plans.All[s.Plan[t]].Assign(w, t);
            }
            return w;
        }
    }
}
