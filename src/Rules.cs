using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeathLottery
{
    internal enum Prize { Resurrection, LifeInsurance, LastWill, FuneralTax, HungryMonster, Coffin, Nothing, ExquisiteCorpse }
    internal enum Phase { Idle, Waiting, Spinning, Result }
    internal enum Mood { None, Good, Bad }

    internal static class Rules
    {
        // The dial turns for Roll seconds, then the winning wedge lights up for Shine before the card.
        internal const double Wait = 10, Roll = 6, Shine = 1, Spin = Roll + Shine, Card = 3.5, Hold = 45;
        internal static readonly int[] Defaults = { 4, 10, 17, 15, 10, 17, 22, 5 };
        static readonly int[] FirstDefaults = { 4, 10, 17, 18, 10, 17, 22, 2 };

        // Settings files keep the defaults they were written with. True while a file still documents and holds the
        // rates of 1.0.4 and older, untouched. The next save documents the new defaults, so this happens once.
        internal static bool HasFirstRates(string file) => FirstDefaults.Select((w, i) => Regex.IsMatch(file,
            $@"^# Default value: {w}\r?\n(#.*\n)*{(Prize)i}Chance = {w}\r?$", RegexOptions.Multiline)).All(x => x);
        internal static int BiteDamage(int hp) => hp <= 10 ? 0 : Math.Min(2, hp - 10);

        internal static bool Autopilot(bool inView, double now, double lastInput) =>
            !inView || Age(now, lastInput) >= 3;
        internal static bool CanBite(bool held, double now, double lastBite) =>
            !held && Age(now, lastBite) >= 3;

        internal static double Angle(double stop, double seconds)
        {
            double remaining = 1 - Math.Max(0, Math.Min(1, seconds / Roll));
            return (1440 + stop) * (1 - remaining * remaining * remaining);
        }
        internal static Mood MoodOf(Prize prize) => prize switch
        {
            Prize.Nothing => Mood.None,
            Prize.FuneralTax => Mood.Bad,
            Prize.HungryMonster => Mood.Bad,
            Prize.Coffin => Mood.Bad,
            _ => Mood.Good
        };
        // A prize that could not be applied gets a neutral card, good or bad.
        internal static Mood MoodOf(Outcome result) => result switch
        {
            Outcome.Revived => Mood.Good,
            Outcome.Paid => Mood.Good,
            Outcome.Ghost => Mood.Good,
            Outcome.Loose => Mood.Good,
            Outcome.Taxed => Mood.Bad,
            Outcome.Called => Mood.Bad,
            Outcome.Trapped => Mood.Bad,
            _ => Mood.None
        };
        // Seconds into the tune: normal speed while waiting, then 38% faster after a two-second ramp.
        internal static double TunePosition(Phase phase, double waited, double age)
        {
            age = Math.Max(0, age);
            return phase == Phase.Waiting ? age : waited + age + .38 * (age < 2 ? age * age / 4 : age - 1);
        }
        // How loud and bright the tune is, 0 to 1: it creeps in, simmers while waiting and swells during the spin.
        internal static double Swell(Phase phase, double waited, double age)
        {
            static double Ease(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
            static double Simmer(double t) => .4 * Ease(t / 1.5) + .15 * Ease((t - 1.5) / 8);
            if (phase == Phase.Waiting) return Simmer(age);
            double from = Simmer(waited);
            return (from + (1 - from) * Ease(age / 3)) * Math.Max(0, Math.Min(1, (Roll - age) / .06));
        }
        internal static int Pegs(double angle) => (int)Math.Floor(angle / 30 + .5);
        internal static bool AcceptSpin(Phase phase, int serial, int requested, int actor, int sender, bool disabled, bool test, double age) =>
            phase == Phase.Waiting && serial == requested && actor == sender && (disabled || test) && age < Wait;
        internal static int Insurance(int levels, int cap) => Math.Min(cap, 3 + Math.Max(0, levels));
        internal static int Tax(int extractedK, int walletK, int percent) =>
            extractedK <= 0 || walletK <= 0 ? 0 : Math.Min(walletK, Math.Max(1, (int)Math.Ceiling(extractedK * (double)percent / 100)));

        // PhotonNetwork.Time wraps at the unsigned millisecond boundary.
        internal static double Age(double now, double then)
        {
            const double cycle = 4294967.296;
            double delta = now - then;
            return delta < -cycle / 2 ? delta + cycle : delta > cycle / 2 ? delta - cycle : delta;
        }
    }

    // Geometry and draw share the same cumulative angles, clockwise from noon.
    internal sealed class Wheel
    {
        internal readonly int[] Weights, Kinds;
        internal readonly double[] Edges;
        internal readonly int Total;
        internal int Length => Kinds.Length;
        internal double Width(int i) => Edges[i + 1] - Edges[i];
        internal double Axis(int i) => Edges[i] + Width(i) / 2;

        internal Wheel(int[] weights)
        {
            Weights = weights.Select(x => Math.Max(0, Math.Min(100, x))).ToArray();
            if (Weights.Sum() == 0) Weights[(int)Prize.Nothing] = 1;
            int most = Array.IndexOf(Weights, Weights.Max());
            if (Weights.Sum() == Weights[most])
                Weights[most == (int)Prize.Nothing ? (int)Prize.LifeInsurance : (int)Prize.Nothing] = Weights[most];
            Total = Weights.Sum();
            int[] copies = Weights.Select(w => 100*w > 12*Total ? 2 : w > 0 ? 1 : 0).ToArray();
            // The only impossible circle is two kinds with a 2:1 split. Split the thin one too.
            if (copies[most] * 2 > copies.Sum()) copies[Array.IndexOf(copies, 1)]++;
            Kinds = new int[copies.Sum()];
            int pos = 0;
            foreach (int kind in Enumerable.Range(0, copies.Length).OrderByDescending(i => copies[i]))
                for (int j = 0; j < copies[kind]; j++)
                {
                    if (pos >= Length) pos = 1;
                    Kinds[pos] = kind;
                    pos += 2;
                }
            if (Weights.SequenceEqual(Rules.Defaults))
                Kinds = new[] { 0, 4, 2, 6, 3, 5, 7, 1, 6, 2, 5, 3 };
            Edges = new double[Length + 1];
            double Arc(int k) => 360d * Weights[k] / Total / copies[k];
            Edges[0] = -Arc(Kinds[0]) / 2;
            for (int i = 0; i < Length; i++) Edges[i+1] = Edges[i] + Arc(Kinds[i]);
            Edges[Length] = Edges[0] + 360;
        }

        // The other prizes keep their proportions. Unchanged if nothing but Nothing would remain.
        internal Wheel Without(Prize kind)
        {
            var rest = Weights.ToArray();
            rest[(int)kind] = 0;
            return rest.Where((w, i) => w > 0 && i != (int)Prize.Nothing).Any() ? new Wheel(rest) : this;
        }

        internal int At(double angle)
        {
            angle %= 360;
            if (angle < Edges[0]) angle += 360;
            if (angle >= Edges[Length]) angle -= 360;
            for (int i = 1; i < Length; i++) if (angle < Edges[i]) return i - 1;
            return Length - 1;
        }

        internal int Draw(Random random) => At(random.NextDouble() * 360);
        internal double Stop(int index, Random random) =>
            (Edges[index] + (.08 + .84 * random.NextDouble()) * Width(index) + 360) % 360;
    }

    internal sealed class DeathQueue<T>
    {
        readonly Queue<T> pending = new Queue<T>();
        readonly Dictionary<string, int> spent = new Dictionary<string, int>();
        internal int Used { get; private set; }
        internal int Spent(string player) => spent.TryGetValue(player, out int n) ? n : 0;
        internal int Count => pending.Count;
        internal double? HeldSince { get; private set; }
        internal bool Admit(T item, int limit, bool last, bool allowLast, double now, string player = "", int each = int.MaxValue)
        {
            if (Used >= limit || Spent(player) >= each || (last && !allowLast)) return false;
            Used++;
            spent[player] = Spent(player) + 1;
            pending.Enqueue(item);
            if (last) Hold(now);
            return true;
        }
        internal void Hold(double now) => HeldSince ??= now;
        internal T Next() => pending.Dequeue();
        internal bool Holding(double now) => HeldSince.HasValue && Rules.Age(now, HeldSince.Value) < Rules.Hold;
        internal void Release() => HeldSince = null;
        internal void ResetCount()
        {
            Used = 0;
            spent.Clear();
        }
    }

    /// <summary>
    /// Who sees a wheel while alive. A death nearby makes a witness, even if the wheel only starts later in the queue.
    /// Someone who finds the head before the spin joins in. Nobody joins or leaves a wheel that already turns.
    /// </summary>
    internal sealed class Audience
    {
        internal const float Range = 15;
        readonly HashSet<int> near = new HashSet<int>();
        int serial = -1;
        bool seated;

        internal void Death(int actor, bool close)
        {
            if (close) near.Add(actor);
            else near.Remove(actor);
        }

        internal bool Sees(int wheel, int actor, Phase phase, bool always, Func<bool> finds)
        {
            if (phase == Phase.Idle) return false;
            if (serial != wheel) { serial = wheel; seated = false; }
            return seated = seated || always || near.Contains(actor) || phase == Phase.Waiting && finds();
        }
    }
}
