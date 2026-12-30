using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Harness;

/// <summary>
/// A stand-in for a person at the stick, to measure the bot levels against. It is not a model fitted to anyone: it chases the lead,
/// everything it does (stick, throttle and buttons) reaches the jet <see cref="Delay"/> late, its hand wanders and smooths, it looks
/// round late for missiles, and it plans nothing. It knows what a player's screen shows: the team's contacts, the lead, the lock.
/// The ground is the autopilot's job, as for the bots, so it crashes less than a person would.
/// </summary>
sealed class Chase : IPilot
{
    public float Delay = 0.2f;        // s from seeing to the stick moving
    public float Hand = 0.08f;        // s the stick takes to follow the hand
    public float Shake = 0.06f;       // share of full stick its hand wanders by
    public float Wander = 1f;         // deg its aim wanders
    public float MaxG = 9f, Cone = 4f, Range = 900f; // g; deg off the lead and m at which it fires
    public float Ponder = 0.8f;        // s from a good tone to the shot, half to one and a half times
    public float Sees = 0.7f, Misses = 0.1f; // s to see a missile (half to one and a half times), and the chance it never does
    public float FlareAt = 3f, BreakAt = 5f; // s before impact
    public float Ahead = 0.7f;        // s it leads the motion of the aim point by: a pilot pulls to where it will be
    public float Clear = 200f;        // m over the ground it wants
    public float Roll = 1.5f, Turn = 1.6f; // 1/s: how fast it rolls and pulls for an error it sees; much more and a loop this late swings
    public bool Burns = true;         // uses the burner in the fight

    public static Chase Player() => new Chase();
    /// <summary>A new player: slower, shakier, softer on the stick, sprays from too far, and forgets the flares.</summary>
    public static Chase NewPlayer() => new Chase { Delay = 0.3f, Hand = 0.12f, Shake = 0.1f, Wander = 3f, MaxG = 6f, Cone = 6f, Range = 1100f, Ponder = 2f, Sees = 1.2f, Misses = 0.35f, FlareAt = 2f, BreakAt = 3f, Ahead = 0.3f, Clear = 600f, Burns = false };

    private SimRandom _rng;
    private readonly Queue<ControlInput> _late = new Queue<ControlInput>();
    private readonly BotNumbers _numbers = new BotNumbers();
    private float _pitch, _roll, _shakeP, _shakeR, _yawOff, _pitchOff, _nextWander, _fireAt, _seenAt;
    private Vector3 _lastAim;
    private int _missile = -1;
    private bool _missed;

    private void Decide(World w, Aircraft me, ref ControlInput input)
    {
        Aircraft foe = null;
        float d = float.MaxValue;
        foreach (int id in me.KnownContacts)
        {
            var o = w.Get(id);
            if (o == null || !o.Alive) continue;
            float far = Vector3.Distance(o.Position, me.Position);
            if (far < d) { d = far; foe = o; }
        }
        if (w.Time >= _nextWander)
        {
            _nextWander = w.Time + _rng.Range(0.4f, 1.2f);
            _yawOff = _rng.Range(-Wander, Wander) * SimMath.Deg2Rad;
            _pitchOff = _rng.Range(-Wander, Wander) * SimMath.Deg2Rad;
        }
        float best = me.BestTurnSpeed, maxG = MaxG, speed = SimConfig.CruiseSpeed;
        bool burner = false;
        Vector3 want;
        if (foe == null || d > 9000f)
        {
            Vector3 goal = foe?.Position ?? Vector3.Zero;
            float near = float.MaxValue;
            if (foe == null) foreach (var blip in w.Sweep[me.Team].Values) { float far = SimMath.Flat(blip.Position - me.Position).Length(); if (far < near) { near = far; goal = blip.Position; } }
            want = Autopilot.HoldHeight(w, me, SimMath.SafeNormalize(SimMath.Flat(goal - me.Position), me.Forward), 2500f);
            maxG = Math.Min(maxG, 4f);
        }
        else
        {
            input.Designated = foe.Id + 1;
            Vector3 to = foe.Position - me.Position, lead = Gunnery.Aim(me, foe, out _);
            want = d < 1600f ? lead : SimMath.SafeNormalize(to, me.Forward);
            float swing = SimMath.Angle(_lastAim, want);
            Vector3 aim = want;
            if (swing > 1e-5f && swing < 0.1f) want = Vector3.Transform(want, Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(_lastAim, want)), MathF.Atan(swing / SimConfig.Dt * Ahead)));
            _lastAim = aim;
            want = SimMath.SafeNormalize(want + me.Right * _yawOff + me.Up * _pitchOff, want);
            speed = best * 1.1f;
            burner = Burns && me.Speed < best * 0.95f;
            if (me.Speed < best * 0.6f) maxG = Math.Min(maxG, 4f); // slow: ease off, the first thing a pilot learns
            if (d < Range && SimMath.Angle(me.Forward, lead) < Cone * SimMath.Deg2Rad) input.FireGun = true;
            if (w.ShotBlocker(me) == null && me.LockInRange && me.LockProgress >= 1f && !Flying(w, me))
            {
                if (_fireAt <= 0f) _fireAt = w.Time + Ponder * _rng.Range(0.5f, 1.5f);
                if (w.Time >= _fireAt) { input.FireMissile = true; _fireAt = 0f; }
            }
            else _fireAt = 0f;
        }
        var m = me.Incoming;
        if (m == null) _missile = -1;
        else
        {
            if (_missile != m.Id) { _missile = m.Id; _seenAt = w.Time + Sees * _rng.Range(0.5f, 1.5f); _missed = _rng.Chance(Misses); }
            if (w.Time >= _seenAt && !_missed)
            {
                burner = false;
                input.Flares = me.Flares > 0 && me.IncomingTime < FlareAt;
                if (me.IncomingTime < BreakAt)
                {
                    Vector3 from = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward), beam = SimMath.Yaw(from, MathF.PI * 0.5f);
                    want = Vector3.Dot(beam, me.Forward) >= 0f ? beam : -beam;
                    speed = best;
                }
            }
        }
        // About to be hit by a jet: pull away from where it will pass.
        foreach (var o in w.Aircraft)
        {
            if (o == me || !o.Alive) continue;
            Vector3 p = o.Position - me.Position, v = o.Velocity - me.Velocity;
            float t = -Vector3.Dot(p, v) / Math.Max(v.LengthSquared(), 1f);
            if (t <= 0f || t > 1.2f) continue;
            Vector3 miss = p + v * t, side = miss - Vector3.Dot(miss, me.Forward) * me.Forward;
            if (miss.Length() < 45f) { want = SimMath.SafeNormalize(me.Forward - SimMath.SafeNormalize(side, -me.Up) * 2f, me.Forward); maxG = 9f; }
        }
        want = Autopilot.ApplySafety(w, me, want, ref maxG);
        Autopilot.Steer(me, want, ref input, maxG);
        if (Autopilot.SamPush(w, me, out _) >= 1f || Autopilot.NeedsPower(w, me)) { speed = 1000f; burner = true; }
        Autopilot.HoldSpeed(me, speed, ref input, burner);
    }

    /// <summary>Its numbers changed by name: "Delay=0.3,Cone=3".</summary>
    public Chase With(string set)
    {
        foreach (var part in set.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=');
            var f = GetType().GetField(kv[0]) ?? throw new ArgumentException($"no number {kv[0]}");
            float v = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
            f.SetValue(this, f.FieldType == typeof(bool) ? v > 0.5f : (object)v);
        }
        return this;
    }

    public Chase Seeded(int seed) { _rng = new SimRandom(seed); return this; }

    public void Think(World w, Aircraft me, float dt, ref ControlInput input)
    {
        BotNumbers.Now = _numbers;
        _numbers.MinClearance = Clear; _numbers.RollGain = Roll; _numbers.TurnGain = Turn;
        var now = new ControlInput();
        Decide(w, me, ref now);
        _late.Enqueue(now);
        input = _late.Count > (int)MathF.Round(Delay / dt) ? _late.Dequeue() : new ControlInput();
        float follow = 1f - MathF.Exp(-dt / Hand), drift = MathF.Sqrt(2f * dt / 0.3f); // the shake comes and goes in about 0.3 s
        _pitch += (input.Pitch - _pitch) * follow; _roll += (input.Roll - _roll) * follow;
        _shakeP += -_shakeP * dt / 0.3f + drift * _rng.Range(-1.7f, 1.7f);
        _shakeR += -_shakeR * dt / 0.3f + drift * _rng.Range(-1.7f, 1.7f);
        input.Pitch = Math.Clamp(_pitch + _shakeP * Shake, -1f, 1f);
        input.Roll = Math.Clamp(_roll + _shakeR * Shake, -1f, 1f);
    }

    private static bool Flying(World w, Aircraft me)
    {
        foreach (var m in w.Missiles) if (m.Alive && m.ShooterId == me.Id) return true;
        return false;
    }
}
