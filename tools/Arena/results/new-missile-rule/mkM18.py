import shutil,glob,sys
g='tools/Arena/gens/M18/'; shutil.rmtree(g,ignore_errors=True); shutil.copytree('tools/Arena/gens/P12',g)
for f in glob.glob(g+'*.cs'):
    s=open(f).read(); open(f,'w',newline='\n').write(s.replace('Gens.P12','Gens.M18'))
def sub(p,*r):
    s=open(p).read()
    for a,b in r:
        assert s.count(a)==1,(p,a,s.count(a)); s=s.replace(a,b)
    open(p,'w',newline='\n').write(s)
sub(g+'Cfg.cs',("        public float BreakTime = 8f, BreakRange = 4000f, DefendTime = 3f;","""        public bool FlareTurn = true;     // flaring a missile it keeps turning: flares do little on a jet rolled out on the beam
        public float FlarePulls = 0f;     // the flares it counts on for fighting on: 0 as in a full turn, 1 at the pull it has now
        public float FlareSooner = 1.5f;  // x FlareMargin, whose numbers date from stronger flares
        public float FlareOver = 2f, FlareOverSpeed = 0.6f; // s from impact: the limiter off from here while flaring, with this share of the best turn speed left
        public float BreakTime = 8f, BreakRange = 4000f, DefendTime = 3f;"""))
sub(g+'BotBrain.cs',("""            if (t < my.QuickTime)
""","""            if (input.Flares && Level.DefendsEarly)
            {
                if (my.FlareTurn && SimMath.Angle(me.Forward, desired) < 1f) desired = SimMath.SafeNormalize(SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Forward), me.Forward), _breakSide * 1.4f) + new Vector3(0, my.BreakUp, 0), me.Forward);
                if (t < my.FlareOver && me.Speed > me.BestTurnSpeed * my.FlareOverSpeed) _over = true;
            }
            if (t < my.QuickTime)
"""),("m.Lock * fightOn < FlareDrain(t, toMissile.Length(), me.Flares / 2)","m.Lock * fightOn < FlareDrain(t, toMissile.Length(), me.Flares / 2) * SimMath.Lerp(1f, Math.Min(World.FlarePull(me), 1f), my.FlarePulls)"),("(m.Lock + fed) * my.FlareMargin;","(m.Lock + fed) * my.FlareMargin * my.FlareSooner;"),
("            float most = MathF.Pow(k.FlareBurst, (int)(WeaponDefs.Flare.BurnTime / every));\n",""),
("stack = Math.Min(most, MathF.Pow(k.FlareBurst, burning))","stack = MathF.Pow(k.FlareBurst, burning)"),
("stack = Math.Min(most, stack * k.FlareBurst)","stack *= k.FlareBurst"))
