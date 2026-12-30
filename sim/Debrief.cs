using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>One look at a jet: where it was, how it was turned and what it had (a debrief sample).</summary>
    public struct JetSample
    {
        public int Tick;
        public Vector3 Position;
        public Quaternion Rotation;
        /// <summary>m/s.</summary>
        public float Speed;
        /// <summary>Load factor (<see cref="Aircraft.LoadFactor"/>).</summary>
        public float G;
        /// <summary>Energy height in metres (<see cref="Aircraft.EnergyHeight"/>).</summary>
        public float Energy;
        /// <summary>kg of stores on board, and the stores' drag coefficient: with the height, what the jet's EM diagram depends on.</summary>
        public float StoresMass, StoresDrag;
        public bool Alive;

        /// <summary>Height above sea level, m.</summary>
        public float Height => Position.Y;
    }

    /// <summary>A jet through the whole match.</summary>
    public sealed class JetTrack
    {
        public int Id, Team;
        public string Name;
        public AircraftType Type;
        /// <summary>Copies of how it flew when the match started (the debrief is built on the recording's own tuning, which the
        /// dev menu's replaces afterwards): its EM diagram is drawn from these.</summary>
        public Flight.Airframe Frame;
        public Flight.FlyByWire Fbw;
        /// <summary>The ticks it went down on and was back from, in order; -1: it stayed down. More than one, or a way back, only in a free-for-all.</summary>
        public readonly List<(int From, int To)> Down = new List<(int, int)>();
        /// <summary>The tick it went down on for good, or -1 if it flew at the end.</summary>
        public int DeathTick => Down.Count > 0 && Down[^1].To < 0 ? Down[^1].From : -1;
        /// <summary>Whether it is flying at a (fractional) tick.</summary>
        public bool AliveAt(double tick)
        {
            foreach (var (from, to) in Down) if (tick >= from && (to < 0 || tick < to)) return false;
            return true;
        }
        /// <summary>The start of the life it is in at a tick, or, down, of the one that ended last: 0, or when it was back in a fresh jet.</summary>
        public int LifeFrom(double tick)
        {
            int start = 0;
            foreach (var (_, to) in Down) if (to >= 0 && to <= tick) start = to;
            return start;
        }
        /// <summary>From tick 0, every <see cref="Debrief.SampleTicks"/> ticks, plus its death tick or the last tick.</summary>
        public readonly List<JetSample> Samples = new List<JetSample>();
        /// <summary>When its pilot held the gun trigger, first and last tick of each time (nothing is fired while the gun is too hot).</summary>
        public readonly List<(int From, int To)> Trigger = new List<(int, int)>();

        /// <summary>Its EM diagram as it was at <paramref name="s"/> (that height and stores).</summary>
        public EmDiagram EmAt(JetSample s, EmDiagram into = null) =>
            EmDiagram.For(Frame, Fbw, s.Height, s.StoresMass, s.StoresDrag, into);
    }

    public struct MissileSample
    {
        public int Tick;
        public Vector3 Position;
        public float Speed;
    }

    /// <summary>A missile from the tick it was fired to the tick it burst, gave up, or the match ended.</summary>
    public sealed class MissileTrack
    {
        public int Id, ShooterId, TargetId, LaunchTick, EndTick;
        public bool Bomb;
        public readonly List<MissileSample> Samples = new List<MissileSample>();
    }

    /// <summary>A ground target through the match: what it is, and its health each time that changed.</summary>
    public sealed class GroundTrack
    {
        public int Id, Team;
        public GroundKind Kind;
        public string Name;
        public Vector3 Position;
        public float Heading, MaxHealth;
        /// <summary>The first at tick 0; then one for each tick it was hit on.</summary>
        public readonly List<(int Tick, float Health)> Health = new List<(int, float)>();
        /// <summary>The tick it was destroyed on, or -1.</summary>
        public int DestroyedTick = -1;

        public float HealthAt(double tick)
        {
            float h = Health[0].Health;
            foreach (var (t, health) in Health) { if (t > tick) break; h = health; }
            return h;
        }
    }

    public enum DebriefEventKind
    {
        GunBurst,
        MissileLaunch,
        MissileHit,
        MissileDefeated,
        Flares,
        FlaresEmpty,
        Kill,
        Collision,
        /// <summary>A ground target destroyed (<see cref="DebriefEvent.TargetId"/> is its id, from <see cref="World.FirstGroundId"/> up).</summary>
        GroundKill,
        BombDrop,
        /// <summary>A bomb went off: on the ground target it hurt, or (-1) nowhere near it.</summary>
        BombBurst,
        MatchOver,
        /// <summary>A player dropped out of an online match (a bot took the seat, or the jet was already down).</summary>
        Dropped,
        /// <summary>A bot flies a seat until its returning player's first input.</summary>
        BotTakeover,
        /// <summary>A player who dropped is back for their seat.</summary>
        Rejoined,
        /// <summary>A returned player flies their seat again.</summary>
        FlyingAgain,
    }

    /// <summary>One line of the debrief's event list.</summary>
    public sealed class DebriefEvent
    {
        public DebriefEventKind Kind;
        public int Tick;
        /// <summary>Who did it (the shooter, the jet that dropped flares), or -1.</summary>
        public int ActorId = -1;
        /// <summary>Whom it was done to (the jet shot at, the one killed; a ground target by its own id, which is no index in <see cref="Debrief.Jets"/>), or -1.</summary>
        public int TargetId = -1;
        public Vector3 Position;
        public string Text;
        /// <summary>A gun burst's last firing tick (= <see cref="Tick"/> for other events).</summary>
        public int EndTick;
        /// <summary>A gun burst's rounds fired and hits scored.</summary>
        public int Rounds, Hits;

        public float Time => Tick / SimConfig.TickRate;
    }

    /// <summary>The whole picture at one moment: every jet, and every missile in the air.</summary>
    public sealed class DebriefPicture
    {
        public float Time;
        /// <summary>One per jet, by id. A dead jet holds where it went down, with <see cref="JetSample.Alive"/> false.</summary>
        public JetSample[] Jets;
        public readonly List<(MissileTrack Missile, Vector3 Position)> Missiles = new List<(MissileTrack, Vector3)>();
    }

    /// <summary>
    /// What a debrief shows (issue #136, part 1 of #131): built by playing a <see cref="Replay"/> once, it holds each jet's
    /// track with its speed, height, g and energy over time, each missile's track, and the event list, with gun fire grouped
    /// into bursts; <see cref="At"/> gives the picture at any time without replaying. Engine-free: the game's viewer only
    /// draws it. Same build only, like the replay: <see cref="Build"/> refuses another build's recording.
    /// </summary>
    public sealed class Debrief
    {
        /// <summary>Ticks between two samples: 10 a second (docs/decisions.md, 2026-12-11).</summary>
        public const int SampleTicks = 6;
        /// <summary>Firing ticks this close together are one burst: a quarter of a second (docs/decisions.md).</summary>
        public const int BurstGapTicks = 15;
        /// <summary>Flare pairs this close together are one stream (held, a pair goes every 0.1 s): half a second.</summary>
        public const int FlareGapTicks = 30;

        public readonly List<JetTrack> Jets = new List<JetTrack>();
        public readonly List<MissileTrack> MissileTracks = new List<MissileTrack>();
        /// <summary>The ground targets, by id less <see cref="World.FirstGroundId"/>: the airfield in attack and defend, else none.</summary>
        public readonly List<GroundTrack> Ground = new List<GroundTrack>();
        public readonly List<DebriefEvent> Events = new List<DebriefEvent>();

        // What the followed jet's HUD is drawn from (DebriefWorld).
        /// <summary>The whole match state every <see cref="SampleTicks"/> ticks from tick 0, and at the last tick.</summary>
        public readonly List<DebriefFrame> Frames = new List<DebriefFrame>();
        /// <summary>Every gun round and flare, as it was made and when it ended.</summary>
        public readonly List<RoundTrack> Rounds = new List<RoundTrack>();
        public readonly List<FlareTrack> Flares = new List<FlareTrack>();
        /// <summary>The match's own events with their ticks (radar sweeps left out).</summary>
        public readonly List<(int Tick, SimEvent Event)> SimEvents = new List<(int, SimEvent)>();
        /// <summary>Shots asked for that nothing came of: the tick and the jet.</summary>
        public readonly List<(int Tick, int Jet)> RefusedShots = new List<(int, int)>();
        /// <summary>Where each player looked and what they had designated (<see cref="Replay.Views"/>), by jet.</summary>
        public IReadOnlyList<List<PilotView>> Views = Array.Empty<List<PilotView>>();
        /// <summary>The ticks the ground radar swept on, which the large TSD ticks at.</summary>
        public readonly List<(int Tick, SimEvent Event)> Sweeps = new List<(int, SimEvent)>();
        /// <summary>The recording's start and ground: with them a <see cref="DebriefWorld"/> can be made. Null for a debrief not made from a replay.</summary>
        public Net.MatchStart Start;
        public bool FreeForAll => Start != null && Start.FreeForAll > 0;

        /// <summary>The ground target with this id, or null (a jet's id gives null).</summary>
        public GroundTrack GroundOf(int id)
        {
            int i = id - World.FirstGroundId;
            return i >= 0 && i < Ground.Count ? Ground[i] : null;
        }

        /// <summary>What a line calls a jet or a ground target.</summary>
        internal string NameOf(int id) =>
            id >= 0 && id < Jets.Count ? Jets[id].Name : GroundOf(id) is { } g ? "the " + g.Name.ToLowerInvariant() : "?";
        public Terrain Terrain;

        /// <summary>The last tick played.</summary>
        public int Ticks;
        public int Winner = -1;
        /// <summary>Attack and defend's round (0 or 1).</summary>
        public int Round;
        /// <summary>The playback's state hash held at every checkpoint (false: the debrief after the first miss is not the match).</summary>
        public bool Held;

        public float Duration => Ticks / SimConfig.TickRate;

        /// <summary>Every kill (a mid-air is two), in order.</summary>
        public IEnumerable<DebriefEvent> Kills
        {
            get { foreach (var e in Events) if (e.Kind == DebriefEventKind.Kill) yield return e; }
        }

        /// <summary>Roughly what the tracks take in memory, in bytes (the samples; the lists' slack and the events left out).</summary>
        public long SampleBytes
        {
            get
            {
                long n = 0;
                foreach (var j in Jets) n += (long)j.Samples.Count * Unsafe.SizeOf<JetSample>();
                foreach (var m in MissileTracks) n += (long)m.Samples.Count * Unsafe.SizeOf<MissileSample>();
                return n;
            }
        }

        // ------------------------------------------------------------------ building

        /// <summary>
        /// Plays <paramref name="replay"/> once and builds its debrief. Throws <see cref="ReplayException"/> for a recording
        /// this build can't play: another build, other tuning (put its own in place first with <see cref="Replay.UseItsTuning"/>,
        /// as the harness does), or one whose start doesn't match its inputs.
        /// </summary>
        public static Debrief Build(Replay replay, Terrain terrain)
        {
            if (replay.Commit != BuildInfo.Commit)
                throw new ReplayException($"replay was recorded by build {replay.Commit}; this is build {BuildInfo.Commit}. " +
                                          "Replays play on the same build only: check out that commit to see it");
            Recorder b = null;
            var p = replay.Play(terrain, w => b.AfterTick(w), w => b = new Recorder(w, replay.Session));
            var d = b.End(p.World);
            d.Held = p.Held;
            d.Views = replay.Views;
            d.Start = replay.Start;
            d.Terrain = p.World.Terrain; // the map at the match's start spot
            return d;
        }

        /// <summary><see cref="Build"/> that gives the reason instead of throwing.</summary>
        public static bool TryBuild(Replay replay, Terrain terrain, out Debrief debrief, out string error)
        {
            try { debrief = Build(replay, terrain); error = null; return true; }
            catch (ReplayException e) { debrief = null; error = e.Message; return false; }
        }

        /// <summary>Reads a recording's bytes and builds its debrief; false with the reason for one this build can't read or play.</summary>
        public static bool TryBuild(byte[] bytes, Terrain terrain, out Debrief debrief, out string error)
        {
            Replay replay;
            try { replay = Replay.FromBytes(bytes); }
            catch (ReplayException e) { debrief = null; error = e.Message; return false; }
            return TryBuild(replay, terrain, out debrief, out error);
        }

        /// <summary>
        /// Builds a debrief while a world runs: made on the world before its first tick, fed after every tick (with that
        /// tick's events still in <see cref="World.Events"/>), ended after the last. <see cref="Build"/> drives it from a
        /// replay; tests drive it from a scripted world (a mid-air no seeded match has).
        /// </summary>
        public sealed class Recorder
        {
            private readonly Debrief _d = new Debrief { Held = true };
            private int[] _rounds;
            private DebriefEvent[] _burst;
            private DebriefEvent[] _flareRun;
            private readonly Dictionary<int, (Missile Missile, MissileTrack Track)> _flying = new Dictionary<int, (Missile, MissileTrack)>();
            private readonly HashSet<int> _seen = new HashSet<int>();
            private readonly List<int> _ended = new List<int>();
            private readonly Dictionary<DebriefEvent, Dictionary<int, int>> _burstHits = new Dictionary<DebriefEvent, Dictionary<int, int>>();
            private readonly List<SessionRecord> _session = new List<SessionRecord>();
            private int _nextSession;

            /// <summary>
            /// On the world as built, before the first tick. <paramref name="session"/>: the replay's changes of who flies a
            /// seat (<see cref="Replay.Session"/>), each listed at its tick with the jet where it was then.
            /// </summary>
            public Recorder(World w, IReadOnlyList<SessionRecord> session = null)
            {
                if (session != null)
                {
                    _session.AddRange(session);
                    var idx = new List<(SessionRecord R, int I)>();
                    for (int i = 0; i < _session.Count; i++) idx.Add((_session[i], i));
                    idx.Sort((a, b) => a.R.Tick != b.R.Tick ? a.R.Tick.CompareTo(b.R.Tick) : a.I.CompareTo(b.I)); // stable
                    _session.Clear();
                    foreach (var (r, _) in idx) _session.Add(r);
                }
                _rounds = new int[w.Aircraft.Count];
                _burst = new DebriefEvent[w.Aircraft.Count];
                _flareRun = new DebriefEvent[w.Aircraft.Count];
                foreach (var a in w.Aircraft)
                {
                    var t = new JetTrack { Id = a.Id, Team = a.Team, Name = a.Name, Type = a.Def.Type, Frame = a.Body.Frame.Clone(), Fbw = a.Body.Fbw.Clone() };
                    t.Samples.Add(Sample(a, w.Ticks));
                    if (!a.Alive) t.Down.Add((w.Ticks, -1));
                    _d.Jets.Add(t);
                    _rounds[a.Id] = a.RoundsFired;
                }
                foreach (var g in w.Ground)
                {
                    var t = new GroundTrack { Id = g.Id, Team = g.Team, Kind = g.Kind, Name = g.Name, Position = g.Position, Heading = g.Heading, MaxHealth = g.MaxHealth };
                    t.Health.Add((w.Ticks, g.Health));
                    _d.Ground.Add(t);
                }
                _d.Ticks = w.Ticks;
                _d.Frames.Add(DebriefFrame.Of(w));
                SessionUpTo(w, w.Ticks);
            }

            /// <summary>After each tick, with its events still in <see cref="World.Events"/>.</summary>
            public void AfterTick(World w)
            {
                int tick = w.Ticks;
                _d.Ticks = tick;

                if (tick % SampleTicks == 0) _d.Frames.Add(DebriefFrame.Of(w));
                Shots(w, tick);

                // Gun fire first: a round can hit on the tick it was fired.
                foreach (var a in w.Aircraft)
                {
                    int fired = a.RoundsFired - _rounds[a.Id];
                    _rounds[a.Id] = a.RoundsFired;
                    if (fired <= 0) continue;
                    var b = _burst[a.Id];
                    if (b == null || tick - b.EndTick > BurstGapTicks)
                    {
                        b = new DebriefEvent { Kind = DebriefEventKind.GunBurst, Tick = tick, ActorId = a.Id, Position = a.Position };
                        _burst[a.Id] = b;
                        _d.Events.Add(b);
                    }
                    b.EndTick = tick;
                    b.Rounds += fired;
                }

                var ev = w.Events;
                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];
                    switch (e.Type)
                    {
                        case SimEventType.GunHit: Hit(e, tick); break;
                        case SimEventType.MissileLaunched: Add(DebriefEventKind.MissileLaunch, e, tick); break;
                        case SimEventType.MissileHit: Add(DebriefEventKind.MissileHit, e, tick); break;
                        case SimEventType.MissileDefeated: Add(DebriefEventKind.MissileDefeated, e, tick); break;
                        case SimEventType.Flares: Flares(e, tick); break;
                        case SimEventType.FlaresEmpty: Add(DebriefEventKind.FlaresEmpty, e, tick); break;
                        case SimEventType.BombDropped: Add(DebriefEventKind.BombDrop, e, tick); break;
                        case SimEventType.BombBurst: Add(DebriefEventKind.BombBurst, e, tick); break;
                        case SimEventType.GroundKill: Add(DebriefEventKind.GroundKill, e, tick); break;
                        case SimEventType.MatchOver: Add(DebriefEventKind.MatchOver, e, tick); break;
                        case SimEventType.Kill:
                            // A mid-air kills both jets one after the other (World.CheckCollisions): one collision line for the pair.
                            if (Collided(w, e) && !(i > 0 && ev[i - 1].Type == SimEventType.Kill && Collided(w, ev[i - 1])))
                            {
                                int other = i + 1 < ev.Count && ev[i + 1].Type == SimEventType.Kill && Collided(w, ev[i + 1]) ? ev[i + 1].TargetId : -1;
                                var a = w.Get(e.TargetId);
                                var o = w.Get(other);
                                _d.Events.Add(new DebriefEvent
                                {
                                    Kind = DebriefEventKind.Collision, Tick = tick, EndTick = tick, ActorId = e.TargetId, TargetId = other,
                                    Position = e.Position, Text = $"{a?.Name} and {o?.Name ?? "?"} collided",
                                });
                            }
                            Add(DebriefEventKind.Kill, e, tick);
                            break;
                    }
                }

                foreach (var a in w.Aircraft)
                {
                    var t = _d.Jets[a.Id];
                    if (t.DeathTick >= 0)
                    {
                        if (!a.Alive) continue;
                        t.Down[^1] = (t.Down[^1].From, tick); // back in a fresh jet
                        t.Samples.Add(Sample(a, tick));
                    }
                    else if (!a.Alive) { t.Down.Add((tick, -1)); t.Samples.Add(Sample(a, tick)); }
                    else if (tick % SampleTicks == 0) t.Samples.Add(Sample(a, tick));
                }

                for (int i = 0; i < _d.Ground.Count; i++)
                {
                    var t = _d.Ground[i];
                    float health = w.Ground[i].Health;
                    if (health == t.Health[t.Health.Count - 1].Health) continue;
                    t.Health.Add((tick, health));
                    if (health <= 0f) t.DestroyedTick = tick;
                }

                _seen.Clear();
                foreach (var m in w.Missiles)
                {
                    _seen.Add(m.Id);
                    if (!_flying.TryGetValue(m.Id, out var f))
                    {
                        var track = new MissileTrack { Id = m.Id, ShooterId = m.ShooterId, TargetId = m.TargetId, Bomb = m.IsBomb, LaunchTick = tick, EndTick = tick };
                        track.Samples.Add(Sample(m, tick));
                        _flying[m.Id] = (m, track);
                        _d.MissileTracks.Add(track);
                        continue;
                    }
                    f.Track.EndTick = tick;
                    if (tick % SampleTicks == 0) f.Track.Samples.Add(Sample(m, tick));
                }
                // Missiles that burst or gave up this tick are already out of the world's list; the object still holds where it ended.
                _ended.Clear();
                foreach (var kv in _flying) if (!_seen.Contains(kv.Key)) _ended.Add(kv.Key);
                foreach (int id in _ended)
                {
                    var (m, track) = _flying[id];
                    track.EndTick = tick;
                    track.Samples.Add(Sample(m, tick));
                    _flying.Remove(id);
                }

                // A change of who flies a seat at this tick came after it was flown (the next tick is the first under it).
                SessionUpTo(w, tick);
            }

            private readonly Dictionary<(int Owner, int Serial), RoundTrack> _inAir = new Dictionary<(int, int), RoundTrack>();
            private int _lastFlare = -1;

            /// <summary>The rounds and flares made this tick, the rounds that hit, the shots refused, and the tick's events.</summary>
            private void Shots(World w, int tick)
            {
                foreach (var b in w.Bullets)
                {
                    if (b.Tick != tick) continue;
                    var r = new RoundTrack(b, tick);
                    _d.Rounds.Add(r);
                    _inAir[(b.OwnerId, b.Serial)] = r;
                }
                foreach (var (owner, serial, at) in w.SpentRounds)
                    if (at == tick && _inAir.Remove((owner, serial), out var hit)) hit.EndTick = tick;
                foreach (var f in w.Flares)
                {
                    if (f.Id <= _lastFlare) continue; // ids only go up
                    _lastFlare = f.Id;
                    _d.Flares.Add(new FlareTrack(f, tick));
                }
                foreach (var e in w.Events) (e.Type == SimEventType.Sweep ? _d.Sweeps : _d.SimEvents).Add((tick, e));
                foreach (var a in w.Aircraft)
                {
                    if (!a.Alive || !a.Input.FireGun) continue;
                    var held = _d.Jets[a.Id].Trigger;
                    if (held.Count > 0 && held[^1].To == tick - 1) held[^1] = (held[^1].From, tick);
                    else held.Add((tick, tick));
                }
                foreach (var a in w.Aircraft)
                    if (a.Input.FireMissile && _d.Jets[a.Id].DeathTick < 0 && !w.Events.Exists(e => e.Type is SimEventType.MissileLaunched or SimEventType.BombDropped && e.ActorId == a.Id))
                        _d.RefusedShots.Add((tick, a.Id));
            }

            /// <summary>The session records at or before <paramref name="tick"/> not listed yet, each at its own tick.</summary>
            private void SessionUpTo(World w, int tick)
            {
                for (; _nextSession < _session.Count && _session[_nextSession].Tick <= tick; _nextSession++)
                {
                    var r = _session[_nextSession];
                    var jet = w.Get(r.Seat);
                    var (kind, text) = r.Kind switch
                    {
                        SessionEventKind.Drop => (DebriefEventKind.Dropped, r.BotFlies ? $"{r.Name} dropped out, a bot flies seat {r.Seat}"
                                                                                       : $"{r.Name} dropped out, seat {r.Seat} was already down"),
                        SessionEventKind.BotTakeover => (DebriefEventKind.BotTakeover, $"A bot flies seat {r.Seat} until {r.Name}'s first input"),
                        SessionEventKind.Rejoin => (DebriefEventKind.Rejoined, $"{r.Name} is back for seat {r.Seat}"),
                        _ => (DebriefEventKind.FlyingAgain, $"{r.Name} flies seat {r.Seat} again"),
                    };
                    _d.Events.Add(new DebriefEvent
                    {
                        Kind = kind, Tick = r.Tick, EndTick = r.Tick, ActorId = jet != null ? r.Seat : -1,
                        Position = jet?.Position ?? Vector3.Zero, Text = text,
                    });
                }
            }

            /// <summary>After the last tick: close the tracks still open, write the bursts' lines, and hand over the debrief.</summary>
            public Debrief End(World w)
            {
                int tick = w.Ticks;
                _d.Ticks = tick;
                SessionUpTo(w, int.MaxValue); // any left (a playback that stopped early): where the jets are now
                _d.Round = w.Round;
                _d.Winner = w.State == MatchState.Over ? w.Winner : -1;
                if (_d.Frames[_d.Frames.Count - 1].Tick != tick) _d.Frames.Add(DebriefFrame.Of(w));
                foreach (var a in w.Aircraft)
                {
                    var t = _d.Jets[a.Id];
                    if (t.DeathTick < 0 && t.Samples[t.Samples.Count - 1].Tick != tick) t.Samples.Add(Sample(a, tick));
                }
                foreach (var (m, track) in _flying.Values)
                    if (track.Samples[track.Samples.Count - 1].Tick != tick) { track.EndTick = tick; track.Samples.Add(Sample(m, tick)); }

                foreach (var e in _d.Events)
                {
                    if (e.Kind != DebriefEventKind.GunBurst) continue;
                    string who = _d.Jets[e.ActorId].Name;
                    if (_burstHits.TryGetValue(e, out var hits))
                    {
                        int best = -1, most = 0;
                        foreach (var kv in hits) if (kv.Value > most || (kv.Value == most && kv.Key < best)) { best = kv.Key; most = kv.Value; }
                        e.TargetId = best;
                        string hit = e.Hits == 1 ? "hit" : "hits";
                        e.Text = hits.Count == 1 ? $"{who} fired {e.Rounds} rounds, {e.Hits} {hit} on {_d.NameOf(best)}"
                                                 : $"{who} fired {e.Rounds} rounds, {e.Hits} {hit} ({most} on {_d.NameOf(best)}, {e.Hits - most} on others)";
                    }
                    else e.Text = $"{who} fired {e.Rounds} rounds, none hit";
                }
                return _d;
            }

            private static bool Collided(World w, SimEvent e) =>
                e.ActorId < 0 && w.Get(e.TargetId)?.DeathCause is string c && c.StartsWith("collided with", StringComparison.Ordinal);

            /// <summary>A gun hit counts to its shooter's latest burst: the rounds in flight when the next burst starts are credited to it.</summary>
            private void Hit(SimEvent e, int tick)
            {
                if (e.ActorId < 0 || e.ActorId >= _burst.Length) return;
                var b = _burst[e.ActorId];
                if (b == null) // can't happen (a hit needs a round), but never drop one
                {
                    b = new DebriefEvent { Kind = DebriefEventKind.GunBurst, Tick = tick, EndTick = tick, ActorId = e.ActorId, Position = e.Position };
                    _burst[e.ActorId] = b;
                    _d.Events.Add(b);
                }
                b.Hits++;
                if (!_burstHits.TryGetValue(b, out var hits)) _burstHits[b] = hits = new Dictionary<int, int>();
                hits.TryGetValue(e.TargetId, out int n);
                hits[e.TargetId] = n + 1;
            }

            /// <summary>A held flare button is one mark: the first pair starts it, the rest stretch it.</summary>
            private void Flares(SimEvent e, int tick)
            {
                bool ok = e.ActorId >= 0 && e.ActorId < _flareRun.Length;
                var run = ok ? _flareRun[e.ActorId] : null;
                if (run != null && tick - run.EndTick <= FlareGapTicks) { run.EndTick = tick; return; }
                Add(DebriefEventKind.Flares, e, tick);
                if (ok) _flareRun[e.ActorId] = _d.Events[_d.Events.Count - 1];
            }

            private void Add(DebriefEventKind kind, SimEvent e, int tick)
            {
                string text = e.Text;
                if (kind == DebriefEventKind.MissileDefeated)
                    text = $"{(e.ActorId < 0 ? "SAM site" : _d.NameOf(e.ActorId))}'s missile at {_d.NameOf(e.TargetId)}: {text}";
                if (string.IsNullOrEmpty(text))
                {
                    string who = e.ActorId >= 0 && e.ActorId < _d.Jets.Count ? _d.Jets[e.ActorId].Name : "";
                    text = kind == DebriefEventKind.Flares ? $"{who} dropped flares" : kind == DebriefEventKind.FlaresEmpty ? $"{who} is out of flares" : who;
                }
                _d.Events.Add(new DebriefEvent { Kind = kind, Tick = tick, EndTick = tick, ActorId = e.ActorId, TargetId = e.TargetId, Position = e.Position, Text = text });
            }

            private static JetSample Sample(Aircraft a, int tick) => new JetSample
            {
                Tick = tick, Position = a.Position, Rotation = a.Rotation, Speed = a.Speed, G = a.LoadFactor, Energy = a.EnergyHeight,
                StoresMass = a.Body.StoresMass, StoresDrag = a.Body.StoresDrag, Alive = a.Alive,
            };

            private static MissileSample Sample(Missile m, int tick) => new MissileSample { Tick = tick, Position = m.Position, Speed = m.Speed };
        }

        // ------------------------------------------------------------------ looking up

        /// <summary>The picture <paramref name="seconds"/> into the match (clamped to it), interpolated between samples.</summary>
        public DebriefPicture At(float seconds, DebriefPicture into = null) => AtTick(seconds * (double)SimConfig.TickRate, into);

        /// <summary>The picture at a (fractional) tick, clamped to the match.</summary>
        public DebriefPicture AtTick(double tick, DebriefPicture into = null)
        {
            tick = Math.Clamp(tick, 0, Ticks);
            var p = into ?? new DebriefPicture();
            p.Time = (float)(tick / SimConfig.TickRate);
            if (p.Jets == null || p.Jets.Length != Jets.Count) p.Jets = new JetSample[Jets.Count];
            for (int i = 0; i < Jets.Count; i++) p.Jets[i] = JetAt(i, tick);
            p.Missiles.Clear();
            foreach (var m in MissileTracks)
                if (m.LaunchTick <= tick && tick <= m.EndTick) p.Missiles.Add((m, MissileAt(m, tick)));
            return p;
        }

        /// <summary>One jet at a (fractional) tick: between two samples, the position, speed, g and energy lerped and the attitude slerped.</summary>
        public JetSample JetAt(int jet, double tick)
        {
            var s = Jets[jet].Samples;
            int i = Before(s.Count, k => s[k].Tick, tick);
            if (i < 0) return s[0];
            if (i >= s.Count - 1) return s[s.Count - 1];
            var a = s[i];
            var b = s[i + 1];
            if (tick <= a.Tick || !a.Alive) return a; // down: it stays where it fell until it is back
            float f = (float)((tick - a.Tick) / (b.Tick - a.Tick));
            return new JetSample
            {
                Tick = (int)Math.Floor(tick),
                Position = Vector3.Lerp(a.Position, b.Position, f),
                Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, f),
                Speed = a.Speed + (b.Speed - a.Speed) * f,
                G = a.G + (b.G - a.G) * f,
                Energy = a.Energy + (b.Energy - a.Energy) * f,
                StoresMass = f < 1f ? a.StoresMass : b.StoresMass, // stores go in steps (a missile off its rail)
                StoresDrag = f < 1f ? a.StoresDrag : b.StoresDrag,
                Alive = a.Alive, // a jet alive at a sample stays alive until the sample of its death
            };
        }

        /// <summary>Where a missile was at a (fractional) tick inside its flight.</summary>
        public static Vector3 MissileAt(MissileTrack m, double tick)
        {
            var s = m.Samples;
            int i = Before(s.Count, k => s[k].Tick, tick);
            if (i < 0) return s[0].Position;
            if (i >= s.Count - 1) return s[s.Count - 1].Position;
            var a = s[i];
            var b = s[i + 1];
            float f = (float)((tick - a.Tick) / (b.Tick - a.Tick));
            return Vector3.Lerp(a.Position, b.Position, f);
        }

        /// <summary>Index of the last sample at or before <paramref name="tick"/> (-1 if none): samples are in tick order.</summary>
        private static int Before(int count, Func<int, int> tickOf, double tick)
        {
            int lo = 0, hi = count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (tickOf(mid) <= tick) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return found;
        }
    }
}
