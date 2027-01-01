using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Sim
{
    /// <summary>The whole match at one tick: a network snapshot, and the few numbers a HUD shows that a snapshot leaves out.</summary>
    public sealed class DebriefFrame
    {
        public int Tick;
        public Snapshot State;
        /// <summary>By jet: load factor, and seconds in the SAM sites' reach.</summary>
        public float[] G, SamTimes;
        /// <summary>By jet, as bits: limiter held off, radar on, speed brake out, a full pull caught at a gate, burner asked for.</summary>
        public int OverPull, RadarOn, Brake, HoldTurn, Burner;
        /// <summary>By team, as bits: the enemies its sensors held.</summary>
        public readonly int[] Known = new int[World.MaxTeams];

        public static DebriefFrame Of(World w)
        {
            var f = new DebriefFrame { Tick = w.Ticks, State = Snapshot.Capture(w, w.Ticks), G = new float[w.Aircraft.Count], SamTimes = new float[w.Aircraft.Count] };
            f.State.Rounds.Clear(); // kept whole, as tracks
            f.State.Spent.Clear();
            foreach (var a in w.Aircraft)
            {
                int bit = 1 << a.Id;
                f.G[a.Id] = a.LoadFactor;
                f.SamTimes[a.Id] = a.SamTime;
                if (a.Input.OverPull) f.OverPull |= bit;
                if (a.Input.HoldTurn) f.HoldTurn |= bit;
                if (a.Input.Throttle > 0.6f) f.Burner |= bit;
                if (a.RadarOn) f.RadarOn |= bit;
                if (a.Input.Stick.Brake > 0f) f.Brake |= bit;
                if (a.Alive) foreach (int id in a.KnownContacts) f.Known[a.Team] |= 1 << id;
            }
            return f;
        }
    }

    /// <summary>A gun round from the end of the tick it was fired on. It is ballistic, so that is all of its flight.</summary>
    public sealed class RoundTrack
    {
        public readonly int BornTick;
        /// <summary>The tick it hit a jet on (one that hit nothing flies until <see cref="World.RoundGone"/>).</summary>
        public int EndTick = int.MaxValue;
        private readonly Bullet _born;
        private Bullet _now;
        private int _tick;

        public RoundTrack(in Bullet b, int tick) { _born = _now = b; BornTick = _tick = tick; }

        /// <summary>The round at <paramref name="tick"/>; false before it was fired and once it is gone.</summary>
        public bool At(double tick, World w, out Bullet b)
        {
            b = default;
            if (tick < BornTick || tick >= EndTick) return false;
            if (tick < _tick) { _now = _born; _tick = BornTick; }
            for (; _tick + 1 <= tick && !w.RoundGone(_now); _tick++) World.StepRound(ref _now, SimConfig.Dt);
            if (w.RoundGone(_now)) return false;
            b = _now;
            b.Position += b.Velocity * (float)(tick - _tick) * SimConfig.Dt;
            return true;
        }
    }

    /// <summary>A flare from the end of the tick it was dropped on, as <see cref="RoundTrack"/>.</summary>
    public sealed class FlareTrack
    {
        public readonly int BornTick;
        private readonly Flare _born;
        private Flare _now;
        private int _tick;

        public int OwnerId => _born.OwnerId;

        public FlareTrack(Flare f, int tick) { _born = Copy(f); _now = Copy(f); BornTick = _tick = tick; }

        private static Flare Copy(Flare f) => new Flare { Id = f.Id, OwnerId = f.OwnerId, Position = f.Position, PrevPosition = f.Position, Velocity = f.Velocity, Age = f.Age };

        public bool At(double tick, World w, out Flare f)
        {
            f = null;
            if (tick < BornTick) return false;
            if (tick < _tick) { _now = Copy(_born); _tick = BornTick; }
            for (; _tick + 1 <= tick && !w.FlareGone(_now); _tick++) World.StepFlare(_now, SimConfig.Dt);
            if (w.FlareGone(_now)) return false;
            f = Copy(_now);
            f.PrevPosition = f.Position += f.Velocity * (float)(tick - _tick) * SimConfig.Dt;
            return true;
        }
    }

    /// <summary>
    /// The match as it stood at any moment of a debrief, as a <see cref="Sim.World"/> the game's own HUD can draw: the jets,
    /// missiles, rounds, flares and radar blips, and each jet's contacts and warnings worked out by the match's own
    /// <see cref="Sensors"/>. With it, <see cref="ViewOf"/> is where a player was looking. Never ticked. The recording's
    /// shared tuning must be in place while it is used.
    /// </summary>
    public sealed class DebriefWorld
    {
        public readonly Debrief Debrief;
        public readonly World World;
        /// <summary>The (fractional) tick shown.</summary>
        public double Tick { get; private set; }
        private int _frame;

        public DebriefWorld(Debrief debrief)
        {
            Debrief = debrief;
            World = MatchSetup.Create(debrief.Start, debrief.Terrain);
            foreach (var a in World.Aircraft)
            {
                a.Pilot = null;
                a.Name = debrief.Jets[a.Id].Name;
            }
            World.Events.Clear();
            Show(0f);
        }

        /// <summary>Whether <paramref name="d"/> holds what a HUD needs (one built from a replay does).</summary>
        public static bool Can(Debrief d) => d.Start != null && d.Frames.Count > 0;

        /// <summary>The tick at a time; a time meant for a whole tick (a pause on an event, a seek) gives that tick, not a hair before it.</summary>
        private double TickAt(double seconds)
        {
            double tick = seconds * SimConfig.TickRate, whole = Math.Round(tick);
            return Math.Clamp(Math.Abs(tick - whole) < 0.01 ? whole : tick, 0, Debrief.Ticks);
        }

        private int FrameAt(double tick) => Math.Clamp((int)(tick / Debrief.SampleTicks), 0, Debrief.Frames.Count - 1);

        /// <summary>One jet's state at a tick: a smooth curve between the frames either side, or up to where it went down.</summary>
        private AircraftState StateAt(int jet, double tick, out float g)
        {
            int i = FrameAt(tick);
            var a = Debrief.Frames[i];
            var s = a.State.Aircraft[jet];
            g = a.G[jet];
            if (i + 1 >= Debrief.Frames.Count || !s.Alive && !Debrief.Jets[jet].AliveAt(tick)) return s;
            var b = Debrief.Frames[i + 1];
            var next = b.State.Aircraft[jet];
            float span = (b.Tick - a.Tick) * SimConfig.Dt, t = (float)(tick - a.Tick) * SimConfig.Dt;
            if (next.Alive) // or, down in the first of them, back in a fresh jet since: as it flew on
            {
                s = NetClient.Between(s, next, span, t);
                g = a.State.Aircraft[jet].Alive ? g + (b.G[jet] - g) * SimMath.Clamp01(t / span) : b.G[jet];
                return s;
            }
            // It goes down before the next frame: the track has where.
            var at = Debrief.JetAt(jet, tick);
            s.Position = at.Position;
            s.Rotation = at.Rotation;
            s.Alive = Debrief.Jets[jet].AliveAt(tick);
            return s;
        }

        /// <summary>
        /// Just how a jet flew at a time, into <paramref name="body"/>: enough for the chase camera and the smoke it left.
        /// Returns how damaged it was: 0 whole (or down), 1 about to go.
        /// </summary>
        public float Fly(int jet, float seconds, Flight.FlightBody body)
        {
            var s = StateAt(jet, TickAt(seconds), out float g);
            Pose(s, g, body);
            return s.Alive ? SimMath.Clamp01(1f - s.Health / Math.Max(World.Aircraft[jet].Def.Health, 1f)) : 0f;
        }

        private static void Pose(in AircraftState s, float g, Flight.FlightBody body)
        {
            body.Position = s.Position;
            body.Velocity = s.Velocity;
            body.Rotation = s.Rotation;
            body.Rates = s.Rates;
            body.Controls = s.Controls;
            body.Power = s.Power;
            body.ReadOut(g);
        }

        /// <summary>Puts the world at <paramref name="seconds"/> into the match.</summary>
        public void Show(float seconds)
        {
            double tick = TickAt(seconds);
            Tick = tick;
            _frame = FrameAt(tick);
            var f = Debrief.Frames[_frame];
            var next = _frame + 1 < Debrief.Frames.Count ? Debrief.Frames[_frame + 1] : null;
            var w = World;
            w.Ticks = (int)tick;
            w.State = tick >= Debrief.Ticks ? f.State.State : MatchState.Running;
            w.Winner = f.State.Winner;
            foreach (var a in w.Aircraft)
            {
                var s = StateAt(a.Id, tick, out float g);
                s.Flares -= FlaresSince(a.Id, f.Tick, tick);
                s.ApplyTo(a, w);
                a.Body.Input = new Flight.PilotInput { OverPull = (f.OverPull >> a.Id & 1) != 0, HoldTurn = (f.HoldTurn >> a.Id & 1) != 0, Throttle = (f.Brake >> a.Id & 1) != 0 ? Flight.PilotInput.SlowDown : (f.Burner >> a.Id & 1) };
                a.Input.OverPull = a.Body.Input.OverPull;
                a.Input.Throttle = a.Body.Input.Throttle;
                a.Input.FireGun = TriggerHeld(a.Id, tick);
                a.Body.ReadOut(g);
                a.RadarOn = (f.RadarOn >> a.Id & 1) != 0;
                a.SamTime = f.SamTimes[a.Id] > 0f ? f.SamTimes[a.Id] + (float)(tick - f.Tick) * SimConfig.Dt : 0f;
            }

            foreach (var g in w.Ground) g.Health = Debrief.GroundOf(g.Id).HealthAt(tick);

            w.SamHunters.Clear();
            w.SamHunters.AddRange(f.State.Hunters);

            w.Missiles.Clear();
            foreach (var t in Debrief.MissileTracks)
            {
                if (tick < t.LaunchTick || tick > t.EndTick) continue;
                bool have = Find(f, t.Id, out var m), after = Find(next, t.Id, out var n);
                if (tick == t.EndTick && !(have && f.Tick == t.EndTick)) continue; // on its last tick only if the match ended round it
                if (!have && !after) continue; // in the air for less than a frame
                if (!have) m = n;
                else if (after)
                {
                    float u = SimMath.Clamp01((float)(tick - f.Tick) / (next.Tick - f.Tick));
                    m.Velocity = Vector3.Lerp(m.Velocity, n.Velocity, u);
                    // Down in a line, but a flare's chunk goes at once: keep the drop for the frame it is seen in.
                    if (n.Lock > m.Lock - 5f) m.Lock += (n.Lock - m.Lock) * u;
                }
                var at = Debrief.MissileAt(t, tick);
                w.Missiles.Add(new Missile
                {
                    Id = m.Id, Def = WeaponDefs.MissileOf(m.ShooterId, m.Track == TrackKind.Bomb), ShooterId = m.ShooterId, Team = m.Team, TargetId = m.TargetId, TrackId = m.TrackId,
                    Track = m.Track, Position = at, PrevPosition = at, Velocity = m.Velocity, Age = (float)(tick - t.LaunchTick) * SimConfig.Dt,
                    Detected = have && m.Detected, Lock = m.Lock,
                    Warned = WarnedOf(t),
                });
            }

            w.Bullets.Clear();
            int from = FirstAfter(Debrief.Rounds.Count, i => Debrief.Rounds[i].BornTick, tick - WeaponDefs.Gun.Lifetime * SimConfig.TickRate - 1);
            for (int i = from; i < Debrief.Rounds.Count && Debrief.Rounds[i].BornTick <= tick; i++)
                if (Debrief.Rounds[i].At(tick, w, out var b)) w.Bullets.Add(b);
            FlaresAt(seconds, w.Flares);

            foreach (var blips in w.Sweep) blips.Clear();
            foreach (var (team, id, blip) in f.State.Sweep) w.Sweep[team][id] = blip;
            Sensors.Update(w);
        }

        /// <summary>
        /// A missile's age and lock in the first frame its target was warned of it: the HUD's time marker starts there, and
        /// playback can start anywhere.
        /// </summary>
        private (float Age, float Lock)? WarnedOf(MissileTrack t)
        {
            if (_warned.TryGetValue(t, out var at)) return at;
            at = null;
            int i = FirstAfter(Debrief.Frames.Count, k => Debrief.Frames[k].Tick, t.LaunchTick - 1);
            for (; i < Debrief.Frames.Count && Debrief.Frames[i].Tick <= t.EndTick; i++)
            {
                if (!Find(Debrief.Frames[i], t.Id, out var m) || !m.Detected || m.Track != TrackKind.Aircraft) continue;
                at = ((Debrief.Frames[i].Tick - t.LaunchTick) * SimConfig.Dt, m.Lock);
                break;
            }
            return _warned[t] = at;
        }
        private readonly Dictionary<MissileTrack, (float Age, float Lock)?> _warned = new();

        private static bool Find(DebriefFrame f, int id, out MissileState m)
        {
            if (f != null) foreach (var s in f.State.Missiles) if (s.Id == id) { m = s; return true; }
            m = default;
            return false;
        }

        /// <summary>The flares burning at a time.</summary>
        public void FlaresAt(double seconds, List<Flare> into)
        {
            into.Clear();
            double tick = TickAt(seconds);
            int from = FirstAfter(Debrief.Flares.Count, i => Debrief.Flares[i].BornTick, tick - WeaponDefs.Flare.BurnTime * SimConfig.TickRate - 1);
            for (int i = from; i < Debrief.Flares.Count && Debrief.Flares[i].BornTick <= tick; i++)
                if (Debrief.Flares[i].At(tick, World, out var f)) into.Add(f);
        }

        /// <summary>The flares a jet dropped after <paramref name="from"/>, up to <paramref name="to"/>: the frames' count is only as fresh as the frame.</summary>
        private int FlaresSince(int jet, int from, double to)
        {
            int n = 0;
            for (int i = FirstAfter(Debrief.Flares.Count, k => Debrief.Flares[k].BornTick, from); i < Debrief.Flares.Count && Debrief.Flares[i].BornTick <= to; i++)
                if (Debrief.Flares[i].OwnerId == jet) n++;
            return n;
        }

        private bool TriggerHeld(int jet, double tick)
        {
            var held = Debrief.Jets[jet].Trigger;
            int i = FirstAfter(held.Count, k => held[k].From, tick) - 1;
            return i >= 0 && tick < held[i].To + 1;
        }

        /// <summary>Adds the match's events after <paramref name="from"/> seconds, up to <paramref name="to"/>, with the ground radar's sweeps.</summary>
        public void EventsBetween(double from, double to, List<SimEvent> into)
        {
            double a = TickAt(from), b = TickAt(to);
            foreach (var list in new[] { Debrief.Sweeps, Debrief.SimEvents })
                for (int i = FirstAfter(list.Count, k => list[k].Tick, a); i < list.Count && list[i].Tick <= b; i++) into.Add(list[i].Event);
        }

        /// <summary>Index of the first item (they are in tick order) made after <paramref name="tick"/>.</summary>
        private static int FirstAfter(int count, Func<int, int> tickOf, double tick)
        {
            int lo = 0, hi = count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (tickOf(mid) > tick) hi = mid; else lo = mid + 1;
            }
            return lo;
        }

        // ------------------------------------------------------------------ one player's HUD

        /// <summary>
        /// Where the player of <paramref name="jet"/> looked at a time, and what they had picked; the view turns smoothly
        /// between samples. Without <see cref="PilotView.Person"/> (a bot): straight ahead, nothing designated.
        /// </summary>
        public PilotView ViewOf(int jet, float seconds)
        {
            var views = jet >= 0 && jet < Debrief.Views.Count ? Debrief.Views[jet] : null;
            if (views == null || views.Count == 0) return PilotView.None;
            double at = Math.Max(0.0, seconds * (double)SimConfig.TickRate / Replay.ViewTicks);
            int i = Math.Min((int)at, views.Count - 1);
            var v = views[i];
            if (i + 1 >= views.Count || !views[i + 1].Person) return v;
            if (!v.Person) return views[i + 1]; // the match's first moment, before the first frame was drawn
            var n = views[i + 1];
            float u = (float)(at - i);
            v.Yaw = PilotView.Angle(v.YawDegrees + MathF.IEEERemainder(n.YawDegrees - v.YawDegrees, 360f) * u);
            v.Pitch = PilotView.Angle(v.PitchDegrees + (n.PitchDegrees - v.PitchDegrees) * u);
            return v;
        }

        /// <summary>
        /// Where the enemy <paramref name="id"/> is at the time shown as far as <paramref name="me"/>'s team knew: where it is
        /// while they hold it, else (<paramref name="lost"/>) its last seen track run on, as the player's HUD had it. False if
        /// it is down, or was never seen. A ground target is where it is: everyone knows.
        /// </summary>
        public bool Designated(Aircraft me, int id, out Vector3 position, out bool lost)
        {
            position = default;
            lost = false;
            if (World.GetGround(id) is { } g)
            {
                position = g.AimPoint;
                return World.Hostile(g, me.Team);
            }
            var t = World.Get(id);
            if (t == null || !t.Alive || t.Team == me.Team) return false;
            position = t.Position;
            if (me.KnownContacts.Contains(id)) return true;
            lost = true;
            for (int i = _frame; i >= 0; i--)
            {
                var f = Debrief.Frames[i];
                if ((f.Known[me.Team] >> id & 1) == 0) continue;
                var s = f.State.Aircraft[id];
                position = s.Position + s.Velocity * (float)(Tick - f.Tick) * SimConfig.Dt;
                return true;
            }
            return false;
        }

        /// <summary>What <paramref name="jet"/>'s HUD said at a time: its feed, the message across the middle, and until when the hit circle and a refused shot show.</summary>
        public void News(int jet, float seconds, List<string> feed, out HudNews toast, out bool hit, out bool refused)
        {
            feed.Clear();
            toast = default;
            hit = refused = false;
            foreach (var (tick, e) in Debrief.SimEvents)
            {
                float age = seconds - tick / SimConfig.TickRate;
                if (age < 0f) break;
                bool targetAlive = e.TargetId >= 0 && e.TargetId < Debrief.Jets.Count && Debrief.Jets[e.TargetId].AliveAt(tick);
                var n = HudNews.Of(e, jet, targetAlive);
                if (!string.IsNullOrEmpty(n.Feed)) feed.Add(HudNews.Line(e.Time, n.Feed));
                if (n.Toast != null) toast = age < n.Seconds ? n : default; // the newest message replaces the one before
                hit |= n.Hit && age < HudNews.HitSeconds;
            }
            if (feed.Count > HudNews.FeedLines) feed.RemoveRange(0, feed.Count - HudNews.FeedLines);
            foreach (var (tick, who) in Debrief.RefusedShots)
                refused |= who == jet && seconds >= tick / SimConfig.TickRate && seconds < tick / SimConfig.TickRate + HudNews.DeniedSeconds;
        }
    }
}
