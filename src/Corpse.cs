using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DeathLottery
{
    internal sealed partial class Manager
    {
        sealed class Corpse
        {
            internal PlayerDeathHead Head;
            internal double Start, LastInput, LastBite, Hop;
            internal float PlanAt, ReleasedAt, HonkAt, Chatter;
            internal Vector3 Waypoint;
            internal Quaternion Rest;
            internal bool Held;
            internal Transform Rig, Jaw, Hat, Key;
            internal AudioSource Voice;
            internal int Excluded, Seconds;
            internal readonly NavMeshPath Path = new NavMeshPath();
        }

        readonly Dictionary<int, Corpse> corpses = new Dictionary<int, Corpse>();
        readonly List<(AudioSource voice, float until)> finales = new List<(AudioSource, float)>();
        CorpseModel model;
        bool drivingCorpse;

        internal bool IsCorpse(PlayerDeathHead head)
        {
            if (!head || !head.triggered || !head.playerAvatar || corpses.Count == 0) return false;
            return corpses.TryGetValue(Actor(head.playerAvatar), out var c) && c.Head == head;
        }

        internal bool Quiet(Rigidbody body)
        {
            if (corpses.Count == 0 || !body) return false;
            foreach (var c in corpses.Values)
                if (c.Head && c.Head.physGrabObject && c.Head.physGrabObject.rb == body) return true;
            return false;
        }

        void Dress(Mark mark, PlayerDeathHead head, float age)
        {
            model ??= new CorpseModel();
            var body = head.physGrabObject;
            var c = new Corpse
            {
                Head = head, Start = mark.Start, Seconds = mark.Seconds, LastInput = mark.Start,
                LastBite = mark.Start - 10, Hop = mark.Start - 10, HonkAt = age + 6 + mark.Id%4
            };
            corpses.Add(mark.Id, c);
            // Keep the head's layer, trigger volumes and raycast grab targets. Only filter contacts.
            int mask = LayerMask.GetMask("PhysGrabObject", "PhysGrabObjectHinge", "PhysGrabObjectCart",
                "StaticGrabObject", "Enemy", "Player", "PlayerOnlyCollision");
            c.Excluded = mask & ~(int)body.rb.excludeLayers;
            body.rb.excludeLayers = (int)body.rb.excludeLayers | c.Excluded;
            c.Rig = new GameObject("Exquisite Corpse").transform;
            c.Rig.position = body.centerPoint;
            c.Rig.rotation = head.transform.rotation;
            c.Rig.SetParent(head.meshHeadParent ? head.meshHeadParent.transform : head.transform, true);
            c.Rest = c.Rig.localRotation;
            model.Part("Upper", c.Rig, Vector3.zero);
            c.Jaw = model.Part("Jaw", c.Rig, new Vector3(0, -.153f, .075f));
            c.Hat = model.Part("Hat", c.Rig, new Vector3(.069f, .173f, 0));
            c.Key = model.Part("Key", c.Rig, new Vector3(.292f, -.142f, .082f));
            c.Voice = new GameObject("Party favours").AddComponent<AudioSource>();
            c.Voice.transform.position = body.centerPoint;
            c.Voice.playOnAwake = false;
            c.Voice.spatialBlend = 1;
            c.Voice.dopplerLevel = 0;
            c.Voice.rolloffMode = AudioRolloffMode.Linear;
            c.Voice.minDistance = 1;
            c.Voice.maxDistance = 12;
            if (AudioManager.instance && AudioManager.instance.SoundMasterGroup) c.Voice.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup; // follows the game's volume settings
            c.Voice.volume = ModConfig.Volume.Value / 100f;
            if (age < 1) model.Burst(c.Voice.gameObject);
        }

        static bool Carried(PhysGrabObject body) => body.grabbed || body.playerGrabbing.Count > 0;

        void Animate(Corpse c, float age)
        {
            var h = c.Head;
            var body = h.physGrabObject;
            bool held = Carried(body);
            float speed = Mathf.Clamp01(body.rbVelocity.magnitude / 4);
            c.Chatter += Time.deltaTime * (14 + speed*26);
            float bite = (float)Rules.Age(Clock, c.LastBite);
            float gap = bite >= 0 && bite < .25f ? 22 * Mathf.Max(0, 1 - bite*7) : 6 + 5*Mathf.Sin(c.Chatter);
            c.Jaw.localRotation = Quaternion.Euler(gap, 0, 0);
            c.Key.localRotation = Quaternion.Euler(c.Chatter*9, 0, 0);
            c.Hat.localRotation = Quaternion.Euler(4*Mathf.Sin(c.Chatter*.48f), 0, 3*Mathf.Cos(c.Chatter));
            c.Rig.localRotation = c.Rest * Quaternion.Euler(0, 0, held ? 13*Mathf.Sin(age*24) : 0);
            c.Rig.gameObject.SetActive(!h.playerAvatar.isLocal || !h.spectated);
            c.Voice.transform.position = body.centerPoint;
            c.Voice.volume = ModConfig.Volume.Value / 100f;
            if (age >= c.HonkAt)
            {
                c.HonkAt = age + 6 + Mathf.Repeat(age * 5.3f, 4);
                c.Voice.PlayOneShot(model.Honk);
            }
        }

        void EndCorpse(int actor, bool expired)
        {
            if (!corpses.TryGetValue(actor, out var c)) return;
            corpses.Remove(actor);
            moves.Remove(actor);
            var body = c.Head ? c.Head.physGrabObject : null;
            if (body && body.rb) body.rb.excludeLayers = (int)body.rb.excludeLayers & ~c.Excluded;
            if (c.Rig) Destroy(c.Rig.gameObject);
            if (!c.Voice) return;
            c.Voice.Stop();
            if (expired && body && c.Head.triggered)
            {
                model.Burst(c.Voice.gameObject);
                c.Voice.PlayOneShot(model.Squeak);
                finales.Add((c.Voice, Time.unscaledTime + .8f));
            }
            else Destroy(c.Voice.gameObject);
        }

        void ReconcileCorpses()
        {
            for (int i = finales.Count-1; i >= 0; i--)
            {
                var f = finales[i];
                if (f.voice) f.voice.volume = ModConfig.Volume.Value / 100f;
                if (Time.unscaledTime < f.until) continue;
                if (f.voice) Destroy(f.voice.gameObject);
                finales.RemoveAt(i);
            }
            if (corpses.Count == 0) return;
            foreach (int id in corpses.Keys.ToArray())
            {
                var c = corpses[id];
                bool expired = Rules.Age(Clock, c.Start) >= c.Seconds;
                if (expired || !c.Head || Head(id) != c.Head ||
                    !State.Ghosts.Any(g => g.Id == id && g.Corpse && g.Start == c.Start))
                    EndCorpse(id, expired);
            }
        }

        void ClearCorpses()
        {
            foreach (int id in corpses.Keys.ToArray()) EndCorpse(id, false);
            foreach (var f in finales) if (f.voice) Destroy(f.voice.gameObject);
            finales.Clear();
            model?.Dispose();
            model = null;
            drivingCorpse = false;
        }

        void Trick(int actor, int op, double start)
        {
            if (!corpses.TryGetValue(actor, out var c) || !(Math.Abs(Rules.Age(c.Start, start)) <= .001) ||
                !Ghost(actor) || !c.Head || Head(actor) != c.Head || !c.Head.spectated || c.Head.overrideSpectated) return;
            var body = c.Head.physGrabObject;
            if (Carried(body) || !body.rb || body.rb.isKinematic) return;
            c.LastInput = Clock;
            if (op == BiteRequest) Bite(c, true);
            else if (Rules.Age(Clock, c.Hop) >= .65 &&
                Physics.Raycast(body.centerPoint, Vector3.down, .58f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
            {
                c.Hop = Clock;
                body.rb.AddForce(Vector3.up * 3.5f, ForceMode.VelocityChange);
            }
        }

        void Bite(Corpse c, bool manual)
        {
            if (!Rules.CanBite(Carried(c.Head.physGrabObject), Clock, c.LastBite)) return;
            var from = c.Head.physGrabObject.centerPoint;
            int victim = 0;
            float best = 1.2f * 1.2f;
            foreach (var player in GameDirector.instance.PlayerList)
            {
                if (!player || player.isDisabled || player.deadSet || !player.playerHealth) continue;
                Vector3 to = player.transform.position + Vector3.up * .4f;
                float distance = (to-from).sqrMagnitude;
                if (distance > best || Physics.Linecast(from, to, LayerMask.GetMask("Default", "PhysGrabObjectHinge"),
                    QueryTriggerInteraction.Ignore)) continue;
                best = distance;
                victim = Actor(player);
            }
            if (!manual && victim == 0) return;
            int actor = Actor(c.Head.playerAvatar);
            Chomp(actor, victim);
            Send(Photon.Realtime.ReceiverGroup.Others, true, Tag, State.Level, ChompEvent, actor, victim);
        }

        void Chomp(int actor, int victim)
        {
            if (!corpses.TryGetValue(actor, out var c) || !c.Head || !c.Voice) return;
            c.LastBite = Clock;
            c.Voice.PlayOneShot(model.Chomp);
            var p = PlayerAvatar.instance;
            if (victim != Local || !p || p.deadSet || p.isDisabled || !p.playerHealth || !PlayerController.instance) return;
            // Clamp against the owner's current HP, even if another hit landed in transit.
            int damage = Rules.BiteDamage(p.playerHealth.health);
            if (damage > 0) p.playerHealth.Hurt(damage, false);
            Vector3 away = Vector3.ProjectOnPlane(p.transform.position - c.Head.physGrabObject.centerPoint, Vector3.up);
            PlayerController.instance.ForceImpulse(away.normalized * .65f);
        }

        static Vector3 Plan(Corpse c, Vector3 from)
        {
            const int areas = NavMesh.AllAreas;
            if (NavMesh.SamplePosition(from, out var start, 1.25f, areas))
            {
                foreach (var p in GameDirector.instance.PlayerList.Where(p => p && !p.isDisabled && !p.deadSet &&
                    (p.transform.position-from).sqrMagnitude <= 400).OrderBy(p => (p.transform.position-from).sqrMagnitude))
                {
                    if (!NavMesh.SamplePosition(p.transform.position, out var end, 1, areas) ||
                        !NavMesh.CalculatePath(start.position, end.position, areas, c.Path) ||
                        c.Path.status != NavMeshPathStatus.PathComplete) continue;
                    var corners = c.Path.corners;
                    float length = 0;
                    for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i-1],corners[i]);
                    if (length <= 20) return corners.Length > 1 ? corners[1] : end.position;
                }
            }
            float angle = Mathf.Floor(Time.time / 1.7f) * 137 + c.Head.GetInstanceID()%360;
            for (int j = 0; j < 6; j++)
            {
                var step = Quaternion.Euler(0, angle + j*60, 0) * Vector3.forward * 1.6f;
                if (!Physics.Raycast(from, step, 1.6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) &&
                    Physics.Raycast(from+step, Vector3.down, 1, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                    return from+step;
            }
            return from;
        }

        static void Face(PhysGrabObject body, Vector3 facing, float roll)
        {
            facing.y = 0;
            if (facing.sqrMagnitude < .01f) facing = Vector3.forward;
            var target = Quaternion.LookRotation(facing) * Quaternion.Euler(0,0,roll);
            var rotation = target * Quaternion.Inverse(body.rb.rotation);
            rotation.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            body.rb.AddTorque(Vector3.ClampMagnitude(axis * (angle * 2.4f) - body.rb.angularVelocity * 18, 110),
                ForceMode.Acceleration);
        }

        bool Waddle(Corpse c, ref Vector3 input)
        {
            var h = c.Head;
            var body = h.physGrabObject;
            if (Carried(body))
            {
                c.Held = true;
                return false;
            }
            if (c.Held)
            {
                c.Held = false;
                c.ReleasedAt = Time.time + .6f;
            }
            if (Time.time < c.ReleasedAt) return false;
            bool auto = Rules.Autopilot(h.spectated, Clock, c.LastInput);
            if (auto && (h.inExtractionPoint || h.inTruck)) return false;
            if (auto)
            {
                if (Time.time >= c.PlanAt)
                {
                    c.Waypoint = Plan(c, body.centerPoint);
                    c.PlanAt = Time.time + .32f;
                }
                input = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(c.Waypoint-body.centerPoint, Vector3.up), 1);
                Bite(c,false);
            }
            var facing = auto ? input : h.playerAvatar.localCamera.GetOverrideTransform().forward;
            Face(body, facing, 9*Mathf.Sin(Time.time*11));
            return true;
        }
    }
}
