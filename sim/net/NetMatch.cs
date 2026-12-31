using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The server's stand-in for a pilot on the far end of a link. Each server tick it flies one input slot, in order: the
    /// input the client made on tick <see cref="AppliedTick"/>, <see cref="Delay"/> ticks after it was made. So every input
    /// is flown once, on one server tick, and a client replaying its unacknowledged inputs one per tick lines up with the
    /// server. A slot whose input was lost is flown on the freshest input that has arrived instead (it stands in). The delay
    /// is the longest trip seen lately: it rises at once to an input that would have missed its slot (one slot is flown
    /// twice), and falls a tick when a couple of seconds of inputs all came early (one slot is skipped). When every input has
    /// started to miss its slot by more than that (the client's clock lost time in a hitch, or the route got slower), the
    /// newest still flies the jet, and after <see cref="Patience"/> ticks the delay moves to where they arrive
    /// (<see cref="OfferLate"/>). It also sets the
    /// jet's <see cref="Aircraft.ViewDelay"/>: how far behind this server tick the pilot saw the other jets when making the
    /// input (the delay plus the client's view lag, at most <see cref="SimConfig.MaxRewind"/>), for lag compensation.
    /// </summary>
    public sealed class RemotePilot : IPilot
    {
        /// <summary>The client tick whose input was flown on the last server tick (-1: none yet).</summary>
        public int AppliedTick { get; private set; } = -1;
        /// <summary>Ticks from an input being made to the server flying it (-1: no input yet).</summary>
        public int Delay { get; private set; } = -1;
        /// <summary>Slots flown on a stand-in because their own input never came.</summary>
        public int StoodIn { get; private set; }
        /// <summary>The client tick of the newest input that has arrived (-1: none yet).</summary>
        public int FreshestTick => _have ? _freshest.Tick : -1;
        /// <summary>The server tick about to be flown. The server sets it before it offers inputs and ticks.</summary>
        public int Now;

        private const int Window = 120; // arrivals per look at whether the delay can come down
        private const int Patience = 15; // ticks of nothing but late inputs before the delay moves to them
        private readonly Dictionary<int, InputMessage> _queue = new Dictionary<int, InputMessage>();
        private readonly List<int> _old = new List<int>();
        private InputMessage _freshest;
        private bool _have;
        private int _shotsFired, _windowMax, _windowCount;
        private int _lateSince = -1, _lateMax; // the server tick the late inputs began on (-1: the last one was in time), their longest trip

        /// <summary>Hands the pilot an input that just arrived.</summary>
        public void Offer(InputMessage m)
        {
            int trip = Now - m.Tick;
            _lateSince = -1;
            if (Delay < 0 || trip > Delay) Delay = trip;
            _windowMax = Math.Max(_windowMax, trip);
            if (++_windowCount >= Window)
            {
                if (_windowMax < Delay) Delay--;
                _windowMax = _windowCount = 0;
            }
            if (!_have || m.Tick > _freshest.Tick) { _freshest = m; _have = true; }
            _queue[m.Tick] = m;
        }

        /// <summary>
        /// The newest of this tick's inputs that missed their slots, when none came in time. One that a newer input has
        /// overtaken is of no use. Otherwise it is the pilot's stick as of now, so it stands in from here on; and if that is
        /// all that comes for <see cref="Patience"/> ticks, the slots are in the wrong place and move back to them.
        /// </summary>
        public void OfferLate(InputMessage m)
        {
            if (_have && m.Tick <= _freshest.Tick) return;
            _freshest = m;
            _have = true;
            if (_lateSince < 0) { _lateSince = Now; _lateMax = 0; }
            _lateMax = Math.Max(_lateMax, Now - m.Tick);
            if (Now - _lateSince < Patience) return;
            Delay = _lateMax;
            _lateSince = -1;
            _windowMax = _windowCount = 0;
        }

        /// <summary>
        /// A fresh jet: the stick, trigger and shots from before the old one went down are not for it. It flies straight on until the
        /// first input its pilot makes in it arrives.
        /// </summary>
        public void Respawned(Aircraft self, Aircraft who)
        {
            if (who != self) return;
            if (_have) _shotsFired = Math.Max(_shotsFired, _freshest.MissileShots);
            _have = false;
            _queue.Clear();
            _lateSince = -1;
            _windowMax = _windowCount = 0;
        }

        public void Think(World w, Aircraft self, float dt, ref ControlInput input)
        {
            if (!_have) { input = new ControlInput(); self.ViewDelay = 0f; self.PilotView = PilotView.None; return; }
            int slot = Now - Delay;
            if (!_queue.TryGetValue(slot, out var m))
            {
                m = _freshest;
                if (slot > AppliedTick && m.Tick < slot) StoodIn++;
            }
            _old.Clear();
            foreach (int t in _queue.Keys) if (t <= slot) _old.Add(t);
            foreach (int t in _old) _queue.Remove(t);
            input = m.Input;
            // A stand-in's view lag is a good guess for the lost input's: the client renders a steady distance behind its ticks.
            self.ViewDelay = SimMath.Clamp((Delay + m.ViewLag) * SimConfig.Dt, 0f, SimConfig.MaxRewind);
            self.PilotView = m.View;
            // The shot count is cumulative, so a stand-in or a lost message cannot swallow a shot.
            input.FireMissile = m.MissileShots > _shotsFired;
            if (input.FireMissile) _shotsFired = m.MissileShots;
            AppliedTick = slot;
        }
    }

    /// <summary>
    /// A client: its own <see cref="World"/>, never stepped as a whole, with a pilot (a bot here) flying one jet from what that
    /// world shows. The newest snapshot sets the match, missiles, gun rounds, radar and every jet's status. With
    /// <see cref="Predict"/> on (step 2), the client's own jet is predicted: it flies each input the moment it is made, and on
    /// each snapshot it is reset to the server's state and the inputs the server has not yet applied are flown again. The
    /// other jets are interpolated between snapshots, <see cref="SimConfig.InterpolationDelay"/> behind the client's estimate
    /// of the server's clock. With it off (step 1), every jet is shown as the newest snapshot had it: one trip late.
    /// </summary>
    public sealed class NetClient
    {
        public readonly World View;
        public readonly int AircraftId;
        public readonly IPilot Pilot;
        public readonly INetLink Down, Up;
        public readonly bool Predict;
        /// <summary>The game's, for the final kill replay: given every snapshot and flare pair as it arrives (null: nobody wants them).</summary>
        public KillTape Tape;
        public int SnapshotTick { get; private set; } = -1;
        public int Snapshots { get; private set; }
        public int StaleSnapshots { get; private set; }
        /// <summary>Server time, s on the tick clock, the other jets are shown at (-1 until a snapshot arrives).</summary>
        public float RenderTime { get; private set; } = -1f;
        /// <summary>Seconds from sending an input to seeing a snapshot that includes it.</summary>
        public readonly List<float> RoundTrips = new List<float>();
        /// <summary>Metres the own jet moved when a snapshot corrected the prediction, one sample per snapshot applied.</summary>
        public readonly List<float> Corrections = new List<float>();

        private const int KeepInputs = 120; // ticks of own inputs kept though acknowledged: the server's slots can move back
        private int _shots, _ack = -1;
        private bool _synced, _haveOffset;
        private float _offset; // s from the server's clock to ours: the shortest trip a snapshot has taken lately
        private readonly List<byte[]> _inbox = new List<byte[]>();
        private readonly List<(int Tick, ControlInput Input)> _pending = new List<(int, ControlInput)>();
        private readonly List<Snapshot> _history = new List<Snapshot>(); // received snapshots, oldest first
        private bool[] _wasUp = new bool[0]; // each jet's, before the newest snapshot
        private (Vector3 Position, Quaternion Rotation)[] _prev = new (Vector3, Quaternion)[0]; // each jet's pose a tick ago

        /// <summary>
        /// A gun round the server fired, flown here: its state at the end of server tick <see cref="Tick"/>, stepped one tick at
        /// a time toward the clock its shooter is drawn on. It stops at <see cref="End"/>, the tick the server says it hit.
        /// </summary>
        private sealed class Round { public Bullet B; public int Tick, Born, End = int.MaxValue; public bool Own, Shown, Dead; }
        private readonly Dictionary<long, Round> _rounds = new Dictionary<long, Round>();
        private readonly List<long> _gone = new List<long>();
        private int _newestRounds = int.MinValue;
        private readonly List<Snapshot> _recent = new List<Snapshot>(); // the last few received, oldest first, to find a shooter's pose

        /// <summary>
        /// A flare pair the server released, flown here for show: its flares as they were at the end of server tick
        /// <see cref="Tick"/>, then stepped one tick at a time toward the clock the dropping jet is drawn on. Its event (the
        /// sound) waits until the pair is drawn.
        /// </summary>
        private sealed class FlarePair { public int Tick; public bool Own, Shown; public Flare[] Flares; public SimEvent Event; }
        private readonly List<FlarePair> _flarePairs = new List<FlarePair>();

        private void KeepRecent(Snapshot s)
        {
            int i = _recent.Count;
            while (i > 0 && _recent[i - 1].Tick > s.Tick) i--;
            if (i > 0 && _recent[i - 1].Tick == s.Tick) return;
            _recent.Insert(i, s);
            if (_recent.Count > 8) _recent.RemoveAt(0);
        }

        public NetClient(World view, int aircraftId, IPilot pilot, INetLink down, INetLink up, bool predict = true)
        {
            View = view;
            AircraftId = aircraftId;
            Pilot = pilot;
            Down = down;
            Up = up;
            Predict = predict;
            // The match as it starts is the same on both ends (same set-up, same seed): the shooter's pose for the first rounds.
            _recent.Add(Snapshot.Capture(view, view.Ticks));
        }

        /// <summary>
        /// Takes in what has arrived by <paramref name="now"/>, then flies one tick and sends the input. Last, the flare pairs
        /// handed over (<see cref="AddFlares"/>) are flown to the clock their jet is drawn on.
        /// </summary>
        public void Step(float now, int tick, float dt)
        {
            Advance(now, tick, dt);
            FlyFlares(tick, dt);
        }

        /// <summary>
        /// Hands the client a flare pair the server released on <paramref name="tick"/> (a <see cref="SimEventType.Flares"/>
        /// event, with copies of its flares as they were at the end of that tick: <see cref="ReleasedFlares"/>). From then on
        /// <see cref="Step"/> flies it and draws it in <see cref="View"/>'s Flares, and puts the event in View's Events once,
        /// on the tick the pair is first drawn. Never before the client has a snapshot at or after that tick, as a reliable
        /// channel would deliver the event. A client nobody hands a pair to draws no flares.
        /// </summary>
        public void AddFlares(int tick, Flare[] flares, SimEvent e)
        {
            Tape?.AddFlares(tick, flares);
            _flarePairs.Add(new FlarePair { Tick = tick, Flares = flares ?? new Flare[0], Event = e, Own = e.ActorId == AircraftId });
        }

        /// <summary>
        /// Copies of the flares <paramref name="ownerId"/> released on the server's tick just flown (a pair, or fewer if one is
        /// already in the ground): what a <see cref="SimEventType.Flares"/> event carries to a client. Call it on the tick the
        /// event is raised.
        /// </summary>
        public static Flare[] ReleasedFlares(World server, int ownerId)
        {
            var found = new List<Flare>(2);
            float fresh = SimConfig.Dt * 1.5f; // released in this tick's weapons step, then flown once
            foreach (var f in server.Flares)
                if (f.OwnerId == ownerId && f.Age < fresh)
                    found.Add(new Flare { Id = f.Id, OwnerId = f.OwnerId, Position = f.Position, PrevPosition = f.Position, Velocity = f.Velocity, Age = f.Age });
            return found.ToArray();
        }

        private void Advance(float now, int tick, float dt)
        {
            _inbox.Clear();
            Down.Receive(now, _inbox);
            Snapshot newest = null;
            foreach (var data in _inbox)
            {
                var s = Snapshot.FromBytes(data);
                if (s == null) continue; // broken
                Tape?.Add(s);
                if (Predict) Remember(s);
                KeepRecent(s);
                TakeRounds(s);
                if (s.Tick <= SnapshotTick || (newest != null && s.Tick <= newest.Tick)) { StaleSnapshots++; continue; }
                newest = s;
            }
            var me = View.Get(AircraftId);
            if (_prev.Length != View.Aircraft.Count) { _prev = new (Vector3, Quaternion)[View.Aircraft.Count]; _wasUp = new bool[_prev.Length]; }
            for (int i = 0; i < _prev.Length; i++) { _prev[i] = (View.Aircraft[i].Position, View.Aircraft[i].Rotation); _wasUp[i] = View.Aircraft[i].Alive; }
            if (newest != null)
            {
                Vector3 predicted = me?.Position ?? Vector3.Zero;
                newest.ApplyTo(View);
                // Joined in the middle (a rejoin): when a jet went down before that isn't known, so at the latest it is back this much later.
                if (Snapshots == 0) foreach (var a in View.Aircraft) if (!a.Alive) a.RespawnAt = View.BackAt(newest.Tick * dt);
                for (int i = 0; i < _prev.Length; i++)
                {
                    var a = View.Aircraft[i];
                    if (_wasUp[i] || !a.Alive) continue;
                    // Back in a fresh jet (a free-for-all).
                    a.DeathCause = null;
                    a.RespawnAt = 0f;
                    foreach (var b in View.Aircraft) b.Pilot?.Respawned(b, a);
                    if (a != me) continue;
                    _pending.Clear(); // made in the old jet
                    _synced = false;
                }
                SnapshotTick = newest.Tick;
                Snapshots++;
                foreach (var a in newest.Aircraft)
                    if (a.Id == AircraftId && a.AckInputTick >= 0)
                    {
                        if (a.AckInputTick > _ack) RoundTrips.Add(now - a.AckInputTick * dt);
                        _ack = a.AckInputTick; // goes back when the server moves its slots to inputs that come later
                    }
                // The shortest trip lately: it falls at once to a faster snapshot and creeps up after slower ones, so jitter
                // moves the clock little and a link that slows down is followed.
                float lag = now - newest.Tick * dt;
                if (!_haveOffset || lag < _offset) _offset = lag;
                else _offset += (lag - _offset) * 0.02f;
                _haveOffset = true;
                if (Predict && me != null && me.Alive && _ack >= 0) Reconcile(me, predicted, tick, dt); // until an input is in, fly free
            }
            else if (Predict && View.State == MatchState.Running) View.Time += dt; // over: the clock is part of the result

            if (Predict && _haveOffset) Interpolate(now, dt);
            FlyRounds(tick, dt);

            if (me == null || !me.Alive || View.State != MatchState.Running) return;
            var input = me.Input;
            input.FireMissile = false;
            BotHands.Think(View, me, Pilot, dt, ref input);
            me.Input = input;
            if (input.FireMissile) _shots++;
            // How far behind this tick the other jets are shown: interpolated at the render time, or as the newest snapshot.
            float viewLag = Predict ? (RenderTime >= 0f ? tick - RenderTime / dt : 0f) : (SnapshotTick >= 0 ? tick - SnapshotTick : 0f);
            Up.Send(new InputMessage { Tick = tick, AircraftId = AircraftId, Input = input, MissileShots = _shots, ViewLag = viewLag, View = me.PilotView }.ToBytes(), now);
            if (!Predict) return;
            me.Fly(dt);
            me.Clearance = me.Position.Y - View.Surface(me.Position);
            _pending.Add((tick, input));
        }

        /// <summary>
        /// The snapshot has just put the own jet where the server had it after input <see cref="_ack"/>: fly the inputs made
        /// since then again, and note how far that moved it from where it was predicted to be.
        /// </summary>
        private void Reconcile(Aircraft me, Vector3 predicted, int tick, float dt)
        {
            _pending.RemoveAll(p => p.Tick <= _ack && p.Tick <= tick - KeepInputs);
            var held = me.Input;
            foreach (var (made, input) in _pending)
            {
                if (made <= _ack) continue;
                me.Input = input;
                me.Fly(dt);
            }
            me.Input = held;
            me.Clearance = me.Position.Y - View.Surface(me.Position);
            if (_synced) Corrections.Add(Vector3.Distance(predicted, me.Position)); // the first snapshot only syncs
            _synced = true;
        }

        private static long Key(int owner, int serial) => (long)owner << 32 | (uint)serial;

        /// <summary>
        /// The rounds a snapshot brings (each comes in a couple of snapshots: the first one in counts), made from the shooter's
        /// pose at the start of the tick it fired on, as the server made them, and the hits.
        /// </summary>
        private void TakeRounds(Snapshot s)
        {
            foreach (var r in s.Rounds)
            {
                long k = Key(r.OwnerId, r.Serial);
                if (_rounds.ContainsKey(k)) continue;
                if (!PoseAt(r.OwnerId, r.Tick - 1, out var p)) continue;
                var b = World.NewRound(p.Position, p.Velocity, p.Rotation, r.Late, r.SpreadX, r.SpreadY);
                b.OwnerId = r.OwnerId;
                b.Serial = r.Serial;
                b.Tick = r.Tick;
                b.Team = View.Get(r.OwnerId)?.Team ?? 0;
                // As made it stands at the start of its tick; that tick's step is its first.
                _rounds[k] = new Round { B = b, Tick = r.Tick - 1, Born = r.Tick, Own = r.OwnerId == AircraftId };
            }
            foreach (var (owner, serial, tick) in s.Spent)
                if (_rounds.TryGetValue(Key(owner, serial), out var r) && tick < r.End) r.End = tick;
            _newestRounds = Math.Max(_newestRounds, s.Tick);
        }

        /// <summary>
        /// A jet as the server had it at the end of <paramref name="tick"/>: between the two received snapshots around it (as
        /// the others are drawn), else carried from the nearest one at its velocity and acceleration (its attitude held).
        /// </summary>
        private bool PoseAt(int id, int tick, out AircraftState state)
        {
            Snapshot before = null, after = null;
            foreach (var h in _recent)
            {
                if (h.Tick <= tick && (before == null || h.Tick > before.Tick)) before = h;
                if (h.Tick >= tick && (after == null || h.Tick < after.Tick)) after = h;
            }
            const float dt = SimConfig.Dt;
            if (before != null && after != null && Find(before, id, out var a) && Find(after, id, out var b))
            {
                state = after.Tick == before.Tick ? a : Between(a, b, (after.Tick - before.Tick) * dt, (tick - before.Tick) * dt);
                return true;
            }
            var near = after ?? before;
            if (near != null && Find(near, id, out var n))
            {
                state = Ahead(n, (tick - near.Tick) * dt);
                return true;
            }
            state = default;
            return false;
        }

        /// <summary>
        /// The server ticks a jet is drawn at: <paramref name="others"/>, every other jet's, the render time (it is drawn
        /// <see cref="SimConfig.InterpolationDelay"/> behind); <paramref name="own"/>, ours, the server tick our predicted jet
        /// stands for (this tick plus the server's input delay) while it flies and the server is applying our stick, otherwise
        /// as the others. Without prediction, both at the newest snapshot.
        /// </summary>
        private void Clocks(int tick, float dt, out int others, out int own)
        {
            others = Predict ? (RenderTime >= 0f ? (int)MathF.Floor(RenderTime / dt + 1e-3f) : int.MinValue) : SnapshotTick;
            var me = View.Get(AircraftId);
            own = Predict && me != null && me.Alive && _ack >= 0 ? tick + SnapshotTick - _ack : others;
        }

        /// <summary>
        /// Flies each round on the clock its shooter is drawn on (<see cref="Clocks"/>), so ours leave our jet where it is
        /// drawn. The same ballistic step as the server's puts each where the server has it at that tick. For show only: the
        /// server decides every hit, and says which rounds stopped where.
        /// </summary>
        private void FlyRounds(int tick, float dt)
        {
            View.Bullets.Clear();
            Clocks(tick, dt, out int others, out int own);
            _gone.Clear();
            foreach (var kv in _rounds)
            {
                var r = kv.Value;
                if (r.Dead)
                {
                    // Kept a while so a repeat in a later snapshot isn't taken for a new round.
                    if (_newestRounds - r.Born > (NetConfig.RoundRepeat + 2) * SimConfig.SnapshotInterval) _gone.Add(kv.Key);
                    continue;
                }
                int clock = r.Own ? own : others;
                if (!r.Shown)
                {
                    if (clock < r.Tick) continue;
                    r.Shown = true;
                }
                r.B.PrevPosition = r.B.Position; // held still if the clock did not move
                while (r.Tick < clock)
                {
                    if (r.Tick + 1 >= r.End) { r.Dead = true; break; }
                    World.StepRound(ref r.B, dt);
                    r.Tick++;
                    if (View.RoundGone(r.B)) { r.Dead = true; break; }
                }
                if (!r.Dead) View.Bullets.Add(r.B);
            }
            foreach (long k in _gone) _rounds.Remove(k);
        }

        /// <summary>
        /// Flies each pair handed over on the clock its jet is drawn on (<see cref="Clocks"/>), as the rounds are, so the
        /// flares leave the jet where it is drawn. A flare's flight is ballistic and its burn-out a timer, so stepping the same
        /// numbers here puts it where the server has it at that tick. For show only: the server decides what every missile
        /// chases.
        /// </summary>
        private void FlyFlares(int tick, float dt)
        {
            if (_flarePairs.Count == 0) return;
            Clocks(tick, dt, out int others, out int own);
            for (int i = _flarePairs.Count - 1; i >= 0; i--)
            {
                var p = _flarePairs[i];
                int clock = p.Own ? own : others;
                if (!p.Shown)
                {
                    if (clock < p.Tick || SnapshotTick < p.Tick) continue;
                    p.Shown = true;
                    View.Flares.AddRange(p.Flares);
                    View.Events.Add(p.Event);
                }
                bool alive = false;
                foreach (var f in p.Flares)
                {
                    if (!View.Flares.Contains(f)) continue;
                    f.PrevPosition = f.Position; // held still if the clock did not move
                    for (int t = p.Tick; t < clock && !View.FlareGone(f); t++) World.StepFlare(f, dt);
                    if (View.FlareGone(f)) View.Flares.Remove(f);
                    else alive = true;
                }
                if (clock > p.Tick) p.Tick = clock;
                if (!alive) _flarePairs.RemoveAt(i);
            }
        }

        private void Remember(Snapshot s)
        {
            int i = _history.Count;
            while (i > 0 && _history[i - 1].Tick > s.Tick) i--;
            if (i > 0 && _history[i - 1].Tick == s.Tick) return;
            _history.Insert(i, s);
        }

        /// <summary>Puts every other jet where the snapshots on either side of the render time say it was.</summary>
        private void Interpolate(float now, float dt)
        {
            RenderTime = now - _offset - SimConfig.InterpolationDelay;
            // Keep one snapshot at or before the render time, and everything after it.
            int keep = 0;
            while (keep + 1 < _history.Count && _history[keep + 1].Tick * dt <= RenderTime) keep++;
            if (keep > 0) _history.RemoveRange(0, keep);
            if (_history.Count == 0) return;

            Snapshot a = _history[0], b = _history.Count > 1 ? _history[1] : null;
            for (int i = 0; i < View.Aircraft.Count; i++)
            {
                var jet = View.Aircraft[i];
                if (jet.Id == AircraftId) continue;
                if (!Find(a, jet.Id, out var sa)) continue;
                float ta = a.Tick * dt;
                if (jet.Alive && !sa.Alive)
                {
                    // Back in a fresh jet in a snapshot newer than the time shown: from there, not from where the old one went down.
                    int up = _history.FindIndex(h => Find(h, jet.Id, out var s) && s.Alive);
                    if (up < 0) continue;
                    Find(_history[up], jet.Id, out var fresh);
                    Ahead(fresh, RenderTime - _history[up].Tick * dt).ApplyPose(jet, View);
                    (jet.PrevPosition, jet.PrevRotation) = _wasUp[i] ? _prev[i] : (jet.Position, jet.Rotation);
                    continue;
                }
                if (b != null && RenderTime > ta && Find(b, jet.Id, out var sb))
                    Between(sa, sb, b.Tick * dt - ta, RenderTime - ta).ApplyPose(jet, View);
                else
                    Ahead(sa, SimMath.Clamp(RenderTime - ta, -SimConfig.MaxExtrapolation, SimConfig.MaxExtrapolation)).ApplyPose(jet, View);
                (jet.PrevPosition, jet.PrevRotation) = _prev[i];
            }
            Sensors.Update(View);
        }

        private static bool Find(Snapshot s, int id, out AircraftState state)
        {
            foreach (var a in s.Aircraft) if (a.Id == id) { state = a; return true; }
            state = default;
            return false;
        }

        /// <summary>
        /// The state <paramref name="t"/> s after <paramref name="a"/>, of a span <paramref name="span"/> s long to
        /// <paramref name="b"/>. Position follows a cubic through both ends with both velocities, which keeps a hard turn round
        /// where a straight line would cut the corner.
        /// </summary>
        public static AircraftState Between(AircraftState a, AircraftState b, float span, float t)
        {
            if (!a.Alive && b.Alive) return Ahead(b, t - span); // back in a fresh jet: nowhere near where the old one went down
            float u = SimMath.Clamp01(t / span), u2 = u * u, u3 = u2 * u;
            var s = a;
            s.Position = (2f * u3 - 3f * u2 + 1f) * a.Position + (u3 - 2f * u2 + u) * span * a.Velocity
                       + (-2f * u3 + 3f * u2) * b.Position + (u3 - u2) * span * b.Velocity;
            s.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, u);
            s.Acceleration = Vector3.Lerp(a.Acceleration, b.Acceleration, u);
            s.Rates = Vector3.Lerp(a.Rates, b.Rates, u);
            // The attitude the same way, with both turn rates: a constant turn between them (Slerp) misses a roll or pull that is
            // just starting or stopping, and a round flies off along that error.
            var turn = Quaternion.Concatenate(b.Rotation, Quaternion.Conjugate(a.Rotation)); // from a to b in a's own axes
            if (turn.W < 0f) turn = -turn;
            var axis = new Vector3(turn.X, turn.Y, turn.Z);
            float sin = axis.Length();
            Vector3 mean = sin > 1e-6f ? axis * (2f * MathF.Atan2(sin, turn.W) / (sin * span)) : Vector3.Zero;
            Vector3 off = ((u3 - 2f * u2 + u) * (a.Rates - mean) + (u3 - u2) * (b.Rates - mean)) * span;
            float angle = off.Length();
            s.Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, u);
            if (angle > 1e-6f) s.Rotation = SimMath.RotateLocal(s.Rotation, Quaternion.CreateFromAxisAngle(off / angle, angle));
            return s;
        }

        /// <summary>Dead reckoning: <paramref name="t"/> s on from <paramref name="a"/> at its velocity and acceleration.</summary>
        public static AircraftState Ahead(AircraftState a, float t)
        {
            var s = a;
            s.Position = a.Position + a.Velocity * t + a.Acceleration * (0.5f * t * t);
            s.Velocity = a.Velocity + a.Acceleration * t;
            return s;
        }
    }

    /// <summary>
    /// The server's record of where each jet was over the last <see cref="Length"/> ticks, taken after every tick. The
    /// current tick, mid-step, is read from the jets themselves. For lag compensation (<see cref="World.History"/>) and for
    /// measuring the clients' picture against the truth.
    /// </summary>
    public sealed class PoseHistory : IPoseHistory
    {
        public const int Length = 128; // about 2 s, well past SimConfig.MaxRewind
        private readonly World _w;
        private readonly Vector3[,] _pos;
        private readonly Quaternion[,] _rot;
        private readonly Dictionary<int, int> _index = new Dictionary<int, int>();
        private int _last = -1; // newest tick recorded

        public PoseHistory(World w)
        {
            _w = w;
            _pos = new Vector3[Length, w.Aircraft.Count];
            _rot = new Quaternion[Length, w.Aircraft.Count];
            for (int i = 0; i < w.Aircraft.Count; i++) _index[w.Aircraft[i].Id] = i;
            Record();
        }

        /// <summary>Notes where every jet is and how it is turned now. Call after each tick.</summary>
        public void Record()
        {
            _last = _w.Ticks;
            for (int i = 0; i < _w.Aircraft.Count; i++)
            {
                _pos[_last % Length, i] = _w.Aircraft[i].Position;
                _rot[_last % Length, i] = _w.Aircraft[i].Rotation;
            }
        }

        public bool PositionAt(Aircraft a, float tick, out Vector3 position) => PoseAt(a, tick, out position, out _);

        public bool PoseAt(Aircraft a, float tick, out Vector3 position, out Quaternion rotation)
        {
            position = a.Position;
            rotation = a.Rotation;
            if (!_index.TryGetValue(a.Id, out int i)) return false;
            if (tick >= _w.Ticks) return true; // now (or later: the jet as it is)
            int t0 = (int)MathF.Floor(tick);
            if (!At(a, i, t0, out var p0, out var q0) || !At(a, i, t0 + 1, out var p1, out var q1)) return false;
            position = Vector3.Lerp(p0, p1, tick - t0);
            rotation = Quaternion.Slerp(q0, q1, tick - t0);
            return true;
        }

        private bool At(Aircraft a, int i, int tick, out Vector3 p, out Quaternion q)
        {
            p = a.Position;
            q = a.Rotation;
            if (tick == _w.Ticks) return true;
            if (tick > _last || tick <= _last - Length || tick < 0) return false;
            p = _pos[tick % Length, i];
            q = _rot[tick % Length, i];
            return true;
        }
    }

    /// <summary>
    /// A whole match played through simulated links: an authoritative server <see cref="World"/> and one client per jet, each
    /// with a bot flying from its own copy of the world. Measures how far each client's picture is from the truth, how much
    /// prediction has to correct, and how long inputs take to arrive. Engine-free, so it runs headless (tools/NetTest).
    /// </summary>
    public sealed class NetMatch
    {
        public readonly World Server;
        public readonly List<NetClient> Clients = new List<NetClient>();
        public readonly Dictionary<int, RemotePilot> Remote = new Dictionary<int, RemotePilot>();
        public int Tick { get; private set; }

        /// <summary>Seconds from a client making an input to the server flying it, one sample per input used.</summary>
        public readonly List<float> InputDelays = new List<float>();
        /// <summary>Each client's other jets vs the server's truth now, metres, one sample per client, jet and tick.</summary>
        public readonly List<float> PositionError = new List<float>();
        /// <summary>
        /// With prediction: each client's other jets vs where the server had them at the client's render time, metres, one
        /// sample per client, jet and tick. What interpolation itself gets wrong, apart from showing the past.
        /// </summary>
        public readonly List<float> InterpolationError = new List<float>();
        public int GunHits, GunKills, MissileKills, Crashes;
        /// <summary>Where the server's jets were; with lag compensation on, gun rounds are hit-tested against it.</summary>
        public readonly PoseHistory History;
        public readonly List<string> CrashCauses = new List<string>();
        /// <summary>The size of every snapshot sent, bytes.</summary>
        public readonly List<int> SnapshotBytes = new List<int>();

        private readonly Dictionary<int, int> _acks = new Dictionary<int, int>(), _before = new Dictionary<int, int>();
        private readonly List<byte[]> _inbox = new List<byte[]>();

        /// <param name="predict">Step 2's client prediction and interpolation; false shows the newest snapshot as it is (step 1).</param>
        /// <param name="lagCompensation">Step 3: hit-test each gun round against the other jets as its shooter saw them.</param>
        public NetMatch(int teamSize, int seed, float latency, float jitter, float loss, Flight.Terrain terrain = null,
            bool predict = true, bool lagCompensation = true)
        {
            var types = new AircraftType[teamSize];
            Server = World.CreateMatch(types, types, seed, terrain);
            History = new PoseHistory(Server);
            if (lagCompensation) Server.History = History;
            for (int i = 0; i < Server.Aircraft.Count; i++)
            {
                var a = Server.Aircraft[i];
                var pilot = new RemotePilot();
                a.Pilot = pilot;
                Remote[a.Id] = pilot;
                var view = World.CreateMatch(types, types, seed, terrain); // same seed: same ids and spawn points
                int linkSeed = seed * 131 + a.Id * 2;
                Clients.Add(new NetClient(view, a.Id, new BotBrain(seed * 31 + a.Id),
                    new SimulatedLink(latency, jitter, loss, linkSeed), new SimulatedLink(latency, jitter, loss, linkSeed + 1), predict));
            }
        }

        public bool Running => Server.State == MatchState.Running;

        /// <summary>Corrections of every client's own jet, metres.</summary>
        public IEnumerable<float> Corrections
        {
            get { foreach (var c in Clients) foreach (var x in c.Corrections) yield return x; }
        }

        public void Step()
        {
            const float dt = SimConfig.Dt;
            // The network runs on the tick count (World.Time is derived from it), so every delay here is in whole ticks.
            int start = Tick;
            float now = start * dt;

            // 1. Inputs that have arrived go to the server's remote pilots, then the server ticks.
            foreach (var kv in Remote) kv.Value.Now = start;
            foreach (var c in Clients)
            {
                _inbox.Clear();
                c.Up.Receive(now, _inbox);
                foreach (var data in _inbox)
                {
                    var m = InputMessage.FromBytes(data);
                    if (Remote.TryGetValue(m.AircraftId, out var p)) p.Offer(m);
                }
            }
            foreach (var kv in Remote) _before[kv.Key] = kv.Value.AppliedTick;
            Server.Tick(dt);
            Tick++;
            History.Record();
            foreach (var kv in Remote)
                if (kv.Value.AppliedTick > _before[kv.Key]) InputDelays.Add((start - kv.Value.AppliedTick) * dt); // flies the step from `start`
            foreach (var e in Server.Events)
                if (e.Type == SimEventType.GunHit) GunHits++;
                else if (e.Type == SimEventType.Kill)
                {
                    if (e.ActorId < 0) { Crashes++; CrashCauses.Add($"{e.Text} at {Tick * dt:0} s"); }
                    else if (e.Text != null && e.Text.EndsWith("guns")) GunKills++;
                    else MissileKills++;
                }
            Server.Events.Clear();
            now = Tick * dt;

            // 2. Snapshots out, every few ticks and on the last one.
            if (Tick % SimConfig.SnapshotInterval == 0 || !Running)
            {
                foreach (var kv in Remote) _acks[kv.Key] = kv.Value.AppliedTick;
                var snapshot = Snapshot.Capture(Server, Tick, _acks);
                foreach (var c in Clients)
                {
                    // Each client's own: its jet in full, the others packed, its team's radar (Snapshot.Write).
                    byte[] data = snapshot.ToBytes(c.AircraftId, Server.Get(c.AircraftId).Team);
                    SnapshotBytes.Add(data.Length);
                    c.Down.Send(data, now);
                }
            }

            // 3. Clients take in what has arrived, fly, and send input. Then measure their picture against the truth.
            foreach (var c in Clients)
            {
                c.Step(now, Tick, dt);
                if (c.SnapshotTick < 0) continue;
                for (int i = 0; i < Server.Aircraft.Count; i++)
                {
                    var truth = Server.Aircraft[i];
                    if (!truth.Alive || truth.Id == c.AircraftId) continue;
                    var seen = c.View.Get(truth.Id);
                    PositionError.Add(Vector3.Distance(seen.Position, truth.Position));
                    if (c.Predict && c.RenderTime >= 0f && History.PositionAt(truth, c.RenderTime / SimConfig.Dt, out var then))
                        InterpolationError.Add(Vector3.Distance(seen.Position, then));
                }
            }
        }

        public void Run()
        {
            while (Running) Step();
        }
    }
}
