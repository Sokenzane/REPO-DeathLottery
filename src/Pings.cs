using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeathLottery
{
    internal enum Place { None, Machine, Safe, Dealer }

    /// <summary>
    /// Fixed props from the optional Vending Machines, Safe Cracking and Black Market mods. They have no Photon
    /// view, so only the host looks them up and everyone else receives a kind and a position.
    /// </summary>
    internal static class Landmarks
    {
        internal struct Spot
        {
            internal Place Kind;
            internal int Id;
            internal Transform Root;
            internal Vector3 Center;
        }

        sealed class Link
        {
            internal Place Kind;
            internal string Guid, Type;
            internal float Height;
            Type type;
            bool resolved;
            internal Type Found
            {
                get
                {
                    if (resolved) return type;
                    resolved = true;
                    if (Chainloader.PluginInfos.TryGetValue(Guid, out var info) && info.Instance)
                    {
                        type = info.Instance.GetType().Assembly.GetType(Type);
                        if (type == null || !typeof(Component).IsAssignableFrom(type))
                        {
                            Plugin.Log.LogWarning($"Last Will cannot mark {Type}, this version is not supported.");
                            type = null;
                        }
                    }
                    return type;
                }
            }
        }

        static readonly Link[] links =
        {
            new Link { Kind = Place.Machine, Guid = "Sokenzane.VendingMachines", Type = "VendingMachines.Cabinet", Height = 1.1f },
            new Link { Kind = Place.Safe, Guid = "Sokenzane.SafeCracking", Type = "SafeCracking.SafeTag", Height = .5f },
            new Link { Kind = Place.Dealer, Guid = "Sokenzane.BlackMarket", Type = "BlackMarket.VendorVisual", Height = 1 }
        };

        internal static List<Spot> All()
        {
            var spots = new List<Spot>();
            foreach (var link in links)
            {
                if (link.Found == null) continue;
                // A safe tags several of its parts, all under one root.
                foreach (var root in Object.FindObjectsByType(link.Found, FindObjectsSortMode.None).Select(c => ((Component)c).transform.root).Distinct())
                    spots.Add(new Spot { Kind = link.Kind, Root = root, Center = root.position + Vector3.up * link.Height,
                        Id = root.GetInstanceID() });
            }
            return spots;
        }

        internal static string Name(Place kind) => kind switch
        {
            Place.Machine => Lang.T("Vending machine", "Distributeur"),
            Place.Safe => Lang.T("Safe", "Coffre-fort"),
            Place.Dealer => Lang.T("Black market dealer", "Vendeur du marché noir"),
            _ => ""
        };
    }

    internal sealed partial class Manager
    {
        const float PingTime = 8;

        sealed class Beacon
        {
            internal GameObject Go;
            internal Light Light;
            internal double Start = double.NaN;
        }

        struct Target
        {
            internal PhysGrabObject Body;
            internal Landmarks.Spot Spot;
            internal bool Any => Body || Spot.Kind != Place.None;
        }

        readonly Dictionary<int, Beacon> beacons = new Dictionary<int, Beacon>();
        readonly Dictionary<int, PhysGrabObject> soloPings = new Dictionary<int, PhysGrabObject>();
        readonly List<(string text, Vector3 at)> signs = new List<(string, Vector3)>();

        // Exact aim first, then a forgiving cone around it. Walls and closed doors always block.
        static Target Aimed(PlayerDeathHead head, Vector3 aim)
        {
            var own = head.physGrabObject;
            var from = own.centerPoint;
            var spots = Landmarks.All();
            int players = LayerMask.NameToLayer("Player");
            foreach (var hit in Physics.RaycastAll(from, aim, 25, SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore)
                .OrderBy(x => x.distance))
            {
                if (hit.rigidbody == own.rb || hit.collider.gameObject.layer == players) continue;
                var body = hit.collider.GetComponentInParent<PhysGrabObject>();
                if (Markable(body)) return new Target { Body = body };
                foreach (var s in spots)
                    if (hit.collider.transform.IsChildOf(s.Root)) return new Target { Spot = s };
                break;
            }
            var best = new Target();
            float score = 7;
            float Score(Vector3 center, float radius)
            {
                var to = center - from;
                return to.sqrMagnitude > 625 ? float.MaxValue :
                    Vector3.Angle(aim, to) - Mathf.Atan2(radius, to.magnitude) * Mathf.Rad2Deg;
            }
            var bodies = ValuableDirector.instance.valuableList.Where(v => v).Select(v => v.physGrabObject)
                .Concat(Object.FindObjectsByType<ItemAttributes>(FindObjectsSortMode.None).Select(i => i.GetComponent<PhysGrabObject>()));
            foreach (var b in bodies)
            {
                if (!Markable(b)) continue;
                float s = Score(b.centerPoint, 0);
                if (s >= score || !Clear(from, b.centerPoint, own.transform, b.transform)) continue;
                score = s;
                best = new Target { Body = b };
            }
            foreach (var spot in spots)
            {
                float s = Score(spot.Center, .5f);
                if (s >= score || !Clear(from, spot.Center, own.transform, spot.Root)) continue;
                score = s;
                best = new Target { Spot = spot };
            }
            return best;
        }

        static bool Clear(Vector3 from, Vector3 to, Transform own, Transform target)
        {
            var ray = to - from;
            foreach (var hit in Physics.RaycastAll(from, ray, ray.magnitude,
                LayerMask.GetMask("Default", "PhysGrabObjectHinge", "StaticGrabObject"), QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(target) && !hit.collider.transform.IsChildOf(own)) return false;
            return true;
        }

        static bool Markable(PhysGrabObject b)
        {
            if (!b || b.dead || !b.isActiveAndEnabled || b.isEnemy || b.isPlayer || b.hasHinge || Id(b) == 0 ||
                b.GetComponent<PlayerDeathHead>()) return false;
            var v = b.GetComponent<ValuableObject>();
            if (v) return v.dollarValueCurrent > 0;
            var item = b.GetComponent<ItemEquippable>();
            return !item || !item.IsEquipped();
        }

        static int Id(PhysGrabObject b) => SemiFunc.IsMultiplayer() ? (b.photonView ? b.photonView.ViewID : 0) : b.GetInstanceID();

        PhysGrabObject Pinged(int id)
        {
            if (!SemiFunc.IsMultiplayer()) return soloPings.TryGetValue(id, out var b) ? b : null;
            var pv = PhotonView.Find(id);
            return pv ? pv.GetComponent<PhysGrabObject>() : null;
        }

        void Ping(int actor, Vector3 aim)
        {
            if (!(aim.sqrMagnitude > .98f && aim.sqrMagnitude < 1.02f) || !Ghost(actor) || corpses.ContainsKey(actor) ||
                lastPing.TryGetValue(actor, out double last) && Rules.Age(Clock, last) < 3) return;
            var h = Head(actor);
            if (!h || h.overrideSpectated || !h.spectated || !ValuableDiscover.instance || !Map.Instance) return;
            // Host traces from the actual head, never from a client-supplied position or object id.
            var t = Aimed(h, aim);
            if (!t.Any) return;
            lastPing[actor] = Clock;
            var mark = new Mark { Id = t.Body ? Id(t.Body) : t.Spot.Id, Start = Clock, Place = t.Spot.Kind, Pos = t.Spot.Center };
            if (t.Body && !SemiFunc.IsMultiplayer()) soloPings[mark.Id] = t.Body;
            State.Pings.RemoveAll(m => m.Id == mark.Id && m.Place == mark.Place);
            State.Pings.Add(mark);
            dirty = true;
        }

        void PingTick()
        {
            signs.Clear();
            if (Host) State.Pings.RemoveAll(m => m.Place == Place.None && !Pinged(m.Id));
            foreach (int id in beacons.Keys.Where(k => !State.Pings.Any(m => m.Place != Place.None && m.Id == k)).ToArray())
            {
                if (beacons[id].Go) Destroy(beacons[id].Go);
                beacons.Remove(id);
            }
            if (!Map.Instance || !ValuableDiscover.instance) return;
            foreach (var m in State.Pings)
            {
                float age = (float)Rules.Age(Clock, m.Start);
                if (m.Place != Place.None) { Signpost(m, age); continue; }
                var body = Pinged(m.Id);
                if (!body) continue;
                var v = body.GetComponent<ValuableObject>();
                if (v && !v.discovered) v.DiscoverRPC(); // local: every player runs this, late joiners included
                if (age >= PingTime) continue;
                if (!v || !lit.Contains(v)) Glow(body, body.centerPoint + Vector3.up * .6f, 4, Amber, Pulse(age));
                int beat = Mathf.Max(0, (int)(age / 2));
                if (shownPings.TryGetValue(m.Id, out var seen) && seen.start == m.Start && seen.beat >= beat) continue;
                shownPings[m.Id] = (m.Start, beat);
                ValuableDiscover.instance.New(body,
                    beat == 0 ? ValuableDiscoverGraphic.State.Discover : ValuableDiscoverGraphic.State.Reminder);
            }
        }

        static readonly Color Amber = new Color(1, .86f, .35f);
        static float Pulse(float age) => 4 + 2 * Mathf.Sin(age * 6);

        // A fixed prop has no game highlight: light it, name it on screen and keep a dot on the map for the level.
        void Signpost(Mark m, float age)
        {
            if (!beacons.TryGetValue(m.Id, out var b) || !b.Go)
            {
                b = new Beacon { Go = new GameObject("Death Lottery mark") };
                b.Go.transform.position = m.Pos;
                b.Light = b.Go.AddComponent<Light>();
                b.Light.type = LightType.Point;
                b.Light.renderMode = LightRenderMode.ForcePixel;
                b.Light.shadows = LightShadows.None;
                b.Light.color = Amber;
                b.Light.range = 5;
                // Borrow the sprite of an item so the dot matches the map's own scale.
                var sample = Object.FindObjectsByType<MapCustom>(FindObjectsSortMode.None).FirstOrDefault(x => x.sprite);
                if (sample)
                {
                    var dot = b.Go.AddComponent<MapCustom>();
                    dot.autoAdd = false;
                    dot.sprite = sample.sprite;
                    dot.color = Amber;
                    dot.Add();
                }
                beacons[m.Id] = b;
            }
            b.Light.enabled = age < PingTime;
            if (age >= PingTime) return;
            b.Light.transform.position = m.Pos + Vector3.up * .8f;
            b.Light.intensity = Pulse(age);
            signs.Add((Landmarks.Name(m.Place), m.Pos));
            if (b.Start == m.Start) return;
            b.Start = m.Start;
            if (age < 1 && !(ghostSeconds > 0 && readyAt - Time.unscaledTime > 2)) chime = true;
        }

        void ClearPings()
        {
            foreach (var b in beacons.Values) if (b.Go) Destroy(b.Go);
            beacons.Clear();
            soloPings.Clear();
            signs.Clear();
            shownPings.Clear();
            chime = false;
        }
        bool chime;
    }
}
