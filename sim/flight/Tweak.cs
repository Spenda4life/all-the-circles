using System;
using System.Globalization;
using System.Linq;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>Trials only: JET_TWEAK="X.WingArea*1.1,R.PullShare=0.7,X.Lift*1.05" changes the jets' numbers at start (X radius, R rate).</summary>
    public static class Tweak
    {
        public static T Apply<T>(T on, string jet) where T : class
        {
            foreach (var p in (Environment.GetEnvironmentVariable("JET_TWEAK") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                int at = p.IndexOfAny(new[] { '*', '=' });
                string who = p[..1], name = p[2..at];
                float v = float.Parse(p[(at + 1)..], CultureInfo.InvariantCulture);
                bool times = p[at] == '*';
                if (who != jet) continue;
                if (name == "Lift" || name.StartsWith("Lift", StringComparison.Ordinal) && int.TryParse(name[4..], out _))
                {
                    if (on is not Airframe a) continue;
                    int from = name.Length > 4 ? int.Parse(name[4..]) : 0; // Lift5*1.1: from the sixth point on
                    a.Lift.Points = a.Lift.Points.Select((x, i) => i < from ? x : x * v).ToArray();
                    if (from == 0) a.Lift.Slope *= v;
                    continue;
                }
                var f = typeof(T).GetField(name);
                if (f == null) { if (typeof(Airframe).GetField(name) == null && typeof(FlyByWire).GetField(name) == null) throw new ArgumentException("no jet number " + name); continue; }
                if (f.FieldType == typeof(float)) f.SetValue(on, times ? (float)f.GetValue(on) * v : v);
                else if (f.FieldType == typeof(Derivative)) f.SetValue(on, Scale((Derivative)f.GetValue(on), v));
                else throw new ArgumentException(name + " is a " + f.FieldType);
            }
            return on;
        }

        private static Derivative Scale(Derivative d, float k) => new Derivative(d[0] * k, d[1] * k, d[2] * k, d[3] * k);
    }
}
