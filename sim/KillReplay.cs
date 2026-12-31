using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The last few seconds of a match, kept in memory while it is flown so its final kill can be shown again the moment it
    /// ends. It is made of <see cref="Snapshot"/>s, the same offline, on a host (one a tick) and on an online client (those
    /// that arrive, all on the host's clock), so nobody waits for the host's recording and nobody depends on anyone else.
    /// Flares and events, which a snapshot leaves out, come beside them.
    /// </summary>
    public sealed class KillTape
    {
        /// <summary>How far back it goes: the replay's lead-in, and before it the smoke still hanging when it starts.</summary>
        public const int KeepTicks = 7 * (int)SimConfig.TickRate;

        /// <summary>A free-for-all's: if several go down on its last tick, the winner's kill is the one to show.</summary>
        public bool FreeForAll;

        internal readonly List<Snapshot> Shots = new List<Snapshot>(); // oldest first, one a tick at most
        internal readonly List<SimEvent> Events = new List<SimEvent>();
        internal readonly List<(int Tick, Flare[] Flares)> Pairs = new List<(int, Flare[])>();

        /// <summary>The world after a tick, with that tick's events still in it (offline and on a host).</summary>
        public void Capture(World w)
        {
            if (Shots.Count > 0 && Shots[Shots.Count - 1].Tick == w.Ticks) return; // the tick didn't run: the match is over
            Add(Snapshot.Capture(w, w.Ticks));
            foreach (var e in w.Events)
            {
                Add(e);
                if (e.Type == SimEventType.Flares) AddFlares(w.Ticks, NetClient.ReleasedFlares(w, e.ActorId));
            }
        }

        public void Add(Snapshot s)
        {
            int i = Shots.Count;
            while (i > 0 && Shots[i - 1].Tick > s.Tick) i--;
            if (i > 0 && Shots[i - 1].Tick == s.Tick) return;
            Shots.Insert(i, s);
            int from = Shots[Shots.Count - 1].Tick - KeepTicks, old = 0;
            while (Shots[old].Tick < from) old++;
            if (old == 0) return;
            Shots.RemoveRange(0, old);
            Events.RemoveAll(e => TickOf(e) < from);
            Pairs.RemoveAll(p => p.Tick < from);
        }

        public void Add(SimEvent e) { if (e.Type != SimEventType.Sweep) Events.Add(e); }

        /// <summary>A pair as released at the end of <paramref name="tick"/>. Copied: whoever hands it over goes on flying its own.</summary>
        public void AddFlares(int tick, Flare[] flares)
        {
            if (flares != null && flares.Length > 0) Pairs.Add((tick, Array.ConvertAll(flares, Copy)));
        }

        internal static Flare Copy(Flare f) =>
            new Flare { Id = f.Id, OwnerId = f.OwnerId, Position = f.Position, PrevPosition = f.PrevPosition, Velocity = f.Velocity, Age = f.Age };

        internal static int TickOf(in SimEvent e) => (int)MathF.Round(e.Time * SimConfig.TickRate);

        /// <summary>The end of the match is on the tape (a client hears of the end a moment before the last snapshot is taken in).</summary>
        public bool HasEnd => Shots.Count > 0 && Shots[Shots.Count - 1].State == MatchState.Over;

        /// <summary>
        /// The kill that ended the match: a jet shot down (by a SAM site too), a mid-air, or a jet flown into the ground or sea. None when time ran out. Nor when a
        /// ground target went: the airfield ended it, and the replay films one jet going for another, even if a jet died on that same tick.
        /// </summary>
        public bool FinalKill(out SimEvent kill)
        {
            kill = default;
            if (!HasEnd) return false;
            int end = Shots[Shots.Count - 1].Tick, winner = FreeForAll ? Shots[Shots.Count - 1].Winner : -1;
            bool found = false;
            foreach (var e in Events)
            {
                if (TickOf(e) != end) continue;
                if (e.Type == SimEventType.GroundKill) { kill = default; return false; }
                if (e.Type != SimEventType.Kill) continue;
                if (found && (e.ActorId < 0 || kill.ActorId >= 0) && (winner < 0 || e.ActorId != winner || kill.ActorId == winner)) continue; // two on one tick: the first, a shot before a crash
                kill = e;
                found = true;
            }
            return found;
        }

        /// <summary>The replay of the final kill, or null when there is none to show (<see cref="FinalKill"/>) or too little of it was seen.</summary>
        /// <param name="stage">A world made from the match's own start, for the replay to pose. Never the live one.</param>
        public KillReplay Cut(World stage)
        {
            if (!FinalKill(out var kill) || TickOf(kill) - Shots[0].Tick < SimConfig.TickRate) return null;
            return new KillReplay(this, kill, stage);
        }
    }

    /// <summary>
    /// Plays the end of a <see cref="KillTape"/> into a world of its own (<see cref="Stage"/>), which the game draws exactly as
    /// it draws a match, and says where the camera goes. Time only runs forward (<see cref="Advance"/>). Engine-free.
    /// </summary>
    public sealed class KillReplay
    {
        /// <summary>Match seconds shown before the kill and after it.</summary>
        public static float Lead = 2f, After = 0.7f;
        /// <summary>Match seconds a real second takes.</summary>
        public static float Speed = 0.35f;

        /// <summary>The world as it was at <see cref="Tick"/>. Only posed, never ticked.</summary>
        public readonly World Stage;
        /// <summary>The jet that went down, and who did it: the shooter, the other jet of a mid-air, or -1 (it crashed).</summary>
        public readonly int VictimId, KillerId;
        /// <summary>The missile that did it, or -1.</summary>
        public readonly int MissileId = -1;
        public readonly int KillTick;
        /// <summary>The first tick on the tape, the first shown and the last.</summary>
        public readonly int FirstTick;
        public double StartTick => Math.Max(FirstTick, KillTick - Lead * (double)SimConfig.TickRate);
        public double EndTick => KillTick + After * (double)SimConfig.TickRate;
        public double Tick { get; private set; }
        public bool Done => Tick >= EndTick;
        /// <summary>The events the last <see cref="Advance"/> passed, each where it is seen to happen.</summary>
        public readonly List<SimEvent> Passed = new List<SimEvent>();
        /// <summary>
        /// Ticks the victim is shown in the past: a friend's rounds are hit-tested against the jets as he saw them (lag
        /// compensation), so where the victim was by the host's clock they would be seen to pass behind it.
        /// </summary>
        public readonly float VictimLag;

        private sealed class Round { public Bullet B; public int Tick, Born, End = int.MaxValue; }
        private sealed class MissileRun { public readonly List<(int Tick, MissileState S)> At = new List<(int, MissileState)>(); }

        private readonly List<Snapshot> _shots;
        private readonly List<SimEvent> _events;
        private readonly SimEvent _kill;
        private readonly List<Round> _rounds = new List<Round>();
        private readonly List<(int Born, Flare F)> _flares = new List<(int, Flare)>();
        private readonly Dictionary<int, MissileRun> _missiles = new Dictionary<int, MissileRun>();
        private readonly Dictionary<int, int> _deaths = new Dictionary<int, int>(); // the last on the tape
        private readonly List<(int Id, int Tick)> _falls = new List<(int, int)>(); // all of them: in a free-for-all a jet can go down, come back and go down again
        private readonly float _side = 1f; // which side of the line the camera stands on
        private readonly Vector3 _burst; // where the missile went off
        private int _flown;              // the whole tick the rounds and flares have been flown to
        private const int MissileGap = 12; // ticks a missile may be missing from snapshots (they leave out what doesn't fit) and still be flying

        internal KillReplay(KillTape tape, SimEvent kill, World stage)
        {
            Stage = stage;
            _shots = tape.Shots;
            _events = tape.Events;
            _kill = kill;
            VictimId = kill.TargetId;
            KillTick = KillTape.TickOf(kill);
            FirstTick = _shots[0].Tick;
            KillerId = kill.ActorId;
            SimEvent? hit = null;
            foreach (var e in _events)
            {
                int t = KillTape.TickOf(e);
                if (e.Type == SimEventType.Kill)
                {
                    _deaths[e.TargetId] = t;
                    _falls.Add((e.TargetId, t));
                    // A mid-air is two kills on one tick with nobody credited.
                    if (kill.ActorId < 0 && e.ActorId < 0 && t == KillTick && e.TargetId != VictimId && KillerId < 0) KillerId = e.TargetId;
                }
                if (t == KillTick && e.TargetId == VictimId && e.ActorId == KillerId && (e.Type == SimEventType.GunHit || e.Type == SimEventType.MissileHit)) hit = e;
            }

            foreach (var s in _shots)
                foreach (var m in s.Missiles)
                {
                    if (!_missiles.TryGetValue(m.Id, out var run)) _missiles[m.Id] = run = new MissileRun();
                    run.At.Add((s.Tick, m));
                }
            if (hit is SimEvent h)
            {
                if (h.Type == SimEventType.MissileHit)
                {
                    _burst = h.Position;
                    float best = float.MaxValue;
                    foreach (var kv in _missiles)
                    {
                        var (t, m) = kv.Value.At[kv.Value.At.Count - 1];
                        if ((m.ShooterId == SamSites.ShooterId ? -1 : m.ShooterId) != KillerId || KillTick - t > MissileGap || t >= KillTick) continue;
                        float d = Vector3.Distance(m.Position + m.Velocity * ((KillTick - t) * SimConfig.Dt), h.Position);
                        if (d < best) { best = d; MissileId = kv.Key; }
                    }
                }
                else
                {
                    var v = JetAt(VictimId, KillTick);
                    float back = Vector3.Dot(v.Position - h.Position, v.Velocity) / Math.Max(v.Velocity.LengthSquared(), 1f);
                    // The hit is told where the round's tick ended, up to 20 m past the jet it met. Within the jet's own length of the
                    // way the round flew in that tick, as the jet saw it, it is just where on the jet it hit.
                    var shooter = JetAt(KillerId, KillTick);
                    var way = (SimMath.SafeNormalize(h.Position - shooter.Position, shooter.Velocity) * WeaponDefs.Gun.MuzzleSpeed + shooter.Velocity - v.Velocity) * SimConfig.Dt;
                    var off = h.Position - v.Position;
                    var nearest = off - way * SimMath.Clamp01(Vector3.Dot(off, way) / Math.Max(way.LengthSquared(), 1f));
                    if (nearest.Length() > 15f && back * v.Velocity.Length() > 15f) VictimLag = Math.Min(back, SimConfig.MaxRewind) * SimConfig.TickRate;
                }
            }

            var seen = new Dictionary<(int, int), Round>();
            foreach (var s in _shots)
            {
                foreach (var r in s.Rounds)
                {
                    if (seen.ContainsKey((r.OwnerId, r.Serial)) || r.Tick - 1 < FirstTick) continue;
                    var p = JetAt(r.OwnerId, r.Tick - 1); // as the sim made it: from the pose at the start of its tick
                    var b = World.NewRound(p.Position, p.Velocity, p.Rotation, r.Late, r.SpreadX, r.SpreadY);
                    b.OwnerId = r.OwnerId; b.Serial = r.Serial; b.Tick = r.Tick;
                    b.Team = stage.Get(r.OwnerId)?.Team ?? 0;
                    var round = new Round { B = b, Tick = r.Tick - 1, Born = r.Tick };
                    seen[(r.OwnerId, r.Serial)] = round;
                    _rounds.Add(round);
                }
                foreach (var (owner, serial, tick) in s.Spent)
                    if (seen.TryGetValue((owner, serial), out var r)) r.End = Math.Min(r.End, tick);
            }
            foreach (var (tick, pair) in tape.Pairs) foreach (var f in pair) _flares.Add((tick, KillTape.Copy(f)));

            if (KillerId >= 0)
            {
                // From the side that brings the shooter toward the victim in the picture, not away from it.
                double t = Math.Max(FirstTick, KillTick - 30);
                Vector3 across = Across(SimMath.SafeNormalize(SimMath.Flat(Line(t)), SimMath.Forward));
                _side = Vector3.Dot(JetAt(KillerId, t).Position - VictimAt(t).Position, across) > 0f ? -1f : 1f;
            }

            Tick = _flown = FirstTick;
            Pose();
        }

        /// <summary>Runs on by <paramref name="seconds"/> of match time and poses <see cref="Stage"/>.</summary>
        public void Advance(float seconds)
        {
            double from = Tick;
            Tick = Math.Min(Tick + Math.Max(0f, seconds) * (double)SimConfig.TickRate, Math.Max(from, EndTick));
            Passed.Clear();
            foreach (var e in _events)
            {
                int t = KillTape.TickOf(e);
                if (t <= from || t > Tick) continue;
                var seen = e;
                if (e.Type == SimEventType.Kill && e.TargetId == VictimId) seen.Position = VictimAt(t).Position;
                Passed.Add(seen);
            }
            Pose();
        }

        // ------------------------------------------------------------------ the picture

        private AircraftState VictimAt(double tick) => JetAt(VictimId, tick - VictimLag);

        /// <summary>A jet at a (fractional) tick: between the snapshots on either side, or flown on from the last one.</summary>
        private AircraftState JetAt(int id, double tick)
        {
            Snapshot a = _shots[0], b = null;
            foreach (var s in _shots)
            {
                if (s.Tick <= tick) a = s;
                else { b = s; break; }
            }
            var sa = StateOf(a, id);
            float t = (float)(tick - a.Tick) * SimConfig.Dt;
            if (t <= 0f) return sa;
            return b != null ? NetClient.Between(sa, StateOf(b, id), (b.Tick - a.Tick) * SimConfig.Dt, t) : NetClient.Ahead(sa, t);
        }

        private int ShotBefore(double tick)
        {
            int at = _shots[0].Tick;
            foreach (var s in _shots) { if (s.Tick > tick) break; at = s.Tick; }
            return at;
        }

        private static AircraftState StateOf(Snapshot s, int id)
        {
            foreach (var a in s.Aircraft) if (a.Id == id) return a;
            return default;
        }

        private void Pose()
        {
            var w = Stage;
            w.Time = (float)(Tick / SimConfig.TickRate);
            foreach (var a in w.Aircraft)
            {
                var s = a.Id == VictimId ? VictimAt(Tick) : JetAt(a.Id, Tick);
                if (a.Id == VictimId) s.Alive &= Tick < KillTick;
                else foreach (var (id, at) in _falls) if (id == a.Id && at <= Tick && at > ShotBefore(Tick)) s.Alive = false; // down since the last look
                s.ApplyTo(a, w);
            }

            Snapshot last = _shots[0];
            foreach (var s in _shots) { if (s.Tick > Tick) break; last = s; }
            last.ApplyGround(w);

            w.Missiles.Clear();
            foreach (var kv in _missiles)
                if (MissileAt(kv.Key, Tick, out var m))
                    w.Missiles.Add(new Missile
                    {
                        Id = m.Id, Def = WeaponDefs.MissileOf(m.ShooterId, m.Track == TrackKind.Bomb), ShooterId = m.ShooterId, Team = m.Team, TargetId = m.TargetId, TrackId = m.TrackId,
                        Track = m.Track, Position = m.Position, PrevPosition = m.Position, Velocity = m.Velocity, Age = m.Age, Lock = m.Lock,
                    });

            // Rounds and flares fly tick by tick as they did, and are drawn part-way into the next one.
            int whole = (int)Math.Floor(Tick);
            float part = (float)(Tick - whole) * SimConfig.Dt;
            for (; _flown < whole; _flown++)
            {
                foreach (var r in _rounds) if (r.Tick == _flown) { World.StepRound(ref r.B, SimConfig.Dt); r.Tick++; }
                foreach (var (born, f) in _flares) if (born <= _flown) World.StepFlare(f, SimConfig.Dt);
            }
            w.Bullets.Clear();
            foreach (var r in _rounds)
            {
                if (r.Born > whole || r.End <= whole || w.RoundGone(r.B)) continue;
                var b = r.B;
                b.Position += b.Velocity * part;
                w.Bullets.Add(b);
            }
            w.Flares.Clear();
            foreach (var (born, f) in _flares)
            {
                if (born > whole || w.FlareGone(f)) continue;
                var g = KillTape.Copy(f);
                g.PrevPosition = g.Position += g.Velocity * part;
                w.Flares.Add(g);
            }
        }

        private bool MissileAt(int id, double tick, out MissileState m)
        {
            var at = _missiles[id].At;
            m = at[0].S;
            if (tick < at[0].Tick) return false;
            int i = at.Count - 1;
            while (at[i].Tick > tick) i--;
            m = at[i].S;
            float t = (float)(tick - at[i].Tick) * SimConfig.Dt;
            m.Age += t;
            if (i + 1 < at.Count)
            {
                var n = at[i + 1];
                float span = (n.Tick - at[i].Tick) * SimConfig.Dt;
                var p = NetClient.Between(new AircraftState { Position = m.Position, Velocity = m.Velocity, Rotation = Quaternion.Identity },
                                          new AircraftState { Position = n.S.Position, Velocity = n.S.Velocity, Rotation = Quaternion.Identity }, span, t);
                m.Position = p.Position;
                m.Velocity = p.Velocity;
                return true;
            }
            if (id == MissileId)
            {
                // It went off between two looks: straight on to where it did.
                if (tick >= KillTick) return false;
                m.Position = Vector3.Lerp(m.Position, _burst, SimMath.Clamp01(t / ((KillTick - at[i].Tick) * SimConfig.Dt)));
                return true;
            }
            int last = at[i].Tick;
            if (_shots.Exists(x => x.Tick > last && x.Tick <= tick)) return false; // gone from the next look: it burst or gave up
            m.Position += m.Velocity * t;
            return true;
        }

        // ------------------------------------------------------------------ the camera

        /// <summary>Where the camera stands, which way it looks, and its vertical field of view in degrees.</summary>
        public struct View { public Vector3 Eye, Look; public float Fov; }

        private const float Stand = 70f;         // m from the victim: it is then about as large as one's own jet is in flight
        private const float Side = 0.42f, Rise = 0.2f; // how far beside and above the line, as shares of that
        private const float MaxTilt = 0.6f;      // rad the line may lean up or down, so the horizon stays in the picture's reach
        private const float MinFov = 42f, MaxFov = 70f, Margin = 1.25f;

        /// <summary>
        /// Close by the victim, on the far side of it from what is coming, a little beside and above the line: the victim is
        /// large in front and the shooter (and the missile) come at the camera behind it, at any range and from any side. A
        /// crash is seen from behind the jet, with the ground ahead of it. After the kill the camera runs on and stops.
        /// </summary>
        public View Camera()
        {
            double t = Math.Min(Tick, KillTick);
            Vector3 victim = VictimAt(t).Position;
            Vector3 line = Line(t);
            float tilt = SimMath.Clamp(MathF.Asin(SimMath.Clamp(line.Y, -1f, 1f)), -MaxTilt, MaxTilt);
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(line), SimMath.Forward);
            Vector3 axis = flat * MathF.Cos(tilt) + SimMath.Up * MathF.Sin(tilt);
            Vector3 right = Across(flat) * _side;
            Vector3 eye = victim - axis * Stand + right * (Stand * Side) + SimMath.Up * (Stand * Rise);
            float past = (float)(Tick - t) * SimConfig.Dt;
            const float stop = 0.08f; // s it takes to come to rest, so the cut from flying along to standing isn't a jolt
            eye += VictimAt(KillTick).Velocity * (stop * (1f - MathF.Exp(-past / stop)));
            eye.Y = MathF.Max(eye.Y, Stage.Surface(eye) + 6f);

            Vector3 toVictim = SimMath.SafeNormalize(victim - eye, axis);
            Vector3 look = toVictim;
            float fov = MinFov;
            if (KillerId >= 0)
            {
                Vector3 toKiller = SimMath.SafeNormalize(JetAt(KillerId, Tick).Position - eye, axis);
                float apart = MathF.Acos(SimMath.Clamp(Vector3.Dot(toVictim, toKiller), -1f, 1f));
                // Between the two, but never so far round that the victim leaves the picture.
                float most = MaxFov * 0.5f / Margin * MathF.PI / 180f;
                float turn = MathF.Min(apart * 0.5f, most);
                look = Toward(toVictim, toKiller, apart, turn);
                fov = SimMath.Clamp(turn * 2f * Margin * 180f / MathF.PI, MinFov, MaxFov);
            }
            return new View { Eye = eye, Look = look, Fov = fov };
        }

        private static Vector3 Across(Vector3 flat) => new Vector3(flat.Z, 0f, -flat.X);

        private static Vector3 Toward(Vector3 from, Vector3 to, float apart, float turn)
        {
            if (apart < 1e-3f) return from;
            float s = MathF.Sin(apart);
            if (s < 1e-3f) return from; // straight behind the camera: no way round is better than another
            return Vector3.Normalize(from * (MathF.Sin(apart - turn) / s) + to * (MathF.Sin(turn) / s));
        }

        /// <summary>
        /// The way from the victim to what is coming for it, averaged over about a second so a close pass swings the camera
        /// round rather than whips it: the shooter while it flies, and evenly with it the killing missile's run in.
        /// </summary>
        private Vector3 Line(double tick)
        {
            if (KillerId < 0) return SimMath.SafeNormalize(VictimAt(tick).Velocity, SimMath.Forward);
            Vector3 sum = Vector3.Zero;
            const int half = 30, step = 6;
            for (int k = -half; k <= half; k += step)
            {
                double at = Math.Clamp(tick + k, FirstTick, KillTick - step); // on the kill itself a mid-air has no direction
                sum += SimMath.SafeNormalize(JetAt(KillerId, at).Position - VictimAt(at).Position, SimMath.Forward);
            }
            Vector3 line = SimMath.SafeNormalize(sum, SimMath.Forward);
            if (MissileId < 0) return line;
            var run = _missiles[MissileId].At;
            double near = Math.Max(run[0].Tick, KillTick - 45);
            MissileAt(MissileId, near, out var m);
            Vector3 missile = SimMath.SafeNormalize(m.Position - VictimAt(near).Position, line);
            bool alive = !_deaths.TryGetValue(KillerId, out int died) || died > FirstTick;
            return alive ? SimMath.SafeNormalize(line + missile, missile) : missile;
        }
    }
}
