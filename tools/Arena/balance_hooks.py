def sub(p,o,n):
    t=open(p).read(); assert t.count(o)>=1,(p,o); open(p,'w').write(t.replace(o,n,1))
sub('sim/bots/BotNumbers.cs','Read(HardNumbers.Text)','Read(Environment.GetEnvironmentVariable("TRIAL_HARD") is { } file ? System.IO.File.ReadAllText(file) : HardNumbers.Text)')
f='sim/bots/Foresight.cs'
sub(f,'        private float _next;\n','''        private float _next;
        /// <summary>Measuring only: turn no other way than this (1 right, -1 left, seen from above; 0: as it likes).</summary>
        public int Only;
        public static readonly bool Holds = Environment.GetEnvironmentVariable("TRIAL_HOLD") != null;
''')
sub(f,'            if (ways) Ways(me, foe, c);\n','''            if (ways) Ways(me, foe, c);
            if (Only != 0)
            {
                if (!ways) { Ways(me, foe, c); ways = true; }
                Vector3 to = foe.Position - me.Position, fw = SimMath.SafeNormalize(me.Velocity, me.Forward);
                for (int i = 0; i < Moves; i++)
                {
                    Direct((Move)i, me.Position, me.Velocity, fw, me.Speed, me.BestTurnSpeed, me.LoadFactor, foe.Position, foe.Velocity, foe.Acceleration, to, c, me.Body.Fbw.MaxG, out Vector3 want, out _, out _, out _);
                    if (Vector3.Cross(fw, want).Y * Only < -0.1f) _way[i] = -1e6f;
                }
            }
''')
sub('sim/BotBrain.cs','            var mv = _ahead.Pick(','''            _ahead.Only = Foresight.Holds && SetWay != 0 && d < BotNumbers.Now.BotCircleRange && SimMath.Angle(me.Forward, dir) > BotNumbers.Now.BotCircleHold * SimMath.Deg2Rad ? SetWay : 0;
            var mv = _ahead.Pick(''')
