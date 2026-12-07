using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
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
                var a = w.Spawn(AircraftType.Fighter, team, new Vector3(side * lateral * 0.5f, alt + r.Range(-300f, 300f), 0f),
                    new Vector3(0f, 0f, -side), r.Range(170f, 240f), new BotBrain(r.NextUInt().GetHashCode()));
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
                var bot = new BotBrain(4) { Style = style };
                T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
                var them = T.Jet(w, 1, new Vector3(1500, 6000, 0), new Vector3(theirNoseOnUs ? -1f : 1f, 0, 0), 0f, null);
                them.Frozen = true;
                bool extended = false;
                T.Run(w, seconds, () => extended |= bot.Extending);
                return extended;
            }
            finally { SimConfig.BotPatience = savedPatience; SimConfig.BotExtendWait = savedWait; }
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
                var bot = new BotBrain(4) { Style = BotStyle.Full };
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

        /// <summary>Whether the bot jinks within a second, 900 m nose to nose with a still enemy whose nose is this far off its lead on us.</summary>
        private static bool JinksUnderAHeadOnGun(BotStyle style, float theirLeadOffDeg)
        {
            var w = new World(5);
            var bot = new BotBrain(4) { Style = style };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
            var them = T.Jet(w, 1, new Vector3(0, 6000, 900), -SimMath.Forward, 0f, null);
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
                var a = w.Spawn(AircraftType.Fighter, team, new Vector3(r.Range(-30f, 30f), alt, side * 1500f),
                    new Vector3(0f, 0f, -side), r.Range(190f, 230f), new BotBrain(r.NextUInt().GetHashCode()));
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
        public void AHeadOnPassBetweenTacticsBotsRarelyDecidesTheFight()
        {
            // Holding the nose steady for the shot, two bots trade gun bursts and front-aspect missiles and one dies in
            // most passes (the classic bot); jinking out of the other's line of fire, both usually come through (#33).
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
            Assert.That(c, Is.GreaterThan(n / 2), $"classic passes with a kill: {c} of {n}");
            Assert.That(t, Is.LessThan(n / 2), $"tactics passes with a kill: {t} of {n}");
            Assert.That(t, Is.LessThan(c / 2), $"tactics {t} against classic {c}");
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
                var bot = new BotBrain(seed) { Style = BotStyle.GunsOnly };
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

        [Test]
        public void GunsOnlyTurningFightsEndInAKillNotAnEmptyTank()
        {
            // Before tactics, two guns-only bots circled at the terrain floor until a tank ran dry (over 400 s).
            const int n = 12;
            var lengths = new float[n];
            var fuelLeft = new bool[n];
            Parallel.For(0, n, i =>
            {
                var w = Run(NeutralPass(i + 1, BotStyle.GunsOnly, BotStyle.GunsOnly));
                lengths[i] = w.Time;
                foreach (var a in w.Aircraft) if (a.Alive) fuelLeft[i] = a.Fuel > 0f;
            });
            for (int i = 0; i < n; i++)
            {
                Assert.That(lengths[i], Is.LessThan(300f), $"seed {i + 1}");
                Assert.That(fuelLeft[i], Is.True, $"seed {i + 1}: the winner should still have fuel");
            }
        }
    }
}
