using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// What the debrief draws over the playback (issue #138): a marker per event and which fall under a timeline pixel, the
    /// animations' windows, the event log's lines and where a click goes, the graphs and their scales, and the mid-air.
    /// </summary>
    public class DebriefMarksTests
    {
        private static Debrief _debrief;
        private static DebriefMarks _marks;

        /// <summary>The seeded 2v2 match the debrief model's tests use (it has kills, bursts and missiles).</summary>
        [OneTimeSetUp]
        public void RecordMatch()
        {
            var start = new MatchStart { Seed = 777, TeamSize = 2, Plan = new[] { -1, 0 }, Tuning = Tuning.ExportShared() };
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                w.Events.Clear();
            }
            _debrief = Debrief.Build(rec.Replay, Terrain.Shared);
            _marks = new DebriefMarks(_debrief);
        }

        /// <summary>Two jets flown straight into each other (no seeded match has a mid-air), recorded as a debrief.</summary>
        private static Debrief MidAir()
        {
            var w = new World(3);
            T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, new FixedPilot());
            T.Jet(w, 1, new Vector3(0, 5000, 1500), -SimMath.Forward, 220f, new FixedPilot());
            var rec = new Debrief.Recorder(w);
            T.Run(w, 6f, () => { rec.AfterTick(w); w.Events.Clear(); });
            return rec.End(w);
        }

        // ------------------------------------------------------------------ the mid-air

        [Test]
        public void AMidAirIsOneCollisionEventNamingBothJets()
        {
            var d = MidAir();
            var collisions = d.Events.Where(e => e.Kind == DebriefEventKind.Collision).ToList();
            Assert.That(collisions, Has.Count.EqualTo(1));
            var c = collisions[0];
            Assert.That(new[] { c.ActorId, c.TargetId }, Is.EquivalentTo(new[] { 0, 1 }), "the collision names both jets");
            StringAssert.Contains(d.Jets[0].Name, c.Text);
            StringAssert.Contains(d.Jets[1].Name, c.Text);
            // Both jets die in it (two kills, by nobody), on the collision's tick.
            var kills = d.Kills.ToList();
            Assert.That(kills.Select(k => k.TargetId), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(kills.All(k => k.ActorId < 0 && k.Tick == c.Tick), Is.True);
            Assert.That(d.Jets.All(j => j.DeathTick == c.Tick), Is.True);

            // Its marker is the mid-air's star, and the log names the first jet with the other in its line.
            var marks = new DebriefMarks(d);
            Assert.That(marks.Markers, Has.Count.EqualTo(d.Events.Count));
            Assert.That(DebriefMarks.ShapeOf(c.Kind), Is.EqualTo(MarkShape.Star));
            var line = marks.LogLine(c);
            Assert.That(line.Who, Is.EqualTo(d.Jets[c.ActorId].Name));
            StringAssert.Contains(d.Jets[c.TargetId].Name, line.What);
            Assert.That(DebriefMarks.Showing(c, c.Time + 1f, out _), Is.True, "the flash shows a second on");
            Assert.That(DebriefMarks.Showing(c, c.Time + 3f, out _), Is.False);
        }

        // ------------------------------------------------------------------ markers

        /// <summary>The seat changes of an online match (#152) each have a mark of their own and a name, and no animation.</summary>
        [Test]
        public void SeatChangesHaveTheirOwnMarksAndNames()
        {
            var session = new[] { DebriefEventKind.Dropped, DebriefEventKind.BotTakeover, DebriefEventKind.Rejoined, DebriefEventKind.FlyingAgain };
            var others = Enum.GetValues<DebriefEventKind>().Except(session).ToList();
            foreach (var k in session)
            {
                var shape = DebriefMarks.ShapeOf(k);
                Assert.That(others.Select(DebriefMarks.ShapeOf), Has.None.EqualTo(shape), $"{k} shares a mark with a match event");
                string name = DebriefMarks.KindName(k);
                Assert.That(name, Is.Not.Empty.And.Not.EqualTo(DebriefMarks.KindName(DebriefEventKind.MatchOver)), k.ToString());
                Assert.That(DebriefMarks.EffectSeconds(k), Is.Zero);
            }
            Assert.That(session.Select(DebriefMarks.KindName).Distinct().Count(), Is.EqualTo(session.Length));
            Assert.That(DebriefMarks.ShapeOf(DebriefEventKind.Dropped), Is.EqualTo(MarkShape.Break));
            Assert.That(DebriefMarks.ShapeOf(DebriefEventKind.BotTakeover), Is.EqualTo(MarkShape.HollowDiamond));
            Assert.That(DebriefMarks.ShapeOf(DebriefEventKind.Rejoined), Is.EqualTo(MarkShape.Plus));
            Assert.That(DebriefMarks.ShapeOf(DebriefEventKind.FlyingAgain), Is.EqualTo(MarkShape.Arrow));

            // The log puts the name in its own column, as for the match's events.
            var d = new Debrief();
            d.Jets.Add(new JetTrack { Id = 0, Team = 0, Name = "Sam" });
            var e = new DebriefEvent { Kind = DebriefEventKind.Rejoined, Tick = 60, EndTick = 60, ActorId = 0, Text = "Sam is back for seat 0" };
            d.Events.Add(e);
            d.Ticks = 120;
            var line = new DebriefMarks(d).LogLine(e);
            Assert.That((line.Who, line.What), Is.EqualTo(("Sam", "is back for seat 0")));
        }

        [Test]
        public void EveryEventHasOneMarkerInTimeOrder()
        {
            Assert.That(_marks.Markers, Has.Count.EqualTo(_debrief.Events.Count));
            Assert.That(_marks.Markers, Is.EquivalentTo(_debrief.Events));
            for (int i = 1; i < _marks.Markers.Count; i++) Assert.That(_marks.Markers[i].Tick, Is.GreaterThanOrEqualTo(_marks.Markers[i - 1].Tick));
            var kinds = _marks.Markers.Select(e => e.Kind).ToHashSet();
            Assert.That(kinds, Does.Contain(DebriefEventKind.GunBurst).And.Contain(DebriefEventKind.Kill).And.Contain(DebriefEventKind.MatchOver));
        }

        [Test]
        public void EachKindHasItsOwnShape()
        {
            var kinds = (DebriefEventKind[])Enum.GetValues(typeof(DebriefEventKind));
            Assert.That(kinds.Select(DebriefMarks.ShapeOf).Distinct().Count(), Is.EqualTo(kinds.Length));
            Assert.That(kinds.Select(DebriefMarks.KindName).Distinct().Count(), Is.EqualTo(kinds.Length));
        }

        [Test]
        public void AMarkerIsColouredByItsActorElseItsTarget()
        {
            foreach (var e in _marks.Markers)
            {
                int want = e.ActorId >= 0 ? _debrief.Jets[e.ActorId].Team : e.TargetId >= 0 ? _debrief.Jets[e.TargetId].Team : -1;
                Assert.That(_marks.TeamOf(e), Is.EqualTo(want), e.Text);
            }
        }

        [Test]
        public void MarkersSitAlongTheTimelineByTime()
        {
            Assert.That(DebriefMarks.MarkerX(0f, 100f, 800f), Is.EqualTo(0f));
            Assert.That(DebriefMarks.MarkerX(50f, 100f, 800f), Is.EqualTo(400f));
            Assert.That(DebriefMarks.MarkerX(100f, 100f, 800f), Is.EqualTo(800f));
            Assert.That(DebriefMarks.MarkerX(150f, 100f, 800f), Is.EqualTo(800f), "clamped to the bar");
            Assert.That(DebriefMarks.MarkerX(5f, 0f, 800f), Is.EqualTo(0f), "an empty match has no length");
        }

        [Test]
        public void UnderAPixelAreTheMarkersWithinReachNearestFirst()
        {
            const float width = 1000f, tol = 4f;
            var under = new List<DebriefEvent>();
            foreach (var e in _marks.Markers.Take(20))
            {
                float x = DebriefMarks.MarkerX(e.Time, _debrief.Duration, width);
                _marks.Under(x, width, tol, under);
                Assert.That(under, Does.Contain(e));
                float prev = -1f;
                foreach (var u in under)
                {
                    float off = Math.Abs(DebriefMarks.MarkerX(u.Time, _debrief.Duration, width) - x);
                    Assert.That(off, Is.LessThanOrEqualTo(tol));
                    Assert.That(off, Is.GreaterThanOrEqualTo(prev), "nearest first");
                    prev = off;
                }
                // Everything that is within reach is listed.
                int within = _marks.Markers.Count(m => Math.Abs(DebriefMarks.MarkerX(m.Time, _debrief.Duration, width) - x) <= tol);
                Assert.That(under, Has.Count.EqualTo(within));
            }
            _marks.Under(-50f, width, tol, under);
            Assert.That(under, Is.Empty);
        }

        [Test]
        public void TheLogFollowsThePlayhead()
        {
            Assert.That(_marks.IndexAt(-1f), Is.EqualTo(-1));
            Assert.That(_marks.IndexAt(_debrief.Duration + 1f), Is.EqualTo(_marks.Markers.Count - 1));
            var e = _marks.Markers[_marks.Markers.Count / 2];
            int at = _marks.IndexAt(e.Time);
            Assert.That(_marks.Markers[at].Time, Is.EqualTo(e.Time));
            Assert.That(at + 1 == _marks.Markers.Count || _marks.Markers[at + 1].Time > e.Time, Is.True, "the last at that time");

            const int rows = 8;
            int top = _marks.LogTop(e.Time, rows);
            Assert.That(at, Is.InRange(top, top + rows - 1), "the line at the playhead is on screen");
            Assert.That(_marks.LogTop(0f, rows), Is.EqualTo(0));
            Assert.That(_marks.LogTop(_debrief.Duration, rows), Is.EqualTo(_marks.Markers.Count - rows));
            Assert.That(_marks.LogTop(e.Time, 10000), Is.EqualTo(0), "a log that fits shows from the top");
        }

        [Test]
        public void ALogLineIsTimeWhoAndWhat()
        {
            var kill = _marks.Markers.First(e => e.Kind == DebriefEventKind.Kill && e.ActorId >= 0);
            var line = _marks.LogLine(kill);
            Assert.That(line.Time, Is.EqualTo(DebriefPlayer.Clock(kill.Time)));
            Assert.That(line.Who, Is.EqualTo(_debrief.Jets[kill.ActorId].Name));
            Assert.That(line.What, Does.StartWith("killed "), "the name and its team tag are the who column");
            StringAssert.Contains(_debrief.Jets[kill.TargetId].Name, line.What);

            var burst = _marks.Markers.First(e => e.Kind == DebriefEventKind.GunBurst);
            line = _marks.LogLine(burst);
            Assert.That(line.Who, Is.EqualTo(_debrief.Jets[burst.ActorId].Name));
            Assert.That(line.What, Does.StartWith("fired "));

            var over = _marks.LogLine(_marks.Markers.Last(e => e.Kind == DebriefEventKind.MatchOver));
            Assert.That(over.Who, Is.Empty);
            Assert.That(over.ToString(), Does.StartWith(over.Time));

            // A line with no text says what kind it was.
            var bare = new DebriefEvent { Kind = DebriefEventKind.Flameout, Tick = 60, ActorId = -1, TargetId = -1 };
            Assert.That(_marks.LogLine(bare).What, Is.EqualTo("flameout"));
        }

        [Test]
        public void ClickingAnEventSeeksJustBeforeItAndFollowsItsJet()
        {
            var p = new DebriefPlayer(_debrief, 0);
            p.Camera = DebriefCamera.TopDown;
            var kill = _marks.Markers.Last(e => e.Kind == DebriefEventKind.Kill && e.ActorId >= 0);
            _marks.Go(p, kill);
            Assert.That(p.Time, Is.EqualTo(kill.Time - DebriefMarks.LeadSeconds).Within(1e-4f));
            Assert.That(p.FollowJet, Is.EqualTo(kill.ActorId));
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow));
            Assert.That(p.Playing, Is.False, "paused stays paused");

            var early = new DebriefEvent { Kind = DebriefEventKind.Flares, Tick = 10, ActorId = 1 };
            Assert.That(DebriefMarks.SeekTime(early), Is.EqualTo(0f), "never before the start");
        }

        // ------------------------------------------------------------------ animations

        [Test]
        public void AnimationsShowFromTheEventForTheirSpan()
        {
            var burst = new DebriefEvent { Kind = DebriefEventKind.GunBurst, Tick = 600, EndTick = 660 };
            float start = 600 / SimConfig.TickRate, end = 660 / SimConfig.TickRate;
            Assert.That(DebriefMarks.Showing(burst, start - 0.01f, out _), Is.False);
            Assert.That(DebriefMarks.Showing(burst, start, out float age), Is.True); Assert.That(age, Is.EqualTo(0f));
            Assert.That(DebriefMarks.Showing(burst, end, out age), Is.True); Assert.That(age, Is.EqualTo(0f), "full while it fires");
            Assert.That(DebriefMarks.Showing(burst, end + 0.15f, out age), Is.True); Assert.That(age, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(DebriefMarks.Showing(burst, end + 0.31f, out _), Is.False);

            var kill = new DebriefEvent { Kind = DebriefEventKind.Kill, Tick = 600, EndTick = 600 };
            Assert.That(DebriefMarks.Showing(kill, start + 1000f, out age), Is.True, "a kill's marker stays");
            Assert.That(age, Is.EqualTo(1f));
            Assert.That(DebriefMarks.Showing(kill, start + DebriefMarks.KillFlashSeconds / 2f, out age), Is.True);
            Assert.That(age, Is.EqualTo(0.5f).Within(1e-3f));

            var over = new DebriefEvent { Kind = DebriefEventKind.MatchOver, Tick = 600, EndTick = 600 };
            Assert.That(DebriefMarks.Showing(over, start, out _), Is.False, "the match's end has no animation");
        }

        [Test]
        public void TheShowingListHoldsEveryKillSoFar()
        {
            var showing = new List<DebriefEvent>();
            _marks.Showing(_debrief.Duration, showing);
            var kills = _debrief.Kills.ToList();
            Assert.That(showing.Where(e => e.Kind == DebriefEventKind.Kill), Is.EquivalentTo(kills));
            _marks.Showing(0f, showing);
            Assert.That(showing.Where(e => e.Kind == DebriefEventKind.Kill), Is.Empty);
            foreach (var e in showing) Assert.That(DebriefMarks.Showing(e, 0f, out _), Is.True);
        }

        // ------------------------------------------------------------------ graphs

        [Test]
        public void AGraphSamplesTheJetAcrossTheMatchThenStopsAtItsDeath()
        {
            var dead = _debrief.Jets.First(j => j.DeathTick >= 0);
            var values = new List<float>();
            _marks.Graph(dead.Id, DebriefQuantity.Energy, 100, values);
            Assert.That(values, Has.Count.EqualTo(100));
            Assert.That(values[0], Is.EqualTo(dead.Samples[0].Energy));
            for (int i = 0; i < values.Count; i++)
            {
                double tick = (double)_debrief.Ticks * i / 99;
                if (tick > dead.DeathTick) Assert.That(values[i], Is.NaN, "nothing after it went down");
                else Assert.That(values[i], Is.EqualTo(_debrief.JetAt(dead.Id, tick).Energy).Within(1e-3f));
            }
            _marks.Graph(dead.Id, DebriefQuantity.Speed, 100000, values);
            Assert.That(values, Has.Count.EqualTo(DebriefMarks.MaxGraphColumns));
        }

        [Test]
        public void EachQuantityIsReadFromItsSample()
        {
            var s = new JetSample { Speed = 200f, Position = new Vector3(0, 3000, 0), G = 6.25f, Energy = 5100f };
            Assert.That(DebriefMarks.Value(s, DebriefQuantity.Speed), Is.EqualTo(200f));
            Assert.That(DebriefMarks.Value(s, DebriefQuantity.Height), Is.EqualTo(3000f));
            Assert.That(DebriefMarks.Value(s, DebriefQuantity.G), Is.EqualTo(6.25f));
            Assert.That(DebriefMarks.Value(s, DebriefQuantity.Energy), Is.EqualTo(5100f));
            Assert.That(DebriefMarks.Readout(200f, DebriefQuantity.Speed), Is.EqualTo("389 kt"));
            Assert.That(DebriefMarks.Readout(6.25f, DebriefQuantity.G), Is.EqualTo("6.3 g").Or.EqualTo("6.2 g"));
            Assert.That(DebriefMarks.Readout(5100f, DebriefQuantity.Energy), Is.EqualTo("5,100 m"));
        }

        [TestCase(1f, 0.5f)]
        [TestCase(7f, 2f)]
        [TestCase(1800f, 500f)]
        [TestCase(4000f, 1000f)]
        [TestCase(0.03f, 0.01f)]
        public void StepsAreOneTwoOrFiveTimesAPowerOfTen(float span, float step) =>
            Assert.That(DebriefMarks.NiceStep(span), Is.EqualTo(step).Within(step * 1e-4f));

        [Test]
        public void AScaleHoldsEveryValueOnRoundNumbers()
        {
            foreach (DebriefQuantity q in Enum.GetValues(typeof(DebriefQuantity)))
            {
                var (min, max, step) = _marks.Range(q, 0, 1);
                Assert.That(max, Is.GreaterThan(min));
                foreach (int j in new[] { 0, 1 })
                    foreach (var s in _debrief.Jets[j].Samples)
                        Assert.That(DebriefMarks.Value(s, q), Is.InRange(min, max), q.ToString());
                // Round in the units it is read in: the speed scale is on round knots.
                float k = DebriefMarks.UnitOf(q).Factor;
                double s0 = step * k;
                Assert.That(Math.Abs(min * k / s0 - Math.Round(min * k / s0)), Is.LessThan(1e-3), "the bottom is a whole step");
                Assert.That(Math.Abs(max * k / s0 - Math.Round(max * k / s0)), Is.LessThan(1e-3), "the top is a whole step");
                Assert.That(DebriefMarks.NiceStep((max - min) * k * 0.999f), Is.LessThanOrEqualTo((float)s0 * 1.001f));
            }
            var g = _marks.Range(DebriefQuantity.G, 0);
            Assert.That(g.Min, Is.LessThanOrEqualTo(0f));
            Assert.That(g.Max, Is.GreaterThanOrEqualTo(1f));
            // Two jets' energy share one scale: it holds both.
            var both = _marks.Range(DebriefQuantity.Energy, 0, 1);
            var one = _marks.Range(DebriefQuantity.Energy, 0);
            Assert.That(both.Min, Is.LessThanOrEqualTo(one.Min));
            Assert.That(both.Max, Is.GreaterThanOrEqualTo(one.Max));
        }

        [Test]
        public void AValueSitsOnTheGraphByItsScale()
        {
            Assert.That(DebriefMarks.GraphY(0f, 0f, 100f, 50f), Is.EqualTo(0f));
            Assert.That(DebriefMarks.GraphY(50f, 0f, 100f, 50f), Is.EqualTo(25f));
            Assert.That(DebriefMarks.GraphY(100f, 0f, 100f, 50f), Is.EqualTo(50f));
            Assert.That(DebriefMarks.GraphY(200f, 0f, 100f, 50f), Is.EqualTo(50f), "clamped");
            Assert.That(DebriefMarks.GraphY(5f, 3f, 3f, 50f), Is.EqualTo(0f), "a flat scale");
        }

        [Test]
        public void ASecondJetIsComparedThenNone()
        {
            var p = new DebriefPlayer(_debrief, 1);
            Assert.That(p.CompareJet, Is.EqualTo(-1));
            var seen = new List<int>();
            for (int i = 0; i < _debrief.Jets.Count; i++) { p.CycleCompare(); seen.Add(p.CompareJet); }
            Assert.That(seen, Is.EqualTo(new[] { 0, 2, 3, -1 }), "every jet but the followed one, then none");
            p.CycleCompare();
            Assert.That(p.CompareJet, Is.EqualTo(0));
            p.Follow(0);
            Assert.That(p.CompareJet, Is.EqualTo(-1), "a jet is not compared with itself");
            Assert.That(p.ShowMarkers && p.ShowGraphs && p.ShowLog, Is.True, "all on by default");
        }
    }
}
