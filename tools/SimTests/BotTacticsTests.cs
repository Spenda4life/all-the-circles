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
