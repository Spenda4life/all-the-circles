using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;

/// <summary>
/// Who gains position, and in which kind of fight (owner's ask, 2026-12-30: "see where did a jet go from defensive to offensive ... by
/// flying its circle"). A jet is ahead by how much nearer its nose is to the enemy than the enemy's nose is to it; it is offensive when
/// that is 60 deg or more, inside 3 km, at four readings in a row. Read four times a second from the first pass on.
/// </summary>
sealed class PositionGains
{
    const float Every = 0.25f, Ahead = 60f, NoseOn = 90f, Near = 3000f, Turning = 4f; // deg, m, deg/s
    const int Hold = 4;

    /// <summary>A jet became offensive. Kind: 1 two-circle, -1 one-circle, 0 not both turning. Overturn: it was the defensive one before.</summary>
    public readonly record struct Gain(int Jet, int Kind, bool Overturn, int Sum = 0, int Turns = 0, int All = 0, int From = 0);

    public readonly List<Gain> Gains = new List<Gain>();
    /// <summary>For each gain, how much of the next 10 s the jet stayed that far ahead, s; 10 when it killed its enemy meanwhile.</summary>
    public readonly List<float> Held = new List<float>();
    private readonly List<float> _at = new List<float>();
    /// <summary>One of the two is dead: a gain of the last 10 s by the one still flying (-1: neither) paid off.</summary>
    public void Dead(float time, int alive) { for (int i = 0; i < Gains.Count; i++) if (time - _at[i] <= 10f && Gains[i].Jet == alive) Held[i] = 10f; }
    /// <summary>The way the two were turning at each reading since neither was ahead: how the lead now being built was won.</summary>
    readonly List<int> _rise = new List<int>();
    float _next, _wasLead, _now;
    int _from, _state, _last, _candidate, _held, _riseSum, _riseTurns;

    public void Tick(float time, Aircraft[] jet)
    {
        if (time < _next) return;
        _next = time + Every;
        var gap = jet[1].Position - jet[0].Position;
        float off0 = SimMath.Angle(jet[0].Forward, gap) * SimMath.Rad2Deg, off1 = SimMath.Angle(jet[1].Forward, -gap) * SimMath.Rad2Deg;
        float lead = off1 - off0; bool close = gap.Length() < Near;
        for (int i = Gains.Count - 1; i >= 0 && time - _at[i] <= 10f; i--)
            if (close && (Gains[i].Jet == 0 ? lead >= Ahead && off0 <= NoseOn : lead <= -Ahead && off1 <= NoseOn)) Held[i] += Every;
        _now = time;
        Read(off1 - off0, off0, off1, gap.Length() < Near, Kind(jet));
    }

    static float Yaw(Aircraft j) => Vector3.Cross(j.Velocity, j.Acceleration).Y / Math.Max(j.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;

    static int Kind(Aircraft[] jet)
    {
        float a = Yaw(jet[0]), b = Yaw(jet[1]);
        return Math.Abs(a) < Turning || Math.Abs(b) < Turning ? 0 : a > 0f == b > 0f ? 1 : -1;
    }

    /// <param name="lead">Jet 0's lead over jet 1, deg.</param>
    void Read(float lead, float off0, float off1, bool near, int kind)
    {
        if (lead * _wasLead <= 0f) { _rise.Clear(); _from = (int)(off0 + off1); } // the lead changed hands: a new rise starts
        _wasLead = lead;
        _rise.Add(kind);
        int now = near && lead >= Ahead && off0 <= NoseOn ? 1 : near && lead <= -Ahead && off1 <= NoseOn ? -1 : 0;
        if (now == 0 || now != _candidate) { _candidate = now; _held = 0; _riseSum = _riseTurns = 0; if (now != 0) foreach (int k in _rise) { _riseSum += k; _riseTurns += Math.Abs(k); } }
        if (now != 0 && ++_held >= Hold && now != _state)
        {
            Gains.Add(new Gain(now > 0 ? 0 : 1, _riseTurns < 2 ? 0 : Math.Sign(_riseSum), _last == -now, _riseSum, _riseTurns, _rise.Count, _from));
            Held.Add(0f); _at.Add(_now);
            _state = _last = now;
        }
        if (_state != 0 && lead * _state < Ahead / 2f) _state = 0; // back to neutral only when half the lead is gone, so a wobble isn't a second gain
    }
}
