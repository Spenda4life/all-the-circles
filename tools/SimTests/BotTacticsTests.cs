using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>Turning-fight tactics (BotStyle.Tactics), measured as the balance harness does, on fewer matches.</summary>
    public class BotTacticsTests
    {
        /// <summary>Two jets just past a neutral merge, as the harness's turning-fight section sets them up.</summary>
        private static World NeutralPass(int seed, BotStyle team0, BotStyle team1)
        {
            var w = new World(seed * 7919, Terrain.Shared);
            var r = new SimRandom(seed * 31 + 7);
            float lateral = r.Range(300f, 900f), alt = r.Range(3000f, 6000f);
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                var a = w.Spawn(AircraftType.Base, team, new Vector3(side * lateral * 0.5f, alt + r.Range(-300f, 300f), 0f),
                    new Vector3(0f, 0f, -side), r.Range(170f, 240f), new BotBrain(r.NextUInt().GetHashCode()) { Level = T.Rules });
                ((BotBrain)a.Pilot).Style = team == 0 ? team0 : team1;
            }
            Sensors.Update(w);
            return w;
        }

        private static World Run(World w)
        {
            while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
            return w;
        }

        /// <summary>
        /// A fight that gives no shot: an enemy hanging still 1.5 km off our right wing, its nose pointed at us or away.
        /// No patience at all, and (unless a test says otherwise) no running in front of a nose however long it lasts.
        /// </summary>
        private static bool ExtendsWithin(BotStyle style, bool theirNoseOnUs, float seconds, float wait = 100f)
        {
            float savedPatience = SimConfig.BotPatience, savedWait = SimConfig.BotExtendWait;
            SimConfig.BotPatience = 0.05f;
            SimConfig.BotExtendWait = wait;
            try
            {
                var w = new World(5);
                var bot = new BotBrain(4) { Style = style, Level = T.Rules };
                T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
                var them = T.Jet(w, 1, new Vector3(1500, 6000, 0), new Vector3(theirNoseOnUs ? -1f : 1f, 0, 0), 0f, null);
                them.Frozen = true;
                bool extended = false;
                T.Run(w, seconds, () => extended |= bot.Extending);
                return extended;
            }
            finally { SimConfig.BotPatience = savedPatience; SimConfig.BotExtendWait = savedWait; }
        }

        /// <summary>
        /// Owner's 1v1 of 2026-12-30: at 55% of its best turn speed, climbing after a slow jet with its gun 9° off and coming on,
        /// a bot with 13,000 ft under it levelled off for the speed and rolled its nose 50° away.
        /// </summary>
        [Test]
        public void ASlowBotKeepsAShotThatIsNearlyOnWhileItHasTheHeight()
        {
            float MeanOff(float height, float share)
            {
                var w = new World(5);
                Vector3 up = Vector3.Normalize(new Vector3(0, 0.7f, 1f));
                var me = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, height, 0), up, 150f, new BotBrain(4) { Level = T.Rules });
                me.Body.Reset(me.Position, up, me.BestTurnSpeed * share);
                var them = T.Jet(w, 1, me.Position + 550f * Vector3.Normalize(new Vector3(0, 0.95f, 1f)), up, 0f, null);
                them.Frozen = true;
                float sum = 0f;
                int ticks = 0;
                T.Run(w, 3f, () => { sum += SimMath.Angle(me.Forward, Gunnery.Aim(me, them, out _)) * SimMath.Rad2Deg; ticks++; });
                return sum / ticks;
            }
            Assert.That(MeanOff(6000f, 0.5f), Is.LessThan(8f), "high: the nose stays about the shot");
            Assert.That(MeanOff(1200f, 0.5f), Is.GreaterThan(12f), "low: it levels off");
            Assert.That(MeanOff(6000f, 0.36f), Is.GreaterThan(12f), "nearly stalled: it levels off");
        }

        [Test]
        public void ATacticsBotDoesNotRunWithTheEnemyNoseOnIt()
        {
            Assert.That(ExtendsWithin(BotStyle.Full, theirNoseOnUs: true, 3f), Is.False, "running hands them the shot");
            Assert.That(ExtendsWithin(BotStyle.Classic, theirNoseOnUs: true, 3f), Is.True, "the classic bot runs regardless");
        }

        [Test]
        public void ATacticsBotRunsOnceTheirNoseIsAway()
        {
            Assert.That(ExtendsWithin(BotStyle.Full, theirNoseOnUs: false, 3f), Is.True);
        }

        [Test]
        public void ATacticsBotRunsAnywayWhenTheStalemateDragsOn()
        {
            Assert.That(ExtendsWithin(BotStyle.Full, theirNoseOnUs: true, 3f, wait: 1.5f), Is.True);
        }

        [Test]
        public void AGunsOnlyBotExtendsToo()
        {
            // A fresh merge is a fresh gun pass; staying, two guns-only bots circle until a tank runs dry.
            Assert.That(ExtendsWithin(BotStyle.GunsOnly, theirNoseOnUs: false, 3f), Is.True);
        }

        [Test]
        public void ATacticsBotDoesNotRunWhileAGunIsNearlyOnIt()
        {
            // Both jets hang still; the enemy's nose is on its gun's lead on us. With no patience and no grace, only the
            // near-shot rule keeps the bot in the fight.
            Assert.That(ExtendsUnderAGun(SimConfig.BotNearShot), Is.False, "nearly a shot is not a stalemate");
            Assert.That(ExtendsUnderAGun(0f), Is.True, "without the rule it runs");
        }

        private static bool ExtendsUnderAGun(float nearShot)
        {
            float savedPatience = SimConfig.BotPatience, savedWait = SimConfig.BotExtendWait, savedNear = SimConfig.BotNearShot;
            SimConfig.BotPatience = 0.05f;
            SimConfig.BotExtendWait = 1f;
            SimConfig.BotNearShot = nearShot;
            try
            {
                var w = new World(5);
                var bot = new BotBrain(4) { Style = BotStyle.Full, Level = T.Rules };
                var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
                me.Frozen = true;
                var them = T.Jet(w, 1, new Vector3(800, 6000, 0), -SimMath.Right, 0f, null);
                them.Frozen = true;
                for (int i = 0; i < 3; i++) them.Body.Rotation = SimMath.LookRotation(Gunnery.Aim(them, me, out _), SimMath.Up);
                bool extended = false;
                T.Run(w, 2f, () => extended |= bot.Extending);
                return extended;
            }
            finally { SimConfig.BotPatience = savedPatience; SimConfig.BotExtendWait = savedWait; SimConfig.BotNearShot = savedNear; }
        }

        [TestCase(1)]
        [TestCase(-1)]
        [TestCase(0)]
        public void TheHarnessCanSetWhichWayABotTurns(int turn)
        {
            var w = new World(5);
            var bot = new BotBrain(4) { SetTurn = turn, Level = T.Rules };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
            var them = T.Jet(w, 1, new Vector3(0, 6000, 1500), SimMath.Forward, 0f, null); // dead ahead: left to itself the bot flies straight
            them.Frozen = true;
            T.Run(w, 3f);
            float right = Vector3.Dot(SimMath.Flat(me.Velocity) / me.Speed, SimMath.Right);
            if (turn == 0) Assert.That(System.Math.Abs(right), Is.LessThan(0.2f));
            else Assert.That(right * turn, Is.GreaterThan(0.4f));
        }

        /// <summary>
        /// Seconds the two jets of a real 1v1 turn the same way round and opposite ways after the first pass, over a few seeds,
        /// each told which way round to go (<see cref="BotBrain.SetWay"/>): what the benchmark's set fights rest on.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void BotsToldWhichWayRoundKeepTheFightInOneKindOfCircle(bool two)
        {
            float same = 0f, opposite = 0f;
            for (int seed = 1, flown = 0; flown < 48; seed++) // 16 were too few: 64 to 70% by luck
            {
                var start = new MatchStart { Seed = seed, TeamSize = 1 };
                var types = MatchSetup.Jets(start);
                if (types[0] == types[1]) continue;
                flown++;
                var w = T.ByRules(MatchSetup.Create(start, Terrain.Shared));
                Aircraft a = w.Aircraft[0], b = w.Aircraft[1];
                float passed = -1f, closingWas = 0f;
                while (w.State == MatchState.Running && (passed < 0f || w.Time < passed + 90f))
                {
                    w.Tick(SimConfig.Dt);
                    w.Events.Clear();
                    Vector3 gap = b.Position - a.Position;
                    float closing = -Vector3.Dot(b.Velocity - a.Velocity, gap);
                    if (passed < 0f && closingWas > 0f && closing <= 0f && gap.Length() < 1500f)
                    {
                        passed = w.Time;
                        ((BotBrain)a.Pilot).SetWay = 1;
                        ((BotBrain)b.Pilot).SetWay = two ? 1 : -1;
                    }
                    closingWas = closing;
                    if (passed < 0f || w.Time < passed + 5f || gap.Length() > 3000f) continue;
                    if (Vector3.Cross(a.Velocity, a.Acceleration).Y * Vector3.Cross(b.Velocity, b.Acceleration).Y > 0f) same += SimConfig.Dt; else opposite += SimConfig.Dt;
                }
            }
            float share = (two ? same : opposite) / (same + opposite);
            TestContext.WriteLine($"{share * 100f:0}% of {same + opposite:0} s in the set circle");
            Assert.That(share, Is.GreaterThan(0.65f));
        }

        /// <summary>Whether the bot jinks within a second, nose to nose (900 m by default) with a still enemy whose nose is this far off its lead on us.</summary>
        private static bool JinksUnderAHeadOnGun(BotStyle style, float theirLeadOffDeg, float range = 900f)
        {
            var w = new World(5);
            var bot = new BotBrain(4) { Style = style, Level = new BotLevel() }; // without PressOn, which shoots it out
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
            var them = T.Jet(w, 1, new Vector3(0, 6000, range), -SimMath.Forward, 0f, null);
            them.Frozen = true;
            Vector3 lead = Gunnery.Aim(them, me, out _);
            them.Body.Rotation = SimMath.LookRotation(SimMath.Yaw(lead, theirLeadOffDeg * SimMath.Deg2Rad), SimMath.Up);
            bool jinked = false;
            T.Run(w, 1f, () => jinked |= bot.Jinking);
            return jinked;
        }

        [Test]
        public void ATacticsBotJinksOutOfAHeadOnGunPass()
        {
            Assert.That(JinksUnderAHeadOnGun(BotStyle.Full, 0f), Is.True, "their gun is on us: get out of the line of fire");
            Assert.That(JinksUnderAHeadOnGun(BotStyle.Full, 10f), Is.False, "their gun is well off us: hold the nose for our own shot");
            Assert.That(JinksUnderAHeadOnGun(BotStyle.Classic, 0f), Is.False, "the classic bot holds its nose and trades shots");
        }

        [Test]
        public void TheJinkStartsBeforeTheirGunReaches()
        {
            // Their gun fires inside 1,100 m; a jink begun inside that is a steady pull their lead still solves (#69).
            Assert.That(JinksUnderAHeadOnGun(BotStyle.Full, 0f, 1500f), Is.True, "out of their gun's reach but closing: jink now");
            Assert.That(JinksUnderAHeadOnGun(BotStyle.Full, 0f, 2600f), Is.False, "far out: hold the nose");
        }

        /// <summary>
        /// Two bots 3 km apart flying straight at each other, as two freelance teams meet. True if either died within 8 s of
        /// closing inside 1.5 km: the pass decided the fight.
        /// </summary>
        private static bool HeadOnPassKills(int seed, BotStyle style)
        {
            var w = new World(seed * 7919, Terrain.Shared);
            var r = new SimRandom(seed * 31 + 7);
            float alt = r.Range(3000f, 6000f);
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                var a = w.Spawn(AircraftType.Base, team, new Vector3(r.Range(-30f, 30f), alt, side * 1500f),
                    new Vector3(0f, 0f, -side), r.Range(190f, 230f), new BotBrain(r.NextUInt().GetHashCode()) { Level = T.Rules });
                ((BotBrain)a.Pilot).Style = style;
            }
            Sensors.Update(w);
            float merged = -1f;
            while (w.State == MatchState.Running && (merged < 0f || w.Time < merged + 8f) && w.Time < 30f)
            {
                w.Tick(SimConfig.Dt);
                w.Events.Clear();
                if (merged < 0f && Vector3.Distance(w.Aircraft[0].Position, w.Aircraft[1].Position) < 1500f) merged = w.Time;
            }
            return w.State != MatchState.Running;
        }

        [Test]
        public void AHeadOnPassRarelyDecidesTheFight()
        {
            // Holding the nose steady for the shot, two classic bots once traded gun bursts and front-aspect missiles and one
            // died in most passes (#33). With rear-aspect seekers there is no head-on missile, and a nose held through the pass
            // is a mid-air the bots pull to miss, so neither style's pass decides the fight; the tactics bot's jink still
            // makes its gun passes the less deadly.
            const int n = 40;
            var classic = new bool[n];
            var tactics = new bool[n];
            Parallel.For(0, n, i =>
            {
                classic[i] = HeadOnPassKills(i + 1, BotStyle.Classic);
                tactics[i] = HeadOnPassKills(i + 1, BotStyle.Full);
            });
            int c = 0, t = 0;
            for (int i = 0; i < n; i++) { if (classic[i]) c++; if (tactics[i]) t++; }
            TestContext.WriteLine($"passes with a kill: classic {c}, tactics {t} of {n}");
            Assert.That(c, Is.LessThan(n / 2), $"classic passes with a kill: {c} of {n}");
            Assert.That(t, Is.LessThan(n / 2), $"tactics passes with a kill: {t} of {n}");
            Assert.That(t, Is.LessThanOrEqualTo(c), $"tactics {t} against classic {c}");
        }

        /// <summary>A jet in a steady level turn at 4 g, through the same autopilot as a bot.</summary>
        private sealed class Circler : IPilot
        {
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                Vector3 ahead = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
                Autopilot.Steer(me, SimMath.Yaw(ahead, 1f), ref input, 4f);
                Autopilot.HoldSpeed(me, 200f, ref input, true);
            }
        }

        /// <summary>Seconds a steady guns-only bot, starting 600 m behind a jet turning at 4 g, has its nose within 2° of the lead.</summary>
        private static float OnTheLead(float aimAhead)
        {
            float saved = SimConfig.BotAimAhead;
            SimConfig.BotAimAhead = aimAhead;
            try
            {
                var w = new World(5);
                int seed = 1;
                while (new SimRandom(seed).Value() < 0.9f) seed++; // a steady pilot: the bot's skill is its first draw
                var bot = new BotBrain(seed) { Style = BotStyle.GunsOnly, Level = T.Rules };
                var me = T.Jet(w, 0, new Vector3(0, 6000, -600), SimMath.Forward, 200f, bot);
                var them = T.Jet(w, 1, new Vector3(0, 6000, 0), SimMath.Forward, 200f, new Circler());
                float on = 0f;
                T.Run(w, 20f, () =>
                {
                    if (me.Alive && them.Alive && Vector3.Distance(me.Position, them.Position) < 1100f
                        && SimMath.Angle(me.Forward, Gunnery.Aim(me, them, out _)) < 2f * SimMath.Deg2Rad) on += SimConfig.Dt;
                });
                return on;
            }
            finally { SimConfig.BotAimAhead = saved; }
        }

        [Test]
        public void AimingAheadPutsTheNoseOnATurningTargetsLead()
        {
            float with = OnTheLead(SimConfig.BotAimAhead), without = OnTheLead(0f);
            Assert.That(with, Is.GreaterThan(without * 1.2f), $"pointed at the lead, the nose lags behind it ({with:0.00} s aiming ahead, {without:0.00} s without)");
        }

        [Test]
        public void TacticsBotWinsTurningFightsAgainstTheClassicBot()
        {
            // The edge is about 57-60 % of decided fights against a 54.5 % bar, so 40 matches was a coin toss on any
            // sim change (#27's tick clock moved it from passing to 21:19); 240 measured 145:94 before #27, 137:102 after.
            const int n = 240;
            var won = new int[n];
            Parallel.For(0, n, i =>
            {
                int seed = i + 1;
                bool swap = seed % 2 == 0; // the tactics bot on alternate sides
                var w = Run(NeutralPass(seed, swap ? BotStyle.Classic : BotStyle.Full, swap ? BotStyle.Full : BotStyle.Classic));
                int tactics = swap ? 1 : 0;
                won[i] = w.Winner < 0 ? 0 : w.Winner == tactics ? 1 : -1;
            });
            int wins = 0, losses = 0;
            foreach (int r in won) { if (r > 0) wins++; else if (r < 0) losses++; }
            Assert.That(wins, Is.GreaterThan(losses * 1.2f), $"tactics {wins} : classic {losses}");
        }

        /// <summary>
        /// A slow bot (78% of the best turn speed, 6 km up) with a still enemy 2 km off its right wing, that enemy's nose on
        /// it or away from it. Returns the hardest pull (g) in the first 1.5 s, and the nose's angle off the enemy and its
        /// pitch (degrees, + up) after it.
        /// </summary>
        private static (float g, float off, float pitch) SlowTurnIn(BotStyle style, bool theirNoseOnUs, float remergeAngle)
        {
            float saved = SimConfig.BotRemergeAngle;
            SimConfig.BotRemergeAngle = remergeAngle;
            try
            {
                var w = new World(5);
                var bot = new BotBrain(4) { Style = style, Level = T.Rules };
                var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
                me.Body.Velocity = SimMath.Forward * me.BestTurnSpeed * 0.78f;
                var them = T.Jet(w, 1, new Vector3(2000, 6000, 0), new Vector3(theirNoseOnUs ? -1f : 1f, 0, 0), 0f, null);
                them.Frozen = true;
                float g = 0f;
                T.Run(w, 1.5f, () => g = System.Math.Max(g, me.LoadFactor));
                return (g, SimMath.Angle(me.Forward, them.Position - me.Position) * SimMath.Rad2Deg, System.MathF.Asin(me.Forward.Y) * SimMath.Rad2Deg);
            }
            finally { SimConfig.BotRemergeAngle = saved; }
        }

        [Test]
        public void ASlowTacticsBotStillPullsHard()
        {
            // The classic bot eases to 5 g below 80% of the best turn speed; the tactics bot (PullRule.Limit by default) does
            // not. Capped, it lost the race to point at every head-on re-merge (#54), and #125's situations still find the
            // full pull winning everywhere.
            float tactics = SlowTurnIn(BotStyle.Full, false, SimConfig.BotRemergeAngle).g;
            float classic = SlowTurnIn(BotStyle.Classic, false, SimConfig.BotRemergeAngle).g;
            Assert.That(classic, Is.LessThan(5.5f), "the classic bot eases off");
            // At 78% of the best turn speed the alpha limit gives about 5.5 g, and over-pulling bleeds that fast (#116).
            Assert.That(tactics, Is.GreaterThan(classic + 0.25f), $"tactics {tactics:0.0} g, classic {classic:0.0} g");
        }

        [Test]
        public void ASlowTacticsBotPointsAtANoseComingRoundToIt()
        {
            // Slow with no shot near, the bot drops the nose for speed, unless the other jet's nose is on it: that is a
            // fresh merge, and it goes to whoever points first (#54).
            var with = SlowTurnIn(BotStyle.Full, true, SimConfig.BotRemergeAngle);
            var without = SlowTurnIn(BotStyle.Full, true, 0f);
            Assert.That(with.off, Is.LessThan(without.off), $"nose off them: {with.off:0} deg pointing, {without.off:0} deg not");
            Assert.That(with.pitch, Is.GreaterThan(without.pitch + 5f), $"nose {with.pitch:0} deg pointing, {without.pitch:0} deg dropped for speed (about -7 and -15)");
        }

        private static readonly BotStyle Managing = new BotStyle { Name = "Manage", Missiles = true, Guns = true, Defend = true, Burner = true, Tactics = true, Pull = PullRule.Manage };

        [Test]
        public void AManagedTurnStopsAtTheBuffetOnceSlow()
        {
            // Under the best sustained speed with no shot near, the managed turn pulls no deeper than the buffet onset
            // (BotPullDepth 0) and lights the burner to hold the speed (#125); the default bot pulls to the alpha limit.
            float managed = SlowTurnIn(Managing, false, SimConfig.BotRemergeAngle).g;
            float full = SlowTurnIn(BotStyle.Full, false, SimConfig.BotRemergeAngle).g;
            Assert.That(managed, Is.LessThan(full - 1f), $"managed {managed:0.0} g, full pull {full:0.0} g");
        }

        [Test]
        public void TheSituationalBotSellsOutOnlyForAShotInReach()
        {
            // A lead 20 degrees off the nose at 900 m is a second or two away at the limit: sell out. The same jet 5 km off,
            // or with the nose 150 degrees off it and theirs pointing away, has no shot to reach soon: manage (#125).
            bool SellOut(Vector3 theirPos, Vector3 theirFwd)
            {
                var w = new World(3);
                var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200f);
                var them = T.Jet(w, 1, theirPos, theirFwd, 200f);
                return BotBrain.SellOut(me, them, Gunnery.Aim(me, them, out _), Vector3.Distance(me.Position, them.Position));
            }
            var right = new Vector3(1, 0, 0);
            Assert.That(SellOut(new Vector3(300, 5000, 850), SimMath.Forward), Is.True, "a shot just off the nose");
            Assert.That(SellOut(new Vector3(1700, 5000, 4700), SimMath.Forward), Is.False, "out of range");
            Assert.That(SellOut(new Vector3(800, 5000, -1800), -right), Is.False, "far round the circle, their nose away");
        }

        [Test]
        public void TacticsBotWinsWholeMatchesAgainstTheClassicBot()
        {
            // From the normal start (30 km apart), not only from a neutral pass: the edge has to survive the approach,
            // the head-on pass and the re-merges after it. Measured 65 to 67% of decided matches (400 to 800); 53% before #54.
            const int n = 200;
            var won = new int[n];
            var fighter = new[] { AircraftType.Base };
            Parallel.For(0, n, i =>
            {
                int seed = i + 1;
                bool swap = seed % 2 == 0;
                var w = T.ByRules(World.CreateMatch(fighter, fighter, seed * 7919, Terrain.Shared));
                foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? BotStyle.Full : BotStyle.Classic;
                Run(w);
                int tactics = swap ? 1 : 0;
                won[i] = w.Winner < 0 ? 0 : w.Winner == tactics ? 1 : -1;
            });
            int wins = 0, losses = 0;
            foreach (int r in won) { if (r > 0) wins++; else if (r < 0) losses++; }
            Assert.That(wins, Is.GreaterThan(losses * 1.4f), $"tactics {wins} : classic {losses}");
        }

        [Test]
        public void GunsOnlyTurningFightsEndInAKill()
        {
            // Before tactics, two guns-only bots circled at the terrain floor for over 400 s.
            const int n = 80;
            var lengths = new float[n];
            // Flown with eight-hit guns, so this stays a check of the bots' turning. With the game's sixteen (2026-12-22)
            // 3 of the first 12 pass 400 s, and 43% of 120 such fights end with no kill (docs/decisions.md).
            // And with the narrow cone of then (0.0039 rad; docs/decisions.md, 2026-12-30).
            var g = WeaponDefs.Gun;
            var (damage, spread, tight) = (g.Damage, g.SpreadRadians, g.TightSpread);
            g.SpreadRadians = g.TightSpread = 0.0039f;
            WeaponDefs.Gun.Damage = 12.5f;
            try
            {
                Parallel.For(0, n, i =>
                {
                    var w = Run(NeutralPass(i + 1, BotStyle.GunsOnly, BotStyle.GunsOnly));
                    lengths[i] = w.Time;
                });
            }
            finally { (g.Damage, g.SpreadRadians, g.TightSpread) = (damage, spread, tight); }
            // 300 s before mid-airs: the bots now pull off head-on gun passes they used to press to the end (#104), and
            // over-pulling bleeds the speed (#116), so about one fight in ten circles past 400 s. This was 12 seeds with one, then
            // two, allowed, which turned on the draw. Over 240 seeds: 20 on main before the lock rework, 22 with it, 18 with the
            // slow-speed wobble fix, 29 with both (2026-12-24), where chance alone moves the count by about 5.
            var dragged = new System.Collections.Generic.List<int>();
            for (int i = 0; i < n; i++)
                if (lengths[i] >= 400f) dragged.Add(i + 1);
            Assert.That(dragged.Count, Is.LessThanOrEqualTo(n / 5), $"seeds that circled past 400 s: {string.Join(", ", dragged)}");
        }
    }
}
