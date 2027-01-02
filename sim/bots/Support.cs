using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    public sealed partial class BotNumbers
    {
        // The support contract (Support.cs): in a pair, an enemy on its way into gun range of either of us, and not faced by the one it is after, is the pair's business before the chase we are in.
        public float SupAt = 0f;          // s from its gun range at the speed it closes; 0: never
        public int SupMode = 1;           // 1: the other one of us meets it; 2: the one it is after turns on it; 4: the one it is after flies at the other one of us (a weave: it follows into the other's nose); add them up
        public float SupCone = 35f, SupOff = 50f, SupFar = 6000f; // deg, deg, m: its nose this near the one it is after, who has the nose this far off it; not from farther
        public float SupMate = 5000f;     // m: only with the two of us this near each other
        public float SupHold = 4f;        // s it stays the one to fight
        public float SupGive = 10f;       // deg: our own shot first: gun range, and the nose this near the lead
        // The overshoot: an enemy we are not fighting that has flown past and shows its tail inside RevRange m, within RevCone deg of our nose, is the one to fight for RevHold s. 0: never
        public float RevRange = 0f, RevCone = 45f, RevHold = 3f;
        public float TeamHunt = 0f;       // 1: in the look ahead (TeamSee) the others with their nose within 60 deg of us fly after us, whatever we do, not on as they are
        // Missiles by plan. VictimSeek: the seeker goes to the enemy with the fewest flares left, when it is within 20 deg, by this much (0 to 1) over the one we fight; VictimLock: x the lock a shot at any other needs.
        // CoverSeek: the same for an enemy with its nose on our teammate, inside CoverFar m of it; CoverLock: the lock at which that one is shot at, to make it defend (0: by the usual rules).
        public float VictimSeek = 0f, VictimLock = 1f, CoverSeek = 0f, CoverFar = 2500f, CoverLock = 0f;
        /// <summary>The numbers while an enemy is open (Open.x): one we are not fighting, inside OpenRange m, that no teammate is on: this set with those on top; null: the same as ever.</summary>
        public BotNumbers Open;
        public float OpenRange = 4000f, OpenNose = 180f; // m; deg: its nose no farther off us than this
        // At the pass: of two enemies one behind the other by PassGap m or more, the one in front is worth this much (below 1: both of us on it, above 1: both on the one behind), until PassFor s after the first is inside 1,500 m of any of us. Above the sharing out.
        public float PassLead = 1f, PassGap = 1200f, PassFor = 15f;
        // In the look ahead: what a missile now would do. It starts with its shooter's speed, so a fast jet near a slow one kills (the shotat drill, 2027-01-02: shooter 220 and target 130 m/s, 19 of 100; the other way
        // round 7). WShotAt: the one we fight shooting at us; TeamShotAt: the others at us; WShoot: us at it.
        public float WShotAt = 0f, TeamShotAt = 0f, WShoot = 0f;
        // Fighting wing: the one of us with the higher number keeps WingBack m behind and WingOut m beside the other until an enemy is inside WingFree m of it, or has its nose on either of us. 0: never
        public float WingBack = 0f, WingOut = 300f, WingFree = 2500f;
    }

    public sealed partial class BotBrain
    {
        private int _supFoe = -1, _revFoe = -1; private float _supUntil = -1f, _revUntil = -1f; private bool _weaves; private Aircraft _mate;

        private float _earlyUntil = -1f; private int _earlyFoe = -1;
        /// <summary>
        /// The break before the launch: the bar on the HUD shows an enemy near with this much lock on us (Arms.EarlyLock), and its missile will be here in two seconds, so the turn across its
        /// line begins now: into it, so that nothing more builds from 135 deg between the noses, or (EarlyInto below 0) the way the wings lie. Our own shot first.
        /// </summary>
        private bool EarlyBreak(World w, Aircraft me, Aircraft target, out Vector3 way)
        {
            var my = My(me); way = me.Forward; Aircraft foe = null;
            if (w.Time < _earlyUntil) foe = See(w, _earlyFoe);
            else if (me.LockOnMe >= my.EarlyLock && !OwnShot(me, target, my.EarlyGive))
            {
                float near = my.EarlyRange;
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id); if (e == null || !e.Alive) continue;
                    Vector3 to = me.Position - e.Position; float de = to.Length();
                    if (de < near && SimMath.Angle(e.Forward, to) < WeaponDefs.Lock.Cone * SimMath.Deg2Rad) { near = de; foe = e; }
                }
                if (foe != null) { _earlyFoe = foe.Id; _earlyUntil = w.Time + 0.6f; }
            }
            if (foe == null || !foe.Alive || SimMath.Angle(me.Forward, foe.Forward) > (WeaponDefs.Lock.NoAspect + 5f) * SimMath.Deg2Rad) { _earlyUntil = -1f; return false; }
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward), sight = SimMath.SafeNormalize(foe.Position - me.Position, f);
            Vector3 into = sight - f * Vector3.Dot(sight, f);
            Vector3 pull = my.EarlyInto < 0f || into.Length() < 0.15f ? me.Up - f * Vector3.Dot(me.Up, f) : into;
            way = SimMath.SafeNormalize(f * 0.3f + SimMath.SafeNormalize(pull, me.Up) + new Vector3(0f, my.EarlyUp, 0f), f);
            return true;
        }

        private bool OpenFoe(World w, Aircraft me, Aircraft target, BotNumbers c)
        {
            var mate = NearMate(w, me); if (mate == null || target == null) return false;
            int his = LooksOn(w, mate)?.Id ?? -1;
            foreach (var id in me.KnownContacts)
            {
                if (id == target.Id || id == his) continue;
                var e = See(w, id); if (e == null || !e.Alive) continue;
                Vector3 to = me.Position - e.Position;
                if (to.Length() < c.OpenRange && SimMath.Angle(e.Forward, to) <= c.OpenNose * SimMath.Deg2Rad) return true;
            }
            return false;
        }

        private float _passMet = -1f; private int _passFront = -1;
        private float LeadWorth(World w, Aircraft me, Aircraft t, BotNumbers c)
        {
            var mate = NearMate(w, me); if (mate == null || _passMet >= 0f && w.Time - _passMet > c.PassFor) return 1f;
            Vector3 mid = (me.Position + mate.Position) * 0.5f; float a = float.MaxValue, b = float.MaxValue; int front = -1, n = 0;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                n++; float d = Vector3.Distance(e.Position, mid);
                if (d < a) { b = a; a = d; front = id; } else if (d < b) b = d;
                if (_passMet < 0f && Math.Min(Vector3.Distance(e.Position, me.Position), Vector3.Distance(e.Position, mate.Position)) < 1500f) _passMet = w.Time;
            }
            if (n < 2) return 1f;
            if (_passMet < 0f) _passFront = b - a >= c.PassGap ? front : -1;
            return _passFront < 0 ? 1f : t.Id == _passFront ? c.PassLead : 1f;
        }

        private static Aircraft NearMate(World w, Aircraft me)
        {
            Aircraft best = null; float near = float.MaxValue;
            foreach (var m in w.Aircraft) if (m != me && m.Alive && m.Team == me.Team && Vector3.DistanceSquared(m.Position, me.Position) is var d && d < near) { near = d; best = m; }
            return best;
        }

        /// <summary>The enemy the team spends its missiles on: the one with the fewest flares left by our count, the lower number among equals.</summary>
        private int Victim(World w, Aircraft me)
        {
            int best = -1, least = int.MaxValue;
            foreach (var t in w.Aircraft) if (t.Alive && t.Team != me.Team && FlaresLeft(t) < least) { least = FlaresLeft(t); best = t.Id; }
            return best;
        }

        private static bool After(Aircraft e, Aircraft m, BotNumbers c) { Vector3 to = m.Position - e.Position; return to.Length() < c.CoverFar && SimMath.Angle(e.Forward, to) < 0.5f && SimMath.Angle(m.Forward, -to) > 0.8f; }

        private bool OwnShot(Aircraft me, Aircraft t, float give) => t != null && Vector3.Distance(me.Position, t.Position) < WeaponDefs.Gun.FarRange && SimMath.Angle(me.Forward, Lead(me, t, out _)) < give * SimMath.Deg2Rad;

        private Aircraft Support(World w, Aircraft me, Aircraft target)
        {
            var c = _against ?? _numbers; _weaves = false;
            if (!_team || c.SupAt <= 0f && c.RevRange <= 0f || OwnShot(me, target, c.SupGive)) return null;
            if (c.RevRange > 0f)
            {
                if (w.Time < _revUntil && See(w, _revFoe) is { Alive: true } kept) return kept;
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id); if (e == null || !e.Alive || e == target) continue;
                    Vector3 to = e.Position - me.Position;
                    if (to.Length() > c.RevRange || SimMath.Angle(me.Forward, to) > c.RevCone * SimMath.Deg2Rad || SimMath.Angle(e.Forward, to) > 1.2f) continue;
                    _revFoe = id; _revUntil = w.Time + c.RevHold; return e;
                }
            }
            if (c.SupAt <= 0f) return null;
            _mate = NearMate(w, me);
            if (_mate == null || Vector3.Distance(_mate.Position, me.Position) > c.SupMate) return null;
            if (w.Time < _supUntil && See(w, _supFoe) is { Alive: true } held) return held;
            float soonest = c.SupAt; Aircraft worst = null; bool onMe = false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                for (int i = 0; i < 2; i++)
                {
                    var m = i == 0 ? me : _mate;
                    Vector3 to = m.Position - e.Position; float d = Math.Max(to.Length(), 1f), closing = Vector3.Dot(e.Velocity - m.Velocity, to) / d;
                    if (d > c.SupFar || SimMath.Angle(e.Forward, to) > c.SupCone * SimMath.Deg2Rad || SimMath.Angle(m.Forward, -to) < c.SupOff * SimMath.Deg2Rad) continue;
                    float t = d < WeaponDefs.Gun.FarRange ? 0f : closing > 20f ? (d - WeaponDefs.Gun.FarRange) / closing : 99f;
                    if (t < soonest) { soonest = t; worst = e; onMe = i == 0; }
                }
            }
            if (worst == null) return null;
            if (onMe && (c.SupMode & 4) != 0) { _weaves = true; return null; }
            if (onMe ? (c.SupMode & 2) == 0 : (c.SupMode & 1) == 0) return null;
            _supFoe = worst.Id; _supUntil = w.Time + c.SupHold; return worst;
        }

        /// <summary>Where a wingman goes: behind and beside its leader, on the side it is on already; false: free to fight.</summary>
        private bool Wing(World w, Aircraft me, Aircraft target, out Vector3 way, out float speed)
        {
            var c = BotNumbers.Now; way = me.Forward; speed = 0f;
            if (!_team || c.WingBack <= 0f) return false;
            var m = NearMate(w, me); if (m == null || m.Id > me.Id) return false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                float d = Vector3.Distance(e.Position, me.Position), dm = Vector3.Distance(e.Position, m.Position);
                if (d < c.WingFree || dm < c.WingFree && SimMath.Angle(e.Forward, m.Position - e.Position) < 0.6f || d < 2f * c.WingFree && SimMath.Angle(e.Forward, me.Position - e.Position) < 0.6f) return false;
            }
            Vector3 f = SimMath.SafeNormalize(m.Velocity, m.Forward), side = SimMath.SafeNormalize(Vector3.Cross(Vector3.UnitY, f), m.Right);
            if (Vector3.Dot(me.Position - m.Position, side) < 0f) side = -side;
            Vector3 at = m.Position - f * c.WingBack + side * c.WingOut - me.Position;
            way = SimMath.SafeNormalize(at + m.Velocity * 3f, f); speed = Math.Max(m.Speed + Vector3.Dot(at, f) * 0.15f, me.BestTurnSpeed * 0.8f);
            return true;
        }
    }
}

namespace AllTheCircles.Sim
{
    public sealed partial class Foresight
    {
        /// <summary>0 to 1: how deadly a missile from one jet at the other would be now: in the cone and with an aspect that builds lock, near, and the faster the shooter is than its target.</summary>
        private static float ShotKills(in Ghost by, in Ghost at, float off, float d) =>
            LockSoft(off) * NoseShare(by.Nose, at.Nose) * SimMath.Clamp01(2f - d / 700f) * SimMath.Clamp01(0.5f + (by.Speed - at.Speed) / 150f);
    }
}
