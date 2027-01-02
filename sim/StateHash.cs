using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// FNV-1a, 64-bit, over the bits of what is added. Not System.HashCode: that one is seeded randomly per process, so its
    /// values never repeat across runs.
    /// </summary>
    public struct Fnv
    {
        private ulong _h;
        public ulong Value => _h;

        public void Add(int v)
        {
            if (_h == 0) _h = 14695981039346656037UL;
            for (int i = 0; i < 4; i++) { _h ^= (byte)(v >> (8 * i)); _h *= 1099511628211UL; }
        }

        public void Add(float v) => Add(BitConverter.SingleToInt32Bits(v));
        public void Add(bool v) => Add(v ? 1 : 0);
        public void Add(Vector3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
        public void Add(Quaternion q) { Add(q.X); Add(q.Y); Add(q.Z); Add(q.W); }
        public void Add(string s) { foreach (char c in s) Add(c); Add(s.Length); }
    }

    /// <summary>
    /// One tick of a world folded into a hash: every jet, missile, flare, round, radar blip and event, floats by their bits
    /// (issue #17). Two runs that agree on this every tick are the same match. A pilot's own memory (a bot's plans) is not
    /// in it: a replay flies the same jets with no bots, and must still hash the same (issue #65).
    /// </summary>
    public static class StateHash
    {
        public static ulong Of(World w) => Fold(w).Value;

        public static Fnv Fold(World w)
        {
            var h = new Fnv();
            h.Add(w.Time); h.Add((int)w.State); h.Add(w.Winner); h.Add(w.NextSweep);
            foreach (var a in w.Aircraft)
            {
                var b = a.Body;
                h.Add(a.Id); h.Add(a.Team); h.Add(a.Alive); h.Add(a.RespawnAt);
                h.Add(b.Position); h.Add(b.Velocity); h.Add(b.Rotation); h.Add(b.Rates);
                h.Add(b.Elevator); h.Add(b.Aileron); h.Add(b.Rudder); h.Add(b.Power); h.Add(b.Separated); h.Add(b.Controls.StallTime); h.Add(b.Controls.StallSide); h.Add((int)b.Gate);
                h.Add(b.Alpha); h.Add(b.Beta); h.Add(b.G); h.Add(b.StoresMass); h.Add(b.StoresDrag);
                h.Add(a.Health); h.Add(a.Kills); h.Add(a.Missiles); h.Add(a.Bombs); h.Add(a.Flares);
                h.Add(a.Rounds); h.Add(a.GunHeat); h.Add(a.GunOverheated); h.Add(a.GunCooldown); h.Add(a.GunLockId); h.Add(a.GunLock); h.Add(a.MissileCooldown); h.Add(a.FlareCooldown);
                h.Add(a.LockTargetId); h.Add(a.LockProgress); h.Add(a.Lock); h.Add(a.Heat); h.Add(a.LockInRange); h.Add(a.SamTime); h.Add(a.SamSecond); h.Add(a.SamQuiet); h.Add(a.Clearance);
                h.Add(a.Input.Pitch); h.Add(a.Input.Roll); h.Add(a.Input.Throttle);
                h.Add(a.Input.FireGun); h.Add(a.Input.FireMissile); h.Add(a.Input.Flares); h.Add(a.Input.OverPull); h.Add(a.Input.HoldTurn); h.Add(a.Input.Designated);
                h.Add(a.Incoming?.Id ?? -1); h.Add(a.IncomingTime); h.Add(a.LockOnMe);
                // Iteration order too: bots walk these sets, so their order is part of what must repeat.
                foreach (int id in a.KnownContacts) h.Add(id);
                h.Add(-1);
                foreach (int id in a.OwnContacts) h.Add(id);
                h.Add(-1);
                h.Add(a.RadarOn);
                foreach (var v in a.Heard) h.Add(v);
                h.Add(-1);
            }
            foreach (var m in w.Missiles)
            {
                h.Add(m.Id); h.Add(m.Alive); h.Add(m.Position); h.Add(m.Velocity); h.Add(m.Mass); h.Add(m.Age);
                h.Add((int)m.Track); h.Add(m.TrackId); h.Add(m.Lock); h.Add(m.Burst); h.Add(m.BurstAt); h.Add(m.Detected);
            }
            foreach (var g in w.Ground) { h.Add(g.Id); h.Add(g.Position); h.Add(g.Health); }
            foreach (var t in w.SamHunters) { h.Add(t.At); h.Add(t.Since); }
            foreach (var f in w.Flares) { h.Add(f.Id); h.Add(f.Position); h.Add(f.Velocity); h.Add(f.Age); }
            foreach (var r in w.Bullets) { h.Add(r.OwnerId); h.Add(r.Position); h.Add(r.Velocity); h.Add(r.Age); }
            for (int team = 0; team < w.Teams; team++)
                foreach (var kv in w.Sweep[team]) { h.Add(kv.Key); h.Add(kv.Value.Position); h.Add(kv.Value.Heading); h.Add(kv.Value.Time); }
            foreach (var e in w.Events)
            {
                h.Add((int)e.Type); h.Add(e.Time); h.Add(e.ActorId); h.Add(e.TargetId); h.Add(e.Position); h.Add(e.Text ?? "");
            }
            return h;
        }
    }
}
