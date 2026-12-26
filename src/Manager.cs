using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;

namespace DeathLottery
{
    internal sealed partial class Manager : MonoBehaviour, Photon.Realtime.IOnEventCallback
    {
        sealed class Ticket
        {
            internal int Actor;
            internal string Name;
            internal Vector3 Position;
            internal bool Revived;
        }

        internal static Manager Instance;
        internal static bool Host => GameManager.instance && SemiFunc.IsMasterClientOrSingleplayer();
        internal static bool InLevel => GameManager.instance && RunManager.instance && RunManager.instance.levelCurrent &&
            !RunManager.instance.SceneHandoffActive && !RunManager.instance.restarting &&
            SemiFunc.RunIsLevel() && !SemiFunc.RunIsRecording() && LevelGenerator.Instance && LevelGenerator.Instance.Generated &&
            RoundDirector.instance && GameDirector.instance && ValuableDirector.instance && StatsManager.instance && PunManager.instance &&
            (!SemiFunc.IsMultiplayer() || PhotonNetwork.InRoom) &&
            (GameDirector.instance.currentState == GameDirector.gameState.Main ||
             GameDirector.instance.currentState == GameDirector.gameState.Death);
        internal static double Clock => SemiFunc.IsMultiplayer() ? PhotonNetwork.Time : Time.unscaledTimeAsDouble;
        internal Snapshot State = new Snapshot();
        internal bool Active => isActiveAndEnabled && InLevel && session == RoundDirector.instance && State.Enabled;
        internal bool Started => session;
        readonly System.Random random = new System.Random();
        DeathQueue<Ticket> queue = new DeathQueue<Ticket>();
        readonly Dictionary<int, Ticket> lives = new Dictionary<int, Ticket>();
        Ticket current;
        RoundDirector session;
        internal Wheel Configured;
        int master;
        // Test menu: the prize the next real death must land on, and a solo ghost that outlives the wipe.
        int devPrize = -1;
        float devUntil;
        bool devGhost, insured;
        Wheel fullWheel;
        int haulAtStart, limit, each, blockedFrame = -1;
        bool listening, dirty, lastAllowed, faulted;
        WheelView view;
        Audience audience = new Audience();
        static readonly Snapshot hiddenWheel = new Snapshot();

        void Awake() => Instance = this;
        void OnDisable()
        {
            if (listening) PhotonNetwork.RemoveCallbackTarget(this);
            listening = false;
            Clear();
        }
        void OnDestroy() => Instance = null;

        void Clear()
        {
            session = null;
            master = 0;
            Configured = null;
            queue = new DeathQueue<Ticket>();
            current = null;
            lives.Clear();
            audience = new Audience();
            State = new Snapshot();
            dirty = faulted = false;
            blockedFrame = devPrize = -1;
            devGhost = insured = false;
            ResetNetwork();
            CleanUp();
        }

        internal void Abort(Exception ex)
        {
            queue.Release();
            blockedFrame = devPrize = -1;
            devGhost = false;
            State.Enabled = State.Held = false;
            State.Phase = Phase.Idle;
            State.Ghosts.Clear();
            State.Traps.Clear();
            State.Pings.Clear();
            dirty = faulted = true;
            Plugin.Log.LogError(ex);
            CleanUp();
        }

        void CleanUp()
        {
            try { ClearEffects(); }
            catch (Exception e) { Plugin.Log.LogWarning(e.Message); }
            finally { view?.Dispose(); view = null; }
        }

        void Session()
        {
            var round = InLevel ? RoundDirector.instance : null;
            int currentMaster = round && SemiFunc.IsMultiplayer() ? PhotonNetwork.MasterClient?.ActorNumber ?? -1 : 0;
            if (ReferenceEquals(round, session) && master == currentMaster) return;
            Clear();
            if (!round) return;
            session = round;
            master = currentMaster;
            nonce = random.Next(1, int.MaxValue);
            if (!Host) return;
            haulAtStart = SemiFunc.StatGetRunTotalHaul();
            State.Level = nonce;
            State.Enabled = ModConfig.Enabled.Value;
            State.Open = !ModConfig.WitnessesOnly.Value;
            State.Left = limit = ModConfig.Limit.Value;
            each = ModConfig.Each.Value;
            lastAllowed = ModConfig.LastDeath.Value;
            int[] weights = ModConfig.Weights.Select(c => c.Value).ToArray();
            State.Use(Configured = fullWheel = new Wheel(weights));
            if (!weights.SequenceEqual(Configured.Weights))
                Plugin.Log.LogWarning("Added fallback prize. Effective weights " + string.Join(",", Configured.Weights));
            dirty = true;
        }

        // Only the host needs this deadline. Keep the hard cap independent of Photon clock corrections.
        static double HoldTime => Time.realtimeSinceStartupAsDouble;
        static bool Wiped() => !GameDirector.instance.PlayerList.Any(p => p && !p.isDisabled);
        internal bool HoldCheck => Active && Host && (queue.Holding(HoldTime) || devGhost && State.Ghosts.Count > 0) && Wiped();
        internal bool CanPress => State.Phase == Phase.Waiting && State.Actor == Local && PlayerAvatar.instance &&
            (State.Test || PlayerAvatar.instance.isDisabled) && State.Age < Rules.Wait;
        internal bool BlockJump => Active && PlayerAvatar.instance && PlayerAvatar.instance.isDisabled &&
            (CanPress || blockedFrame == Time.frameCount ||
             Possessed(PlayerAvatar.instance.playerDeathHead) && PlayerAvatar.instance.playerDeathHead.spectated);

        // The Steam id survives a reconnection, the actor number does not.
        static string Seat(PlayerAvatar p) => SemiFunc.IsMultiplayer() && !string.IsNullOrEmpty(p.steamID) ? p.steamID : Actor(p).ToString();

        static Ticket TicketFor(PlayerAvatar p)
        {
            string name = p.playerName;
            if (string.IsNullOrWhiteSpace(name)) name = SemiFunc.PlayerGetName(p);
            return new Ticket { Actor = Actor(p), Position = p.transform.position,
                Name = (name ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim() };
        }

        internal void Death(PlayerAvatar p)
        {
            // Every player notes this for themselves: the host cannot know who will still be close when the wheel starts.
            if (p && session && PlayerAvatar.instance)
                audience.Death(Actor(p), Close(p.transform.position));
            if (!Host || !p || !p.isDisabled || !p.deadSet) return;
            Session();
            if (!Active || Actor(p) <= 0) return;
            var t = TicketFor(p);
            bool last = Wiped();
            if (lives.TryGetValue(t.Actor, out var previous)) previous.Revived = true;
            if (devPrize >= 0 && p.isLocal && State.Phase == Phase.Idle)
            {
                int prize = devPrize;
                devPrize = -1;
                if (Time.unscaledTime < devUntil)
                {
                    if (last) queue.Hold(HoldTime);
                    devGhost = prize == (int)Prize.LastWill || prize == (int)Prize.ExquisiteCorpse;
                    lives[t.Actor] = t;
                    Begin(t, prize, true);
                    return;
                }
            }
            devGhost = false;
            // A wheel already turning can still save a wipe, even when no spin is left for this death.
            if (last && lastAllowed && !State.Test && (State.Phase == Phase.Waiting || State.Phase == Phase.Spinning)) queue.Hold(HoldTime);
            if (!queue.Admit(t, limit, last, lastAllowed, HoldTime, Seat(p), each)) return;
            lives[t.Actor] = t;
            // Never announce more spins than the players present can still use.
            State.Left = Math.Min(limit - queue.Used, GameDirector.instance.PlayerList.Where(x => x)
                .Sum(x => Math.Max(0, each - queue.Spent(Seat(x)))));
            if (State.Test) State.Phase = Phase.Idle;
            if (State.Phase == Phase.Idle) Begin(queue.Next(), -1, false);
            dirty = true;
        }

        static bool Close(Vector3 at) =>
            (PlayerAvatar.instance.transform.position - at).sqrMagnitude <= Audience.Range * Audience.Range;

        // Close is not enough here: a wheel popping up through a wall would give the body away.
        bool FindsHead()
        {
            var head = Head(State.Actor);
            var camera = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : null;
            return head && camera && Close(head.physGrabObject.centerPoint) &&
                Clear(camera.transform.position, head.physGrabObject.centerPoint, PlayerAvatar.instance.transform, head.transform);
        }

        bool Watching() => PlayerAvatar.instance && audience.Sees(State.Serial, State.Actor, State.Phase,
            State.Open || PlayerAvatar.instance.isDisabled || State.Test && State.Actor == Local, FindsHead);

        internal void Returned(PlayerAvatar p)
        {
            if (!p || p.isDisabled || !session) return;
            int id = Actor(p);
            if (lives.TryGetValue(id, out var ticket)) ticket.Revived = true;
            EndCorpse(id, false);
            var head = p.playerDeathHead;
            if (head && lights.TryGetValue(head, out var light))
            {
                if (light) Destroy(light.gameObject);
                lights.Remove(head);
                lit.Remove(head);
            }
            moves.Remove(id);
            lastPing.Remove(id);
            if (Host) queue.Release();
            if (State.Ghosts.RemoveAll(g => g.Id == id) != 0) dirty = true;
            if (p.isLocal) RestoreCamera();
        }

        void Begin(Ticket ticket, int forced, bool test)
        {
            current = ticket;
            State.Test = test;
            State.Actor = ticket.Actor;
            State.Name = ticket.Name;
            State.Serial++;
            State.Amount = 0;
            State.Monster = State.Valuable = "";
            State.Use(test && forced >= 0 && Configured.Weights[forced] == 0 ? new Wheel(Rules.Defaults) : Configured);
            State.Index = forced < 0 ? State.Layout.Draw(random) : Array.IndexOf(State.Layout.Kinds, forced);
            State.Stop = State.Layout.Stop(State.Index, random);
            State.Tune = random.Next(Tunes.Count);
            State.Waited = 0;
            Set(Phase.Waiting);
        }

        void Set(Phase phase)
        {
            if (phase == Phase.Spinning) State.Waited = State.Age;
            State.Phase = phase;
            State.Start = Clock;
            dirty = true;
        }

        void Roll(int sender, int serial)
        {
            var p = Avatar(sender);
            if (p && Rules.AcceptSpin(State.Phase, State.Serial, serial, State.Actor, sender, p.isDisabled, State.Test, State.Age))
                Set(Phase.Spinning);
        }

        void Advance()
        {
            if (queue.HeldSince.HasValue && (!queue.Holding(HoldTime) || !Wiped())) queue.Release();
            switch (State.Phase)
            {
                case Phase.Waiting:
                    var p = Avatar(State.Actor);
                    if (State.Age >= Rules.Wait || !p || (!State.Test && !p.isDisabled)) Set(Phase.Spinning);
                    break;
                case Phase.Spinning when State.Age >= Rules.Spin:
                    Set(Phase.Result);
                    if (!State.Test && State.Kind == (int)Prize.Resurrection) State.Jackpots++;
                    State.Result = Apply((Prize)State.Kind, current, State.Test);
                    break;
                case Phase.Result when State.Age >= Rules.Card:
                    if (queue.Count > 0) Begin(queue.Next(), -1, false);
                    else { queue.Release(); current = null; State.Use(Configured); State.Index = 0; State.Test = false; Set(Phase.Idle); }
                    break;
            }
            State.Held = HoldCheck;
            State.Extracted = Extracted;
        }

        void Update()
        {
            try
            {
                if (!listening && GameManager.instance)
                {
                    PhotonNetwork.AddCallbackTarget(this);
                    listening = true;
                }
                Session();
                if (!session) return;
                NetworkTick();
                if (faulted || !State.Enabled) return;
                if (CanPress && InputManager.instance && SemiFunc.NoTextInputsActive() && InputManager.instance.KeyDown(InputKey.Jump))
                {
                    blockedFrame = Time.frameCount;
                    if (Host) Roll(Local, State.Serial);
                    else Request(SpinRequest, State.Serial);
                }
                if (Host) Advance();
                EffectsTick();
                if (Host && dirty) Publish();
                var wheel = Watching() ? State : hiddenWheel;
                if (wheel.Phase != Phase.Idle || ghostSeconds > 0 || signs.Count > 0) view ??= new WheelView();
                view?.Show(wheel, ghostSeconds, CanPress, drivingCorpse, Time.unscaledTime < noteUntil ? note : "");
                view?.Signs(signs);
                if (chime) view?.Blip(true);
                chime = false;
            }
            catch (Exception ex) { Abort(ex); }
        }
    }
}
