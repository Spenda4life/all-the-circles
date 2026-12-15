using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>How an event's mark looks on the debrief's timeline: one shape per kind (issue #138).</summary>
    public enum MarkShape { Tick, Triangle, Diamond, Ring, Dot, Square, Cross, Star, Flame, Flag, Break, HollowDiamond, Plus, Arrow }

    /// <summary>What the debrief's graphs plot for a jet.</summary>
    public enum DebriefQuantity { Speed, Height, G, Energy }

    /// <summary>One line of the event log: time, who, what.</summary>
    public readonly struct DebriefLogLine
    {
        public readonly string Time, Who, What;
        public DebriefLogLine(string time, string who, string what) { Time = time; Who = who; What = what; }
        public override string ToString() => $"{Time}  {Who}  {What}";
    }

    /// <summary>
    /// What the debrief viewer draws over the playback (issue #138, part 3 of #131), without the engine: the timeline's
    /// event markers and which of them fall under a pixel, the 3D animations each event shows while the playhead is near it,
    /// the event log's lines and where clicking one goes, and the per-jet graphs (speed, height, g and energy height) with
    /// their scales. The game's <c>DebriefScreen</c> and HUD only draw what this says.
    /// </summary>
    public sealed class DebriefMarks
    {
        /// <summary>Clicking a log entry or a marker seeks this many seconds before the event, so its animation plays.</summary>
        public const float LeadSeconds = 1f;
        /// <summary>Columns a graph is sampled at, at most (one value per column; docs/decisions.md, 2026-12-11).</summary>
        public const int MaxGraphColumns = 400;

        public readonly Debrief Debrief;
        /// <summary>Every event of the debrief, each with a marker, in time order.</summary>
        public readonly List<DebriefEvent> Markers;

        public DebriefMarks(Debrief debrief)
        {
            Debrief = debrief ?? throw new ArgumentNullException(nameof(debrief));
            Markers = new List<DebriefEvent>(debrief.Events);
            // Stable: events on one tick keep the order the match had them in.
            var order = new Dictionary<DebriefEvent, int>();
            for (int i = 0; i < Markers.Count; i++) order[Markers[i]] = i;
            Markers.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : order[a].CompareTo(order[b]));
        }

        // ------------------------------------------------------------------ markers

        public static MarkShape ShapeOf(DebriefEventKind kind) => kind switch
        {
            DebriefEventKind.GunBurst => MarkShape.Tick,
            DebriefEventKind.MissileLaunch => MarkShape.Triangle,
            DebriefEventKind.MissileHit => MarkShape.Diamond,
            DebriefEventKind.MissileDefeated => MarkShape.Ring,
            DebriefEventKind.Flares => MarkShape.Dot,
            DebriefEventKind.FlaresEmpty => MarkShape.Square,
            DebriefEventKind.Kill => MarkShape.Cross,
            DebriefEventKind.Collision => MarkShape.Star,
            DebriefEventKind.Flameout => MarkShape.Flame,
            DebriefEventKind.Dropped => MarkShape.Break,
            DebriefEventKind.BotTakeover => MarkShape.HollowDiamond,
            DebriefEventKind.Rejoined => MarkShape.Plus,
            DebriefEventKind.FlyingAgain => MarkShape.Arrow,
            _ => MarkShape.Flag,
        };

        /// <summary>A short name for the kind (the log's and the tooltip's).</summary>
        public static string KindName(DebriefEventKind kind) => kind switch
        {
            DebriefEventKind.GunBurst => "guns",
            DebriefEventKind.MissileLaunch => "missile",
            DebriefEventKind.MissileHit => "missile hit",
            DebriefEventKind.MissileDefeated => "missile defeated",
            DebriefEventKind.Flares => "flares",
            DebriefEventKind.FlaresEmpty => "out of flares",
            DebriefEventKind.Kill => "kill",
            DebriefEventKind.Collision => "mid-air",
            DebriefEventKind.Flameout => "flameout",
            DebriefEventKind.Dropped => "dropped out",
            DebriefEventKind.BotTakeover => "bot flies",
            DebriefEventKind.Rejoined => "back",
            DebriefEventKind.FlyingAgain => "flying again",
            _ => "match over",
        };

        /// <summary>The jet an event is about: who did it, else whom it was done to (a crash, a mid-air), else -1.</summary>
        public int JetOf(DebriefEvent e)
        {
            if (e.ActorId >= 0 && e.ActorId < Debrief.Jets.Count) return e.ActorId;
            if (e.TargetId >= 0 && e.TargetId < Debrief.Jets.Count) return e.TargetId;
            return -1;
        }

        /// <summary>The team an event's marker is coloured by (<see cref="JetOf"/>'s), or -1 (no jet: white).</summary>
        public int TeamOf(DebriefEvent e)
        {
            int j = JetOf(e);
            return j < 0 ? -1 : Debrief.Jets[j].Team;
        }

        /// <summary>A marker's x on a timeline <paramref name="width"/> pixels wide.</summary>
        public static float MarkerX(float seconds, float duration, float width) =>
            duration > 0f ? Math.Clamp(seconds / duration, 0f, 1f) * width : 0f;

        /// <summary>
        /// The markers within <paramref name="tolerance"/> pixels of <paramref name="x"/> on a timeline
        /// <paramref name="width"/> pixels wide, nearest first (ties in time order).
        /// </summary>
        public void Under(float x, float width, float tolerance, List<DebriefEvent> into)
        {
            into.Clear();
            float d = Debrief.Duration;
            var near = new List<(float Off, int Index)>();
            for (int i = 0; i < Markers.Count; i++)
            {
                float off = Math.Abs(MarkerX(Markers[i].Time, d, width) - x);
                if (off <= tolerance) near.Add((off, i));
            }
            near.Sort((a, b) => a.Off != b.Off ? a.Off.CompareTo(b.Off) : a.Index.CompareTo(b.Index));
            foreach (var (_, i) in near) into.Add(Markers[i]);
        }

        /// <summary>The index of the last marker at or before <paramref name="seconds"/>, or -1 (the log follows it).</summary>
        public int IndexAt(float seconds)
        {
            int lo = 0, hi = Markers.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (Markers[mid].Time <= seconds) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return found;
        }

        /// <summary>Where clicking an event takes the playhead: <see cref="LeadSeconds"/> before it.</summary>
        public static float SeekTime(DebriefEvent e) => Math.Max(0f, e.Time - LeadSeconds);

        /// <summary>Seeks the player to the event and follows its jet (paused or playing stays as it was).</summary>
        public void Go(DebriefPlayer player, DebriefEvent e)
        {
            player.Seek(SeekTime(e));
            int j = JetOf(e);
            if (j >= 0) player.Follow(j);
        }

        // ------------------------------------------------------------------ log

        public DebriefLogLine LogLine(DebriefEvent e)
        {
            int j = JetOf(e);
            string who = j < 0 ? "" : Debrief.Jets[j].Name ?? "";
            string what = e.Text ?? KindName(e.Kind);
            // The model's lines start with the actor's name; the log has it in its own column.
            if (who.Length > 0 && what.StartsWith(who, StringComparison.Ordinal))
            {
                string rest = what.Substring(who.Length).TrimStart();
                if (rest.StartsWith("[", StringComparison.Ordinal)) // "[Blue]" after the name
                {
                    int close = rest.IndexOf(']');
                    if (close >= 0) rest = rest.Substring(close + 1).TrimStart();
                }
                if (rest.StartsWith("'s ", StringComparison.Ordinal)) rest = rest.Substring(3);
                if (rest.Length > 0) what = rest;
            }
            if (e.Kind == DebriefEventKind.MatchOver) who = "";
            return new DebriefLogLine(DebriefPlayer.Clock(e.Time), who, what);
        }

        /// <summary>
        /// The first log line to show so the line at the playhead sits in a list of <paramref name="rows"/> rows: about a
        /// third of the way down, so what comes next shows too.
        /// </summary>
        public int LogTop(float seconds, int rows)
        {
            if (rows <= 0 || Markers.Count <= rows) return 0;
            int at = IndexAt(seconds);
            return Math.Clamp(at - rows / 3, 0, Markers.Count - rows);
        }

        // ------------------------------------------------------------------ animations

        /// <summary>
        /// How long an event's 3D animation lasts after its end, in match seconds: a burst's tracers while it fires and a
        /// moment after, a flash, flare puffs. A kill's marker stays to the end (infinity); an event with no animation, 0.
        /// </summary>
        public static float EffectSeconds(DebriefEventKind kind) => kind switch
        {
            DebriefEventKind.GunBurst => 0.3f,
            DebriefEventKind.MissileHit => 1.5f,
            DebriefEventKind.MissileDefeated => 1.5f,
            DebriefEventKind.Flares => 3f,
            DebriefEventKind.Kill => float.PositiveInfinity,
            DebriefEventKind.Collision => 2f,
            DebriefEventKind.Flameout => 3f,
            _ => 0f,
        };

        /// <summary>How long a kill flashes before its marker settles.</summary>
        public const float KillFlashSeconds = 1.5f;

        /// <summary>
        /// Whether an event's animation shows at <paramref name="now"/>, and how far through it is (0 at the event's end,
        /// 1 when it is over; a kill's runs over its flash, then stays at 1).
        /// </summary>
        public static bool Showing(DebriefEvent e, float now, out float age)
        {
            age = 0f;
            float last = EffectSeconds(e.Kind);
            if (last <= 0f) return false;
            float start = e.Tick / SimConfig.TickRate, end = e.EndTick / SimConfig.TickRate;
            if (now < start) return false;
            if (float.IsPositiveInfinity(last)) { age = Math.Min(1f, (now - start) / KillFlashSeconds); return true; }
            if (now > end + last) return false;
            age = now <= end ? 0f : (now - end) / last;
            return true;
        }

        /// <summary>The events whose animation shows at <paramref name="now"/>, in time order.</summary>
        public void Showing(float now, List<DebriefEvent> into)
        {
            into.Clear();
            foreach (var e in Markers)
            {
                if (e.Time > now) break;
                if (Showing(e, now, out _)) into.Add(e);
            }
        }

        // ------------------------------------------------------------------ graphs

        public static float Value(JetSample s, DebriefQuantity q) => q switch
        {
            DebriefQuantity.Speed => s.Speed,
            DebriefQuantity.Height => s.Height,
            DebriefQuantity.G => s.G,
            _ => s.Energy,
        };

        /// <summary>The units a quantity is read out in, and the factor from the sim's: speed in knots like the HUD.</summary>
        public static (string Unit, float Factor) UnitOf(DebriefQuantity q) => q switch
        {
            DebriefQuantity.Speed => ("kt", 1.94384f),
            DebriefQuantity.G => ("g", 1f),
            _ => ("m", 1f),
        };

        /// <summary>A readout: the value in its units ("412 kt", "6.3 g", "5,120 m").</summary>
        public static string Readout(float simValue, DebriefQuantity q)
        {
            var (unit, k) = UnitOf(q);
            float v = simValue * k;
            return q == DebriefQuantity.G ? $"{v:0.0} {unit}" : $"{v:#,0} {unit}";
        }

        /// <summary>A round step (1, 2 or 5 times a power of ten) that cuts <paramref name="span"/> into about four.</summary>
        public static float NiceStep(float span)
        {
            if (!(span > 0f) || float.IsInfinity(span)) return 1f;
            double raw = span / 4.0;
            double p = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double m = raw / p;
            double step = m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10;
            return (float)(step * p);
        }

        /// <summary>
        /// A graph's scale for the given jets' samples while they flew (in the sim's units): from a round number (in the units
        /// it is read in) at or under the lowest to one at or over the highest, never flat. g's scale always holds 0 and 1.
        /// </summary>
        public (float Min, float Max, float Step) Range(DebriefQuantity q, params int[] jets)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (int j in jets)
            {
                if (j < 0 || j >= Debrief.Jets.Count) continue;
                foreach (var s in Debrief.Jets[j].Samples)
                {
                    float v = Value(s, q);
                    if (float.IsNaN(v)) continue;
                    lo = Math.Min(lo, v);
                    hi = Math.Max(hi, v);
                }
            }
            if (lo > hi) { lo = 0f; hi = 1f; }
            if (q == DebriefQuantity.G) { lo = Math.Min(lo, 0f); hi = Math.Max(hi, 1f); }
            // Round in the units it is read in (knots for speed), then back to the sim's.
            float k = UnitOf(q).Factor;
            lo *= k; hi *= k;
            if (hi - lo < 1e-3f) { lo -= 0.5f; hi += 0.5f; }
            // Rounding out widens the span, and a wider span can call for a coarser step (8,000 ft on 2,000s rounds out to
            // 10,000, which reads in 5,000s): take the coarser one until the scale and its step agree.
            float step = NiceStep(hi - lo), bottom = lo, top = hi;
            for (int i = 0; i < 4; i++)
            {
                bottom = (float)Math.Floor(lo / step) * step;
                top = (float)Math.Ceiling(hi / step) * step;
                float again = NiceStep((top - bottom) * 0.999f);
                if (again <= step * 1.001f) break;
                step = again;
            }
            return (bottom / k, top / k, step / k);
        }

        /// <summary>
        /// A jet's quantity across the match, one value per column (<paramref name="columns"/>, at most
        /// <see cref="MaxGraphColumns"/>) at evenly spaced times from 0 to the end; NaN once it is down.
        /// </summary>
        public void Graph(int jet, DebriefQuantity q, int columns, List<float> into)
        {
            into.Clear();
            columns = Math.Clamp(columns, 2, MaxGraphColumns);
            var t = Debrief.Jets[jet];
            double end = Debrief.Ticks;
            for (int i = 0; i < columns; i++)
            {
                double tick = end * i / (columns - 1);
                if (t.DeathTick >= 0 && tick > t.DeathTick) { into.Add(float.NaN); continue; }
                into.Add(Value(Debrief.JetAt(jet, tick), q));
            }
        }

        /// <summary>A value's height on a graph <paramref name="height"/> pixels tall: 0 at the scale's bottom, clamped.</summary>
        public static float GraphY(float v, float min, float max, float height) =>
            max > min ? Math.Clamp((v - min) / (max - min), 0f, 1f) * height : 0f;
    }
}
