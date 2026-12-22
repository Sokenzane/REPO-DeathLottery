using System;
using System.Linq;
using System.Threading.Tasks;
using static System.Math;

namespace DeathLottery
{
    // Both wheel tunes are composed in code, once, away from the main thread.
    internal static class Tunes
    {
        static Task<float[][]> work;
        internal const int Count = 2;
        internal static void Prepare() => work ??= Task.Run(() => new[] { Level(Carnival()), Level(Primetime()) });
        internal static float[] Get(int tune)
        {
            Prepare();
            return work.Result[tune];
        }

        // Same loudness for both, with headroom.
        static float[] Level(double[] loop)
        {
            double mean = loop.Average();
            double gain = Min(.15 / Sqrt(loop.Average(x => (x-mean)*(x-mean))), .95 / loop.Max(x => Abs(x-mean)));
            return loop.Select(x => (float)((x-mean) * gain)).ToArray();
        }

        internal const int Hz = 44100;
        const double Tau = 2 * PI;
        static double F(double note) => 440 * Pow(2, (note - 69) / 12);

        sealed class Tape
        {
            internal readonly double[] Data; readonly Random rng = new Random(168);
            internal Tape(double seconds) => Data = new double[(int)Round(seconds * Hz)];
            // Tails wrap to the start, so the loop has no seam.
            internal void Add(double at, double length, Func<double, double> wave)
            {
                int start = (int)(at * Hz), n = (int)(length * Hz);
                for (int i = 0; i < n; i++)
                    Data[(start + i) % Data.Length] += wave((double)i / Hz) * Min(1, i / 60d) * Min(1, (n - i) / 200d);
            }
            internal double Noise() => rng.NextDouble() * 2 - 1;
            // Differenced twice: only the hiss is left.
            internal void Hiss(double at, double length, double gain, double decay)
            {
                double a = 0, b = 0;
                Add(at, length, t => { double n = Noise(), h = n - 2*a + b; b = a; a = n; return gain * h * Exp(-decay*t); });
            }
            internal void Echo(double delay, double gain)
            {
                var dry = (double[])Data.Clone(); int d = (int)(delay * Hz);
                for (int k = 1; k <= 3; k++) for (int i = 0; i < Data.Length; i++) Data[(i + k*d) % Data.Length] += dry[i] * Pow(gain, k);
            }
            internal void Mix(Tape other) { for (int i = 0; i < Data.Length; i++) Data[i] += other.Data[i]; }
        }

        // 1. A cursed fairground organ: minor waltz, 176 bpm.
        static double[] Carnival()
        {
            const double q = 60d / 176;
            var tape = new Tape(48 * q); var pipes = new Tape(48 * q);
            int[][] chords = {
                new[]{38,62,65,69}, new[]{33,62,65,69}, new[]{33,61,64,67}, new[]{40,61,64,67},
                new[]{33,61,64,67}, new[]{40,61,64,67}, new[]{38,62,65,69}, new[]{33,62,65,69},
                new[]{43,62,67,70}, new[]{38,62,67,70}, new[]{38,62,65,69}, new[]{33,62,65,69},
                new[]{40,62,64,68}, new[]{33,61,64,70}, new[]{38,62,65,69}, new[]{33,61,64,67} };
            for (int bar = 0; bar < 16; bar++)
            {
                double at = bar * 3 * q; var c = chords[bar];
                double bass = F(c[0]);
                tape.Add(at, q * 1.2, t => { double a = Tau*bass*t; return .30*Exp(-3.2*t)*(Sin(a) + .45*Sin(2*a) + .22*Sin(3*a) + .1*Sin(4*a)); });
                tape.Add(at, .16, t => .26*Sin(Tau*(52*t + 2.4*(1-Exp(-30*t))))*Exp(-20*t));
                for (int beat = 1; beat < 3; beat++)
                {
                    for (int k = 1; k < 4; k++)
                    {
                        double f = F(c[k]);
                        tape.Add(at + beat*q, q*.5, t => { double a = Tau*f*t; return .062*Exp(-5*t)*(Sin(a)+.4*Sin(2*a)+.25*Sin(3*a)+.12*Sin(5*a)); });
                    }
                    tape.Hiss(at + beat*q, .12, .018, 42);
                }
            }
            // bar by bar: note, length in beats
            double[][] tune = {
                new[]{74,1,77,1,81,1d}, new[]{80,1,81,2d}, new[]{79,1,76,1,73,1d}, new[]{75,1,76,2d},
                new[]{73,1,76,1,79,1d}, new[]{78,1,79,2d}, new[]{77,1,74,1,69,1d}, new[]{74,2,77,.5,79,.5},
                new[]{82,1,79,1,74,1d}, new[]{81,.5,82,.5,81,1,79,1d}, new[]{77,1,81,1,86,1d}, new[]{85,.5,86,.5,81,2d},
                new[]{80,1,83,1,86,1d}, new[]{85,1,82,1,79,1d}, new[]{77,1,76,.5,75,.5,74,1d}, new[]{74,1,69,1,73,1d} };
            for (int bar = 0; bar < 16; bar++)
            {
                double at = bar * 3 * q;
                for (int i = 0; i < tune[bar].Length; i += 2)
                {
                    double note = tune[bar][i], len = tune[bar][i+1] * q, f = F(note);
                    pipes.Add(at, len * .93, t =>
                    {
                        double wobble = .013 * Min(1, t*5) * Sin(Tau*6.1*t);
                        double a = Tau*f*t + f*wobble*.35, b = Tau*f*1.0045*t + f*wobble*.35;
                        return .115*Min(1, t*70)*(Sin(a) + .5*Sin(b) + .34*Sin(2*a) + .13*Sin(3*b) + .05*Sin(4*a) + .03*pipes.Noise()*Exp(-25*t));
                    });
                    if (bar >= 8) // the music box joins an octave up
                        pipes.Add(at, 1.1, t => .06*Exp(-5*t)*(Sin(Tau*2*f*t) + .35*Exp(-9*t)*Sin(Tau*5.4*f*t)));
                    at += len;
                }
            }
            // drum roll into the repeat
            for (int i = 0; i < 12; i++) tape.Hiss((45 + i*.25)*q, .07, .006 + .0016*i, 48);
            pipes.Echo(.115, .2);
            tape.Mix(pipes);
            return tape.Data;
        }

        // 2. Prime-time game show suspense: 128 bpm, four on the floor.
        static double[] Primetime()
        {
            const double q = 60d / 128, s = q / 4;
            var tape = new Tape(32 * q); var wet = new Tape(32 * q);
            int[] roots = { 45, 45, 41, 43, 45, 45, 38, 40 };
            int[][] chords = { new[]{57,60,64}, new[]{57,60,64}, new[]{57,60,65}, new[]{55,59,62}, new[]{57,60,64}, new[]{57,60,64}, new[]{57,62,65}, new[]{56,59,64} };
            double Saw(double phase, int n, double soft) { double r = 0; for (int k = 1; k <= n; k++) r += Sin(k*phase) / k * Exp(-soft*k); return r; }
            for (int bar = 0; bar < 8; bar++)
            {
                double at = bar * 4 * q; var c = chords[bar];
                for (int b = 0; b < 4; b++)
                {
                    if (bar < 7 || b < 2) tape.Add(at + b*q, .26, t => .50*Sin(Tau*(47*t + 3.4*(1-Exp(-32*t))))*Exp(-11*t));
                    if (b % 2 == 1 && bar < 7)
                        foreach (double d in new[]{0, .011, .023}) { double last = 0; tape.Add(at + b*q + d, .15, t => { double n = tape.Noise(), h = n - last; last = n; return .085*h*Exp(-(d > .02 ? 24 : 120)*t); }); }
                    tape.Hiss(at + (b+.5)*q, .11, .022, 38);
                    tape.Hiss(at + (b+.25)*q, .04, .009, 90);
                    tape.Hiss(at + (b+.75)*q, .04, .009, 90);
                }
                for (int e = 0; e < 8; e++)
                {
                    double f = F(roots[bar] + (e == 3 || e == 6 ? 12 : 0));
                    tape.Add(at + e*q/2, q*.45, t => .23*(e % 2 == 0 ? .75 : 1)*Exp(-4*t)*Saw(Tau*f*t, 9, .1 + 1.2*t));
                }
                for (int i = 0; i < 16; i++)
                {
                    double f = F(c[new[]{0,1,2,1}[i%4]] + 12 + (i%8 >= 4 ? 12 : 0));
                    wet.Add(at + i*s, s*1.7, t => { double a = Tau*f*t; return (i%4 == 0 ? .068 : .046)*Exp(-15*t)*(Sin(a)+.33*Sin(3*a)+.2*Sin(5*a)); });
                }
                // brass stabs
                double[] hits = bar % 2 == 0 ? new[]{0, .75} : bar == 7 ? new[]{0, 1, 1.5} : new[]{1.5, 2.5};
                foreach (double h in hits)
                    foreach (int note in c)
                    {
                        double f = F(note + 12);
                        wet.Add(at + h*q, .27, t => .042*Min(1,t*110)*Exp(-6*t)*(Saw(Tau*f*t, 8, .06+t) + Saw(Tau*f*1.006*t, 8, .06+t)));
                    }
            }
            // the hook, over the second half
            double[] hook = { 16,81,.75, 16.75,84,.75, 17.5,88,1, 18.75,87,.25, 19,88,.75, 20,86,.75, 20.75,84,.75, 21.5,81,2,
                              24,89,.75, 24.75,86,.75, 25.5,81,1, 26.75,84,.25, 27,86,.75, 28,88,.5, 28.5,83,.5, 29,80,.5, 29.5,76,.5, 30,88,1.5 };
            for (int i = 0; i < hook.Length; i += 3)
            {
                double f = F(hook[i+1]);
                wet.Add(hook[i]*q, hook[i+2]*q*.92, t => { double a = Tau*f*t + .1*Min(1,t*3)*Sin(36*t); return .085*Min(1,t*90)*(.35+.65*Exp(-5*t))*(Sin(a)+.45*Sin(2*a)+.3*Sin(3*a)+.12*Sin(5*a)); });
            }
            // fill and riser
            for (int i = 0; i < 8; i++) { double l = 0; int g = i; tape.Add((30 + i*.25)*q, .09, t => { double n = tape.Noise(), h = n - .6*l; l = n; return (.035+.012*g)*h*Exp(-32*t) + .12*Sin(Tau*190*t)*Exp(-34*t); }); }
            { double l = 0, len = 4*q; tape.Add(28*q, len, t => { double x = t/len, n = tape.Noise(); l += (n-l)*(.05+.7*x*x); return .06*x*x*(n-l); }); }
            wet.Echo(q*.75, .3);
            tape.Mix(wet);
            return tape.Data;
        }
    }
}
