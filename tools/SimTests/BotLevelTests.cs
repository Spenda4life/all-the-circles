using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The bots' difficulty: Easy, Medium or Hard, one choice for every bot in the match.</summary>
    public class BotLevelTests
    {
        [Test]
        public void ABotNobodySetIsMedium()
        {
            Assert.That(BotLevels.All[BotLevels.Default], Is.SameAs(BotLevels.Medium));
            Assert.That(new BotBrain(1).Level, Is.SameAs(BotLevels.Medium), "a bot nobody set");
        }

        /// <summary>Medium and Hard have the evolved numbers and look ahead; Easy flies by SimConfig's.</summary>
        [Test]
        public void AllButEasyLookAhead()
        {
            foreach (var level in BotLevels.All)
            {
                var n = BotNumbers.For(level);
                Assert.That(n.ForDuel != null, Is.EqualTo(level != BotLevels.Easy), level.Name);
                Assert.That((n.ForDuel?[0] ?? n).PlanRange > 0f, Is.EqualTo(level != BotLevels.Easy), level.Name);
            }
        }

        /// <summary>The player's autopilot asks for the same numbers a bot does: a bot that has thought must not leave its own behind.</summary>
        [Test]
        public void ABotLeavesItsNumbersToNobody()
        {
            var w = MatchSetup.Create(new MatchStart { Seed = 3, TeamSize = 1, Level = 2 }, null);
            w.Tick(SimConfig.Dt);
            Assert.That(BotNumbers.Now.GroundLead, Is.EqualTo(new BotNumbers().GroundLead));
            Assert.That(BotNumbers.Now.ForDuel, Is.Null);
        }

        [Test]
        public void EveryBotInTheMatchFliesTheLevelPicked([Values(0, 1, 2)] int level, [Values(0, 5)] int freeForAll)
        {
            var s = new MatchStart { Seed = 3, TeamSize = 3, FreeForAll = freeForAll, Level = level };
            s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "x" });
            var bots = MatchSetup.Create(s, null).Aircraft.Where(a => !a.IsPlayer).Select(a => ((BotBrain)a.Pilot).Level).ToList();
            Assert.That(bots.Count, Is.EqualTo(s.Jets - 1));
            Assert.That(bots, Is.All.SameAs(BotLevels.All[level]), "wingmen too");
        }

        [Test]
        public void AStartOnTheWireKeepsItsLevelAndRefusesAnUnknownOne([Values(0, 1, 2, 3, 255)] int level)
        {
            var w = new ByteWriter();
            new MatchStart { Seed = 5, Level = level }.Write(w);
            var r = new ByteReader(w.Buffer, w.Length);
            var back = MatchStart.Read(ref r);
            Assert.That(r.Ok, Is.EqualTo(level < 3));
            if (level < 3) Assert.That(back.Level, Is.EqualTo(level));
        }

        /// <summary>A few 1v1s, each seed from both sides.</summary>
        [Test]
        public void HardBeatsEasy()
        {
            int hard = 0, easy = 0;
            for (int i = 0; i < 24; i++) // enough that luck does not decide it
            {
                var w = MatchSetup.Create(new MatchStart { Seed = (i / 2 + 1) * 7919, TeamSize = 1 }, null);
                foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Level = a.Team == i % 2 ? BotLevels.Hard : BotLevels.Easy;
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                if (w.Winner == i % 2) hard++; else if (w.Winner >= 0) easy++;
            }
            Assert.That(hard, Is.GreaterThan(2 * easy), $"{hard} to {easy} of 24");
        }
    }
}
