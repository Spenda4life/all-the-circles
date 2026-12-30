using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Intrinsics;
using AllTheCircles.Sim;
using V = System.Runtime.Intrinsics.Vector256<float>;

namespace AllTheCircles.Gens.P9
{
    /// <summary>
    /// What a pilot has learned about positions in its jet against that jet: a small network, from the fight as both can see it
    /// to the odds of winning from there (as a logit), trained on fights flown (tools/Arena/learn.py). One for each pairing.
    /// </summary>
    public sealed class Net
    {
        public const int In = 28;
        private readonly float[][] _w; private readonly float[][] _b; private readonly int[] _n;
        private static readonly ConcurrentDictionary<string, Net> All = new ConcurrentDictionary<string, Net>();

        /// <summary>The network of a numbered set for a pairing, from tools/Arena/nets/ID/RX.txt.</summary>
        public static Net Of(int id, string pairing) => All.GetOrAdd($"tools/Arena/nets/{id}/{pairing}.txt", f => new Net(File.ReadAllText(f)));

        private Net(string text)
        {
            var v = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int k = 0, layers = int.Parse(v[k++]);
            _n = new int[layers + 1]; for (int i = 0; i <= layers; i++) _n[i] = int.Parse(v[k++]);
            if (_n[0] != In) throw new InvalidDataException("inputs");
            _w = new float[layers][]; _b = new float[layers][];
            float Next() => float.Parse(v[k++], CultureInfo.InvariantCulture);
            for (int l = 0; l < layers; l++)
            {
                _w[l] = new float[_n[l] * _n[l + 1]]; _b[l] = new float[_n[l + 1]];
                for (int i = 0; i < _w[l].Length; i++) _w[l][i] = Next(); // by output, then input
                for (int i = 0; i < _b[l].Length; i++) _b[l][i] = Next();
            }
        }

        public V Eval(ReadOnlySpan<V> x)
        {
            Span<V> a = stackalloc V[64], b = stackalloc V[64];
            x.CopyTo(a);
            for (int l = 0; l < _w.Length; l++)
            {
                int n = _n[l], m = _n[l + 1]; var w = _w[l];
                for (int o = 0, k = 0; o < m; o++)
                {
                    V s = Vector256.Create(_b[l][o]);
                    for (int i = 0; i < n; i++) s += a[i] * Vector256.Create(w[k++]);
                    b[o] = l < _w.Length - 1 ? Vector256.Max(s, s * Vector256.Create(0.05f)) : s;
                }
                b.CopyTo(a);
            }
            return a[0];
        }

        /// <summary>What doesn't change in a few seconds: missiles left, what each has been hit, the time.</summary>
        public struct Stores
        {
            public float Mine, Theirs, Whole, TheirWhole, Time;
            public Stores(World w, Aircraft me, Aircraft foe) { Mine = me.Missiles * 0.25f; Theirs = foe.Missiles * 0.25f; Whole = me.Health * 0.01f; TheirWhole = foe.Health * 0.01f; Time = Math.Min(w.Time / 600f, 2f); }
        }

        internal static void Read(in Ghosts me, in Ghosts foe, in Stores s, Span<V> x)
        {
            V one = V.One;
            V3 to = foe.P - me.P;
            V d = Vector256.Max(to.Length(), one);
            V3 dir = to * (one / d), mine = me.Nose, theirs = foe.Nose, back = default(V3) - dir;
            V a = E.Acos(V3.Dot(mine, dir)), b = E.Acos(V3.Dot(theirs, back));
            V3 rel = foe.V - me.V;
            V open = V3.Dot(rel, dir);
            V3 across = rel - dir * open;
            V u = d * E.C(1f / 1000f);
            x[0] = a * E.C(1f / MathF.PI); x[1] = b * E.C(1f / MathF.PI);
            x[2] = one / (one + u); x[3] = Vector256.Min(u * E.C(0.25f), E.C(2f));
            x[4] = me.Speed * E.C(1f / me.Best) - one; x[5] = foe.Speed * E.C(1f / foe.Best) - one;
            V up = me.P.Y - foe.P.Y;
            x[6] = Limit(up * E.C(1f / 1500f));
            x[7] = Limit((up + (me.Speed * me.Speed - foe.Speed * foe.Speed) * E.C(1f / (2f * SimMath.G))) * E.C(1f / 3000f));
            x[8] = me.P.Y * E.C(1f / 5000f) - one;
            x[9] = Limit(open * E.C(-1f / 300f));
            x[10] = V3.Dot(me.U, dir); x[11] = V3.Dot(foe.U, back); x[12] = V3.Dot(me.F, foe.F);
            x[13] = me.F.Y; x[14] = foe.F.Y;
            x[15] = Vector256.Min(across.Length() / d * E.C(3f), E.C(2f));
            x[16] = Near(me, foe, to, mine, d); x[17] = Near(foe, me, default(V3) - to, theirs, d);
            x[18] = Foresight.Lock8(a, b); x[19] = Foresight.Lock8(b, a);
            x[20] = me.Load * E.C(1f / 9f); x[21] = foe.Load * E.C(1f / 9f);
            x[22] = E.C(s.Mine); x[23] = E.C(s.Theirs); x[24] = E.C(s.Whole); x[25] = E.C(s.TheirWhole); x[26] = E.C(s.Time);
            x[27] = a * b * E.C(1f / (MathF.PI * MathF.PI));
        }
        private static V Limit(V x) => Vector256.Min(Vector256.Max(x, E.C(-2f)), E.C(2f));
        private static V Near(in Ghosts s, in Ghosts t, in V3 to, in V3 nose, V d) => Foresight.Gun8(s, t, to, nose, d, 8f);

        /// <summary>For the recorder: the same picture of a moment, as plain numbers.</summary>
        public static void Read(World w, Aircraft me, Aircraft foe, Span<float> into)
        {
            Span<V> x = stackalloc V[In];
            Read(new Ghosts(new Ghost(me, true)), new Ghosts(new Ghost(foe, false)), new Stores(w, me, foe), x);
            for (int i = 0; i < In; i++) into[i] = x[i].GetElement(0);
        }
    }
}
