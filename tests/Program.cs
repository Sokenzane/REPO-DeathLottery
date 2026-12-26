using System;
using System.Linq;
using DeathLottery;

static void Check(bool test, string message)
{
    if (!test) throw new Exception(message);
}

var random = new Random(168);
int cases = 0;
void Verify(int[] weights)
{
    var dial = new Wheel(weights);
    Check(dial.Length >= 4 && dial.Length <= 16, "size");
    var widths = new double[8];
    var copies = new int[8];
    for (int j = 0; j < dial.Length; j++)
    {
        int kind = dial.Kinds[j];
        Check(kind != dial.Kinds[(j+1) % dial.Length], "adjacent");
        widths[kind] += dial.Width(j);
        copies[kind]++;
        Check(dial.At(dial.Edges[j]+.0001) == j && dial.At(dial.Edges[j+1]-.0001) == j, "edge");
        double stop = dial.Stop(j, random);
        double offset = Math.Abs(Math.IEEERemainder(stop - dial.Axis(j), 360));
        Check(offset <= dial.Width(j)*.42 + 1e-10, "clearance");
        Check(dial.At((float)Rules.Angle(stop, Rules.Spin)) == j, "rendered landing");
    }
    if (weights.Count(x => x > 0) >= 2) Check(weights.SequenceEqual(dial.Weights), "preserve");
    for (int k = 0; k < 8; k++)
    {
        Check(Math.Abs(widths[k]*dial.Total - dial.Weights[k]*360) < 1e-8, "area");
        if (dial.Weights[k]*100 > dial.Total*12) Check(copies[k] == 2, "split");
    }
    Check((widths[0] > 0) == (weights[0] > 0), "Resurrection eligibility");
    cases++;
}
int[] input = new int[8];
for (int value = 0; value < 823543; value++)
{
    int rest = value;
    for (int j = 0; j < 7; j++) { input[j] = rest % 7; rest /= 7; }
    Verify(input);
}
for (int value = 0; value < 65536; value++)
{
    int[] edge = {0, 1, 12, 100};
    for (int j = 0; j < 8; j++) input[j] = edge[(value >> (j*2)) & 3];
    Verify(input);
}
var wheel = new Wheel(Rules.Defaults);
Check(wheel.Total == 100 && wheel.Length == 12 && wheel.Weights.SequenceEqual(new[]{4,10,17,15,10,17,22,5}), "rates");
Check(new Wheel(new int[8]).Weights.SequenceEqual(new[]{0,1,0,0,0,0,1,0}), "empty fallback");
Check(new Wheel(new[]{0,0,0,0,0,0,0,93}).Weights.SequenceEqual(new[]{0,0,0,0,0,0,93,93}), "single fallback");
var threshold = new Wheel(new[]{12,13,75,0,0,0,0,0});
Check(threshold.Kinds.Count(k=>k==0)==1 && threshold.Kinds.Count(k=>k==1)==2, "strict split threshold");
Check(!Rules.Autopilot(true, 5.99, 3) && Rules.Autopilot(true, 6, 3) && Rules.Autopilot(false, 3, 3), "control handoff");
Check(!Rules.CanBite(true, 12, 3) && !Rules.CanBite(false, 5.99, 3) && Rules.CanBite(false, 6, 3), "bite gating");
foreach (double start in new[]{0d, 3000000d, 4294967d})
    Check(Rules.CanBite(false, start, start - 10), "immediate bite");
Check(!Rules.CanBite(false, 1, 4294966) && Rules.CanBite(false, 2, 4294966), "bite wrap");
Check(wheel.Kinds.SequenceEqual(new[] {0,4,2,6,3,5,7,1,6,2,5,3}), "art order");
foreach (var dial in new[] { wheel, new Wheel(new[]{100,1,0,0,0,0,0,0}), new Wheel(new[]{12,10,78,0,0,0,0,0}) })
{
    Verify(dial.Weights);
    var hits = new int[dial.Length];
    var mean = new double[dial.Length];
    for (int i = 0; i < 500000; i++)
    {
        int j = dial.Draw(random);
        double stop = dial.Stop(j,random);
        hits[j]++;
        mean[j] += Math.IEEERemainder(stop-dial.Axis(j),360)/dial.Width(j);
        Check(dial.At(stop) == j, "stop");
    }
    for (int j = 0; j < hits.Length; j++)
    {
        double expected = 500000 * dial.Width(j)/360;
        Check(Math.Abs(hits[j]-expected) < 5*Math.Sqrt(expected), "weighted draw");
        Check(Math.Abs(mean[j]) < 1.3*Math.Sqrt(hits[j]), "stop bias");
        double last = 0;
        for (int frame = 0; frame <= 60 * Rules.Spin; frame++)
        {
            double a = Rules.Angle(dial.Axis(j), frame / 60d);
            Check(a >= last, "reverse movement");
            last = a;
        }
        Check(dial.At(last) == j, "landing");
    }
}
for (int i = 0; i < 60; i++)
    Check(Rules.Pegs(30*i+14.999) == i && Rules.Pegs(30*i+15.001) == i+1, "peg");
for (int hp = 0; hp <= 100; hp++)
    Check(hp - Rules.BiteDamage(hp) == Math.Min(hp,Math.Max(10,hp-2)), "bite floor");
Check(Rules.AcceptSpin(Phase.Waiting, 4, 4, 7, 7, true, false, 9.9), "valid request");
Check(!Rules.AcceptSpin(Phase.Waiting, 4, 4, 7, 8, true, false, 2), "wrong sender");
Check(!Rules.AcceptSpin(Phase.Waiting, 4, 3, 7, 7, true, false, 2), "stale serial");
Check(!Rules.AcceptSpin(Phase.Spinning, 4, 4, 7, 7, true, false, 2), "duplicate request");
Check(!Rules.AcceptSpin(Phase.Waiting, 4, 4, 7, 7, false, false, 2), "revived");
Check(!Rules.AcceptSpin(Phase.Waiting, 4, 4, 7, 7, true, false, 10), "late request");
var q = new DeathQueue<int>();
Check(q.Admit(8, 3, false, true, 0) && !q.Holding(0), "first");
Check(q.Admit(9, 3, false, true, 2) && q.Admit(7, 3, true, true, 3), "queue");
Check(!q.Admit(4, 3, true, true, 4) && q.Used == 3 && q.Count == 3, "cap");
Check(q.Next() == 8 && q.Next() == 9 && q.Next() == 7, "order");
Check(q.Holding(47.999) && !q.Holding(48), "timeout");
q.Release();
q.ResetCount();
Check(!q.Admit(2, 1, true, false, 0) && q.Used == 0 && !q.Holding(0), "opt out");
Check(q.Admit(2, 1, true, true, 4294966) && q.Holding(4) && !q.Holding(45), "Photon wrap");
q.Release();
Check(!q.Holding(5), "revived");
var seats = new DeathQueue<int>();
Check(seats.Admit(1,3,false,true,0,"a",1) && !seats.Admit(1,3,false,true,1,"a",1) && seats.Used == 1, "one spin each");
Check(!seats.Admit(1,3,true,true,2,"a",1) && !seats.Holding(2), "no hold without a spin of your own");
Check(seats.Admit(2,3,false,true,3,"b",1) && seats.Admit(3,3,false,true,4,"c",1) && !seats.Admit(4,3,false,true,5,"d",1), "team cap");
seats.ResetCount();
Check(seats.Admit(1,3,false,true,6,"a",2) && seats.Admit(1,3,false,true,7,"a",2) && !seats.Admit(1,3,false,true,8,"a",2), "two each");
for (int i = 0; i < Tunes.Count; i++)
{
    var tune = Tunes.Get(i);
    Check(tune.Length > 14*Tunes.Hz && tune.All(x => Math.Abs(x) <= .951) && Math.Abs(tune[0]-tune[^1]) < .01, "tune " + i);
}
Check(Rules.TunePosition(Phase.Waiting, 0, 3) == 3 && Math.Abs(Rules.TunePosition(Phase.Spinning, 3, 2) - 5.38) < 1e-9 &&
      Math.Abs(Rules.TunePosition(Phase.Spinning, 3, 4) - 8.14) < 1e-9, "tune position");
Check(Rules.Angle(77, Rules.Roll) == 1517 && Rules.Angle(77, Rules.Spin) == 1517 && Rules.Angle(77, Rules.Roll - 2) > 1517 - 60, "slow finish, then still");
Check(Enumerable.Range(0, 8).Select(i => Rules.MoodOf((Prize)i)).SequenceEqual(new[]{Mood.Good,Mood.Good,Mood.Good,Mood.Bad,Mood.Bad,Mood.Bad,Mood.None,Mood.Good}) &&
      Rules.MoodOf(Outcome.NoHead) == Mood.None && Rules.MoodOf(Outcome.Taxed) == Mood.Bad && Rules.MoodOf(Outcome.Loose) == Mood.Good, "moods");
Check(Rules.Swell(Phase.Waiting, 0, 0) == 0 && Math.Abs(Rules.Swell(Phase.Waiting, 0, 1.5) - .4) < 1e-9 && Math.Abs(Rules.Swell(Phase.Spinning, 1, 4) - 1) < 1e-9 &&
      Rules.Swell(Phase.Spinning, 0, Rules.Roll) == 0 && Enumerable.Range(0, 100).All(i => Math.Abs(Rules.Swell(Phase.Waiting, 0, i / 10d) - Rules.Swell(Phase.Spinning, i / 10d, 0)) < 1e-9) &&
      Enumerable.Range(0, 59).All(i => Rules.Swell(Phase.Spinning, 2, i / 10d) <= Rules.Swell(Phase.Spinning, 2, (i + 1) / 10d) || i >= 59 - 1), "swell");
string Settings(int[] w, int[] d) => "[2. Wedges]\r\n\r\n" + string.Join("\r\n", w.Select((x, i) =>
    $"## Relative weight.\r\n# Setting type: Int32\r\n# Default value: {d[i]}\r\n# Acceptable value range: From 0 to 100\r\n{(Prize)i}Chance = {x}\r\n"));
int[] first = {4,10,17,18,10,17,22,2}, custom = {4,10,17,18,10,17,22,9};
Check(Rules.HasFirstRates(Settings(first, first)) && !Rules.HasFirstRates(Settings(custom, first)) &&
      !Rules.HasFirstRates(Settings(first, Rules.Defaults)) && !Rules.HasFirstRates(""), "old default rates");
var crowd = new Audience();
bool No() => false;
bool Yes() => true;
crowd.Death(4, true); crowd.Death(5, false);
Check(crowd.Sees(1, 4, Phase.Waiting, false, No) && crowd.Sees(1, 4, Phase.Result, false, No) && !crowd.Sees(1, 4, Phase.Idle, false, No), "witness");
Check(!crowd.Sees(2, 5, Phase.Waiting, false, No) && !crowd.Sees(2, 5, Phase.Spinning, false, Yes), "far away, too late to join");
Check(crowd.Sees(3, 5, Phase.Waiting, false, Yes) && crowd.Sees(3, 5, Phase.Spinning, false, No), "finds the head, then keeps the wheel");
Check(!crowd.Sees(4, 5, Phase.Spinning, false, No) && crowd.Sees(4, 5, Phase.Spinning, true, No) && crowd.Sees(4, 5, Phase.Result, false, No), "dies during the wheel");
crowd.Death(4, false);
Check(!crowd.Sees(5, 4, Phase.Waiting, false, No), "second death out of range");
foreach (var (on, open) in new[] { (false, false), (true, false), (true, true) })
{
    var w = Wire.Pack(new Snapshot { Enabled = on, Open = open });
    var r = Wire.Unpack(1, (int[])w[0], (double[])w[1], (string[])w[2]);
    Check(r.Enabled == on && r.Open == open && ((int[])w[0])[9] != 0 == on, "visibility on the wire");
}
var late = new DeathQueue<int>();
late.Hold(5); late.Hold(9);
Check(late.Holding(49.9) && !late.Holding(50) && late.Used == 0, "hold without a spin");
Check(Rules.Insurance(0,12)==3 && Rules.Insurance(5,12)==8 && Rules.Insurance(25,12)==12, "insurance");
Check(Rules.Tax(0,10,5)==0 && Rules.Tax(5,0,5)==0 && Rules.Tax(1,8,5)==1 &&
      Rules.Tax(20,8,5)==1 && Rules.Tax(21,8,5)==2 && Rules.Tax(100,2,5)==2, "tax");
var claimed = new Wheel(Rules.Defaults).Without(Prize.LifeInsurance);
Check(claimed.Total == 90 && !claimed.Kinds.Contains((int)Prize.LifeInsurance), "insurance leaves the wheel");
for (int i = 0; i < Rules.Defaults.Length; i++)
    if (i != (int)Prize.LifeInsurance)
        Check(Math.Abs(Enumerable.Range(0, claimed.Length).Where(j => claimed.Kinds[j] == i).Sum(claimed.Width) - 360d * Rules.Defaults[i] / 90) < 1e-9, "proportions");
for (int i = 0; i < claimed.Length; i++) Check(claimed.Kinds[i] != claimed.Kinds[(i+1)%claimed.Length], "neighbours after insurance");
var onlyPair = new Wheel(new[] {0,5,0,0,0,0,5,0});
Check(ReferenceEquals(onlyPair, onlyPair.Without(Prize.LifeInsurance)), "no fallback loop");
var sent = new Snapshot { Revision=7, Left=2, Jackpots=1, Serial=3, Actor=4, Index=5, Amount=6, Extracted=8, Tune=1, Enabled=true, Held=true,
    Weights=new[]{1,2,3,4,5,6,7,8}, Stop=12.5, Waited=1.25, Start=99.5, Name="Zoé", Monster="M", Valuable="V", Phase=Phase.Result, Result=Outcome.Claimed };
sent.Ghosts.Add(new Mark { Id=4, Corpse=true, Seconds=30, Start=98 });
sent.Traps.Add(new Mark { Id=1001, Start=97 });
sent.Pings.Add(new Mark { Id=-9, Place=Place.Dealer, Pos=new UnityEngine.Vector3(1.5f,-2,3), Start=96 });
sent.Pings.Add(new Mark { Id=1002, Start=95 });
var parts = Wire.Pack(sent);
var got = Wire.Unpack(11, (int[])parts[0], (double[])parts[1], (string[])parts[2]);
string Text(object x) => System.Text.Json.JsonSerializer.Serialize(x, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
sent.Level = 11;
Check(got != null && got.Ghosts.Count == 1 && got.Traps.Count == 1 && got.Pings.Count == 2 && Text(got) == Text(sent), "snapshot round trip");
Check(Wire.Unpack(11, ((int[])parts[0])[..^1], (double[])parts[1], (string[])parts[2]) == null, "short snapshot");
var broken = (double[])((double[])parts[1]).Clone(); broken[^1] = double.NaN;
Check(Wire.Unpack(11, (int[])parts[0], broken, (string[])parts[2]) == null, "bad number");
Console.WriteLine($"Passed {cases} layouts, 1.5M seeded draws, landings, boundaries, pegs, bite floor and cooldown, autopilot, requests, queue, cap, timeout, wrap and money.");

// Stand-ins for the two game types Snapshot.cs needs.
namespace UnityEngine
{
    struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }
}
namespace DeathLottery
{
    static class Manager { internal static double Clock => 0; }
}
