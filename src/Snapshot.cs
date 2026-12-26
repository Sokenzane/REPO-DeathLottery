using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeathLottery
{
    internal enum Outcome { Revived, Paid, Ghost, Taxed, Called, Trapped, Nothing, Alive, Left, NoHead, Unsafe, Empty, Broke, NoEnemy, NoLoot, Error, Loose, Wipe, Claimed }
    internal enum Place { None, Machine, Safe, Dealer }

    internal sealed class Mark
    {
        public int Id;
        public bool Corpse;
        public int Seconds = 60;
        public Place Place;
        public Vector3 Pos;
        public double Start;
    }

    internal sealed class Snapshot
    {
        public int Level, Revision, Left, Jackpots, Serial, Actor, Index, Amount, Extracted, Tune;
        // Open: every living player sees the wheel, not only the witnesses.
        public bool Enabled, Open, Test, Held;
        public int[] Weights = Rules.Defaults;
        public double Stop, Waited;
        internal Wheel Dial;
        internal Wheel Layout => Dial ??= new Wheel(Weights);
        internal void Use(Wheel wheel)
        {
            Dial = wheel;
            Weights = wheel.Weights;
        }
        public string Name = "", Monster = "", Valuable = "";
        public Phase Phase;
        public double Start;
        public Outcome Result;
        public List<Mark> Ghosts = new List<Mark>(), Traps = new List<Mark>(), Pings = new List<Mark>();
        internal double Age => Rules.Age(Manager.Clock, Start);
        internal int Kind => Layout.Kinds[Index];
    }

    /// <summary>
    /// The host's snapshot as plain arrays. Do not use JsonUtility for it: Unity's serializer leaves out lists of
    /// types from a plugin assembly without any error, so other players never received ghosts, traps or pings.
    /// </summary>
    internal static class Wire
    {
        const int Head = 18, MarkInts = 4, MarkNumbers = 4, MaxMarks = 4096;

        internal static object[] Pack(Snapshot s)
        {
            var ints = new List<int>
            {
                s.Revision, s.Left, s.Jackpots, s.Serial, s.Actor, s.Index, s.Amount, s.Extracted, s.Tune,
                // 1 and 2 both mean enabled to 1.0.5 and older, which show every wheel to everyone.
                !s.Enabled ? 0 : s.Open ? 1 : 2, s.Test ? 1 : 0, s.Held ? 1 : 0, (int)s.Phase, (int)s.Result,
                s.Weights.Length, s.Ghosts.Count, s.Traps.Count, s.Pings.Count
            };
            ints.AddRange(s.Weights);
            var numbers = new List<double> { s.Stop, s.Waited, s.Start };
            foreach (var m in s.Ghosts.Concat(s.Traps).Concat(s.Pings))
            {
                ints.Add(m.Id); ints.Add(m.Corpse ? 1 : 0); ints.Add(m.Seconds); ints.Add((int)m.Place);
                numbers.Add(m.Pos.x); numbers.Add(m.Pos.y); numbers.Add(m.Pos.z); numbers.Add(m.Start);
            }
            return new object[] { ints.ToArray(), numbers.ToArray(), new[] { s.Name ?? "", s.Monster ?? "", s.Valuable ?? "" } };
        }

        /// <summary>Null when the arrays do not fit together or hold values out of range.</summary>
        internal static Snapshot Unpack(int level, int[] ints, double[] numbers, string[] texts)
        {
            if (ints.Length < Head || texts.Length != 3 || texts.Any(x => x == null)) return null;
            int weights = ints[14], ghosts = ints[15], traps = ints[16], pings = ints[17];
            if (weights != Rules.Defaults.Length || new[] { ghosts, traps, pings }.Any(x => x < 0 || x > MaxMarks)) return null;
            int marks = ghosts + traps + pings;
            if (ints.Length != Head + weights + marks * MarkInts || numbers.Length != 3 + marks * MarkNumbers ||
                numbers.Any(x => double.IsNaN(x) || double.IsInfinity(x)) ||
                !Enum.IsDefined(typeof(Phase), ints[12]) || !Enum.IsDefined(typeof(Outcome), ints[13])) return null;
            var s = new Snapshot
            {
                Level = level, Revision = ints[0], Left = ints[1], Jackpots = ints[2], Serial = ints[3], Actor = ints[4],
                Index = ints[5], Amount = ints[6], Extracted = ints[7], Tune = ints[8],
                Enabled = ints[9] != 0, Open = ints[9] == 1, Test = ints[10] != 0, Held = ints[11] != 0,
                Phase = (Phase)ints[12], Result = (Outcome)ints[13],
                Weights = ints.Skip(Head).Take(weights).ToArray(),
                Stop = numbers[0], Waited = numbers[1], Start = numbers[2],
                Name = texts[0], Monster = texts[1], Valuable = texts[2]
            };
            int i = Head + weights, n = 3;
            foreach (var (list, count) in new[] { (s.Ghosts, ghosts), (s.Traps, traps), (s.Pings, pings) })
                for (int k = 0; k < count; k++)
                {
                    var m = new Mark { Id = ints[i++], Corpse = ints[i++] != 0, Seconds = ints[i++], Place = (Place)ints[i++] };
                    if (!Enum.IsDefined(typeof(Place), m.Place)) return null;
                    m.Pos = new Vector3((float)numbers[n++], (float)numbers[n++], (float)numbers[n++]);
                    m.Start = numbers[n++];
                    list.Add(m);
                }
            return s;
        }
    }
}
