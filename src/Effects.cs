using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace DeathLottery
{
    internal sealed partial class Manager
    {
        readonly Dictionary<int, (Vector3 pos, double time)> destinations = new Dictionary<int, (Vector3, double)>();
        internal readonly HashSet<PhysGrabObjectImpactDetector> Trapped = new HashSet<PhysGrabObjectImpactDetector>();
        readonly Dictionary<Component, Light> lights = new Dictionary<Component, Light>();
        readonly HashSet<Component> lit = new HashSet<Component>();
        readonly List<(EnemyParent enemy, Vector3 pos, double start, float next)> calls =
            new List<(EnemyParent, Vector3, double, float)>();
        int Extracted => Math.Max(0, SemiFunc.StatGetRunTotalHaul() - haulAtStart);

        Outcome Apply(Prize kind, Ticket ticket, bool test)
        {
            var p = Avatar(ticket.Actor);
            var pos = ticket.Position;
            switch (kind)
            {
                case Prize.Resurrection:
                case Prize.LastWill:
                case Prize.ExquisiteCorpse:
                    if (!p) return Outcome.Left;
                    if (ticket.Revived || !p.isDisabled || !p.deadSet) return Outcome.Alive;
                    if (!p.playerDeathHead || !p.playerDeathHead.triggered || !p.playerDeathHead.physGrabObject)
                        return Outcome.NoHead;
                    if (kind == Prize.Resurrection) return Revive(p, pos);
                    bool corpse = kind == Prize.ExquisiteCorpse;
                    if (corpse && Wiped())
                    {
                        if (!test) return Outcome.Wipe;
                        devGhost = true;
                    }
                    EndCorpse(ticket.Actor, false);
                    moves.Remove(ticket.Actor);
                    lastPing.Remove(ticket.Actor);
                    State.Ghosts.RemoveAll(m => m.Id == ticket.Actor);
                    int seconds = corpse ? ModConfig.CorpseTime.Value : 60;
                    State.Ghosts.Add(new Mark { Id = ticket.Actor, Start = Clock, Corpse = corpse, Seconds = seconds });
                    if (corpse) State.Amount = seconds;
                    return corpse ? Outcome.Loose : Outcome.Ghost;
                case Prize.LifeInsurance:
                    // One payout per level, then the wedge leaves the wheel for the whole team.
                    if (!test)
                    {
                        if (insured) return Outcome.Claimed;
                        insured = true;
                        Configured = Configured.Without(Prize.LifeInsurance);
                    }
                    State.Amount = Rules.Insurance(SemiFunc.RunGetLevelsCompleted(), ModConfig.Cap.Value);
                    Pay(State.Amount);
                    return Outcome.Paid;
                case Prize.FuneralTax:
                    if (Extracted <= 0) return Outcome.Empty;
                    State.Amount = Rules.Tax(Extracted, SemiFunc.StatGetRunCurrency(), ModConfig.Tax.Value);
                    if (State.Amount == 0) return Outcome.Broke;
                    Pay(-State.Amount);
                    return Outcome.Taxed;
                case Prize.HungryMonster:
                    if (!EnemyDirector.instance) return Outcome.NoEnemy;
                    var enemy = EnemyDirector.instance.enemiesSpawned.Where(CanInvestigate)
                        .OrderBy(e => (e.Enemy.transform.position - pos).sqrMagnitude).FirstOrDefault();
                    if (!enemy) return Outcome.NoEnemy;
                    State.Monster = enemy.name;
                    enemy.Enemy.StateInvestigate.Set(pos, false);
                    calls.Add((enemy, pos, Clock, Time.time + 1));
                    return Outcome.Called;
                case Prize.Coffin:
                    var v = ValuableDirector.instance.valuableList.Where(Eligible)
                        .Where(x => (x.physGrabObject.centerPoint - pos).sqrMagnitude <= 900)
                        .OrderBy(x => (x.physGrabObject.centerPoint - pos).sqrMagnitude).FirstOrDefault();
                    if (!v) return Outcome.NoLoot;
                    State.Valuable = v.name;
                    State.Traps.Add(new Mark { Id = Id(v), Start = Clock });
                    return Outcome.Trapped;
                default: return Outcome.Nothing;
            }
        }

        // Extraction updates the cumulative run haul and wallet. Bonuses and taxes affect only the wallet.
        static void Pay(int delta)
        {
            SemiFunc.StatSetRunCurrency(SemiFunc.StatGetRunCurrency() + delta);
            if (CurrencyUI.instance && CurrencyUI.instance.Text) CurrencyUI.instance.FetchCurrency();
        }

        static bool CanInvestigate(EnemyParent e)
        {
            if (!e || !e.Spawned || e.forceLeave || !e.Enemy || !e.Enemy.isActiveAndEnabled ||
                !e.Enemy.HasStateInvestigate || !e.Enemy.StateInvestigate || !e.Enemy.StateInvestigate.isActiveAndEnabled) return false;
            if (e.Enemy.Health && e.Enemy.Health.dead) return false;
            var state = e.Enemy.CurrentState;
            if (state == EnemyState.Despawn || state == EnemyState.Spawn || state == EnemyState.Stunned) return false;
            return e.Enemy.StateInvestigate.OnlyEvent || state == EnemyState.Roaming ||
                state == EnemyState.Investigate || state == EnemyState.ChaseEnd || state == EnemyState.ChaseSlow;
        }

        static int Id(ValuableObject v) => SemiFunc.IsMultiplayer() ? (v.photonView ? v.photonView.ViewID : 0) : v.GetInstanceID();
        static ValuableObject Resolve(int id)
        {
            if (!SemiFunc.IsMultiplayer()) return ValuableDirector.instance.valuableList.FirstOrDefault(v => v && v.GetInstanceID() == id);
            var pv = PhotonView.Find(id);
            return pv ? pv.GetComponent<ValuableObject>() : null;
        }
        bool Eligible(ValuableObject v) => v && v.isActiveAndEnabled && v.dollarValueCurrent > 0 && v.physGrabObject &&
            v.impactDetector && !v.impactDetector.inCart && !v.committedToExtraction && v.roomVolumeCheck &&
            !v.roomVolumeCheck.inExtractionPoint && Id(v) != 0 && !State.Traps.Any(m => m.Id == Id(v));

        static bool ClearSpot(Vector3 pos)
        {
            if (Physics.CheckCapsule(pos + Vector3.up * .39f, pos + Vector3.up * 1.48f, .34f,
                SemiFunc.LayerMaskGetShouldHits(), QueryTriggerInteraction.Ignore)) return false;
            foreach (var other in GameDirector.instance.PlayerList)
                if (other && !other.isDisabled && (other.transform.position - pos).sqrMagnitude < 1.1f) return false;
            return true;
        }

        static bool FindSpot(PlayerAvatar dead, Vector3 origin, out Vector3 pos)
        {
            var near = GameDirector.instance.PlayerList.Where(a => a && !a.isDisabled && !a.deadSet)
                .OrderBy(a => (a.transform.position - origin).sqrMagnitude).FirstOrDefault();
            pos = default;
            if (!near)
            {
                // Truck interiors need not have an enemy navmesh. Use the actual player spawns.
                if (dead.spawned && !dead.spawnDebug && ClearSpot(dead.spawnPosition))
                {
                    pos = dead.spawnPosition;
                    return true;
                }
                foreach (var point in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
                    if (point && !point.debug && ClearSpot(point.transform.position))
                    {
                        pos = point.transform.position;
                        return true;
                    }
                return false;
            }
            var anchor = near.transform.position;
            if (!NavMesh.SamplePosition(anchor, out var start, 2, NavMesh.AllAreas)) return false;
            for (int i = 0; i < 32; i++)
            {
                var sample = start.position + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * (i < 16 ? 1.6f : 2.6f);
                if (!NavMesh.SamplePosition(sample, out var hit, .75f, NavMesh.AllAreas) ||
                    NavMesh.Raycast(start.position, hit.position, out _, NavMesh.AllAreas) ||
                    !Physics.Raycast(hit.position + Vector3.up * .5f, Vector3.down, out var floor, 1,
                        LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) || floor.normal.y < .8f ||
                    !ClearSpot(floor.point)) continue;
                pos = floor.point + .08f * Vector3.up;
                return true;
            }
            return false;
        }

        Outcome Revive(PlayerAvatar p, Vector3 origin)
        {
            if (!p.playerHealth || !FindSpot(p, origin, out var pos)) return Outcome.Unsafe;
            int actor = Actor(p);
            // Reliable channel zero, immediately before vanilla ReviveRPC on the same channel.
            destinations[actor] = (pos, Clock);
            Send(Photon.Realtime.ReceiverGroup.Others, true, Tag, State.Level, Destination, actor, pos);
            p.Revive();
            if (p.isDisabled) return Outcome.Unsafe;
            p.playerHealth.HealOther(24, true); // ReviveRPC already gives the owner one HP.
            return Outcome.Revived;
        }

        internal Vector3 ReviveCenter(PlayerAvatar p, Vector3 natural)
        {
            int id = Actor(p);
            if (!Active || !destinations.TryGetValue(id, out var d)) return natural;
            destinations.Remove(id);
            return Rules.Age(Clock, d.time) <= 3 ? d.pos + Vector3.up * .25f : natural;
        }

        void Illuminate(Component target, bool ghost, float age, bool corpse = false)
        {
            var body = ghost ? ((PlayerDeathHead)target).physGrabObject : ((ValuableObject)target).physGrabObject;
            Glow(target, (body ? body.centerPoint : target.transform.position) + Vector3.up * (ghost ? .35f : .6f), ghost ? 3 : 4,
                corpse ? new Color(1, .64f, .14f) : ghost ? new Color(.55f, .94f, 1) : new Color(1, .025f, .008f),
                ghost ? 1.6f + .3f * Mathf.Sin(age * 3) : age < 5 ? 4 + 3 * Mathf.Sin(age * 7) : .85f);
        }

        void Glow(Component target, Vector3 at, float range, Color color, float intensity)
        {
            lit.Add(target);
            if (!lights.TryGetValue(target, out var light) || !light)
            {
                light = new GameObject("Death Lottery glow").AddComponent<Light>();
                lights[target] = light;
                light.renderMode = LightRenderMode.ForcePixel;
                light.type = LightType.Point;
                light.range = range;
                light.shadows = LightShadows.None;
            }
            light.color = color;
            light.transform.position = at;
            light.intensity = intensity;
        }

        void EffectsTick()
        {
            lit.Clear();
            Trapped.Clear();
            if (Host)
            {
                for (int i = calls.Count - 1; i >= 0; i--)
                {
                    var c = calls[i];
                    if (!c.enemy || !c.enemy.Spawned || Rules.Age(Clock, c.start) >= 10) { calls.RemoveAt(i); continue; }
                    if (Time.time < c.next) continue;
                    if (CanInvestigate(c.enemy)) c.enemy.Enemy.StateInvestigate.Set(c.pos, false);
                    c.next = Time.time + 1;
                    calls[i] = c;
                }
                State.Traps.RemoveAll(m => !Resolve(m.Id));
            }
            foreach (var m in State.Traps)
            {
                var v = Resolve(m.Id);
                if (!v || !v.impactDetector) continue;
                Trapped.Add(v.impactDetector);
                Illuminate(v, false, (float)Rules.Age(Clock, m.Start));
            }
            GhostTick();
            if (lights.Count > lit.Count)
                foreach (var key in lights.Keys.Where(k => !k || !lit.Contains(k)).ToArray())
                {
                    if (lights[key]) Destroy(lights[key].gameObject);
                    lights.Remove(key);
                }
        }

        void ClearEffects()
        {
            Trapped.Clear();
            ClearCorpses();
            calls.Clear();
            moves.Clear();
            lastPing.Clear();
            ClearPings();
            RestoreHead();
            note = "";
            readyAt = 0;
            ghostSeconds = 0;
            foreach (var light in lights.Values) if (light) Destroy(light.gameObject);
            lights.Clear();
            lit.Clear();
            RestoreCamera();
        }
    }
}
