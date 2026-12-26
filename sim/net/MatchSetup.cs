using System;
using System.Collections.Generic;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim.Net
{
    /// <summary>A person in an online match: which seat is theirs and which jet they fly.</summary>
    public struct MatchHuman
    {
        public int PlayerId;
        public int Slot; // the aircraft id
        public string Name;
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
        /// <summary>Attack and defend: a team match over an airfield (<see cref="World.CreateAirfieldMatch"/>). Never with a free-for-all.</summary>
        public bool Airfield;
        /// <summary>Attack and defend's round: 0, or 1 with the sides changed over, after the round <see cref="First"/> tells of.</summary>
        public int Round;
        public RoundResult First;

        /// <summary>
        /// The second round of the match whose first ended as <paramref name="over"/>: the same people in the same jets, from the
        /// same seed, so the bots' jets are the same too. The caller numbers it.
        /// </summary>
        public MatchStart NextRound(World over)
        {
            var s = (MatchStart)MemberwiseClone();
            s.Round = 1;
            s.First = RoundResult.Of(over);
            return s;
        }
        /// <summary>Jets in the match.</summary>
        public int Jets => FreeForAll > 0 ? FreeForAll : 2 * TeamSize;
        /// <summary>The match's size as people say it: "2v2", "FFA6".</summary>
        public string SizeName => FreeForAll > 0 ? $"FFA{FreeForAll}" : Airfield ? $"{TeamSize}v{TeamSize} airfield" : $"{TeamSize}v{TeamSize}";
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
            if (TeamSize < 1 || TeamSize > NetConfig.MaxPerTeam || !NetConfig.FreeForAllOk(FreeForAll) || Airfield && FreeForAll > 0 || Round > 0 && !Airfield || Humans.Count > NetConfig.MaxPlayers) return false;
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
            w.Bool(Airfield);
            w.U8(Round);
            if (Round > 0) { w.U8(First.Winner); w.I32(First.Ticks); w.U16(First.Left); }
            w.U8(Level);
            w.I8(Plan[0]);
            w.I8(Plan[1]);
            w.U8(Humans.Count);
            foreach (var h in Humans)
            {
                w.U8(h.PlayerId);
                w.U8(h.Slot);
                w.Str(h.Name);
                w.U8((int)h.Jet);
            }
            // The host's dev-menu values: a bit for each shared value up to the last changed one, then each changed one's steps
            // from its default, a byte or two apiece, so even all of them fit the lobby packet (OnlineTests).
            var pairs = Sim.Tuning.SharedPairs(Tuning);
            int bits = pairs.Count == 0 ? 0 : pairs[^1].Index + 1;
            w.U16(bits);
            var changed = new byte[(bits + 7) / 8];
            foreach (var (index, _) in pairs) changed[index / 8] |= (byte)(1 << (index % 8));
            w.Raw(changed);
            foreach (var (_, steps) in pairs) w.Int(steps);
        }

        public static MatchStart Read(ref ByteReader r)
        {
            var s = new MatchStart { MatchId = r.U8(), Seed = r.I32(), TeamSize = Math.Clamp(r.U8(), 1, NetConfig.MaxPerTeam), FreeForAll = r.U8() };
            if (!NetConfig.FreeForAllOk(s.FreeForAll)) { r.Ok = false; return s; }
            s.Airfield = r.Bool();
            s.Round = r.U8();
            if (s.Round > 1) { r.Ok = false; return s; }
            if (s.Round > 0)
            {
                s.First = new RoundResult { Winner = r.U8(), Ticks = r.I32(), Left = r.U16() };
                if (s.First.Winner > 1 || s.First.Ticks < 1) { r.Ok = false; return s; }
            }
            s.Level = r.U8();
            if (!BotLevels.Ok(s.Level)) { r.Ok = false; return s; }
            s.Plan[0] = r.I8();
            s.Plan[1] = r.I8();
            int n = r.U8();
            if (n > NetConfig.MaxPlayers) { r.Ok = false; return s; }
            for (int i = 0; i < n && r.Ok; i++)
            {
                s.Humans.Add(new MatchHuman { PlayerId = r.U8(), Slot = r.U8(), Name = r.Str(), Jet = AircraftDefs.TypeOf(r.U8()) });
            }
            int bits = r.U16();
            var indexes = new List<int>();
            for (int i = 0; i < bits && r.Ok; i += 8)
            {
                int b = r.U8();
                for (int k = 0; k < 8; k++) if ((b >> k & 1) != 0) indexes.Add(i + k);
            }
            var pairs = new List<(int, int)>(indexes.Count);
            for (int i = 0; i < indexes.Count && r.Ok; i++) pairs.Add((indexes[i], r.Int()));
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

        /// <summary>The match's world as built, before anyone is seated: the jets in their places, at the start spot the seed draws, or on attack and defend's island.</summary>
        public static World Build(MatchStart s, Terrain terrain)
        {
            var jets = Jets(s);
            if (s.Airfield) return World.CreateAirfieldMatch(jets[..s.TeamSize], jets[s.TeamSize..], s.Seed, terrain == null ? null : Terrain.Island, s.Round, s.First);
            var spot = StartSpots.Of(s.Seed);
            terrain = terrain?.At(spot);
            return s.FreeForAll > 0 ? World.CreateFreeForAll(jets, s.Seed, terrain, spot.Heading)
                                 : World.CreateMatch(jets[..s.TeamSize], jets[s.TeamSize..], s.Seed, terrain, spot.Heading);
        }

        /// <summary>
        /// Builds the match. Called with the same <paramref name="s"/> on the host and every client, it gives the same jets with
        /// the same ids, names and places. People's jets get a <see cref="PlayerPilot"/>; the caller swaps in what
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
            }
            // The gun has a drum only if the tuning sets one.
            foreach (var a in w.Aircraft)
            {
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
